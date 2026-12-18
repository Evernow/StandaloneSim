using AnoMech.Core.Native.Interfaces;
using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Bard's songs and their Repertoire — the Song Gauge a ResourceGauge can't hold — written as retail
// writes them. A song sets SongFlags to itself, its last-played bits and (Minstrel's Coda) its coda,
// starts the 45s SongTimer the server counts down, and clears Repertoire. At every 3s mark of the timer
// left (42 down to 3) it rolls 80% for a Repertoire: a stack for the Minuet (Pitch Perfect) or the Paeon,
// half a charge of Bloodletter's group for the Ballad. Leaving the Paeon for another song with stacks
// grants Army's Muse; letting it run out with stacks grants Army's Ethos, which the next song turns into
// Muse. The song statuses and the DoTs themselves come from the JobActions data table.
internal sealed unsafe class BardStateHandler : IUserActionHandler
{
    private const uint MagesBallad = 114, ArmysPaeon = 116, WanderersMinuet = 3559;
    private const uint PitchPerfect = 7404, EmpyrealArrow = 3558, Bloodletter = 110, RadiantFinale = 25785;
    private const uint IronJaws = 3560, WardensPaean = 3561;
    private const uint StraightShot = 98, RefulgentArrow = 7409, WideVolley = 36974, Shadowbite = 16494;
    private const ushort MagesBalladStatus = 2217, ArmysPaeonStatus = 2218, WanderersMinuetStatus = 2216;
    private const ushort HawksEye = 3861, Barrage = 128, WardensPaeanBarrier = 866;
    private const ushort ArmysMuse = 1932, ArmysEthos = 1933;
    private static readonly ushort[] Dots = [124, 129, 1200, 1201];   // Venomous Bite, Windbite, Caustic Bite, Stormbite

    private const float SongSeconds = 45f, ProcSeconds = 3f, DotSeconds = 45f;
    private const float MuseSeconds = 10f, EthosSeconds = 30f, BarrierSeconds = 30f;
    private const float RepertoireChance = 0.8f;
    private const int MinuetMaxRepertoire = 3, PaeonMaxRepertoire = 4;
    private const int SoulVoicePerRepertoire = 5, SoulVoiceMax = 100;
    private const int SoulVoiceLevel = 80, ArmysMuseLevel = 78, CodaLevel = 90;
    // A Ballad Repertoire cuts the group by half a charge.
    private const float BalladRecastCut = 7.5f;
    private const SongFlags SongMask = (SongFlags)3, LastPlayedMask = SongFlags.WanderersMinuetLastPlayed;
    private const SongFlags CodaMask = SongFlags.MagesBalladCoda | SongFlags.ArmysPaeonCoda | SongFlags.WanderersMinuetCoda;

    private readonly Random rng = new();
    private float songLeft, nextProcAt;

    public void OnScenarioStart() => songLeft = nextProcAt = 0f;

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.Bard || Plugin.Game?.Player is not { } player) return;
        switch (actionId)
        {
            case IronJaws: RefreshDots(targetId); break;
            case StraightShot or RefulgentArrow or WideVolley or Shadowbite: SpendShotProc(player); break;
            case WardensPaean: WardensBarrier(player, targetId); break;
        }

        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Bard;
        switch (actionId)
        {
            case MagesBallad: Sing(player, g, SongFlags.MagesBallad); break;
            case ArmysPaeon: Sing(player, g, SongFlags.ArmysPaeon); break;
            case WanderersMinuet: Sing(player, g, SongFlags.WanderersMinuet); break;
            case PitchPerfect: g->Repertoire = 0; break;
            case EmpyrealArrow: Repertoire(g); break;
            case RadiantFinale:
                g->RadiantFinaleCoda = (byte)BitOperations.PopCount((uint)(g->SongFlags & CodaMask));
                g->SongFlags &= ~CodaMask;
                break;
        }
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Bard || Plugin.Game?.Player is not { } player) return;
        JobActions.EndPelotonInCombat();
        var peek = JobGaugeEdit.Peek();
        if (peek == null || (peek->Bard.SongFlags & SongMask) == 0) return;

        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Bard;
        // A song ends early with its status (the bard died).
        if (!player.HasStatus(SongStatus(g->SongFlags)))
        {
            EndSong(player, g, ranOut: false);
            return;
        }
        songLeft -= deltaSeconds;
        for (; nextProcAt > 0f && songLeft <= nextProcAt; nextProcAt -= ProcSeconds)
            if (rng.NextSingle() < RepertoireChance) Repertoire(g);
        if (songLeft <= 0f) EndSong(player, g, ranOut: true);
        else g->SongTimer = (ushort)(songLeft * 1000f);
    }

    // Iron Jaws renews the DoTs already on its target, and applies none.
    private static void RefreshDots(ulong targetId)
    {
        if (Plugin.Game?.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && (ulong)e.GameObjectId == targetId) is not { } enemy) return;
        foreach (var dot in Dots.Where(enemy.HasStatus))
            enemy.AddStatus(dot, DotSeconds);
    }

    // One proc per shot, Barrage before Hawk's Eye.
    private static void SpendShotProc(SimPlayer player)
    {
        if (player.HasStatus(Barrage)) player.RemoveStatus(Barrage);
        else player.RemoveStatus(HawksEye);
    }

    // The Paean's barrier goes up only on a target with nothing it can cleanse.
    private static void WardensBarrier(SimPlayer player, ulong targetId)
    {
        if (Plugin.Game is not { } game) return;
        SimCharacter target = game.World.Party.ActiveMembers().FirstOrDefault(m => (ulong)m.GameObjectId == targetId) ?? player;
        if (target.ActiveStatuses.Any(s => Natives.Data.Status(s.StatusId) is { CanDispel: true })) return;
        target.AddStatus(WardensPaeanBarrier, BarrierSeconds).ShownAsFrom(player);
    }

    private void Sing(SimPlayer player, BardGauge* g, SongFlags song)
    {
        var leaving = g->SongFlags & SongMask;
        if (song != SongFlags.ArmysPaeon && Natives.PlayerActionState.Level >= ArmysMuseLevel)
        {
            if (leaving == SongFlags.ArmysPaeon && g->Repertoire > 0) Muse(player, g->Repertoire);
            else if (player.FindStatus(ArmysEthos) is { } ethos) Muse(player, ethos.StatusParam);
        }
        if (leaving != 0) EndSongStatus(SongStatus(leaving));

        var coda = Natives.PlayerActionState.Level < CodaLevel ? SongFlags.None : song switch
        {
            SongFlags.MagesBallad => SongFlags.MagesBalladCoda,
            SongFlags.ArmysPaeon => SongFlags.ArmysPaeonCoda,
            _ => SongFlags.WanderersMinuetCoda,
        };
        g->SongFlags = (g->SongFlags & ~(SongMask | LastPlayedMask)) | song | (SongFlags)((int)song << 2) | coda;
        g->SongTimer = (ushort)(SongSeconds * 1000f);
        g->Repertoire = 0;
        songLeft = SongSeconds;
        nextProcAt = SongSeconds - ProcSeconds;
    }

    // Army's Muse replaces Ethos (same exclusion group), carrying the Paeon's stack count. The count as
    // the status param is UNVERIFIED.
    private static void Muse(SimPlayer player, ushort repertoire)
    {
        player.RemoveStatus(ArmysEthos);
        player.AddStatus(ArmysMuse, MuseSeconds, repertoire).ShownAsFrom(player);
    }

    private void EndSong(SimPlayer player, BardGauge* g, bool ranOut)
    {
        var song = g->SongFlags & SongMask;
        if (ranOut && song == SongFlags.ArmysPaeon && g->Repertoire > 0 && Natives.PlayerActionState.Level >= ArmysMuseLevel)
            player.AddStatus(ArmysEthos, EthosSeconds, g->Repertoire).ShownAsFrom(player);
        EndSongStatus(SongStatus(song));
        g->SongFlags &= ~SongMask;
        g->SongTimer = 0;
        g->Repertoire = 0;
        songLeft = nextProcAt = 0f;
    }

    // The song's buff ends on everyone it reached.
    private static void EndSongStatus(ushort statusId)
    {
        if (Plugin.Game is not { } game) return;
        foreach (var member in game.World.Party.ActiveMembers())
            if (member.HasStatus(statusId)) member.RemoveStatus(statusId);
    }

    // A Repertoire for the song playing; none outside one. Soul Voice comes with every one granted, a
    // stack past the cap or a Ballad cut on a full group included ("each time Repertoire is granted").
    private static void Repertoire(BardGauge* g)
    {
        switch (g->SongFlags & SongMask)
        {
            case SongFlags.WanderersMinuet: g->Repertoire = (byte)Math.Min(g->Repertoire + 1, MinuetMaxRepertoire); break;
            case SongFlags.ArmysPaeon: g->Repertoire = (byte)Math.Min(g->Repertoire + 1, PaeonMaxRepertoire); break;
            case SongFlags.MagesBallad: CutBloodletterRecast(); break;
            default: return;
        }
        if (Natives.PlayerActionState.Level >= SoulVoiceLevel)
            g->SoulVoice = (byte)Math.Min(g->SoulVoice + SoulVoicePerRepertoire, SoulVoiceMax);
    }

    // Bloodletter / Heartbreak Shot and Rain of Death share the group.
    private static void CutBloodletterRecast()
    {
        var state = Natives.PlayerActionState;
        state.AdvanceRecast(state.RecastGroup(Bloodletter), BalladRecastCut);
    }

    private static ushort SongStatus(SongFlags flags) => (flags & SongMask) switch
    {
        SongFlags.MagesBallad => MagesBalladStatus,
        SongFlags.ArmysPaeon => ArmysPaeonStatus,
        _ => WanderersMinuetStatus,
    };
}

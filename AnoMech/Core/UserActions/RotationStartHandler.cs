using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions;

// Puts the player where the picked start stands: gauge, MP, statuses, recasts and combo at once, their pet and
// what they left on the boss once the boss is there. UserActions then lets every handler read its clocks off
// that (OnRotationStart).
internal sealed unsafe class RotationStartHandler : IUserActionHandler
{
    // A pet comes out by then even with no boss for it.
    private const float PetWaits = 1f;

    private static readonly Dictionary<ushort, uint> Dots = new()
    {
        [1228] = 7489, [3871] = 36986, [163] = 153, [1881] = 16554, [843] = 3608, [248] = 23, [1837] = 16153, [1838] = 16159, [1871] = 16532, [144] = 132,
        [1895] = 16540, [189] = 17865, [3883] = 37012, [2616] = 24314, [2615] = 24308, [2614] = 24293, [2719] = 25772, [118] = 88, [1200] = 7406, [1201] = 7407,
    };

    private RotationStart? start;
    private PetOut? pet;
    private float waited;

    // Someone else keeps what this status on the boss does.
    public event Action<SimEnemy, SimStatus>? PutOnBoss;

    public void OnScenarioStart()
    {
        start = null;
        pet = null;
        waited = 0f;
    }

    public void OnSessionEnd() => OnScenarioStart();

    public void Begin(RotationStart picked, SimPlayer player)
    {
        if (JobSheets.Of(PlayerJob.Current, Natives.PlayerActionState.Level) is not { } sheet) return;
        start = picked;
        DiagnosticLog.Info($"[RotationStart] {PlayerJob.Current} starts mid-rotation, with {picked.Own.Count} statuses, {picked.OnBoss.Count} on the boss and {picked.Recasts.Count} recasts: {StartCode.Write(picked, PlayerJob.Current)}");
        using (var edit = JobGaugeEdit.Begin()) edit.Write(picked.Gauge);
        if (sheet.UsesMana && player.Proxy is { Exists: true } chara) ManaHandler.Add(player, picked.Mp - (int)chara.Mana);

        foreach (var status in sheet.Buffs) player.RemoveStatus(status.Id);
        foreach (var held in picked.Own.Where(h => sheet.Buffs.Any(b => b.Id == h.Id)))
        {
            player.AddReportedStatus(held.Id, held.Seconds, held.Stacks > 0 ? (ushort)held.Stacks : null).ShownAsFrom(player);
            if (player is ISimPartyMember seat) HostReport.RoleStatus([seat.Role], held.Id, held.Seconds, held.Stacks);
        }

        var state = Natives.PlayerActionState;
        foreach (var recast in sheet.Attacks.Concat(sheet.Others))
        {
            var left = MathF.Min(picked.Recast(recast.Action), recast.Full);
            if (left <= 0f || state.RecastGroup(recast.Action) is not (>= 0 and var group)) continue;
            state.SetRecast(group, recast.Action, recast.Seconds * recast.Slots);
            state.AdvanceRecast(group, recast.Full - left);
        }
        state.SetCombo(picked.Combo, picked.ComboSeconds);
        pet = PetOut.Of(player);
    }

    public void OnTick(float deltaSeconds)
    {
        if (start is not { } picked || Plugin.Game is not { Player: { } player } game) return;
        waited += deltaSeconds;
        var boss = game.World.BossNow();
        if (boss is null && waited < PetWaits) return;
        if (pet is { } @out)
        {
            pet = null;
            var now = @out with { Age = @out.Age + waited };
            var target = boss is null ? 0 : (ulong)boss.GameObjectId;
            HostReport.PetOut(now, target);
            game.World.Party.Pets.Resume(player, now, target);
        }
        if (boss is not null) Mark(picked, player, boss);
        else if (picked.OnBoss.Any(s => s.Seconds > waited)) return;
        start = null;
    }

    private void Mark(RotationStart picked, SimPlayer player, SimEnemy boss)
    {
        foreach (var held in picked.OnBoss)
        {
            var left = held.Seconds - waited;
            if (left <= 0f) continue;
            var status = boss.AddReportedStatus(held.Id, left, (ushort)held.Stacks).ShownAsFrom(player);
            if (Dots.TryGetValue(held.Id, out var action)
                && Potencies.For((byte)PlayerJob.Current, action, Natives.PlayerActionState.Level) is { Dot: > 0 } row) PeriodicTicks.Dot(player, boss, status, row.Dot);
            PutOnBoss?.Invoke(boss, status);
        }
    }
}

// A pet that is out as the run starts: the press that called it and how long ago that was. Strikes and
// Kamaitachi are Bunshin's.
internal readonly record struct PetOut(uint Action, float Age, int Strikes = 0, bool Kamaitachi = false)
{
    private const uint Bahamut = 7427, Phoenix = 25831, SolarBahamut = 36992, Seraph = 16545, Dissipation = 3587, Queen = 16501, Rook = 2864, LivingShadow = 16472, Bunshin = 16493;
    private const uint EarthlyStar = 7439;
    private const ushort EarthlyDominance = 1224, GiantDominance = 1248;
    private const float StarGrows = 10f, StarSeconds = 20f;
    private const ushort DissipationStatus = 791, BunshinStatus = 1954, KamaitachiReady = 2723;
    private const float DemiSeconds = 15f, SeraphSeconds = 22f, DissipationSeconds = 30.6f, QueenSeconds = 12.45f, RookSeconds = 9.65f, ShadowSeconds = 22.71f;
    private const float BunshinSeconds = 30.7f, KamaitachiSeconds = 45.7f;
    private const int QueenLevel = 80;

    public const float Longest = KamaitachiSeconds;
    public const int MostStrikes = 5;

    public static bool BelongsTo(uint action, byte classJob) => (JobId)classJob switch
    {
        JobId.Summoner => action is Bahamut or Phoenix or SolarBahamut,
        JobId.Scholar => action is Seraph or Dissipation,
        JobId.Machinist => action is Queen or Rook,
        JobId.DarkKnight => action == LivingShadow,
        JobId.Ninja => action == Bunshin,
        JobId.Astrologian => action == EarthlyStar,
        _ => false,
    };

    public static unsafe PetOut? Of(SimPlayer player)
    {
        var jgm = JobGaugeEdit.Snapshot();
        float? Left(ushort status) => player.FindStatus(status)?.RemainingTime;
        PetOut? Out(uint action, float lasts, float left) => left > 0f ? new(action, MathF.Max(lasts - left, 0f)) : null;
        switch (PlayerJob.Current)
        {
            case JobId.Summoner when DemiOut(jgm.Summoner):
                var demi = ((int)jgm.Summoner.AetherFlags >> 2 & 3) switch
                {
                    JobActions.SmnBahamut => Bahamut,
                    JobActions.SmnPhoenix => Phoenix,
                    _ => SolarBahamut,
                };
                return Out(demi, DemiSeconds, jgm.Summoner.SummonTimer / 1000f);
            case JobId.Scholar when jgm.Scholar.SeraphTimer > 0:
                return Out(Seraph, SeraphSeconds, jgm.Scholar.SeraphTimer / 1000f);
            case JobId.Scholar when Left(DissipationStatus) is { } left:
                return Out(Dissipation, DissipationSeconds, left);
            case JobId.Machinist:
                var queen = Natives.PlayerActionState.Level >= QueenLevel;
                return Out(queen ? Queen : Rook, queen ? QueenSeconds : RookSeconds, jgm.Machinist.SummonTimeRemaining / 1000f);
            case JobId.DarkKnight:
                return Out(LivingShadow, ShadowSeconds, jgm.DarkKnight.ShadowTimer / 1000f);
            case JobId.Ninja when Left(BunshinStatus) is { } left:
                return new PetOut(Bunshin, MathF.Max(BunshinSeconds - left, 0f), player.FindStatus(BunshinStatus)!.Stacks, Left(KamaitachiReady) > 0f);
            case JobId.Ninja when Left(KamaitachiReady) is { } left:
                return new PetOut(Bunshin, MathF.Max(KamaitachiSeconds - left, 0f), 0, true);
            case JobId.Astrologian when Left(EarthlyDominance) is { } left:
                return Out(EarthlyStar, StarGrows, left);
            case JobId.Astrologian when Left(GiantDominance) is { } left:
                return Out(EarthlyStar, StarSeconds, left);
            default:
                return null;
        }
    }

    // The same timer runs while an egi leaves, which no Arcanum does then.
    public static bool DemiOut(SummonerGauge g) => g.SummonTimer > 0 && (g.Attunement & 3) == 0 && ((byte)g.AetherFlags & 0xE0) == 0xE0;
}

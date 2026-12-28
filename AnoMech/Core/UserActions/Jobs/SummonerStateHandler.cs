using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.SimObjects.Pets;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Summoner's non-scalar gauge: the demi trance (SummonTimer), the demi cycle (AetherFlags bits 2-3,
// naming the demi out during a trance and the next one otherwise), the three Arcanum (bits 5-7), and the
// elemental attunement (Attunement = count << 2 | type, with AttunementTimer). Aetherflow (bits 0-1) and
// the statuses are the JobActions table's. Carbuncle, the demis and the egis are real pets
// (PartyPets), whose row in the client's own PetInfo opens the client's own gates for the summons.
internal sealed unsafe class SummonerStateHandler : IUserActionHandler
{
    // Attunement type codes (Attunement & 3).
    private const byte Fire = 1, Earth = 2, Wind = 3;

    // Ruby / Topaz / Emerald Arcanum: what lets Summon Ifrit / Titan / Garuda be used.
    private const byte RubyArcanum = 0x20, TopazArcanum = 0x40, EmeraldArcanum = 0x80;

    private const int TranceMs = 15000, AttunementMs = 30000, EgiMs = 8000;
    // Carbuncle's Pet row: who comes back when the demi or the egi leaves.
    private const byte CarbuncleRow = 23;

    private const uint Rekindle = 25830;
    private const ushort RekindleStatus = 2704, UndyingFlame = 2705;
    private const float UndyingFlameSeconds = 15f, UndyingFlameBelow = 0.75f;
    private const int UndyingFlamePotency = 200;

    // The client counts both gauge timers down itself; the server only starts them and answers their end.
    private float tranceLeft, attunementLeft, egiLeft;
    // The demi out, as the flags named it when it came: the client clears one of its two bits itself as its own
    // timer ends, a moment before the server's answer.
    private int demiOut;
    private readonly List<(SimCharacter Holder, SimStatus Status)> rekindled = [];

    public void OnScenarioStart()
    {
        tranceLeft = attunementLeft = egiLeft = 0f;
        rekindled.Clear();
    }

    // An egi on its way out is taken as gone: only the demi's timer stands.
    public void OnRotationStart()
    {
        if (PlayerJob.Current != JobId.Summoner) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var g = &edit.Gauge->Summoner;
        attunementLeft = g->AttunementTimer / 1000f;
        demiOut = Demi(g);
        if (PetOut.DemiOut(*g)) tranceLeft = g->SummonTimer / 1000f;
        else (g->SummonTimer, g->ReturnSummon) = (0, 0);
    }

    public void OnAction(ActionType actionType, uint actionId, ulong targetId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Summoner || Plugin.Game?.Player is not { } player) return;
        if (actionId == Rekindle) Watch(player);
        var level = Natives.PlayerActionState.Level;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Summoner;

        switch (actionId)
        {
            // The demi bits already name the one summoned; it is the expiry that moves them on.
            case 7427:  // Summon Bahamut
            case 25831: // Summon Phoenix
            case 36992: // Summon Solar Bahamut
            case 3581:  // Dreadwyrm Trance (58-69)
                g->SummonTimer = TranceMs;
                g->ReturnSummon = CarbuncleRow;
                tranceLeft = TranceMs / 1000f;
                egiLeft = 0f;
                demiOut = Demi(g);
                EndAttunement(g);
                SetFlags(g, RubyArcanum | TopazArcanum | EmeraldArcanum);
                break;

            // Ifrit grants 2 attunement, Titan and Garuda 4; each spends its own Arcanum.
            case 25805: case 25838: Attune(g, Fire, 2, RubyArcanum); CallEgi(g, actionId, player, targetId); break;      // Summon Ifrit / Ifrit II
            case 25806: case 25839: Attune(g, Earth, 4, TopazArcanum); CallEgi(g, actionId, player, targetId); break;    // Summon Titan / Titan II
            case 25807: case 25840: Attune(g, Wind, 4, EmeraldArcanum); CallEgi(g, actionId, player, targetId); break;   // Summon Garuda / Garuda II

            // Attunement spenders (Gemshine/Precious Brilliance and their aspected forms) → -1 count.
            case 25883: case 25884:                     // Gemshine / Precious Brilliance
            case 25808: case 25809: case 25810:         // Ruby / Topaz / Emerald Ruin (sub-72)
            case 25811: case 25812: case 25813:         // Ruby / Topaz / Emerald Ruin II (sub-72)
            case 25817: case 25818: case 25819:         // Ruby / Topaz / Emerald Ruin III (sub-72)
            case 25814: case 25815: case 25816:         // Ruby / Topaz / Emerald Outburst (sub-74)
            case 25823: case 25824: case 25825:         // Ruby / Topaz / Emerald Rite
            case 25827: case 25828: case 25829:         // Ruby / Topaz / Emerald Disaster
            case 25832: case 25833: case 25834:         // Ruby / Topaz / Emerald Catastrophe
                SpendAttunement(g); break;
        }
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Summoner || Plugin.Game?.Player is not { } player) return;
        TickRekindle(player);
        var tranceEnds = RunsOut(ref tranceLeft, deltaSeconds);
        var attunementEnds = RunsOut(ref attunementLeft, deltaSeconds);
        var egiLeaves = RunsOut(ref egiLeft, deltaSeconds);
        if (!tranceEnds && !attunementEnds && !egiLeaves) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Summoner;
        if (tranceEnds)
        {
            g->SummonTimer = 0;
            g->ReturnSummon = 0;
            NextDemi(g, demiOut, Natives.PlayerActionState.Level);
        }
        if (egiLeaves)
        {
            g->SummonTimer = 0;
            g->ReturnSummon = 0;
        }
        if (attunementEnds) EndAttunement(g);
    }

    private void EndAttunement(SummonerGauge* g)
    {
        attunementLeft = 0f;
        g->AttunementTimer = 0;
        g->AttunementCount = 0;
        g->AttunementType = 0;
    }

    private void CallEgi(SummonerGauge* g, uint actionId, SimPlayer player, ulong targetId)
    {
        g->SummonTimer = EgiMs;
        g->ReturnSummon = CarbuncleRow;
        egiLeft = Plugin.Game!.World.Party.Pets.EgiStays(actionId, player, targetId);
    }

    // Rekindle waits on its holder, and turns into Undying Flame as it runs out or they drop low.
    private void Watch(SimPlayer player)
    {
        foreach (var member in Plugin.Game?.World.Party.ActiveMembers() ?? [])
            if (member.FindStatus(RekindleStatus) is { } held && held.ShownSource == player.GameObjectId && !rekindled.Any(r => ReferenceEquals(r.Status, held)))
            {
                rekindled.Add((member, held));
                held.RanOut = () => Kindle(player, member);
            }
    }

    private void TickRekindle(SimPlayer player)
    {
        for (var i = rekindled.Count - 1; i >= 0; i--)
        {
            var (holder, status) = rekindled[i];
            if (status.IsActive && holder.Proxy is { MaxHealth: > 0 } chara && chara.Health < chara.MaxHealth * UndyingFlameBelow)
            {
                holder.RemoveStatus(RekindleStatus);
                Kindle(player, holder);
            }
            if (!status.IsActive) rekindled.RemoveAt(i);
        }
    }

    private static void Kindle(SimPlayer player, SimCharacter holder)
    {
        if (!holder.IsAlive()) return;
        PeriodicTicks.Regen(player, holder, holder.AddStatus(UndyingFlame, UndyingFlameSeconds).ShownAsFrom(player), UndyingFlamePotency);
    }

    private static int Demi(SummonerGauge* g) => ((byte)g->AetherFlags >> 2) & 3;

    private static bool RunsOut(ref float left, float deltaSeconds)
    {
        if (left <= 0f) return false;
        left -= deltaSeconds;
        return left <= 0f;
    }

    // The demi that returns hands over to the next: Bahamut and Phoenix alternate from 80 (Enhanced
    // Summon Bahamut), and at 100 Solar Bahamut comes between them.
    private static void NextDemi(SummonerGauge* g, int demi, int level)
    {
        int next;
        if (level >= 100)
            next = demi switch
            {
                JobActions.SmnSolarFirst => JobActions.SmnBahamut,
                JobActions.SmnBahamut => JobActions.SmnSolarSecond,
                JobActions.SmnSolarSecond => JobActions.SmnPhoenix,
                _ => JobActions.SmnSolarFirst,
            };
        else if (level >= 80) next = demi == JobActions.SmnBahamut ? JobActions.SmnPhoenix : JobActions.SmnBahamut;
        else next = JobActions.SmnBahamut;
        g->AetherFlags = (AetherFlags)(((byte)g->AetherFlags & ~0xC) | (next << 2));
    }

    private static void SetFlags(SummonerGauge* g, byte bits) => g->AetherFlags = (AetherFlags)((byte)g->AetherFlags | bits);

    private void Attune(SummonerGauge* g, byte type, byte count, byte arcanum)
    {
        g->AetherFlags = (AetherFlags)((byte)g->AetherFlags & ~arcanum);
        g->AttunementType = type;
        g->AttunementCount = count;
        g->AttunementTimer = AttunementMs;
        attunementLeft = AttunementMs / 1000f;
    }

    // The last attunement spent ends it (timer included: Wrath reads a 0 timer as "no egi").
    private void SpendAttunement(SummonerGauge* g)
    {
        int count = g->AttunementCount;
        if (count <= 0) return;
        count--;
        g->AttunementCount = (byte)count;
        if (count == 0) EndAttunement(g);
    }
}

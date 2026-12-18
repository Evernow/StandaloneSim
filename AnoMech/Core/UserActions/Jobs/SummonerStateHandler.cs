using System;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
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

    private const int TranceMs = 15000, AttunementMs = 30000;

    // The fraction of a millisecond each frame's step drops.
    private float carryMs;

    public void OnScenarioStart() => carryMs = 0f;

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Summoner) return;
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
                SetFlags(g, RubyArcanum | TopazArcanum | EmeraldArcanum);
                break;

            // Ifrit grants 2 attunement, Titan and Garuda 4; each spends its own Arcanum.
            case 25805: case 25838: Attune(g, Fire, 2, RubyArcanum); break;      // Summon Ifrit / Ifrit II
            case 25806: case 25839: Attune(g, Earth, 4, TopazArcanum); break;    // Summon Titan / Titan II
            case 25807: case 25840: Attune(g, Wind, 4, EmeraldArcanum); break;   // Summon Garuda / Garuda II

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
        if (PlayerJob.Current != JobId.Summoner) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Summoner;

        carryMs += deltaSeconds * 1000f;
        var step = (int)carryMs;
        carryMs -= step;
        if (g->SummonTimer > 0)
        {
            var t = g->SummonTimer - step;
            if (t <= 0) { g->SummonTimer = 0; NextDemi(g, Natives.PlayerActionState.Level); }
            else g->SummonTimer = (ushort)t;
        }
        if (g->AttunementTimer > 0)
        {
            var t = g->AttunementTimer - step;
            if (t <= 0) { g->AttunementTimer = 0; g->AttunementCount = 0; g->AttunementType = 0; }
            else g->AttunementTimer = (ushort)t;
        }
    }

    // The demi that returns hands over to the next: Bahamut and Phoenix alternate from 80 (Enhanced
    // Summon Bahamut), and at 100 Solar Bahamut comes between them. Which Solar value leads to which
    // demi is UNVERIFIED (the two only differ in what follows).
    private static void NextDemi(SummonerGauge* g, int level)
    {
        var demi = ((byte)g->AetherFlags >> 2) & 3;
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

    private static void Attune(SummonerGauge* g, byte type, byte count, byte arcanum)
    {
        g->AetherFlags = (AetherFlags)((byte)g->AetherFlags & ~arcanum);
        g->AttunementType = type;
        g->AttunementCount = count;
        g->AttunementTimer = AttunementMs;
    }

    // The last attunement spent ends it (timer included: Wrath reads a 0 timer as "no egi").
    private static void SpendAttunement(SummonerGauge* g)
    {
        int count = g->AttunementCount;
        if (count <= 0) return;
        count--;
        if (count == 0) { g->AttunementType = 0; g->AttunementTimer = 0; }
        g->AttunementCount = (byte)count;
    }
}

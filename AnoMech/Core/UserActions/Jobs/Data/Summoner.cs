using System.Collections.Generic;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions;

// The trance timer, the demi cycle, the Arcanum and the attunement are SummonerStateHandler's.
internal static unsafe partial class JobActions
{
    // AetherFlags bits 0-1: the Aetherflow count, 0-2.
    private static readonly ResourceGauge SmnAetherflow = new()
    {
        Read = jgm => (byte)jgm->Summoner.AetherFlags & 3,
        Write = (jgm, v) => jgm->Summoner.AetherFlags = (AetherFlags)(((byte)jgm->Summoner.AetherFlags & ~3) | v),
        Max = 2,
    };

    // AetherFlags bits 2-3: the demi out now, or summoned next (0 Bahamut, 1 Phoenix, 2/3 Solar Bahamut).
    public const int SmnBahamut = 0, SmnPhoenix = 1, SmnSolarFirst = 2, SmnSolarSecond = 3;
    private static readonly ResourceGauge SmnDemi = new()
    {
        Read = jgm => ((byte)jgm->Summoner.AetherFlags >> 2) & 3,
        Write = (jgm, v) => jgm->Summoner.AetherFlags = (AetherFlags)(((byte)jgm->Summoner.AetherFlags & ~0xC) | (v << 2)),
        Max = 3,
    };

    // Gemshine / Precious Brilliance's aspected forms: their MP is cost type 72-74.
    private static readonly uint[] SmnAspected =
    [
        25808, 25809, 25810, 25811, 25812, 25813, 25814, 25815, 25816, 25817, 25818, 25819,
        25823, 25825, 25827, 25828, 25829, 25832, 25834,
    ];

    private static JobTable Summoner()
    {
        var actions = new Dictionary<uint, IActionEffect[]>
        {
            [25801] = [TargetStatus(2703, 20f), Unlocks(36991, Status(3873, 30f))],   // Searing Light (party, 30 y) + Ruby's Glimmer
            [36992] = [Status(3874, 30f)],                     // Summon Solar Bahamut → Refulgent Lux
            [16508] = [SetGauge(SmnAetherflow, 2), AtLevel(62, Status(2701, 60f))],   // Energy Drain → Aetherflow II + Further Ruin
            [16510] = [SetGauge(SmnAetherflow, 2), AtLevel(62, Status(2701, 60f))],   // Energy Siphon
            [25838] = [Status(2724, 0f)],                      // Summon Ifrit II → Ifrit's Favor
            [25805] = [Unlocks(25835, Status(2724, 0f))],      // Summon Ifrit (86-89)
            [25840] = [Status(2725, 0f)],                      // Summon Garuda II → Garuda's Favor
            [25807] = [Unlocks(25837, Status(2725, 0f))],      // Summon Garuda (86-89)
            [25824] = [Unlocks(25836, Status(2853, 0f)), ExtraMpCost()],   // Topaz Rite → Titan's Favor (Elemental Mastery, 86)
            [25833] = [Unlocks(25836, Status(2853, 0f)), ExtraMpCost()],   // Topaz Catastrophe
            [25835] = [Status(4403, 0f)],                      // Crimson Cyclone → Crimson Strike Ready
            [25799] = [ByPet(25841, Status(2702, 30f))],       // Radiant Aegis, with Carbuncle's
            [25830] = [TargetStatus(2704, 30f)],               // Rekindle (the Undying Flame it turns into is a heal)
        };
        foreach (var id in SmnAspected) actions[id] = [ExtraMpCost()];
        return new(JobId.Summoner)
        {
            Actions = actions,
            Clears = new()
            {
                [2701] = [ActionId(7426)], [3873] = [ActionId(36991)], [3874] = [ActionId(36997)],
                [2724] = [ActionId(25835)], [2725] = [ActionId(25837)], [2853] = [ActionId(25836)], [4403] = [ActionId(25885)],
            },
            CostGauges = new()
            {
                [30] = [SmnAetherflow],   // Fester / Necrotize / Painflare
            },
            // A fresh pull at 100 opens on Solar Bahamut; below, on Bahamut (the cleared gauge).
            StartingResources = [AtLevel(100, SetGauge(SmnDemi, SmnSolarFirst))],
        };
    }
}

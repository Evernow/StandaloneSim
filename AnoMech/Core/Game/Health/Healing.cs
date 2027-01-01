using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// How much a cure of a job comes to in this fight, and what the statuses up make of it.
internal static class Healing
{
    // Percent on what its holder heals. SpellsOnly: abilities take nothing from it.
    private static readonly Dictionary<ushort, (int Percent, bool SpellsOnly)> Dealt = new()
    {
        [1872] = (20, true),    // Temperance
        [791]  = (20, true),    // Dissipation
        [1892] = (20, true),    // Neutral Sect
        [2611] = (50, true),    // Zoe
        [3898] = (20, true),    // Philosophia
    };

    // Percent on what its holder is healed for.
    private static readonly Dictionary<ushort, int> Received = new()
    {
        [87]   = 20,   // Thrill of Battle
        [102]  = 10,   // Mantra
        [1202] = 15,   // Nature's Minne
        [1912] = 10,   // Asylum
        [2707] = 5,    // Magick Barrier
        [317]  = 10,   // Fey Illumination
        [1875] = 10,   // Seraphic Illumination
        [2620] = 10,   // Physis II
        [2622] = 20,   // Krasis
        [2710] = 10,   // Protraction
        [3888] = 10,   // The Arrow
    };

    private const uint Spell = 2;
    private const ushort Rampart = 1191;

    public static double Multiplier(SimCharacter healer, SimCharacter target, uint actionId)
    {
        var spell = Natives.Data.Action(actionId)?.ActionCategory == Spell;
        var multiplier = 1.0;
        foreach (var id in healer.ActiveStatuses.Select(s => s.StatusId).Distinct())
            if (Dealt.TryGetValue(id, out var dealt) && (spell || !dealt.SpellsOnly)) multiplier *= 1 + dealt.Percent / 100.0;
        return multiplier * ReceivedBy(target);
    }

    public static double ReceivedBy(SimCharacter target)
        => target.ActiveStatuses.Select(s => s.StatusId).Distinct().Aggregate(1.0, (m, id) => m * (1 + (id == Rampart && FightLevel.Now >= 94 ? 15 : Received.GetValueOrDefault(id)) / 100.0));

    public static long Base(FightNumbers numbers, byte classJob, int potency)
        => (long)(potency * PerPotency(numbers, (JobId)classJob) / 100f);

    private static float PerPotency(FightNumbers numbers, JobId job) => job switch
    {
        JobId.WhiteMage or JobId.Scholar or JobId.Astrologian or JobId.Sage => numbers.HealerHealing,
        JobId.Paladin or JobId.Warrior or JobId.DarkKnight or JobId.Gunbreaker => numbers.TankHealing,
        _ => numbers.OtherHealing,
    };
}

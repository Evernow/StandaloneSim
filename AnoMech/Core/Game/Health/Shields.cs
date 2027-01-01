using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// How much a shield holds: the fight's own number for it, and what makes this one bigger.
internal static class Shields
{
    // As much bigger as the heal it comes with.
    private static readonly HashSet<ushort> WithTheHeal =
    [
        297,    // Galvanize
        1918,   // Catalyze
        2607,   // Eukrasian Diagnosis
        2608,   // Differential Diagnosis
        2609,   // Eukrasian Prognosis
        1889,   // Intersection
        NeutralShield,
        3365,   // Holosakos
        1898,   // Brutal Shell
    ];

    // By what its giver and whoever gets it have up.
    private static readonly HashSet<ushort> ByPotency =
    [
        1218,   // Divine Benison
        3903,   // Divine Aura
        2612,   // Haima
        2613,   // Panhaima
        1917,   // Seraphic Veil
        3892,   // The Spire
    ];

    private const ushort NeutralShield = 1921, ShakeItOff = 1457, ImprovisedFinish = 2697, RisingRhythm = 2696;
    private const double NeutralSect = 1.2;
    // Thrill of Battle, Vengeance, Damnation, Raw Intuition, Bloodwhetting.
    private static readonly HashSet<ushort> GivesUpForIt = [87, 89, 3832, 735, 2678];

    private const uint DeploymentTactics = 3585;
    private const ushort Galvanize = 297;

    // What is left of the Galvanize being spread, their strongest.
    private static uint Spread(SimCharacter giver)
        => Plugin.Game?.World.Party.ActiveMembers().Where(m => m.Vitals is not null)
            .SelectMany(m => m.ActiveStatuses.Where(s => s.StatusId == Galvanize && s.ShownSource == giver.GameObjectId).Select(s => m.Vitals!.LeftIn(s)))
            .DefaultIfEmpty(0u).Max() ?? 0u;

    private static double Plain(FightNumbers numbers, SimCharacter target, uint actionId, ushort statusId)
    {
        var job = (JobId)((target as ISimPartyMember)?.ClassJob ?? 0);
        return (numbers.ShieldOf(actionId, statusId) ?? numbers.ShieldOf(MitButton.AtLevel(actionId, FightLevel.Now), statusId)) is { } share ? share.Of(job) * (double)numbers.MaxHp.GetValueOrDefault(job) : 0;
    }

    // One that comes back by itself.
    public static uint Again(FightNumbers numbers, SimCharacter target, ushort statusId) => (uint)(Plain(numbers, target, 0, statusId) * Healing.ReceivedBy(target));

    // 0: not a shield.
    public static uint Given(FightNumbers numbers, SimCharacter giver, byte classJob, SimCharacter target, uint actionId, ushort statusId, uint healed,
        IReadOnlySet<ushort>? held = null, IReadOnlyDictionary<ushort, int>? stacks = null)
    {
        if (actionId == DeploymentTactics && statusId == Galvanize) return Spread(giver);
        var plain = Plain(numbers, target, actionId, statusId);
        if (plain == 0) return 0;
        if (statusId == ShakeItOff) plain += numbers.MaxHp.GetValueOrDefault((JobId)((target as ISimPartyMember)?.ClassJob ?? 0)) * 0.02 * (held?.Count(GivesUpForIt.Contains) ?? 0);
        else if (statusId == ImprovisedFinish) plain *= stacks?.GetValueOrDefault(RisingRhythm) is var rhythm and < 4 ? 0.5 + 0.1 * rhythm.Value : 1;
        else if (WithTheHeal.Contains(statusId) && healed > 0 && Potencies.For(classJob, actionId, FightLevel.Now) is { Cure: > 0 and var cure })
            plain *= healed / (Healing.Base(numbers, classJob, cure) * (statusId == NeutralShield ? NeutralSect : 1));
        else if (ByPotency.Contains(statusId)) plain *= Healing.Multiplier(giver, target, actionId);
        return (uint)plain;
    }
}

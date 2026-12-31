using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sSlaughtershedActions
{
    private static readonly VulnSpec VulnToMagic = VulnerableTo(StatusId.MagicVulnerabilityUp);

    // Shows the arms he still has, those of the round before: nothing about the coming ones.
    public static readonly EnemyAction WithFists = Shows(ActionId.SlaughtershedFists, 4.1f);
    public static readonly EnemyAction WithSnakes = Shows(ActionId.SlaughtershedSnakes, 4.1f);

    public static readonly EnemyAction Slaughtershed = new(ActionId.SlaughtershedHits)
    {
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.31f },
    };

    private static readonly IReadOnlyDictionary<ArmsTell, EnemyAction> Tells = new[] { ArmsTell.SnakesWest, ArmsTell.FistsWest, ArmsTell.SnakesEast, ArmsTell.FistsEast }
        .ToDictionary(arms => arms, arms => Shows(arms.Tell, 9.1f));

    public static EnemyAction Tell(ArmsTell arms) => Tells[arms];

    // 31 times the damage to anyone a spread or the stack has just hit.
    public static readonly EnemyAction Burst = new(ActionId.Burst)
    {
        Cast = new() { OmenDelay = 1f, AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.48f },
    };

    public static readonly EnemyAction Spread = new(ActionId.SlaughtershedSpread)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(VulnToMagic), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
        Timing = new() { ImpactDelay = 0.49f },
    };

    // Nobody lives through it alone.
    public static readonly EnemyAction Stack = new(ActionId.SlaughtershedStack)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(VulnToMagic, split: new SharedByThree()), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
        Timing = new() { ImpactDelay = 0.54f },
    };

    private static readonly EnemyAction FistWest = Shows(ActionId.RaptorKnucklesWestCast, 4.6f), FistEast = Shows(ActionId.RaptorKnucklesEastCast, 4.6f);
    private static readonly EnemyAction SnakesWest = Shows(ActionId.SerpentineScourgeWestCast, 4.6f), SnakesEast = Shows(ActionId.SerpentineScourgeEastCast, 4.6f);

    public static EnemyAction Arm(bool fist, bool west) => (fist, west) switch
    {
        (true, true) => FistWest,
        (true, false) => FistEast,
        (false, true) => SnakesWest,
        _ => SnakesEast,
    };

    public static readonly EnemyAction RaptorKnuckles = new(ActionId.RaptorKnuckles)
    {
        Effects = [Damage(), Knockback(KnockbackId.RaptorKnuckles, ignoresKbi: false)],
        Timing = new() { ImpactDelay = 0.61f },
    };

    public static readonly EnemyAction SerpentineScourge = new(ActionId.SerpentineScourge)
    {
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.48f },
    };

    public static readonly EnemyAction RefreshingOverkill = Shows(ActionId.RefreshingOverkill, 0.2f);

    public static readonly EnemyAction Survived = new(ActionId.RefreshingOverkillSurvived)
    {
        Cast = new() { AnimationLock = 8.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 5.5f },
    };

    public static readonly EnemyAction Enrage = new(ActionId.RefreshingOverkillEnrage)
    {
        Cast = new() { AnimationLock = 8.1f },
        Effects = [Damage(Severity.InstantDeath)],
        Timing = new() { ImpactDelay = 5.5f },
    };

    public static readonly EnemyAction TheFixer = new(ActionId.TheFixerEnrage)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(Severity.InstantDeath)],
        Timing = new() { ImpactDelay = 0.3f + 1.35f },
    };

    private static EnemyAction Shows(uint actionId, float animationLock) => new(actionId) { Cast = new() { AnimationLock = animationLock } };
}

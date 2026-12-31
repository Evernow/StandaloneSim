using System;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sCurtainCallActions
{
    // The sheet's omen is 120 degrees; it hits a little less.
    public const float ReachHalfAngle = 58.5f * MathF.PI / 180f;
    // His head is all there is to go by until just before it hits.
    public const float ReachOmenDelay = 9.6f;

    public static readonly EnemyAction CurtainCall = Shows(ActionId.GrotesquerieCurtainCall);
    public static readonly EnemyAction RavenousReach = Shows(ActionId.RavenousReach, 10.1f);
    public static readonly EnemyAction RavenousReachLetsGo = Shows(ActionId.RavenousReachEnds, 7.1f);
    public static readonly EnemyAction HeadReachesEast = Shows(ActionId.RavenousReachWest, 10.1f), HeadReachesWest = Shows(ActionId.RavenousReachEast, 10.1f);
    public static readonly EnemyAction HeadBitesEast = Shows(ActionId.RavenousReachBiteA, 5.1f), HeadBitesWest = Shows(ActionId.RavenousReachBiteB, 5.1f);

    public static readonly EnemyAction PhagocyteSpotlight = WrongPlace(ActionId.PhagocyteSpotlight, 0.92f);

    public static readonly EnemyAction RavenousReachHits = new(ActionId.RavenousReachCone)
    {
        Cast = new() { OmenDelay = ReachOmenDelay, AnimationLock = 0.6f },
        Area = new() { Size = ReachHalfAngle },
        Effects =
        [
            OnHavingStatus(StatusId.RottingFlesh, Damage()),
            OnLackingStatus(StatusId.RottingFlesh, Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)),
        ],
        Timing = new() { ImpactDelay = 0.52f },
        DeathExplanation = "stood in Ravenous Reach without Rotting Flesh",
    };

    public static readonly EnemyAction CellShedding = Bursts(ActionId.CellShedding, StatusId.PoisonResistanceDown, 1.96f, "stood within 6 yalms of someone else who lost Rotting Flesh");
    public static readonly EnemyAction DramaticLysis = Bursts(ActionId.DramaticLysisSpread, StatusId.MagicVulnerabilityUp, 1.96f, "stood within 6 yalms of someone else who burst");
    public static readonly EnemyAction ChainBreaks = Bursts(ActionId.DramaticLysisChain, StatusId.MagicVulnerabilityUp, 8.96f, "was hit by a breaking chain right after another");

    public static readonly EnemyAction CellDeath = new(ActionId.CellDeath)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "still had Rotting Flesh after Ravenous Reach",
    };

    // For as long as a chain holds: at first on nobody, then on both its ends.
    public static readonly EnemyAction ChainPulses = Pulses(Targets.Nobody);
    public static readonly EnemyAction ChainHits = Pulses(Targets.OnlyCastTarget, Damage(), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true));
    public static readonly EnemyAction ChainKills = Pulses(Targets.OnlyCastTarget, Damage(Severity.Lethal)) with { DeathExplanation = "didn't break their chain in time" };

    public static readonly EnemyAction Burst = WrongPlace(ActionId.Burst, 0.48f, omenDelay: 1f);

    private static EnemyAction WrongPlace(uint actionId, float impactDelay, float omenDelay = 0f) => new(actionId)
    {
        Cast = new() { OmenDelay = omenDelay, AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = impactDelay },
    };

    private static EnemyAction Bursts(uint actionId, ushort leaves, float seconds, string why) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(VulnerableTo(leaves)), ApplyStatus(leaves, seconds)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = why,
    };

    private static EnemyAction Pulses(ITargetAdjustment who, params IEnemyActionEffect[] effects) => new(ActionId.DramaticLysisChainRing)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { AdjustTargets = who },
        Effects = effects,
        Timing = new() { ImpactDelay = 0.18f },
    };
}

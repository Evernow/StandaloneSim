using System;
using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sAct1Actions
{
    private const float AfterTheBar = 0.3f, HurtFor = 30f, SprayedFor = 15f, VulnerableFor = 2f;

    public static readonly EnemyAction LeadsIn = Shows(ActionId.LeadsIntoAct1, 6.1f);
    public static readonly EnemyAction Grotesquerie = Shows(ActionId.GrotesquerieAct1, 3.1f);
    public static readonly EnemyAction RavenousReach = Shows(ActionId.RavenousReach, 10.1f);
    public static readonly EnemyAction RavenousReachEnds = Shows(ActionId.RavenousReachEnds, 7.1f);
    public static readonly EnemyAction HeadComesFromTheWest = Shows(ActionId.RavenousReachWest, 10.1f);
    public static readonly EnemyAction HeadComesFromTheEast = Shows(ActionId.RavenousReachEast, 10.1f);
    public static readonly EnemyAction HeadBitesFromTheWest = Shows(ActionId.RavenousReachBiteA, 5.1f);
    public static readonly EnemyAction HeadBitesFromTheEast = Shows(ActionId.RavenousReachBiteB, 5.1f);

    public static readonly EnemyAction Spotlight = StayOut(ActionId.PhagocyteSpotlight, new AreaSpec(), 1.1f, 0.62f);
    public static readonly EnemyAction Burst = StayOut(ActionId.Burst, new AreaSpec(), 1.1f, 0.18f, omenDelay: 1f);
    public static readonly EnemyAction RavenousReachCone = StayOut(ActionId.RavenousReachCone, new AreaSpec { Size = M12sCurtainCallActions.ReachHalfAngle }, 0.6f, 0.22f, omenDelay: M12sCurtainCallActions.ReachOmenDelay);

    // Whoever is hit once is hit about 30 times as hard within the next two seconds, by the other explosions of the
    // same moment too.
    public static readonly EnemyAction Bursting = Explosion(ActionId.DramaticLysisSpread, 0.49f, Distribution.Each) with { DeathExplanation = "was hit by more than one explosion" };
    public static readonly EnemyAction Shared = Explosion(ActionId.FourthWallFusionStack, 0.53f, Distribution.Stack(4));
    public static readonly EnemyAction LastStack = Explosion(ActionId.FourthWallFusionBurst, 0.58f, Distribution.Stack(5));

    public static readonly EnemyAction Directed = new(ActionId.HemorrhagicProjection)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 12f, AdjustTargets = Targets.ExceptOriginator },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.MagicVulnerabilityUp, VulnerableFor), ApplyStatus(StatusId.SustainedDamage, SprayedFor)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "stood where someone's cone went",
    };

    // As much mitigation as nearly every tank had who lived; two tanks close together are both hit by both.
    private static readonly Severity Alone = Severity.TankBuster.MinMit(0.28f), Together = Severity.TankBuster.MinMit(0.40f);

    public static EnemyAction VisceralBurst(M12sPlans plans) => new(ActionId.VisceralBurst)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            On(Targets.Tanks, Damage(VulnerableTo(StatusId.MagicVulnerabilityUp), split: new M12sPlannedBuster(plans.IsInvulnerableForAct1, new ByHowManyTanks()))),
            On(Targets.NonTanks, Damage(Severity.Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.65f },
    };

    private sealed record ByHowManyTanks : Distribution
    {
        internal override (Hit? Hit, string? Reason) Assign(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits, int index, SimCharacter target) => (hits.Count > 1 ? Together : Alone, null);
    }

    private static EnemyAction StayOut(uint actionId, AreaSpec area, float animationLock, float lands, float omenDelay = 0f) => new(actionId)
    {
        Cast = new() { OmenDelay = omenDelay, AnimationLock = animationLock },
        Area = area,
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, HurtFor, atImpact: true)],
        Timing = new() { ImpactDelay = AfterTheBar + lands },
    };

    private static EnemyAction Explosion(uint actionId, float lands, Distribution split) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(VulnerableTo(StatusId.MagicVulnerabilityUp), split: split), ApplyStatus(StatusId.MagicVulnerabilityUp, VulnerableFor)],
        Timing = new() { ImpactDelay = lands },
    };
}

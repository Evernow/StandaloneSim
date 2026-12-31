using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// The hits people are meant to take leave them vulnerable to magic for a while; the next one then kills.
internal static class M12sReplication2Actions
{
    private const float WaveHalf = MathF.PI / 36f, ProjectionHalf = MathF.PI / 8f;

    public static readonly EnemyAction Staging = Shows(ActionId.Staging);
    public static readonly EnemyAction StagingPlaces = Shows(ActionId.StagingPlaces, 1.1f);
    public static readonly EnemyAction Replication = Shows(ActionId.Replication);
    public static readonly EnemyAction FirefallSplashCast = Shows(ActionId.FirefallSplashCast, 0.2f);
    public static readonly EnemyAction ManaBurstCast = Shows(ActionId.ManaBurstCast);
    public static readonly EnemyAction GrotesquerieCast = Shows(ActionId.GrotesquerieCast);
    public static readonly EnemyAction GrotesquerieFacing = Shows(ActionId.GrotesquerieFacing, 1.1f);
    public static readonly EnemyAction Reenactment = Shows(ActionId.Reenactment);
    public static readonly EnemyAction NetherwrathNear = Shows(ActionId.NetherwrathNear);
    public static readonly EnemyAction NetherwrathFar = Shows(ActionId.NetherwrathFar);
    public static readonly EnemyAction GrotesquerieReenacted = Shows(ActionId.GrotesquerieReenacted);
    public static readonly EnemyAction ManaBurstReenactedCast = Shows(ActionId.ManaBurstReenactedCast);
    public static readonly EnemyAction HeavySlamReenactedCast = Shows(ActionId.HeavySlamReenactedCast, 5.1f);

    // Only for whoever has the boss's tether.
    public static readonly EnemyAction FirefallSplash = new(ActionId.FirefallSplash)
    {
        Cast = new() { AnimationLock = 0.8f },
        Effects = [OnTarget(MagicHit()), OnOthers(Damage(Severity.Lethal)), Vulnerable(4.96f)],
        Timing = new() { ImpactDelay = 0.62f },
        DeathExplanation = "stood where the boss landed on someone else",
    };

    public static readonly EnemyAction ScaldingWaves = Waves(ActionId.ScaldingWaves, 4.96f);
    public static readonly EnemyAction ScaldingWavesReenacted = Waves(ActionId.ScaldingWavesReenacted, 5.96f);

    public static readonly EnemyAction ManaBurst = new(ActionId.ManaBurst)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [MagicHit(), Vulnerable(1.96f)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "was hit right after another hit",
    };

    public static readonly EnemyAction HeavySlam = Slam(ActionId.HeavySlam, 4.1f, lands: 0.71f, vulnerableFor: 4.96f);
    public static readonly EnemyAction HeavySlamReenacted = Slam(ActionId.HeavySlamReenacted, 2.1f, lands: 0.22f, vulnerableFor: 5.96f);

    public static readonly EnemyAction UnmitigatedImpact = new(ActionId.UnmitigatedImpact)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(), ApplyStatus(StatusId.SustainedDamage, 15f, atImpact: true, amplitude: DamageOverTimeAmplitude)],
        Timing = new() { ImpactDelay = 0.67f },
    };

    // Out of a player, the way they face.
    public static readonly EnemyAction HemorrhagicProjection = new(ActionId.HemorrhagicProjectionClone)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = ProjectionHalf, AdjustTargets = Targets.ExceptOriginator },
        Effects = [Damage(Severity.Lethal)],
        Timing = new() { ImpactDelay = 0.53f },
        DeathExplanation = "stood in front of the player the cone came out of",
    };

    public static readonly EnemyAction SnakingKick = new(ActionId.SnakingKick)
    {
        Cast = new() { AnimationLock = 3.1f },
        Area = new() { Size = MathF.PI / 2f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.94f },
    };

    // A tank can take one alone, anyone else can't.
    public static readonly EnemyAction TimelessSpite = new(ActionId.TimelessSpite)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [MagicHit(Distribution.Stack(2, understacked: Severity.TankBuster)), Vulnerable(5.96f)],
        Timing = new() { ImpactDelay = 0.67f },
    };

    public static readonly EnemyAction FirefallSplashReenacted = new(ActionId.FirefallSplashReenacted)
    {
        Cast = new() { AnimationLock = 5.1f },
        Effects = [Damage(Severity.Lethal), Vulnerable(5.96f)],
        Timing = new() { ImpactDelay = 1.52f },
        DeathExplanation = "stood where a boss clone landed",
    };

    public static readonly EnemyAction ManaBurstReenacted = new(ActionId.ManaBurstReenacted)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(Severity.Lethal)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "too close to a player clone doing a defamation",
    };

    public static readonly EnemyAction HemorrhagicProjectionReenacted = new(ActionId.HemorrhagicProjectionReenacted)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = ProjectionHalf },
        Effects = [Damage(Severity.Lethal)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "stood in front of a player clone doing a cone",
    };

    private static IEnemyActionEffect MagicHit(Distribution? split = null) => Damage(VulnerableTo(StatusId.MagicVulnerabilityUp), split: split);

    private static IEnemyActionEffect Vulnerable(float seconds) => ApplyStatus(StatusId.MagicVulnerabilityUp, seconds);

    private static EnemyAction Shows(uint actionId, float animationLock = 3.1f) => new(actionId) { Cast = new() { AnimationLock = animationLock } };

    // Each at one player, who is its originator.
    private static EnemyAction Waves(uint actionId, float vulnerableFor) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = WaveHalf, AdjustTargets = new PastTheirPoint() },
        Effects = [MagicHit(), On(Targets.ExceptOriginator, Damage(Severity.Lethal)), Vulnerable(vulnerableFor)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "stood in the line at someone else",
    };

    private static EnemyAction Slam(uint actionId, float animationLock, float lands, float vulnerableFor) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Effects = [MagicHit(Distribution.Stack(3)), Vulnerable(vulnerableFor)],
        Timing = new() { ImpactDelay = lands },
    };

    // Nobody right where they come from is hit, which is where whoever the boss landed on stands.
    private sealed class PastTheirPoint : ITargetAdjustment
    {
        private const float Point = 0.5f;

        public IReadOnlyList<SimCharacter> Adjust(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
            => hits.Where(hit => M12sScript.Apart(hit.Position, ctx.Origin.Position) > Point).ToList();
    }
}

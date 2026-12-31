using System;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sIdyllicDreamActions
{
    private const float ToTheRelease = CastSpec.ActionEffectOffset;
    private const float ShortVulnerability = 1.96f, LongVulnerability = 5.96f;
    // A second hit under it does 31 times the damage.
    private const int VulnerabilityAmplitude = 3000, DamageDownAmplitude = -50;
    // Only itself, whoever stands in the preview.
    private static readonly AreaSpec Nobody = new() { CastTypeOverride = CastType.SingleTarget };

    public static readonly EnemyAction IdyllicDream = Raidwide(ActionId.IdyllicDream, ToTheRelease + 1.43f);
    public static readonly EnemyAction LindwurmsMeteor = Raidwide(ActionId.LindwurmsMeteor, ToTheRelease + 2.28f);

    public static readonly EnemyAction Staging = Shows(ActionId.Staging);
    public static readonly EnemyAction StagingPlaces = Shows(ActionId.StagingPlaces, 1.1f);
    public static readonly EnemyAction Replication = Shows(ActionId.Replication);
    public static readonly EnemyAction TwistedVision = Shows(ActionId.TwistedVision);
    public static readonly EnemyAction Downfall = Shows(ActionId.Downfall);
    public static readonly EnemyAction ArcadianArcanumCast = Shows(ActionId.ArcadianArcanumCast);
    public static readonly EnemyAction TemporalCurtain = Shows(ActionId.TemporalCurtain);
    public static readonly EnemyAction Reenactment = Shows(ActionId.Reenactment);

    // -- The three --

    public static readonly EnemyAction SidewaysPreview = Shows(ActionId.PowerGusherSidewaysPreview, 0.2f);
    public static readonly EnemyAction StraightPreview = Shows(ActionId.PowerGusherStraightPreview, 0.2f);
    public static readonly EnemyAction KickPreview = Shows(ActionId.SnakingKickPreview, 0.2f) with { Area = Nobody };
    public static readonly EnemyAction KickPreviewOnAPlatform = Shows(ActionId.SnakingKickPlatformPreview, 0.2f) with { Area = Nobody };
    public static readonly EnemyAction ConeOmen = Shows(ActionId.PowerGusherOmen, 1.1f) with { Area = Nobody };
    public static readonly EnemyAction SidewaysMotion = Shows(ActionId.PowerGusherSidewaysMotion);
    public static readonly EnemyAction StraightMotion = Shows(ActionId.PowerGusherStraightMotion);
    public static readonly EnemyAction KickMotion = Shows(ActionId.SnakingKickMotion);
    public static readonly EnemyAction SidewaysFromTheTear = Shows(ActionId.PowerGusherSidewaysFromTear);
    public static readonly EnemyAction StraightFromTheTear = Shows(ActionId.PowerGusherStraightFromTear);
    public static readonly EnemyAction IntoTheTear = Shows(ActionId.IntoTheTear, 2.1f);
    public static readonly EnemyAction OutOfTheTear = Shows(ActionId.OutOfTheTear, 2.1f);
    public static readonly EnemyAction Leap = Shows(ActionId.Reposition, 2.1f);

    public static readonly EnemyAction SnakingKick = Wrong(ActionId.SnakingKickCircle, 0.2f, new());
    public static readonly EnemyAction PowerGusher = Wrong(ActionId.PowerGusher, 0.18f, new() { Size = MathF.PI / 4f });

    // -- The eight --

    public static readonly EnemyAction ManaBurstMotion = Shows(ActionId.ManaBurstVisionCast, 4.1f);
    public static readonly EnemyAction ManaBurst = new(ActionId.ManaBurstVision)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [OnTarget(Damage(VulnerableTo(StatusId.MagicVulnerabilityUp))), OnOthers(Damage(Severity.Lethal)), Vulnerability(ShortVulnerability)],
        Timing = new() { ImpactDelay = 0.49f },
    };
    public static readonly EnemyAction HeavySlam = new(ActionId.HeavySlamVision)
    {
        Cast = new() { AnimationLock = 4.1f },
        Effects = [Shared, Vulnerability(ShortVulnerability)],
        Timing = new() { ImpactDelay = 0.71f },
    };
    // One that came down on nobody.
    public static readonly EnemyAction UnmitigatedImpact = new(ActionId.UnmitigatedImpact)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(), ApplyStatus(StatusId.SustainedDamage, 15f, atImpact: true, amplitude: DamageOverTimeAmplitude)],
        Timing = new() { ImpactDelay = 0.67f },
    };

    public static readonly EnemyAction ManaBurstMotionReenacted = Shows(ActionId.ManaBurstReenactedCast);
    public static readonly EnemyAction HeavySlamMotionReenacted = Shows(ActionId.HeavySlamReenactedCast, 5.1f);
    public static readonly EnemyAction ManaBurstReenacted = new(ActionId.ManaBurstReenacted)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(Severity.Lethal), Vulnerability(LongVulnerability)],
        Timing = new() { ImpactDelay = 0.49f },
    };
    public static readonly EnemyAction HeavySlamReenacted = new(ActionId.HeavySlamReenacted)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Shared, Vulnerability(LongVulnerability)],
        Timing = new() { ImpactDelay = 0.22f },
    };

    // -- The platforms --

    public static readonly EnemyAction ArcadianArcanum = new(ActionId.ArcadianArcanum)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            OnTarget(Damage(VulnerableTo(StatusId.LightResistanceDown)), ApplyStatus(StatusId.LightResistanceDown, 23.96f)),
            OnOthers(Damage(Severity.Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.63f },
    };

    public static readonly EnemyAction CosmicKiss = new(ActionId.CosmicKiss)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.62f },
    };
    // One for every tower nobody stood in.
    public static readonly EnemyAction UnmitigatedExplosion = Explosion(Severity.Normal);
    // More of them than anybody gets over.
    public static readonly EnemyAction TooManyUnmitigatedExplosions = Explosion(Severity.Lethal, "too many towers were empty");

    public static readonly EnemyAction LindwurmsDark = new(ActionId.LindwurmsDark)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            Damage(),
            OnLackingStatus(StatusId.WardensPaean, ApplyStatus(StatusId.Doom, DoomSeconds, atImpact: true)),
            OnHavingStatus(StatusId.WardensPaean, RemoveStatus(StatusId.WardensPaean, atImpact: true)),
        ],
        Timing = new() { ImpactDelay = DoomShows },
    };
    public const float DoomSeconds = 8f, DoomShows = 0.49f;

    public static readonly EnemyAction LindwurmsStone = Wrong(ActionId.LindwurmsStone, ToTheRelease + 0.63f, new());

    public static readonly EnemyAction PyreticWurm = Wrong(ActionId.PyreticWurm, 0.67f, new()) with { DeathExplanation = "moved while Hot-blooded" };

    public static readonly EnemyAction LindwurmsGlare = new(ActionId.LindwurmsGlare)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(VulnerableTo(StatusId.MagicVulnerabilityUp).VulnerableTo(StatusId.LightResistanceDown)), Vulnerability(ShortVulnerability)],
        Timing = new() { ImpactDelay = 0.62f },
    };
    public const float ConeOfAPortent = MathF.PI / 12f;
    public static readonly EnemyAction LindwurmsThunder = new(ActionId.LindwurmsThunder)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = ConeOfAPortent, AdjustTargets = Targets.ExceptOriginator },
        Effects = [Damage(VulnerableTo(StatusId.MagicVulnerabilityUp)), Vulnerability(ShortVulnerability)],
        Timing = new() { ImpactDelay = 0.63f },
    };

    private static IEnemyActionEffect Shared => Damage(VulnerableTo(StatusId.MagicVulnerabilityUp), split: new SharedByThree(Alone: Severity.TankBuster.MinMit(0.29f)));

    private static IEnemyActionEffect Vulnerability(float seconds) => ApplyStatus(StatusId.MagicVulnerabilityUp, seconds, amplitude: VulnerabilityAmplitude);

    private static EnemyAction Raidwide(uint actionId, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = impactDelay },
    };

    private static EnemyAction Wrong(uint actionId, float impactDelay, AreaSpec area) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = area,
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true, amplitude: DamageDownAmplitude)],
        Timing = new() { ImpactDelay = impactDelay },
    };

    private static EnemyAction Explosion(Severity severity, string? why = null) => new(ActionId.UnmitigatedExplosionTowerEmpty)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(severity), ApplyStatus(StatusId.SustainedDamage, 15f, atImpact: true, amplitude: DamageOverTimeAmplitude)],
        Timing = new() { ImpactDelay = 0.71f },
        DeathExplanation = why,
    };
}

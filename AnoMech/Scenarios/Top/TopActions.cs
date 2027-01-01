using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Core.EnemyActions.Distribution;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Core.EnemyActions.Targets;
using static AnoMech.Core.EnemyActions.Severity;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Scenarios.Top;

public static class TopActions
{
    private static readonly VulnSpec MagicVulns = VulnSpec.None
        .VulnerableTo(StatusId.MagicVulnerabilityUp)
        .VulnerableTo(StatusId.VulnerabilityUp)
        .VulnerableTo(StatusId.MagicVulnerabilityUpMini, minStacks: 2);


    private static readonly RuinSpec ComeRuin = new((2, StatusId.TwiceComeRuin), (3, StatusId.TriceComeRuin))
    {
        Doom = (StatusId.Doom, Duration.Doom),
    };

    // -- Autos --
    public static readonly EnemyAction AutoAttackP1 = new(ActionId.AutoAttackP1)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.62f },
    };

    public static readonly EnemyAction AutoAttackP3 = new(ActionId.AutoAttackP3)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.8f },
    };

    // Only where hits take real HP.
    public static readonly EnemyAction AutoAttackP5 = AutoAttackP3 with { ActionId = ActionId.Unknown7c02 };

    // UNVERIFIED: how far past its hitbox Final Omega reaches its tank.
    private const float FinalOmegaAutoAttackReach = 3f;

    // A swing that falls in a cast's hold is left out, since the real one doesn't turn the boss there.
    public static void FinalOmegaAutoAttack(SimEnemy? omega, SimCharacter? tank, byte swing)
    {
        if (omega is not { IsActive: true, IsCasting: false, AnimationLock: false } || tank is null || !tank.IsAlive()
            || Vector3.Distance(omega.Position, tank.Position) > omega.HitboxRadius + FinalOmegaAutoAttackReach)
            return;
        omega.SetTarget(tank, follow: false);
        omega.Cast(AutoAttackP3, tank, swing);
    }

    // -- P1 Program Loop --
    private static readonly VulnSpec LoopVulns = MagicVulns.VulnerableTo(StatusId.HPPenalty);

    // Anyone else the blast reaches dies, as the fight's second Ruin or 1% HP Penalty finishes them.
    public static readonly EnemyAction LoopBlaster = new(ActionId.BlasterAoe)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects =
        [
            OnOthers(Damage(Lethal)),
            OnTarget(Damage(LoopVulns)),
            OnTarget(ApplyRuin(ComeRuin, 2, 10.96f)),
            OnTarget(ApplyStatus(StatusId.HPPenalty, 9f, atImpact: true)),
        ],
    };

    // Only a Looper holder takes the hit, which cleanses them; anyone else inside is listed as a
    // miss. Looper goes last: the filters read it as each effect runs.
    public static readonly EnemyAction LoopTower = new(ActionId.StorageViolationSolo)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.63f },
        Effects =
        [
            OnLackingStatus(StatusId.Looper, Dodge()),
            OnHavingStatus(StatusId.Looper, Damage(LoopVulns)),
            OnHavingStatus(StatusId.Looper, ApplyRuin(ComeRuin, 2, 10.96f)),
            OnHavingStatus(StatusId.Looper, RemoveStatus(StatusId.FirstInLine)),
            OnHavingStatus(StatusId.Looper, RemoveStatus(StatusId.SecondInLine)),
            OnHavingStatus(StatusId.Looper, RemoveStatus(StatusId.ThirdInLine)),
            OnHavingStatus(StatusId.Looper, RemoveStatus(StatusId.FourthInLine)),
            OnHavingStatus(StatusId.Looper, RemoveStatus(StatusId.Looper)),
        ],
    };

    public static readonly EnemyAction LoopObliteration = new(ActionId.StorageViolationObliteration)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.67f },
        Effects =
        [
            Damage(LoopVulns),
            ApplyRuin(ComeRuin, 2, 10.96f),
            ApplyStatus(StatusId.DamageDown, 180f, atImpact: true),
        ],
        DeathExplanation = "tower unfilled",
    };

    private static IEnemyActionEffect ApplyMagicVuln(float duration) => ApplyStatus(StatusId.MagicVulnerabilityUp, duration, amplitude: 1500);

    // -- Sword/shield/leg/staff body forms --
    public static readonly EnemyAction EfficientBladework = new(ActionId.EfficientBladework)
    {
        Cast = new() { OmenDelay = Duration.OmegaAttackOmenDelay, AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 0.9f },
        Effects = [Damage(Lethal)],
    };

    public static readonly EnemyAction BeyondStrength = new(ActionId.BeyondStrength)
    {
        Cast = new() { OmenDelay = Duration.OmegaAttackOmenDelay, AnimationLock = 3.1f },
        Area = new() { Size = Geometry.BeyondStrengthSafeRadius },
        Effects = [Damage(Lethal)],
    };

    public static readonly EnemyAction OptimizedBlizzardIII = new(ActionId.OptimizedBlizzardIII)
    {
        Cast = new() { OmenDelay = Duration.OmegaAttackOmenDelay, AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.14f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    // Visual only: the two helpers' SuperliminalSteelL/R deal the damage.
    public static readonly EnemyAction SuperliminalSteel = new(ActionId.SuperliminalSteel)
    {
        Cast = new() { AnimationLock = 3.1f },
    };

    public static readonly EnemyAction SuperliminalSteelL = SuperliminalSteelSide(ActionId.SuperliminalSteelOmenL);
    public static readonly EnemyAction SuperliminalSteelR = SuperliminalSteelSide(ActionId.SuperliminalSteelOmenR);

    private static EnemyAction SuperliminalSteelSide(uint actionId) => new(actionId)
    {
        Cast = new() { OmenDelay = Duration.OmegaAttackOmenDelay, AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.48f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction BeyondDefense = new(ActionId.BeyondDefenseAOE)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 0.76f },
        Effects =
        [
            On(ExceptCastTarget, Damage(Lethal)),
            On(OnlyCastTarget, Damage()),
            On(OnlyCastTarget, ApplyRuin(ComeRuin, 2, 6.96f)),
        ],
    };

    public static readonly EnemyAction PilePitch = new(ActionId.PilePitch)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 0.8f },
        Effects = [Damage(MagicVulns, split: Stack(3)), ApplyRuin(ComeRuin, 2, 6.96f)],
    };

    // -- Omega-M / Omega-F form swaps --
    public static readonly EnemyAction SubjectSimulationF = FormSwap(ActionId.SubjectSimulationF, 2.1f, 1.07f, 0x06, (StatusId.Superfluid, Transformation.Superfluid));
    public static readonly EnemyAction SubjectSimulationM = FormSwap(ActionId.SubjectSimulationM, 2.1f, 1.63f, 0x05, (StatusId.Superfluid, Transformation.Superfluid));
    public static readonly EnemyAction SubjectSimulationFDynamis = FormSwap(ActionId.SubjectSimulationFDynamis, 2.1f, 1.09f, 0x06, (StatusId.Superfluid, Transformation.Superfluid));
    public static readonly EnemyAction SubjectSimulationFWarpDown = FormSwap(ActionId.SubjectSimulationFWarpDown, 4.1f, 0.54f, 0x0B);
    public static readonly EnemyAction Unknown7b17 = FormSwap(ActionId.Unknown7b17, 4.1f, 0.65f, 0x0B);
    public static readonly EnemyAction Unknown7b1d = FormSwap(ActionId.Unknown7b1d, 4.1f, 3.30f, 0x06, (StatusId.OmegaM_D7E, Transformation.OmegaM));
    public static readonly EnemyAction SubjectSimulationFWarpUp = FormSwap(ActionId.SubjectSimulationFWarpUp, 4.1f, 3.65f, 0x05, (StatusId.OmegaF, Transformation.OmegaF));
    public static readonly EnemyAction Unknown7f30 = FormSwap(ActionId.Unknown7f30, 4.1f, 3.69f, 0x05, (StatusId.OmegaF, Transformation.OmegaFDynamis));
    public static readonly EnemyAction Unknown7b1f = FormSwap(ActionId.Unknown7b1f, 2.1f, 0.79f, 0x0B);
    public static readonly EnemyAction Unknown7b20 = FormSwap(ActionId.Unknown7b20, 2.1f, 0.61f, 0x0B);

    private static EnemyAction FormSwap(uint actionId, float animationLock, float impactDelay, byte modelState, (ushort Status, ushort Transformation)? form = null) => new(actionId)
    {
        Cast = new() { AnimationLock = animationLock },
        Timing = new() { ImpactDelay = impactDelay },
        Effects = form is { } f
            ? [ApplyStatus(f.Status, 0f, statusParam: f.Transformation), SetCasterModelState(modelState)]
            : [SetCasterModelState(modelState)],
    };

    public static readonly EnemyAction Discharger = new(ActionId.Discharger)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 0.77f },
        Effects = [Knockback(KnockbackId.Discharger, knockbackDelay: 0.73f)],
    };

    public static readonly EnemyAction OptimizedFireIII = new(ActionId.OptimizedFireIII)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns), ApplyMagicVuln(1.96f)],
    };

    // -- Wave Cannon / Oversampled / Diffuse --
    public static readonly EnemyAction OversampledWaveCannon = new(ActionId.OversampledWaveCannonAoe)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.64f },
        Effects =
        [
            Damage(MagicVulns),
            ApplyMagicVuln(4.96f),
            ApplyRuin(ComeRuin, 2, 6.96f),
        ],
    };

    public static readonly EnemyAction WaveCannon = new(ActionId.WaveCannonAoe)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.66f },
        Effects = [Damage(MagicVulns), ApplyMagicVuln(1.96f)],
    };

    public static readonly EnemyAction DiffuseWaveCannon = new(ActionId.OmegaDiffuseWaveCannonAOE)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 3f },
        Timing = new() { ImpactDelay = 0.48f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    // -- Omega-specific --
    public static readonly EnemyAction RunMiOmegaVersion = new(ActionId.RunMiOmegaVersion)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.16f },
        Effects = [Damage(MagicVulns)],
    };

    public static readonly EnemyAction Blaster = new(ActionId.OmegaBlasterAoe)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.64f },
        Effects =
        [
            Damage(MagicVulns),
            // amplitude UNVERIFIED: retail's byte read as signed.
            ApplyStatus(StatusId.HPPenalty, 3f, atImpact: true, amplitude: -99),
            ApplyRuin(ComeRuin, 2, 10.96f),
            ApplyMagicVuln(4.96f),
        ],
    };

    // UNVERIFIED: the ImpactDelay of both Solar Rays and of Blind Faith.
    public static readonly EnemyAction SolarRay = new(ActionId.SolarRay_81AD)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(MagicVulns, TankBuster), ApplyStatus(StatusId.MagicVulnerabilityUp, 4f)],
    };

    public static readonly EnemyAction SolarRayFollowUp = new(ActionId.SolarRay_7B02)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(MagicVulns, TankBuster)],
    };

    public static readonly EnemyAction BlindFaith = new(ActionId.BlindFaithSuccess)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(MagicVulns), new ThrownToTheWall()],
    };

    // Blind Faith's Knockback row throws everyone the way its caster faces, where the Knockback
    // effect would push them away from it, and only the arena wall stops them. It leaves them
    // Down for the Count.
    private sealed class ThrownToTheWall : IEnemyActionEffect
    {
        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
        {
            var row = Natives.Data.Knockback(KnockbackId.BlindFaith);
            var heading = ctx.Caster.Rotation;
            var forward = new Vector2(MathF.Sin(heading), MathF.Cos(heading));
            const float wallSq = Geometry.ArenaWallRadius * Geometry.ArenaWallRadius;
            foreach (var who in hits)
            {
                if (ctx.IsKilled(who)) continue;
                // From where the client slides them.
                var position = new Vector2(who.Live.Position.X, who.Live.Position.Z);
                var along = Vector2.Dot(position, forward);
                var toWall = MathF.Sqrt(MathF.Max(0f, along * along - position.LengthSquared() + wallSq)) - along;
                var distance = Math.Clamp(toWall, 0f, row?.Distance ?? 0f);
                if (distance > 0f && row is { Speed: > 0f }) who.Push(heading, distance, distance / row.Speed);
                ctx.AddStatus(who, StatusId.DownForTheCount, statusParam: TimelineId.KnockoutLoop);
            }
        }
    }

    // -- Towers --
    public static readonly EnemyAction StorageViolationSolo = StorageViolation(ActionId.StorageViolationSolo, 0.63f);
    public static readonly EnemyAction StorageViolationPair = StorageViolation(ActionId.StorageViolationPair, 0.66f);

    private static EnemyAction StorageViolation(uint actionId, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = impactDelay },
        Effects =
        [
            Damage(MagicVulns),
            ApplyRuin(ComeRuin, 2, 10.96f),
            RemoveStatus(StatusId.Looper, inActionEffect: false),
        ],
    };

    public static readonly EnemyAction StorageViolationObliteration = new(ActionId.StorageViolationObliteration)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.67f },
        Effects = [Damage(MagicVulns, Lethal)],
        DeathExplanation = "tower unfilled",
    };

    // -- Hyper Pulse --
    public static readonly EnemyAction HyperPulseSigma = new(ActionId.HyperPulseSigma)
    {
        Cast = new() { AnimationLock = 2.1f },
        Timing = new() { ImpactDelay = 0.48f },
        Effects = [Damage(MagicVulns), ApplyMagicVuln(4.96f)],
    };

    public static readonly EnemyAction HyperPulseCharging = new(ActionId.HyperPulseDeltaCharging)
    {
        Timing = new() { ImpactDelay = 0.79f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction HyperPulseShoot = new(ActionId.HyperPulseDeltaShoot)
    {
        Timing = new() { ImpactDelay = 0.49f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    // -- Delta-specific --
    public static readonly EnemyAction RunMiDeltaVersion = new(ActionId.RunMiDeltaVersion)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.15f },
        Effects = [Damage(MagicVulns)],
    };

    public static readonly EnemyAction DeltaExplosion = new(ActionId.DeltaExplosion)
    {
        Cast = new() { AnimationLock = 2.1f },
        Timing = new() { ImpactDelay = 1.1f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction DeltaUnmitigatedExplosion = new(ActionId.DeltaUnmitigatedExplosion)
    {
        Timing = new() { ImpactDelay = 1.1f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction SwivelCannonLeft = SwivelCannon(ActionId.SwivelCannonL, MathF.PI / 2);
    public static readonly EnemyAction SwivelCannonRight = SwivelCannon(ActionId.SwivelCannonR, -MathF.PI / 2);

    private static EnemyAction SwivelCannon(uint actionId, float rotation) => new(actionId)
    {
        Cast = new() { OmenDelay = 8.0f, Rotation = rotation, AnimationLock = 3.1f },
        Area = new() { Size = Geometry.SwivelCannonHalfAngle },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction HwTetherBreak = new(ActionId.HwTetherBreak)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.63f },
        Effects =
        [
            Damage(MagicVulns),
            // amplitude UNVERIFIED: 244 or 500, both send the same byte.
            ApplyStatus(StatusId.MagicVulnerabilityUpMini, Duration.HwTetherBreakStack, amplitude: 244),
            ApplyRuin(ComeRuin, 3, Duration.HwTetherBreakStack),
        ],
    };

    public static readonly EnemyAction HwTetherFail = new(ActionId.HwTetherFail)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.63f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    // -- Sigma-specific --
    public static readonly EnemyAction RunMiSigmaVersion = new(ActionId.RunMiSigmaVersion)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.03f },
        Effects = [Damage(MagicVulns)],
    };

    public static readonly EnemyAction RearLasersCharging = new(ActionId.RearLasersCharging)
    {
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction RearLasersShoot = new(ActionId.RearLasersShoot)
    {
        Effects = [Damage(MagicVulns, Lethal)],
    };

    // -- Hello World --
    public static readonly EnemyAction HelloWorldFail = new(ActionId.HelloWorldFail)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.63f },
        Effects = [Damage(MagicVulns, Lethal)],
        DeathExplanation = "Failed Hello World mechanic",
    };

    public static readonly EnemyAction HelloNearWorld = HelloWorldSoak(ActionId.HelloNearWorld, 0.63f);
    public static readonly EnemyAction HelloNearWorldJump = HelloWorldSoak(ActionId.HelloNearWorldJump, 0.61f);
    public static readonly EnemyAction HelloDistantWorld = HelloWorldSoak(ActionId.HelloDistantWorld, 0.63f);
    public static readonly EnemyAction HelloDistantWorldJump = HelloWorldSoak(ActionId.HelloDistantWorldJump, 0.61f);

    private static EnemyAction HelloWorldSoak(uint actionId, float impactDelay) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = impactDelay },
        Effects =
        [
            Damage(MagicVulns, split: Exactly(1)),
            ApplyStatus(StatusId.QuickeningDynamis, 0f),
            ApplyMagicVuln(4.96f),
        ],
    };

    // -- Optical Unit --
    // UNVERIFIED: the ImpactDelay.
    public static readonly EnemyAction OpticalLaser = new(ActionId.OpticalLaser)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.48f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    // -- P2 Party Synergy --
    public static readonly EnemyAction Spotlight = new(ActionId.Spotlight)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.6f },
        Effects = [Damage(MagicVulns, split: Stack(4)), ApplyMagicVuln(1.96f)],
    };

    // Solo has nobody to share a Spotlight with.
    public static readonly EnemyAction SoloSpotlight = Spotlight with
    {
        Effects = [Damage(MagicVulns), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    public static readonly EnemyAction PartySynergyOpticalLaser = OpticalLaser with { Timing = new() { ImpactDelay = 0.48f } };

    // -- P3 intermission --
    // P2's enrage is already under way when the intermission starts: its bar is cast with what is
    // left of it.
    public static readonly EnemyAction LaserShower = new(ActionId.LaserShower)
    {
        Cast = new() { CastSecondsOverride = 4.36f },
    };

    // UNVERIFIED: the ImpactDelay.
    public static readonly EnemyAction WaveRepeater1 = new(ActionId.WaveRepeater1)
    {
        Cast = new() { AnimationLock = 2.1f },
        Timing = new() { ImpactDelay = 0.97f },
        Effects = [Damage(Lethal)],
    };

    // UNVERIFIED: the 6-12 and 18-24 rings' ImpactDelay, taken to be the 12-18 one's.
    public static readonly EnemyAction WaveRepeater2 = WaveRepeaterRing(ActionId.WaveRepeater2, 6f);
    public static readonly EnemyAction WaveRepeater3 = WaveRepeaterRing(ActionId.WaveRepeater3, 12f);
    public static readonly EnemyAction WaveRepeater4 = WaveRepeaterRing(ActionId.WaveRepeater4, 18f);

    private static EnemyAction WaveRepeaterRing(uint actionId, float innerRadius) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = innerRadius },
        Timing = new() { ImpactDelay = 0.67f },
        Effects = [Damage(Lethal)],
    };

    // UNVERIFIED: the ImpactDelay.
    public static readonly EnemyAction ColossalBlow = new(ActionId.ColossalBlow)
    {
        Cast = new() { AnimationLock = 2.1f },
        Timing = new() { ImpactDelay = 0.9f },
        Effects = [Damage(Lethal)],
    };

    public static readonly EnemyAction SniperCannon = new(ActionId.SniperCannon)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Timing = new() { ImpactDelay = 0.63f },
        Effects =
        [
            OnOthers(Damage(Lethal)),
            OnTarget(Damage(MagicVulns)),
            OnTarget(ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)),
        ],
    };

    public static readonly EnemyAction HighPoweredSniperCannon = new(ActionId.HighPoweredSniperCannon)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Timing = new() { ImpactDelay = 0.67f },
        Effects = [Damage(MagicVulns, split: Stack(2)), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    // A holder who dies first has the debuff go off on someone else, and it kills everyone it reaches.
    public static readonly EnemyAction SniperCannonOnSomeoneElse = SniperCannon with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "its holder died first",
    };

    public static readonly EnemyAction HighPoweredSniperCannonOnSomeoneElse = HighPoweredSniperCannon with
    {
        Effects = [Damage(Lethal)],
        DeathExplanation = "its holder died first",
    };

    // -- P3 Hello World --
    public static readonly EnemyAction HelloWorld = new(ActionId.HelloWorld)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.26f },
        Effects = [Damage(MagicVulns)],
    };

    // The defamation it gives anyone without an Overflow Debugger wipes the party during Monitors.
    public static readonly EnemyAction CriticalError = new(ActionId.CriticalError)
    {
        Cast = new() { AnimationLock = 3.1f },
        Timing = new() { ImpactDelay = 1.26f },
        Effects =
        [
            Damage(ProtectedBy(StatusId.HWImmuneDefamation), Lethal),
            RemoveStatus(StatusId.HWImmuneDefamation),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 1f),
        ],
    };

    public static readonly EnemyAction CascadingLatentDefectUnsoaked = TowerUnsoaked(ActionId.CascadingLatentDefectUnsoaked);
    public static readonly EnemyAction LatentPerformanceDefectUnsoaked = TowerUnsoaked(ActionId.LatentPerformanceDefectUnsoaked);

    // UNVERIFIED: never seen cast; the damage delay is the default.
    private static EnemyAction TowerUnsoaked(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        DeathExplanation = "a tower nobody took",
    };

    public static readonly EnemyAction CascadingLatentDefect = Tower(ActionId.CascadingLatentDefect, StatusId.HWRedTower);
    public static readonly EnemyAction LatentPerformanceDefect = Tower(ActionId.LatentPerformanceDefect, StatusId.HWBlueTower);

    private static EnemyAction Tower(uint actionId, ushort debuff) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.92f },
        Effects =
        [
            Damage(Harmless),
            ApplyStatus(debuff, 10f, atImpact: true),
        ],
    };

    // UNVERIFIED: the red one's damage delay, taken from the blue one's.
    public static readonly EnemyAction CascadingLatentDefectExpired = TowerExpired(ActionId.CascadingLatentDefectExpired);
    public static readonly EnemyAction LatentPerformanceDefectExpired = TowerExpired(ActionId.LatentPerformanceDefectExpired);

    private static EnemyAction TowerExpired(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.78f },
        Effects = [Damage(Lethal)],
        DeathExplanation = "a tower debuff ran out before its rot",
    };

    public static readonly EnemyAction CriticalSynchronizationBug = new(ActionId.CriticalSynchronizationBug)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.67f },
        Effects =
        [
            Damage(MagicVulns, split: Stack(2)),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 0.96f),
            RemoveStatus(StatusId.HWNeedStack),
        ],
    };

    public static readonly EnemyAction CriticalOverflowBug = new(ActionId.CriticalOverflowBug)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.65f },
        Effects =
        [
            Damage(MagicVulns),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 0.96f),
            OnOthers(RemoveStatus(StatusId.HWNeedDefamation)),
        ],
    };

    public static readonly EnemyAction CriticalUnderflowBug = RotBurst(ActionId.CriticalUnderflowBug, StatusId.HWRedTower);
    public static readonly EnemyAction CriticalPerformanceBug = RotBurst(ActionId.CriticalPerformanceBug, StatusId.HWBlueTower);

    // Its holder takes nothing while carrying that colour's tower debuff, which the burst spends.
    // UNVERIFIED: that it kills a holder without one.
    private static EnemyAction RotBurst(uint actionId, ushort towerDebuff) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.63f },
        Effects =
        [
            OnTarget(Damage(Harmless)),
            OnTarget(OnLackingStatus(towerDebuff, Damage(Lethal))),
            OnOthers(Damage(Lethal)),
            OnTarget(RemoveStatus(towerDebuff)),
        ],
    };

    // UNVERIFIED: never seen cast.
    public static readonly EnemyAction LatentSynchronizationDefect = new(ActionId.LatentSynchronizationDefect)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        DeathExplanation = "never shared a stack",
    };

    // UNVERIFIED: never seen cast.
    public static readonly EnemyAction LatentDefectExpired = new(ActionId.LatentDefectExpired)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        DeathExplanation = "never took a defamation",
    };

    // -- P4 Blue Screen --
    // P3's enrage, already under way as P4 opens. A bar can't start part-filled, so it runs only
    // what the real one has left.
    public static readonly EnemyAction IonEffluxUnderWay = new(ActionId.IonEfflux)
    {
        Cast = new() { CastSecondsOverride = 4.53f },
    };

    public static readonly EnemyAction P4WaveCannonProtean = new(ActionId.P4WaveCannonProtean)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.49f },
        Effects = [Damage(MagicVulns), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    // UNVERIFIED: the ImpactDelay.
    public static readonly EnemyAction P4WaveCannonProteanAoe = new(ActionId.P4WaveCannonProteanAoe)
    {
        Cast = new() { OmenDelay = 4.3f, AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.79f },
        Effects = [Damage(MagicVulns, Lethal)],
        DeathExplanation = "lingering line",
    };

    public static readonly EnemyAction P4WaveCannonStack = new(ActionId.P4WaveCannonStack)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.38f },
        Effects = [Damage(MagicVulns, split: Stack(4)), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    public static readonly EnemyAction BlueScreenAoe = new(ActionId.BlueScreenAoe)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.65f },
        Effects = [Damage(MagicVulns)],
    };

    // -- P6 Alpha Omega --
    // Only a tank LB3, or an invuln, lives through Cosmo Memory and Magic Number.
    private static readonly VulnSpec TankLimitBreakRaidwide = VulnSpec.None
        .ProtectedBy(StatusId.LastBastion)
        .ProtectedBy(StatusId.LandWaker)
        .ProtectedBy(StatusId.DarkForce)
        .ProtectedBy(StatusId.GunmetalSoul)
        .ProtectedBy(StatusId.HallowedGround)
        .ProtectedBy(StatusId.Holmgang)
        .ProtectedBy(StatusId.LivingDead)
        .ProtectedBy(Mitigation.WalkingDead)
        .ProtectedBy(Mitigation.UndeadRebirth)
        .ProtectedBy(StatusId.Superbolide);

    // Each player's result lands 1.96s after the effect.
    public static readonly EnemyAction CosmoMemory = new(ActionId.CosmoMemory)
    {
        Cast = new() { AnimationLock = 4.1f },
        Timing = new() { ImpactDelay = 2.26f },
        Effects = [Damage(TankLimitBreakRaidwide, Lethal)],
        DeathExplanation = "no tank LB3",
    };

    // Visual only: Flash Gale is the hit.
    public static readonly EnemyAction AlphaOmegaAutoAttack = new(ActionId.AlphaOmegaAutoAttack)
    {
        Cast = new() { AnimationLock = 1.1f },
    };

    public static readonly EnemyAction FlashGale = new(ActionId.FlashGale)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns, TankBuster), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    public static readonly EnemyAction CosmoArrow = new(ActionId.CosmoArrow)
    {
        Cast = new() { AnimationLock = 8.1f },
    };

    public static readonly EnemyAction Inhale = new(ActionId.Inhale)
    {
        Cast = new() { AnimationLock = 2.1f },
    };

    public static readonly EnemyAction CosmoArrowOmen = new(ActionId.CosmoArrowOmen)
    {
        Cast = new() { OmenDelay = 2.0f, AnimationLock = 2.1f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction CosmoArrowLine = new(ActionId.CosmoArrowDamage)
    {
        Cast = new() { AnimationLock = 2.1f },
        Timing = new() { ImpactDelay = 0.63f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction CosmoDive = new(ActionId.CosmoDive)
    {
        Cast = new() { AnimationLock = 9.1f },
    };

    public static readonly EnemyAction CosmoDiveTankbusterOne = CosmoDiveTankbuster(0.36f);
    public static readonly EnemyAction CosmoDiveTankbusterTwo = CosmoDiveTankbuster(0.43f);

    private static EnemyAction CosmoDiveTankbuster(float requiredMitigation) => new(ActionId.CosmoDive_7BA7)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns, TankBuster.MinMit(requiredMitigation)), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    public static readonly EnemyAction CosmoDiveStack = new(ActionId.CosmoDive_7BA8)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns, split: Stack(6)), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    public static readonly EnemyAction UnlimitedWaveCannon = new(ActionId.UnlimitedWaveCannon)
    {
        Cast = new() { AnimationLock = 5.1f },
    };

    public static readonly EnemyAction ExaflareFirst = new(ActionId.WaveCannon_7BAD)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.92f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction ExaflareRest = new(ActionId.WaveCannon_7BAE)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction WaveCannonPuddle = new(ActionId.WaveCannon_7BAF)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.92f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction AlphaOmegaWaveCannon = new(ActionId.WaveCannon_7BA9)
    {
        Cast = new() { AnimationLock = 0.2f },
    };

    // Someone else's protean kills.
    public static readonly EnemyAction WaveCannonProtean = new(ActionId.WaveCannonProtean)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.64f },
        Effects =
        [
            OnTarget(Damage(MagicVulns)),
            OnOthers(Damage(MagicVulns, Lethal)),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f),
        ],
    };

    // All eight have to stand in the line; its front two take it as a tankbuster.
    public static readonly EnemyAction WaveCannonWildChargeOne = WaveCannonWildCharge(0.51f);
    public static readonly EnemyAction WaveCannonWildChargeTwo = WaveCannonWildCharge(0.43f);

    private static EnemyAction WaveCannonWildCharge(float frontMitigation) => new(ActionId.WaveCannonWildCharge)
    {
        Cast = new() { AnimationLock = 4.1f },
        Timing = new() { ImpactDelay = 0.78f },
        Effects = [Damage(MagicVulns, split: WildCharge(front: 2, min: 8, frontHit: TankBuster.MinMit(frontMitigation)))],
    };

    public static readonly EnemyAction CosmoMeteor = new(ActionId.CosmoMeteor)
    {
        Cast = new() { AnimationLock = 3.1f },
    };

    public static readonly EnemyAction CosmoMeteorEnd = new(ActionId.CosmoMeteorEnd)
    {
        Cast = new() { AnimationLock = 5.1f },
    };

    public static readonly EnemyAction CosmoMeteorPuddle = new(ActionId.CosmoMeteorPuddle)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.92f },
        Effects = [Damage(MagicVulns, Lethal)],
    };

    public static readonly EnemyAction CosmoMeteorSpread = new(ActionId.CosmoMeteorSpread)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns), ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
    };

    public static readonly EnemyAction CosmoMeteorStack = new(ActionId.CosmoMeteorStack)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(MagicVulns, split: Stack(5))],
    };

    // UNVERIFIED: that it kills anyone else inside 20y. Two flares that close kill each other.
    public static readonly EnemyAction CosmoMeteorFlare = new(ActionId.CosmoMeteorFlare)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [OnTarget(Damage(MagicVulns)), OnOthers(Damage(MagicVulns, split: Falloff(20f)))],
    };

    public static readonly EnemyAction CosmoMeteorEnrage = new(ActionId.CosmoMeteorEnrage)
    {
        Cast = new() { AnimationLock = 1.1f },
        Timing = new() { ImpactDelay = 0.62f },
        Effects = [Damage(Lethal)],
        DeathExplanation = "a comet or meteor lived to its enrage",
    };

    public static readonly EnemyAction MagicNumber = new(ActionId.MagicNumber)
    {
        Cast = new() { AnimationLock = 5.1f },
        Timing = new() { ImpactDelay = 2.26f },
        Effects = [Damage(TankLimitBreakRaidwide, Lethal), new MagicNumberEffect()],
        DeathExplanation = "no tank LB3",
    };

    // Visual only: Alpha Omega dies before its result lands.
    public static readonly EnemyAction RunMi = new(ActionId.RunMi)
    {
        Cast = new() { AnimationLock = 16.1f },
    };

    // Only a healer LB3 lifts it; running out kills.
    private sealed class MagicNumberEffect : IEnemyActionEffect
    {
        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
        {
            foreach (var target in hits)
                if (!ctx.IsKilled(target) && target.IsAlive()
                    && ctx.AddStatus(target, StatusId.MagicNumber, 6f, atImpact: true) is { } status)
                    status.RanOut = () => target.Die(ActionId.MagicNumber, "Magic Number ran out");
        }
    }
}

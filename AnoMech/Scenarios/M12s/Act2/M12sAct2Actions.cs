using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sAct2Actions
{
    // Signed percent, as the gain shows them.
    private const int ThirtyfoldMagicDamage = 3000, HalfTheDamage = -50;

    public static readonly EnemyAction Grotesquerie = Shows(ActionId.GrotesquerieAct2, 3.1f);

    public static readonly EnemyAction Spotlight = new(ActionId.PhagocyteSpotlightAct2)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), DamageDown],
        Timing = new() { ImpactDelay = 0.3f + 0.49f },
    };

    // -- The coil --

    private static readonly EnemyAction CoilsUpEast = StaysPut(ActionId.CruelCoilA, 6f), CoilsUpWest = StaysPut(ActionId.CruelCoilB, 6f),
        CoilsUpNorth = StaysPut(ActionId.CruelCoilC, 6f), CoilsUpSouth = StaysPut(ActionId.CruelCoilD, 6f);

    public static EnemyAction CoilsUp(Direction head) => head.Index() switch
    {
        2 => CoilsUpEast,
        6 => CoilsUpWest,
        0 => CoilsUpNorth,
        _ => CoilsUpSouth,
    };

    // By where his head was as he coiled up.
    private static readonly EnemyAction ConstrictorEast = StaysPut(ActionId.ConstrictorA, 7.1f), ConstrictorWest = StaysPut(ActionId.ConstrictorB, 7.1f),
        ConstrictorNorth = StaysPut(ActionId.ConstrictorC, 7.1f), ConstrictorSouth = StaysPut(ActionId.ConstrictorD, 7.1f);

    public static EnemyAction Constrictor(Direction head) => head.Index() switch
    {
        2 => ConstrictorEast,
        6 => ConstrictorWest,
        0 => ConstrictorNorth,
        _ => ConstrictorSouth,
    };

    public static readonly EnemyAction PullsThemIn = new(ActionId.CruelCoilBinds)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [new Pull()],
        Timing = new() { ImpactDelay = 0.35f },
    };

    public static readonly EnemyAction Turns = Shows(ActionId.Skinsplitter, 5f);

    // Goes off over everyone in the ring and does nothing.
    public static readonly EnemyAction Hisses = new(ActionId.CruelCoilHits)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { AdjustTargets = Targets.Nobody },
    };

    public static readonly EnemyAction Skinsplitter = new(ActionId.SkinsplitterRing)
    {
        Cast = new() { AnimationLock = 0.6f },
        Area = new() { Size = 9f },
        Effects = [Damage(Severity.Lethal), DamageDown, new Pull()],
        Timing = new() { ImpactDelay = 0.18f },
    };

    public static readonly EnemyAction ConstrictorHits = new(ActionId.ConstrictorHits)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), DamageDown, new Pull()],
        Timing = new() { ImpactDelay = 0.3f + 0.18f },
    };

    // -- The chains --

    // For as long as a chain holds: at first on nobody, then on both its ends.
    public static readonly EnemyAction ChainPulses = Pulses(Targets.Nobody);
    public static readonly EnemyAction ChainHits = Pulses(Targets.OnlyCastTarget, Damage(), DamageDown);
    public static readonly EnemyAction ChainKills = Pulses(Targets.OnlyCastTarget, Damage(Severity.Lethal)) with { DeathExplanation = "didn't break their chain in time" };

    // One on each end, so the nearest is that end.
    public static readonly EnemyAction ChainBreaks = Bursts(onItsEnd: Severity.Normal, onOthers: Severity.Lethal, "too close to a breaking chain");
    public static readonly EnemyAction ChainBreaksOnOthers = Bursts(onItsEnd: Severity.Lethal, onOthers: Severity.Normal, "broke their chain too close to others");

    // -- The towers --

    public static readonly EnemyAction BlobTower = Tower(ActionId.RoilingMassAlpha);
    public static readonly EnemyAction ChainTower = Tower(ActionId.RoilingMassBeta);

    // Somebody else took it.
    public static readonly EnemyAction BlobTowerMissed = Missed(ActionId.RoilingMassAlpha);
    public static readonly EnemyAction ChainTowerMissed = Missed(ActionId.RoilingMassBeta);

    // Aimed at whoever should have been in it, where there is one.
    public static readonly EnemyAction TowerLeftEmpty = new(ActionId.UnmitigatedExplosionTower)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects =
        [
            OnTarget(Damage(Severity.Lethal)),
            OnOthers(Damage(VulnerableTo(StatusId.MagicVulnerabilityUp))),
            ApplyStatus(StatusId.SustainedDamage, 15f, atImpact: true, amplitude: DamageOverTimeAmplitude),
        ],
        Timing = new() { ImpactDelay = 0.58f },
        DeathExplanation = "a tower went unsoaked",
    };

    private static IEnemyActionEffect DamageDown => ApplyStatus(StatusId.DamageDown, 30f, atImpact: true, amplitude: HalfTheDamage);

    private static EnemyAction StaysPut(uint actionId, float animationLock) => new(actionId) { Cast = new() { AnimationLock = animationLock, FaceTarget = false } };

    private static EnemyAction Pulses(ITargetAdjustment who, params IEnemyActionEffect[] effects) => new(ActionId.DramaticLysisChainRing)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { AdjustTargets = who },
        Effects = effects,
        Timing = new() { ImpactDelay = 0.18f },
    };

    private static EnemyAction Bursts(Severity onItsEnd, Severity onOthers, string why) => new(ActionId.DramaticLysisChain)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            On(Targets.Front(1), Damage(VulnerableTo(StatusId.MagicVulnerabilityUp), onItsEnd)),
            On(Targets.BehindFront(1), Damage(VulnerableTo(StatusId.MagicVulnerabilityUp), onOthers)),
            ApplyStatus(StatusId.MagicVulnerabilityUp, 8.96f, amplitude: ThirtyfoldMagicDamage),
        ],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = why,
    };

    private static EnemyAction Missed(uint actionId) => new(actionId)
    {
        Cast = new() { CastSecondsOverride = 0f, AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { AdjustTargets = Targets.OnlyCastTarget },
        Effects = [Damage(Severity.Lethal)],
        Timing = new() { ImpactDelay = 0.3f + 0.49f },
        DeathExplanation = "someone else was in their tower",
    };

    private static EnemyAction Tower(uint actionId) => new(actionId)
    {
        Cast = new() { OmenDelay = 1f, AnimationLock = 1.1f },
        Effects =
        [
            Damage(VulnerableTo(StatusId.MagicVulnerabilityUp).VulnerableTo(StatusId.PoisonResistanceDown)),
            ApplyStatus(StatusId.PoisonResistanceDown, 25f),
        ],
        Timing = new() { ImpactDelay = 0.3f + 0.49f },
    };

    // Everyone it catches and doesn't kill, to where it goes off.
    private sealed class Pull : IEnemyActionEffect
    {
        private const float Speed = 20f, Near = 0.05f;

        public void Apply(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
        {
            var to = ctx.Origin.Position;
            foreach (var who in hits)
            {
                if (ctx.IsKilled(who)) continue;
                ctx.Events.Add(ctx.Action.Timing.ImpactDelay, () =>
                {
                    if (Towards(who.Live.Position, to) is { } move) who.TakePush(move);
                    if (who.IsAlive() && who.StratPath is { } path && Towards(path.Position, to) is { } same) path.Force(same);
                });
            }
        }

        private static ForcedMove? Towards(Vector3 from, Vector3 to)
        {
            var (east, south) = (to.X - from.X, to.Z - from.Z);
            var distance = MathF.Sqrt(east * east + south * south);
            return distance < Near ? null : new ForcedMove.Push(MathF.Atan2(east, south), distance, distance / Speed);
        }
    }
}

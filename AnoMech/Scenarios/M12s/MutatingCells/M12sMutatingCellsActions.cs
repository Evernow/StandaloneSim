using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sMutatingCellsActions
{
    private const float Quarter = System.MathF.PI / 2f, Third = System.MathF.PI / 3f;

    public static readonly EnemyAction MutatingCells = Shows(ActionId.MutatingCells);
    public static readonly EnemyAction BloodMana = Shows(ActionId.BloodMana);
    public static readonly EnemyAction BloodWakening = Shows(ActionId.BloodWakening);
    public static readonly EnemyAction NetherworldNear = Shows(ActionId.NetherworldNear);
    public static readonly EnemyAction NetherworldFar = Shows(ActionId.NetherworldFar);
    public static readonly EnemyAction MutatingCellsPlaces = Shows(ActionId.MutatingCellsPlaces, 1.1f);

    public static readonly EnemyAction HoleSwallows = Shows(ActionId.HoleSwallows, 1.1f);
    public static readonly EnemyAction HolePulses = Shows(ActionId.HolePulses, 5.1f);
    public static readonly EnemyAction SphereFliesOut = Shows(ActionId.SphereFliesOut, 1.1f);
    public static readonly EnemyAction SphereGoesIn = Shows(ActionId.SphereGoesIn, 2.1f);

    public static readonly EnemyAction DramaticLysis = OnOne(ActionId.DramaticLysisRight, Severity.Harmless);
    public static readonly EnemyAction HurtAsAlpha = OnOne(ActionId.UnmitigatedExplosionWrong, Severity.Lethal, "was hurt while they had Mutation α");
    public static readonly EnemyAction NotHurtAsBeta = OnOne(ActionId.UnmitigatedExplosionWrong, Severity.Lethal, "took no damage while they had Mutation β");

    // For a tank with alpha who still had the boss, because the other one never took him.
    public static readonly EnemyAction WasLeftTheBoss = OnOne(ActionId.UnmitigatedExplosionWrong, Severity.Flat) with { Effects = [Damage(Severity.Flat), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)] };
    public static readonly EnemyAction LetAlphaKeepHim = OnOne(ActionId.UnmitigatedExplosionWrong, Severity.Lethal, "left the boss to the tank with Mutation α");
    public static readonly EnemyAction MissedTheWave = OnOne(ActionId.UnmitigatedExplosionWrong, Severity.Lethal, "wasn't in Netherworld's stack while they had Mutation β");

    public static readonly EnemyAction BloodyBurst = new(ActionId.BloodyBurst)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(split: new SharedByThree())],
        Timing = new() { ImpactDelay = 0.49f },
    };

    // Once the second letters are out nobody has any business with a sphere.
    public static readonly EnemyAction StrayBurst = BloodyBurst with { Effects = [Damage(split: new SharedByThree { KillsWhoTouchedIt = true })] };

    // With fewer than three only a tank lives, and one all alone needs some mitigation.
    private sealed record SharedByThree : Distribution
    {
        private const int Enough = 3;
        public bool KillsWhoTouchedIt { get; init; }

        internal override (Hit? Hit, string? Reason) Assign(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits, int index, SimCharacter target)
        {
            if (KillsWhoTouchedIt && target == ctx.Target) return (Severity.Lethal, "walked into a sphere");
            if (hits.Count >= Enough) return (null, null);
            var isTank = target is ISimPartyMember seat && seat.Role.IsTank();
            return (!isTank ? Severity.Lethal : hits.Count == 1 ? Severity.TankBuster.MinMit(0.15f) : Severity.TankBuster, $"{hits.Count}/{Enough} players in stack");
        }
    }

    private static readonly EnemyAction Water = Eruption(ActionId.LindwurmsWater, new AreaSpec());
    private static readonly EnemyAction Wind = Eruption(ActionId.LindwurmsAero, new AreaSpec { Size = 5f });
    private static readonly EnemyAction Thunder = Eruption(ActionId.StraightforwardThunder, new AreaSpec { Size = Third });
    private static readonly EnemyAction Fire = Eruption(ActionId.SidewaysFire, new AreaSpec { Size = Third });

    // Each with where it faces: 0 is south.
    public static IReadOnlyList<(EnemyAction Action, float Facing)> Eruptions(SphereKind kind) => kind switch
    {
        SphereKind.Water => [(Water, 0f)],
        SphereKind.Wind => [(Wind, 0f)],
        SphereKind.Thunder => [(Thunder, 2f * Quarter), (Thunder, 0f)],
        _ => [(Fire, Quarter), (Fire, -Quarter)],
    };

    public static readonly EnemyAction WailingWave = new(ActionId.WailingWave)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(split: Distribution.Stack(3))],
        Timing = new() { ImpactDelay = 0.71f },
    };

    private static EnemyAction OnOne(uint actionId, Severity severity, string? why = null) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(severity)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = why,
    };

    private static EnemyAction Eruption(uint actionId, AreaSpec area) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = area,
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.62f },
    };
}

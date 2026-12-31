using System;
using AnoMech.Core.EnemyActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sReplication1Actions
{
    public static readonly EnemyAction Replication = Shows(ActionId.Replication, 3.1f);
    public static readonly EnemyAction WingedScourgeNorthSouth = Shows(ActionId.WingedScourgeA, 4.1f);
    public static readonly EnemyAction WingedScourgeEastWest = Shows(ActionId.WingedScourgeB, 4.1f);
    public static readonly EnemyAction TopTierSlamCast = Shows(ActionId.TopTierSlamCast, 0.2f);
    public static readonly EnemyAction MightyMagicCast = Shows(ActionId.MightyMagicCast, 4.1f);

    // One of the two cones of a clone.
    public static readonly EnemyAction WingedScourge = new(ActionId.WingedScourge)
    {
        Cast = new() { OmenDelay = 2.5f, AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 12f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.3f + 0.18f },
    };

    // A tank can take it alone.
    public static readonly EnemyAction TopTierSlam = new(ActionId.TopTierSlam)
    {
        Cast = new() { AnimationLock = 4.1f, FaceTarget = false },
        Effects =
        [
            Damage(VulnerableTo(StatusId.FireResistanceDown), split: Distribution.Stack(2, understacked: Severity.TankBuster)),
            ApplyStatus(StatusId.FireResistanceDown, 24.96f),
        ],
        Timing = new() { ImpactDelay = 0.67f },
        DeathExplanation = "it takes two people, and neither may have been hit by fire before",
    };

    public static readonly EnemyAction MightyMagic = new(ActionId.MightyMagic)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(VulnerableTo(StatusId.DarkResistanceDown)), ApplyStatus(StatusId.DarkResistanceDown, 23.96f)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "had already been hit by dark",
    };

    public static readonly EnemyAction SnakingKick = new(ActionId.SnakingKick)
    {
        Cast = new() { AnimationLock = 3.1f },
        Area = new() { Size = MathF.PI / 2f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.3f + 0.94f },
    };
}

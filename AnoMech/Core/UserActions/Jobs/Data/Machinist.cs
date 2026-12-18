using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

internal static unsafe partial class JobActions
{
    private const uint GaussRound = 2874, Ricochet = 2890;

    private static JobTable Machinist() => new(JobId.Machinist)
    {
        Actions = new()
        {
            // Heated forms combo as their base ids (PlayerCombo.ComboForms).
            [7411]  = [Gauge(MchHeat, 5)],                                 // Heated Split Shot
            [7412]  = [Combo(Gauge(MchHeat, 5))],                          // Heated Slug Shot
            [7413]  = [Combo(Gauge(MchHeat, 5), Gauge(MchBattery, 10))],   // Heated Clean Shot
            [2870]  = [Gauge(MchHeat, 5)],                                 // Spread Shot
            [25786] = [Gauge(MchHeat, 10)],                                // Scattergun
            [2872]  = [Gauge(MchBattery, 20)],                             // Hot Shot
            [16500] = [Gauge(MchBattery, 20)],                             // Air Anchor
            [16499] = [new ConeEnemyStatusEffect(1866, 15f)],              // Bioblaster
            [25788] = [Gauge(MchBattery, 20), Unlocks(36981, Status(3865, 30f))],   // Chain Saw (+ Excavator Ready, Enhanced Multiweapon II)
            [36981] = [Gauge(MchBattery, 20)],                             // Excavator
            [2876]  = [Status(851, 5f)],                                   // Reassemble
            [17209] = [Status(2688, 10f, 5)],                              // Hypercharge → Overheated ×5; the gauge's Overheat in MachinistStateHandler
            // Heat Blast / Blazing Shot cut Gauss Round and Ricochet (Double Check and Checkmate share their groups).
            [7410]  = [ReduceRecast(GaussRound, 15f), ReduceRecast(Ricochet, 15f)],
            [36978] = [ReduceRecast(GaussRound, 15f), ReduceRecast(Ricochet, 15f)],
            [7414]  = [Status(3864, 30f), Unlocks(36982, Status(3866, 30f))],   // Barrel Stabilizer (+ Full Metal Machinist)
            [2878]  = [EnemyStatus(861, 10f), Status(1946, 10f)],          // Wildfire; Detonator's end of it in MachinistStateHandler
            [16889] = [TargetStatus(1951, 15f)],                           // Tactician
            [2887]  = [EnemyStatus(860, 10f)],                             // Dismantle
            [7418]  = [Status(1205, 10f)],                                 // Flamethrower; ended by moving in MachinistStateHandler
        },
        Clears = new()
        {
            [851] = [AnyWeaponskill()], [2688] = [ActionId(36978), ActionId(7410), ActionId(16497)],
            [3864] = [ActionId(17209)], [3866] = [ActionId(36982)], [3865] = [ActionId(36981)], [1946] = [ActionId(16766)],
            [1205] = [new AnyActionPredicate()],   // the press that grants it re-grants after
        },
        // Hypercharge is free under Hypercharged, read before the clear ends it.
        FreeUnder = new()
        {
            [17209] = 3864,
        },
        // The summons spend the whole Battery Gauge, in MachinistStateHandler.
        CostGauges = new()
        {
            [61] = [MchHeat],
        },
    };

    // Leaf: debuff the enemies in a cone toward the action's target (the sheet's CastType 3, which
    // ActionTargets doesn't read). The cone's 90° width is UNVERIFIED.
    private sealed class ConeEnemyStatusEffect(ushort statusId, float duration) : IActionEffect
    {
        private const float HalfAngle = MathF.PI / 4f;

        public void Apply(ActionContext ctx)
        {
            if (Plugin.Game is not { } game || Natives.Data.Action(ctx.ActionId) is not { } action) return;
            var enemies = game.World.Children.OfType<SimEnemy>().Where(e => e.IsActive).ToList();
            var origin = ctx.Caster.Position;
            var aim = enemies.FirstOrDefault(e => (ulong)e.GameObjectId == ctx.TargetId) is { } target
                ? MathF.Atan2(target.Position.X - origin.X, target.Position.Z - origin.Z)
                : ctx.Caster.Rotation;
            foreach (var enemy in enemies)
            {
                var dx = enemy.Position.X - origin.X;
                var dz = enemy.Position.Z - origin.Z;
                var reach = action.EffectRange + enemy.HitboxRadius;
                if (dx * dx + dz * dz > reach * reach) continue;
                var off = MathF.Abs(MathF.IEEERemainder(MathF.Atan2(dx, dz) - aim, 2f * MathF.PI));
                if (dx * dx + dz * dz > 0.01f && off > HalfAngle) continue;
                enemy.AddStatus(statusId, duration).ShownAsFrom(ctx.Caster);
            }
        }
    }
}

using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Four tethers one after another, the boss's first, then three images'. Each charge lets fire or lightning loose on
// whoever stands closest to its target.
internal static class FruP1FallOfFaith
{
    private sealed record Charge(float TetheredAt, float FetteredAt, float HitsAt, Direction? Image);

    private static readonly Charge[] Charges =
    [
        new(85.49f, 95.26f, 98.66f, null), new(88.65f, 98.3f, 101.69f, Direction.NW), new(91.16f, 100.82f, 104.21f, Direction.N), new(93.67f, 103.33f, 106.71f, Direction.NE),
    ];

    private const float ImageAppearsBefore = 1.05f;
    private const float CastsAfter = 0.05f;
    private const float PushedBefore = 0.09f;
    private const float PushedOutTo = 5.5f, PushSeconds = 0.3f;
    private const float BowShockAfter = 0.24f;

    public static void Schedule(FruP1Script script)
    {
        script.At(85.4f, script.Aggro.HoldStill);
        for (var i = 0; i < Charges.Length; i++) ScheduleCharge(script, i, Charges[i]);
        script.At(100.4f, script.Aggro.OnlyTurn);
        script.At(107f, script.Aggro.TurnWithThem);
    }

    private static void ScheduleCharge(FruP1Script script, int order, Charge charge)
    {
        var (world, rolls) = (script.World, script.State.Rolls);
        var element = rolls.FallOfFaithElement(order);
        Func<SimEnemy?> from = order == 0 ? () => script.Boss : () => script.Objects.FaithImages.ElementAtOrDefault(order - 1);
        var faith = new FruP1Faith(world, from, rolls.FallOfFaithTarget(order));

        if (charge.Image is { } edge)
        {
            script.At(charge.TetheredAt - ImageAppearsBefore, () => FruP1FatebreakerObjects.Appear(world, from(), FruP1FatebreakerObjects.AtTheEdge(edge)));
            script.At(charge.FetteredAt + FruP1Faith.ChargesAfter + FruP1Faith.ImageLeavesAfter, () => FruP1FatebreakerObjects.Vanish(world, from()));
        }
        script.At(charge.TetheredAt, () => faith.Tether(element.FallOfFaithTether));
        script.At(charge.TetheredAt + CastsAfter, () => from()?.Cast(element.FallOfFaith));
        if (order == 0) script.At(charge.FetteredAt - PushedBefore, () => PushOut(script.Boss, faith.Target));
        script.At(charge.FetteredAt, faith.Fetter);
        script.At(charge.FetteredAt + FruP1Faith.ChargesAfter, () => faith.Charge(element.FallOfFaithCharge));
        script.At(charge.HitsAt, () =>
        {
            if (faith.Target is not { } target) return;
            if (element == FatebreakerElement.Fire) Throw(1, Actions.Sinblaze);
            else from()?.CastFromHelper(Actions.FallOfFaithSinsmite, target, target.Placement());
        });
        script.At(charge.HitsAt + BowShockAfter, () =>
        {
            if (element == FatebreakerElement.Lightning) Throw(3, Actions.BowShock);
        });
        return;

        // At whoever is closest to them.
        void Throw(int cones, Core.EnemyActions.EnemyAction action)
        {
            if (faith.Target is not { } target) return;
            foreach (var near in world.Party.ActiveMembers().Where(m => m != target && m.IsAlive()).OrderBy(m => FruP1Script.Apart(m, target)).Take(cones).ToList())
                from()?.CastFromHelper(action, at: target.Placement().Face(near.Position), originator: target);
        }
    }

    // He can't charge anyone who stands closer than that.
    private static void PushOut(SimEnemy? boss, SimCharacter? target)
    {
        if (boss is null || target is null) return;
        var outward = PushedOutTo - FruP1Script.Apart(target, boss);
        if (outward <= 0f) return;
        boss.Cast(ActionId.FallOfFaithPush, target, animationLock: 1.1f);
        target.Push(boss.Position, outward, PushSeconds);
    }
}

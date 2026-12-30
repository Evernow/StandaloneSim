using System;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// One tether of Bound of Faith or Fall of Faith: whoever holds it is held in place, then charged.
internal sealed class FruP1Faith(SimWorld world, Func<SimEnemy?> from, PartyRole role)
{
    public const float ChargesAfter = 2.06f;
    public const float ImageLeavesAfter = 3.08f;
    private const float LetsGoAfter = 1.42f;
    private const float LandsAfter = 1.07f, LandsShortBy = 5.5f;

    private SimTether? tether;

    // Null once they're dead.
    public SimCharacter? Target => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    public void Tether(ushort tetherId)
    {
        if (Target is not { } target) return;
        target.AddStatus(StatusId.Prey);
        tether = world.Tether(from(), target, tetherId);
    }

    public void Fetter()
    {
        tether?.Despawn();
        if (Target is { } target) from()?.Cast(Actions.FloatingFetters, target);
    }

    public void Charge(EnemyAction charge)
    {
        if (Target is not { } target) return;
        from()?.Cast(charge, target);
        var towards = target.Position;
        world.Events.Add(LandsAfter, () => LandBefore(towards));
        world.Events.Add(LetsGoAfter, () => target.RemoveStatus(StatusId.Prey));
    }

    private void LandBefore(Vector3 target)
    {
        if (from() is not { } charging) return;
        var there = charging.Placement().Face(target);
        var way = Vector2.Distance(new(there.Position.X, there.Position.Z), new(target.X, target.Z)) - LandsShortBy;
        if (way > 0f) charging.SetPosition(there.MoveForward(way));
    }
}

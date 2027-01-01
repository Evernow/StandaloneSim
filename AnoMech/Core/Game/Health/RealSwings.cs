using System;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Health;

// A boss's swings at its tank that a scenario has only where hits take real HP.
internal static class RealSwings
{
    // Lands: when each does, on the run's clock. Tank: who takes them while the boss is on nobody.
    public static void Add(SimWorld world, EnemyAction swing, Func<SimEnemy?> boss, PartyRole tank, params float[] lands)
    {
        if (world.Numbers is null) return;
        foreach (var at in lands)
            world.Events.Add(at - swing.Timing.ImpactDelay, () =>
            {
                if (boss() is not { IsActive: true, IsCasting: false } it) return;
                if ((it.Target ?? world.Party.Get(tank)) is { } target && target.IsAlive()) it.Cast(swing, target);
            });
    }
}

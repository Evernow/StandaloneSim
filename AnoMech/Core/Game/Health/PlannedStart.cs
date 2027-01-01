using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Health;

// A rotation picked for a mechanic comes from another pull, so what the plan wants of the player may still be on
// recast there, or their gauge empty. Both are brought far enough for them to follow it.
internal static class PlannedStart
{
    // Ready this long before the plan's own time.
    private const float Ahead = 3f;
    // The gauge holds what is spent in the first of it; the rest comes back in time.
    private const float GaugeFor = 25f;

    public static void Ready(SimWorld world, IScenario scenario, MitPlan plan)
    {
        if (world.Party.Player is not ISimPartyMember { Role: var seat, ClassJob: var job } || scenario.KnownHits is not { } known) return;
        var (level, startsAt) = (Natives.PlayerActionState.Level, scenario.StartPoints?.Start.Start ?? 0f);
        var presses = MitSchedule.Of(plan, plan.Of(scenario), known, MitSchedule.PartyOf(world), level, startsAt)
            .Where(p => p.Seat == seat && !p.StillUp && p.Fits)
            .SelectMany(p => p.Line.Button.Presses[(JobId)job].Skip(p.From).Select(a => (Action: MitButton.AtLevel(a, level), At: MathF.Max(0f, p.At - startsAt - Ahead))))
            .OrderBy(p => p.At).ToList();
        foreach (var of in presses.GroupBy(p => Natives.PlayerActionState.RecastGroup(p.Action)).Where(g => g.Key >= 0)) Bring(of.Key, (JobId)job, level, [.. of]);
        JobActions.HoldFor(presses.Where(p => p.At <= GaugeFor).Select(p => p.Action));
    }

    // Its nth press needs n charges back by then.
    private static void Bring(int group, JobId job, int level, IReadOnlyList<(uint Action, float At)> presses)
    {
        var state = Natives.PlayerActionState;
        var (elapsed, total) = state.Recast(group);
        if (total <= 0f) return;
        var recast = MitSchedule.RecastOf(job, level, presses[0].Action);
        var needs = MathF.Min(recast.Full, presses.Select((p, i) => (i + 1) * recast.Seconds - p.At).Max());
        if (needs > elapsed) state.AdvanceRecast(group, needs - elapsed);
    }
}

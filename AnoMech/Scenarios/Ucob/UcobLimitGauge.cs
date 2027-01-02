using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ucob;

// The party's limit break gauge through a phase, in fight time: what it holds at `From`, and what living
// through a big hit adds on top of the ticks.
internal sealed record LimitGaugeFills(float From, float Units, IReadOnlyList<(float At, float Units)> Hits, float TicksFrom = float.MinValue);

internal sealed class UcobLimitGauge
{
    private const float BarUnits = 10_000f;
    private const float FullUnits = 3 * BarUnits;
    private const float TickUnits = 220f;
    private const float TickSeconds = 3f;

    private readonly SimWorld world;
    private readonly LimitGaugeFills phase;
    private float upTo;
    private float units;

    // `usedAt`: when the phase's own limit breaks land, for a start after them.
    public UcobLimitGauge(SimWorld world, LimitGaugeFills phase, float fightTime, params float[] usedAt)
    {
        this.world = world;
        this.phase = phase;
        (upTo, units) = (phase.From, phase.Units);
        foreach (var used in usedAt.Where(used => used < fightTime)) (upTo, units) = (used, 0f);
        Fill(fightTime);
        world.Events.Add(0f, Show);
        world.OnLimitBreakLanded(landing =>
        {
            // Whatever it held past the level used goes too.
            units = MathF.Max(0f, MathF.Floor(units / BarUnits) - landing.Level) * BarUnits;
            Show();
        });
    }

    public void Tick(float fightTime)
    {
        if (Fill(fightTime)) Show();
    }

    private bool Fill(float fightTime)
    {
        if (fightTime <= upTo) return false;
        float Ticks(float t) => MathF.Floor(MathF.Max(t, phase.TicksFrom) / TickSeconds);
        var gained = (Ticks(fightTime) - Ticks(upTo)) * TickUnits + phase.Hits.Where(hit => hit.At > upTo && hit.At <= fightTime).Sum(hit => hit.Units);
        upTo = fightTime;
        if (gained <= 0f || units >= FullUnits) return false;
        units = MathF.Min(FullUnits, units + gained);
        return true;
    }

    private void Show() => world.Party.LimitBreak.Set(units / BarUnits);
}

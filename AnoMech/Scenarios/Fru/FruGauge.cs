using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Scenarios.Fru;

// The party's limit break gauge through a phase: what it held as the phase began, the ticks, and what living
// through each hit adds on top of them.
public class FruGauge
{
    public const float BarUnits = 10_000f;
    protected const float FullUnits = 3 * BarUnits;
    private const float TickUnits = 220f;
    private const float TickSeconds = 3f;

    private readonly IReadOnlyList<(float At, float Units)> fills;
    private float upTo;

    public float Units { get; private set; }
    public float Bars => Units / BarUnits;

    protected FruGauge(float phaseTime, float units, float from, IReadOnlyList<(float At, float Units)> fills)
    {
        (this.fills, upTo) = (fills, from);
        Units = MathF.Min(FullUnits, units + Gained(phaseTime));
        upTo = phaseTime;
    }

    private float Gained(float phaseTime)
        => (MathF.Floor(phaseTime / TickSeconds) - MathF.Floor(upTo / TickSeconds)) * TickUnits
           + fills.Where(fill => fill.At > upTo && fill.At <= phaseTime).Sum(fill => fill.Units);

    // Whether it changed.
    public bool Advance(float phaseTime)
    {
        var gained = Gained(phaseTime);
        upTo = phaseTime;
        if (gained <= 0f || Units >= FullUnits) return false;
        Units = MathF.Min(FullUnits, Units + gained);
        return true;
    }

    public void Spend(int bars) => Units = MathF.Max(0f, Units - bars * BarUnits);
}

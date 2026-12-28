using System;
using System.Linq;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// The party's limit break gauge through the phase: full before Pandora's Box, empty after it, and
// filled to the top once Paradise Lost's cast ends.
public sealed class FruP5PandoraGauge
{
    public const float BarUnits = 10_000f;
    private const float FullUnits = 3 * BarUnits;
    // On the phase's clock.
    private const float UnitsAtZero = 24_860f;
    private const float TickUnits = 220f;
    private const float TickSeconds = 3f;
    // When the tank LB3 for Pandora's Box empties it, for a run that starts later.
    private const float SpentAt = 104.4f;

    // What living through each hit adds on top of the ticks.
    private static readonly (float At, float Units)[] Fills =
    [
        (108.42f, 2400f), (120.7f, 900f), (147.7f, 1500f), (171.1f, 600f), (211.3f, 900f), (238.3f, 1800f), (259.19f, FullUnits),
    ];

    public float Units { get; private set; }
    public float Bars => Units / BarUnits;
    private float upTo;

    public FruP5PandoraGauge(float phaseTime)
    {
        (upTo, Units) = phaseTime > SpentAt ? (SpentAt, 0f) : (0f, UnitsAtZero);
        Units = MathF.Min(FullUnits, Units + Gained(phaseTime));
        upTo = phaseTime;
    }

    private float Gained(float phaseTime)
        => (MathF.Floor(phaseTime / TickSeconds) - MathF.Floor(upTo / TickSeconds)) * TickUnits
           + Fills.Where(fill => fill.At > upTo && fill.At <= phaseTime).Sum(fill => fill.Units);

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

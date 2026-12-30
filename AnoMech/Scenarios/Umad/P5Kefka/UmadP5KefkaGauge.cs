using System;
using System.Linq;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// The party's limit break gauge through the phase, full a while before Forsaken Null.
public sealed class UmadP5KefkaGauge
{
    public const float BarUnits = 10_000f;
    private const float FullUnits = 3 * BarUnits;
    // On the phase's clock.
    private const float UnitsAtZero = 11_300f;
    private const float TickUnits = 220f;
    private const float TickSeconds = 3f;

    // What living through each hit adds on top of the ticks.
    private static readonly (float At, float Units)[] Fills =
    [
        (13.1f, 300f), (16.2f, 300f), (19.3f, 600f), (42.5f, 300f), (45.4f, 300f), (50f, 300f), (57f, 300f), (91f, 300f), (95f, 300f), (98.2f, 300f),
        (131f, 300f), (133.9f, 300f), (137.4f, 300f), (148.3f, 300f), (160.5f, 1800f), (164.7f, 900f),
    ];

    public float Units { get; private set; } = UnitsAtZero;
    public float Bars => Units / BarUnits;
    private float upTo;

    public UmadP5KefkaGauge(float phaseTime) => Advance(MathF.Max(0f, phaseTime));

    // Whether it changed.
    public bool Advance(float phaseTime)
    {
        if (phaseTime <= upTo) return false;
        var gained = (MathF.Floor(phaseTime / TickSeconds) - MathF.Floor(upTo / TickSeconds)) * TickUnits
                     + Fills.Where(fill => fill.At > upTo && fill.At <= phaseTime).Sum(fill => fill.Units);
        upTo = phaseTime;
        if (gained <= 0f || Units >= FullUnits) return false;
        Units = MathF.Min(FullUnits, Units + gained);
        return true;
    }

    public void Spend(int bars) => Units = MathF.Max(0f, Units - bars * BarUnits);
}

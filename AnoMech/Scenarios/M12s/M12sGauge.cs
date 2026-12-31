using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Scenarios.M12s;

// The party's limit gauge: empty at the start of each phase, then the ticks and what living through each hit adds.
public sealed class M12sGauge
{
    public const float BarUnits = 10_000f;
    private const float FullUnits = 3 * BarUnits, TickUnits = 220f, TickSeconds = 3f, EmptyAt = -10.2f;

    private static readonly IReadOnlyList<(float At, float Units)> First =
    [
        (4.99f, 1800f), (33.44f, 300f), (39.43f, 300f), (77.94f, 1800f), (87.15f, 900f), (97.21f, 1800f), (218.7f, 300f), (230.46f, 1800f), (257.43f, 300f), (257.9f, 600f),
        (308.6f, 600f), (332.15f, 900f), (361.1f, 1500f), (390f, 1500f),
    ];

    private static readonly IReadOnlyList<(float At, float Units)> Second =
    [
        (4.99f, 1800f), (66.64f, 300f), (68.3f, 600f), (158.4f, 300f), (190.7f, 300f), (226.06f, 1800f), (242.91f, 300f), (259.13f, 1800f), (461.6f, 1800f), (477.5f, 600f),
    ];

    private readonly bool secondPhase;
    private float upTo;

    public float Units { get; private set; }
    public float Bars => Units / BarUnits;

    public M12sGauge(bool secondPhase, float phaseTime)
    {
        (this.secondPhase, upTo) = (secondPhase, EmptyAt);
        Units = MathF.Min(FullUnits, Gained(phaseTime));
        upTo = phaseTime;
    }

    private float Gained(float phaseTime)
        => (MathF.Floor(phaseTime / TickSeconds) - MathF.Floor(upTo / TickSeconds)) * TickUnits
           + (secondPhase ? Second : First).Where(fill => fill.At > upTo && fill.At <= phaseTime).Sum(fill => fill.Units);

    // Whether it changed.
    public bool Advance(float phaseTime)
    {
        if (phaseTime <= upTo) return false;
        var gained = Gained(phaseTime);
        upTo = phaseTime;
        if (gained <= 0f || Units >= FullUnits) return false;
        Units = MathF.Min(FullUnits, Units + gained);
        return true;
    }

    public void Spend(int bars) => Units = MathF.Max(0f, Units - bars * BarUnits);
}

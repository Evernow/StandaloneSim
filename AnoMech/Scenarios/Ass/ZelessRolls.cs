using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ass;

// Who each Firesteel Strike leap lands on.
public sealed record JumpTarget(string Label) : IRollValue
{
    public static readonly JumpTarget First = new("First leap");
    public static readonly JumpTarget Second = new("Second leap");
}

// The Brand, then Flame, a player breaks lasers with.
public sealed record BrandNumber(string Label, int Number) : IRollValue
{
    public static readonly BrandNumber First = new("First Brand", 1);
    public static readonly BrandNumber Second = new("Second Brand", 2);
    public static readonly BrandNumber Third = new("Third Brand", 3);
    public static readonly BrandNumber Fourth = new("Fourth Brand", 4);

    public static readonly IReadOnlyList<BrandNumber> All = [First, Second, Third, Fourth];
}

// Cast Shadow's twelve fans from the boss, 30 degrees each: the fast six sit this far off every 60
// degrees from south, the slow six fill the gaps.
public sealed record CastShadowFans(string Label, float FastDegrees) : IRollValue
{
    public static readonly CastShadowFans Clockwise = new("Fast fans +15°", 15f);
    public static readonly CastShadowFans CounterClockwise = new("Fast fans -15°", -15f);

    public static readonly IReadOnlyList<CastShadowFans> All = [Clockwise, CounterClockwise];

    public const float HalfAngle = MathF.PI / 12f;

    public IEnumerable<float> FastHeadings => Enumerable.Range(0, 6).Select(k => (FastDegrees + 60f * k) * MathF.PI / 180f);
    public IEnumerable<float> SlowHeadings => Enumerable.Range(0, 6).Select(k => (-FastDegrees + 60f * k) * MathF.PI / 180f);
}

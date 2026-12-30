using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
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

    // Each role's number, 0 for none.
    public static int[] ForNetworkReplay(Assigned<BrandNumber> brands)
        => Enum.GetValues<PartyRole>().Select(role => brands.TryGet(role, out var brand) ? brand.Number : 0).ToArray();

    public static Assigned<BrandNumber>? FromNetworkReplay(int[]? numbers)
    {
        var roles = Enum.GetValues<PartyRole>();
        if (numbers is null || numbers.Length != roles.Length || numbers.Any(n => n is < 0 or > 4)) return null;
        var held = roles.Zip(numbers).Where(pair => pair.Second > 0).ToList();
        if (held.Select(pair => pair.Second).Distinct().Count() != held.Count) return null;
        return new Assigned<BrandNumber>(held.Select(pair => pair.First).ToList(), held.ToDictionary(pair => pair.First, pair => All[pair.Second - 1]));
    }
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

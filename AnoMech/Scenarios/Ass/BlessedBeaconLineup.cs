using System;
using System.Numerics;

namespace AnoMech.Scenarios.Ass;

// Where the party stands for Blessed Beacon once the boss has landed on the second leap target: someone
// without a vuln in front of each target, the two lines turned apart so neither catches the other's people.
public readonly record struct BlessedBeaconLineup(Vector3 FirstTarget, Vector3 FirstCover, Vector3 SecondTarget, Vector3 SecondCover)
{
    public const float TargetBehindCover = 3.5f;
    public const float FarthestCover = 8.5f;

    private const float FarthestTarget = FarthestCover + TargetBehindCover;
    private const float CleaveHalfWidth = 4f;
    private const float CleaveClearance = 0.75f;
    private const float RoomMargin = 0.9f;
    private static readonly float[] CoverDistances = [FarthestCover, 6.5f, 5f, 3.5f];

    // The first target walks in along their own line when the room allows a second one turned well away from
    // it; in a corner they step out along another.
    public static BlessedBeaconLineup Of(Vector3 boss, Vector3 first)
    {
        var toFirst = first - boss;
        var line = toFirst.LengthSquared() > 0.01f ? Vector3.Normalize(toFirst) : new Vector3(0f, 0f, -1f);
        var reach = MathF.Min(toFirst.Length(), FarthestTarget);
        if (reach > TargetBehindCover + 1f && WithSecondLine(boss, line, reach) is { } own) return own;
        for (var degrees = 15; degrees <= 180; degrees += 15)
        foreach (var sign in new[] { 1f, -1f })
        foreach (var cover in CoverDistances)
        {
            var turned = ZelessGeometry.Rotate(line, sign * degrees * MathF.PI / 180f);
            if (ZelessGeometry.InArena(boss + (cover + TargetBehindCover) * turned, RoomMargin)
                && WithSecondLine(boss, turned, cover + TargetBehindCover) is { } lineup) return lineup;
        }
        return new(boss + reach * line, boss + 3.5f * line, ZelessGeometry.Clamp(boss - 6f * line, RoomMargin), ZelessGeometry.Clamp(boss - 3f * line, RoomMargin));
    }

    // The second pair stands clear of a cleave at `first`, and they of the second one.
    public bool StaysClearOf(Vector3 boss, Vector3 first)
    {
        var line = Vector3.Normalize(first - boss);
        return OutsideCleave(SecondTarget, boss, line) && OutsideCleave(SecondCover, boss, line)
            && OutsideCleave(first, boss, Vector3.Normalize(SecondTarget - boss));
    }

    // As far out as the room allows, then turned as far from the first line as that leaves room for.
    private static BlessedBeaconLineup? WithSecondLine(Vector3 boss, Vector3 line, float reach)
    {
        var (first, firstCover) = (boss + reach * line, boss + (reach - TargetBehindCover) * line);
        foreach (var cover in CoverDistances)
        for (var degrees = 180; degrees >= 45; degrees -= 5)
        foreach (var sign in new[] { 1f, -1f })
        {
            var second = ZelessGeometry.Rotate(line, sign * degrees * MathF.PI / 180f);
            var lineup = new BlessedBeaconLineup(first, firstCover, boss + (cover + TargetBehindCover) * second, boss + cover * second);
            if (ZelessGeometry.InArena(lineup.SecondTarget, RoomMargin) && lineup.StaysClearOf(boss, first) && OutsideCleave(firstCover, boss, second)) return lineup;
        }
        return null;
    }

    private static bool OutsideCleave(Vector3 point, Vector3 from, Vector3 direction)
    {
        var offset = point - from;
        var along = Vector3.Dot(offset, direction);
        var across = MathF.Abs(offset.X * direction.Z - offset.Z * direction.X);
        return along < -CleaveClearance || across > CleaveHalfWidth + CleaveClearance;
    }
}

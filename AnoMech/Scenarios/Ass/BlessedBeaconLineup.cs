using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ass;

// Where the party stands for Blessed Beacon once the boss has landed on the second leap target: someone
// without a vuln in front of each target, the two lines turned apart so neither catches the other's people.
public static class BlessedBeaconLineup
{
    private const float CleaveHalfWidth = 4f;
    private const float CleaveClearance = 0.75f;
    private const float RoomMargin = 0.9f;
    private static readonly float[] InterceptDistances = [3.5f, 5f, 6.5f];
    private static readonly float[] SecondTargetBehindIntercept = [3f, 5f];

    public static Dictionary<PartyRole, Vector3> Spots(SimWorld world, IReadOnlyList<PartyRole> seats, PartyRole first, PartyRole second, Vector3 bossLanding)
    {
        var spots = new Dictionary<PartyRole, Vector3>();
        if (world.Party.Get(first) is not { } firstTarget) return spots;
        var toFirst = firstTarget.Position - bossLanding;
        var firstCleave = toFirst.LengthSquared() > 0.01f ? Vector3.Normalize(toFirst) : new Vector3(0f, 0f, -1f);
        var layout = Layout(bossLanding, firstTarget.Position, firstCleave);
        if (layout.FirstTarget is { } moved) spots[first] = moved;
        spots[second] = layout.SecondTarget;
        var interceptors = seats.Where(role => role != first && role != second)
            .OrderBy(role => world.Party.Get(role) is { } m ? Vector3.Distance(m.Position, layout.FirstIntercept) : float.MaxValue).ToList();
        if (interceptors.Count > 0) spots[interceptors[0]] = layout.FirstIntercept;
        if (interceptors.Count > 1) spots[interceptors[1]] = layout.SecondIntercept;
        return spots;
    }

    private static bool OutsideCleave(Vector3 point, Vector3 from, Vector3 direction)
    {
        var offset = point - from;
        var along = Vector3.Dot(offset, direction);
        var across = MathF.Abs(offset.X * direction.Z - offset.Z * direction.X);
        return along < -CleaveClearance || across > CleaveHalfWidth + CleaveClearance;
    }

    private readonly record struct Lineup(Vector3? FirstTarget, Vector3 FirstIntercept, Vector3 SecondTarget, Vector3 SecondIntercept);

    // The first target stays put when the room allows a second line turned well away from theirs; in a
    // corner they step out along another line.
    private static Lineup Layout(Vector3 boss, Vector3 first, Vector3 firstCleave)
    {
        if (SecondLine(boss, first, firstCleave, null) is { } stay) return stay;
        for (var degrees = 15; degrees <= 180; degrees += 15)
        foreach (var sign in new[] { 1f, -1f })
        {
            var turned = ZelessGeometry.Rotate(firstCleave, sign * degrees * MathF.PI / 180f);
            foreach (var firstAt in InterceptDistances)
            foreach (var behind in SecondTargetBehindIntercept)
            {
                var moved = boss + (firstAt + behind) * turned;
                if (ZelessGeometry.InArena(moved, RoomMargin) && SecondLine(boss, moved, turned, moved) is { } lineup) return lineup;
            }
        }
        return new(null, boss + 3.5f * firstCleave, ZelessGeometry.Clamp(boss - 6f * firstCleave, RoomMargin), ZelessGeometry.Clamp(boss - 3f * firstCleave, RoomMargin));
    }

    // The widest turn from the first line that keeps each line clear of the other's people, nearest the
    // boss as the room allows.
    private static Lineup? SecondLine(Vector3 boss, Vector3 first, Vector3 firstCleave, Vector3? movedFirst)
    {
        var firstReach = Vector3.Distance(boss, first);
        for (var degrees = 180; degrees >= 45; degrees -= 5)
        foreach (var sign in new[] { 1f, -1f })
        foreach (var firstAt in InterceptDistances)
        foreach (var secondAt in InterceptDistances)
        foreach (var behind in SecondTargetBehindIntercept)
        {
            if (firstAt >= firstReach - 1f) continue;
            var secondCleave = ZelessGeometry.Rotate(firstCleave, sign * degrees * MathF.PI / 180f);
            var firstIntercept = boss + firstAt * firstCleave;
            var secondIntercept = boss + secondAt * secondCleave;
            var secondTarget = boss + (secondAt + behind) * secondCleave;
            if (!ZelessGeometry.InArena(secondTarget, RoomMargin) || !ZelessGeometry.InArena(firstIntercept, RoomMargin)) continue;
            if (!OutsideCleave(secondTarget, boss, firstCleave) || !OutsideCleave(secondIntercept, boss, firstCleave)) continue;
            if (!OutsideCleave(firstIntercept, boss, secondCleave) || !OutsideCleave(first, boss, secondCleave)) continue;
            return new(movedFirst, firstIntercept, secondTarget, secondIntercept);
        }
        return null;
    }
}

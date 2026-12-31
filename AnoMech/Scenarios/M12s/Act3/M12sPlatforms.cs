using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sAct3Actions;

namespace AnoMech.Scenarios.M12s;

public enum FloorSnakeKind { A, B, C }

// When a floor snake sets about diving in and where, which way it faces, and where it comes out.
internal sealed record FloorSnakeDive(float At, FloorSnakeKind Kind, Vector3 In, Vector3 Out, float Facing)
{
    // After that.
    public const float GoesIn = 2.98f, ComesOut = 3.47f;
}

// The two floors Act 3 leaves behind: the platforms stay and the snakes take what's between them. What grows back
// has holes where the other layout's platforms would have been.
internal static class M12sPlatforms
{
    private const float ThrowNorthOrSouth = 20f, ThrowEastOrWest = 30f;

    private static readonly IReadOnlyList<FloorSnakeDive> CardinalDives =
    [
        new(199.02f, FloorSnakeKind.B, At(-17.5f, -12.5f), At(-7.5f, -7.5f), 1.107f),
        new(199.33f, FloorSnakeKind.B, At(7.5f, -12.5f), At(17.5f, -7.5f), 1.107f),
        new(199.64f, FloorSnakeKind.A, At(7.5f, -2.5f), At(-7.5f, 2.5f), -1.249f),
        new(199.96f, FloorSnakeKind.B, At(-17.5f, 7.5f), At(-7.5f, 12.5f), 1.107f),
        new(200.23f, FloorSnakeKind.B, At(7.5f, 7.5f), At(17.5f, 12.5f), 1.107f),
    ];

    private static readonly IReadOnlyList<FloorSnakeDive> IntercardinalDives =
    [
        new(198.95f, FloorSnakeKind.A, At(-7.5f, -12.5f), At(7.5f, -7.5f), 1.249f),
        new(199.26f, FloorSnakeKind.C, At(-17.5f, -2.5f), At(-12.5f, 2.5f), 0.785f),
        new(199.58f, FloorSnakeKind.A, At(-7.5f, -2.5f), At(7.5f, 2.5f), 1.249f),
        new(199.89f, FloorSnakeKind.C, At(12.5f, -2.5f), At(17.5f, 2.5f), 0.785f),
        new(200.16f, FloorSnakeKind.A, At(-7.5f, 7.5f), At(7.5f, 12.5f), 1.249f),
    ];

    // Each runs 10 yalms south from there.
    private static readonly IReadOnlyList<(EnemyAction Action, Vector3 From)>
        CardinalBreaks =
        [
            (Actions.BringDownTheHouse15, At(-12.5f, -15f)), (Actions.BringDownTheHouse15, At(12.5f, -15f)), (Actions.BringDownTheHouse20, At(0f, -5f)),
            (Actions.BringDownTheHouse15, At(-12.5f, 5f)), (Actions.BringDownTheHouse15, At(12.5f, 5f)),
        ],
        IntercardinalBreaks =
        [
            (Actions.BringDownTheHouse20, At(0f, -15f)), (Actions.BringDownTheHouse20, At(0f, -5f)), (Actions.BringDownTheHouse20, At(0f, 5f)),
            (Actions.BringDownTheHouse10, At(-15f, -5f)), (Actions.BringDownTheHouse10, At(15f, -5f)),
        ];

    public static IReadOnlyList<FloorSnakeDive> Dives(bool cardinalsStay) => cardinalsStay ? CardinalDives : IntercardinalDives;
    public static IReadOnlyList<(EnemyAction Action, Vector3 From)> Breaks(bool cardinalsStay) => cardinalsStay ? CardinalBreaks : IntercardinalBreaks;

    // West, then east.
    public static IReadOnlyList<Placement> Heads(bool cardinalsStay) => cardinalsStay
        ? [new(At(-15f, -10f), MathF.PI / 4f), new(At(15f, -10f), -MathF.PI / 4f)]
        : [new(At(-15f, 0f), MathF.PI / 2f), new(At(15f, 0f), -MathF.PI / 2f)];

    // Where two on a platform are far enough apart, seen from its middle.
    public static readonly IReadOnlyList<Vector3> Corners = [At(-3.9f, -3.9f), At(3.9f, -3.9f), At(-3.9f, 3.9f), At(3.9f, 3.9f)];

    // Where someone's cells land, seen from them.
    public static Vector3 Throw(Direction arrow) => arrow == Direction.N ? At(0f, -ThrowNorthOrSouth)
        : arrow == Direction.S ? At(0f, ThrowNorthOrSouth)
        : arrow == Direction.E ? At(ThrowEastOrWest, 0f) : At(-ThrowEastOrWest, 0f);

    public static float Heading(Direction arrow) => MathF.IEEERemainder(MathF.PI - arrow.RadiansFromNorth, MathF.Tau);

    // The middle of the platform an arrow is thrown from: across from where it points, or a step clockwise of there
    // with the corners.
    public static Vector3 ThrownFrom(Direction arrow, bool cardinalsStay)
        => M12sFloors.Platforms(cardinalsStay)[(arrow.Index() / 2 + 2) % 4];

    public static IArenaShape WithHoles(bool cardinalsStayed) => new BrokenArena(M12sFloors.Floor, M12sFloors.PlatformsOnly(!cardinalsStayed));

    // Where to run first to get there without falling into one of the holes.
    public static Vector3 RoundTheHoles(Vector3 from, Vector3 to, bool cardinalsStayed) => WayRoundTheHoles(from, to, cardinalsStayed).First;

    public static (Vector3 First, float Length) WayRoundTheHoles(Vector3 from, Vector3 to, bool cardinalsStayed)
    {
        var roads = cardinalsStayed ? RoadsPastCorners : RoadsPastCardinals;
        // At one of the turns already, as near as anyone gets.
        foreach (var turn in roads.Turns)
            if (Vector3.Distance(from, turn) < 0.35f) from = turn;
        if (!roads.Crosses(from, to)) return (to, Vector3.Distance(from, to));
        var (best, first) = (float.MaxValue, to);
        for (var last = 0; last < roads.Turns.Count; last++)
        {
            if (roads.Crosses(roads.Turns[last], to)) continue;
            for (var next = 0; next < roads.Turns.Count; next++)
            {
                if (roads.Turns[next] == from) continue;
                var length = Vector3.Distance(from, roads.Turns[next]) + roads.Between[next, last] + Vector3.Distance(roads.Turns[last], to);
                if (length < best && !roads.Crosses(from, roads.Turns[next])) (best, first) = (length, roads.Turns[next]);
            }
        }
        return (first, best);
    }

    private static readonly Roads RoadsPastCorners = new(M12sFloors.Platforms(cardinal: false)), RoadsPastCardinals = new(M12sFloors.Platforms(cardinal: true));

    // The places to turn at, just off the holes' corners, and how far each is from every other.
    private sealed class Roads
    {
        private const float KeepsOff = 0.7f;

        private readonly IReadOnlyList<Vector3> holes;
        public IReadOnlyList<Vector3> Turns { get; }
        public float[,] Between { get; }

        public Roads(IReadOnlyList<Vector3> holes)
        {
            this.holes = holes;
            const float away = Geometry.PlatformHalfWidth + KeepsOff;
            Turns = holes.SelectMany(hole => new[] { At(-away, -away), At(-away, away), At(away, -away), At(away, away) }.Select(corner => hole + corner))
                .Where(turn => !M12sFloors.Floor.IsOutside(turn) && holes.All(hole => Off(turn - hole) > Geometry.PlatformHalfWidth)).ToList();
            var count = Turns.Count;
            Between = new float[count, count];
            for (var a = 0; a < count; a++)
                for (var b = 0; b < count; b++)
                    Between[a, b] = Crosses(Turns[a], Turns[b]) ? float.MaxValue / 4f : Vector3.Distance(Turns[a], Turns[b]);
            for (var via = 0; via < count; via++)
                for (var a = 0; a < count; a++)
                    for (var b = 0; b < count; b++)
                        Between[a, b] = MathF.Min(Between[a, b], Between[a, via] + Between[via, b]);
        }

        public bool Crosses(Vector3 from, Vector3 to)
        {
            foreach (var hole in holes)
                if (Crosses(from - hole, to - hole, MathF.Min(Geometry.PlatformHalfWidth + KeepsOff, MathF.Min(Off(from - hole), Off(to - hole))) - 0.05f)) return true;
            return false;
        }

        private static float Off(Vector3 at) => MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Z));

        // Whether the way between the two goes over a square around the middle.
        private static bool Crosses(Vector3 from, Vector3 to, float halfWidth)
        {
            var (enters, leaves) = (0f, 1f);
            return Narrows(from.X, to.X - from.X, halfWidth, ref enters, ref leaves) && Narrows(from.Z, to.Z - from.Z, halfWidth, ref enters, ref leaves) && enters < leaves;
        }

        private static bool Narrows(float start, float along, float halfWidth, ref float enters, ref float leaves)
        {
            if (MathF.Abs(along) < 1e-4f) return MathF.Abs(start) < halfWidth;
            var (a, b) = ((-halfWidth - start) / along, (halfWidth - start) / along);
            (enters, leaves) = (MathF.Max(enters, MathF.Min(a, b)), MathF.Min(leaves, MathF.Max(a, b)));
            return true;
        }
    }

    private static Vector3 At(float x, float z) => new(x, 0f, z);
}

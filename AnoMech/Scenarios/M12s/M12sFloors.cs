using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Map;
using AnoMech.Core.Scenarios;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Only what is on one of the pieces is floor.
public sealed record PiecesArena(IReadOnlyList<(Vector3 At, IArenaShape Piece)> Pieces) : IArenaShape
{
    public bool IsOutside(Vector3 local) => Pieces.All(p => p.Piece.IsOutside(local - p.At));
}

// A floor some pieces are missing from.
public sealed record BrokenArena(IArenaShape Whole, PiecesArena Missing) : IArenaShape
{
    public bool IsOutside(Vector3 local) => Whole.IsOutside(local) || !Missing.IsOutside(local);
}

public static class M12sFloors
{
    public static readonly IArenaShape Floor = new RectArena(Geometry.FloorHalfWidth, Geometry.FloorHalfDepth);
    public static readonly IArenaShape Stage = new CircleArena(Geometry.StageRadius);

    // Where the four platforms Act 3 leaves are, clockwise from the north or the northeast one.
    public static IReadOnlyList<Vector3> Platforms(bool cardinal) => cardinal
        ? [new(0f, 0f, -10f), new(15f, 0f, 0f), new(0f, 0f, 10f), new(-15f, 0f, 0f)]
        : [new(15f, 0f, -10f), new(15f, 0f, 10f), new(-15f, 0f, 10f), new(-15f, 0f, -10f)];

    public static PiecesArena PlatformsOnly(bool cardinal) => Pieces(cardinal, Geometry.PlatformHalfWidth);

    // Floor whichever of the two sets of holes is in it, half a yalm clear of either.
    public static readonly IArenaShape BesideAnyHole = new BrokenArena(new BrokenArena(Floor, Pieces(true, Geometry.PlatformHalfWidth + 0.5f)), Pieces(false, Geometry.PlatformHalfWidth + 0.5f));

    private static PiecesArena Pieces(bool cardinal, float halfWidth)
        => new(Platforms(cardinal).Select(at => (at, (IArenaShape)new SquareArena(halfWidth))).ToList());

    // Somewhere the floor still is, by what the duty's director was last told of it.
    public static Vector3 SafeGround(uint? floor) => floor switch
    {
        DirectorId.OnlyCardinalPlatforms or DirectorId.HolesAtTheCorners => Platforms(cardinal: true)[2],
        DirectorId.OnlyIntercardinalPlatforms or DirectorId.HolesAtTheCardinals => Platforms(cardinal: false)[1],
        DirectorId.SplitStage => M12sSplitStage.East,
        _ => Vector3.Zero,
    };
}

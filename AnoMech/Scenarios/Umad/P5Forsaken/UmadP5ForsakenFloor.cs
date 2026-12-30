using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

// On the run's clock.
public sealed record BrokenFloor(float Time, Vector3 At);

// The nine places the floor can break at: the middle, the four edges and the four corners, each clockwise.
internal sealed class UmadP5ForsakenFloor(SimWorld world)
{
    public const float HoleRadius = 8f;
    private const float Out = 13.5f;
    private const float HalfWay = 6.75f;
    // Halfway to a corner nothing ever breaks.
    public static readonly Vector3 AlwaysThere = new(HalfWay, 0f, HalfWay);
    private const uint Breaks = 0x00200010;

    private sealed record Tile(byte Slot, Vector3 At);

    private static readonly Tile Middle = new(0x14, Vector3.Zero);
    private static readonly Tile[] Edges = [new(0x16, new Vector3(0f, 0f, -Out)), new(0x15, new Vector3(Out, 0f, 0f)), new(0x18, new Vector3(0f, 0f, Out)), new(0x17, new Vector3(-Out, 0f, 0f))];
    private static readonly Tile[] Corners = [new(0x1A, new Vector3(Out, 0f, -Out)), new(0x19, new Vector3(Out, 0f, Out)), new(0x1C, new Vector3(-Out, 0f, Out)), new(0x1B, new Vector3(-Out, 0f, -Out))];

    private readonly List<Tile> broken = [];
    private readonly List<BrokenFloor> broke = [];

    public IReadOnlyList<BrokenFloor> Broke => broke;
    private IReadOnlyList<Vector3> Holes => broken.Select(tile => tile.At).ToList();

    public void Fence() => world.EnforceArenaBoundary(new CircleArena(Geometry.ArenaRadius), "Fell off the arena");

    // The edge or the spot halfway to a corner that's nearest to them.
    public static Vector3 PuddleNearest(Vector3 to)
        => Edges.Select(edge => edge.At).Concat(Corners.Select(corner => corner.At * (HalfWay / Out))).MinBy(spot => Vector3.DistanceSquared(spot, to));

    // The two places that break after a set, given where its other puddle goes. `roll`: from 0 up to 1.
    public IReadOnlyList<Vector3> PickNext(int set, Vector3 puddle, float roll) => Pick(set, puddle, roll).Select(tile => tile.At).ToList();

    private IReadOnlyList<Tile> Pick(int set, Vector3 puddle, float roll)
    {
        var eighths = (int)MathF.Round(MathF.Atan2(puddle.X, -puddle.Z) / (MathF.PI / 4f)) + 8;
        var (onAnEdge, clockwise) = (eighths % 2 == 0, eighths / 2 % 4);
        switch (set)
        {
            case 0 when onAnEdge:
                return [Middle, Corners[(clockwise + (roll < 0.5f ? 0 : 3)) % 4]];
            case 0:
                return [Middle, Corners[(clockwise + roll switch { < 0.52f => 0, < 0.81f => 1, _ => 3 }) % 4]];
            case 1:
                return AllBut(One(Left(Corners), roll), Left(Corners));
            case 2:
                Tile[] beside = onAnEdge ? [Edges[(clockwise + 1) % 4], Edges[(clockwise + 3) % 4]] : [Edges[clockwise], Edges[(clockwise + 1) % 4]];
                return [.. Left(Corners).Take(1), One(beside, roll)];
            default:
                return AllBut(Left(Edges).Find(edge => edge.At == puddle) ?? One(Left(Edges), roll), Left(Edges));
        }
    }

    private List<Tile> Left(Tile[] tiles) => tiles.Except(broken).ToList();
    private static Tile One(IReadOnlyList<Tile> tiles, float roll) => tiles[Math.Min((int)(roll * tiles.Count), tiles.Count - 1)];
    private static List<Tile> AllBut(Tile one, List<Tile> tiles) => tiles.Where(tile => tile != one).ToList();

    public void Break(IReadOnlyList<Vector3> places)
    {
        foreach (var tile in places.Select(place => Edges.Concat(Corners).Append(Middle).First(tile => tile.At == place)))
        {
            broken.Add(tile);
            broke.Add(new BrokenFloor(world.Events.Elapsed, tile.At));
            world.Map.AddEffect(Breaks, tile.Slot);
        }
        world.EnforceArenaBoundary(new HoledArena(Geometry.ArenaRadius, Holes, HoleRadius), "Fell off the arena");
    }
}

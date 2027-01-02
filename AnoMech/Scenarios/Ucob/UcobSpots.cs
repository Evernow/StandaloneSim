using System;
using System.Numerics;

namespace AnoMech.Scenarios.Ucob;

// Arena coordinates (+x east, +y south) by compass bearing, clockwise from north.
public static class UcobSpots
{
    public static Vector2 Bearing(float radians) => new(MathF.Sin(radians), -MathF.Cos(radians));

    public static Vector2 Polar(float degrees, float radius) => Bearing(degrees * MathF.PI / 180f) * radius;

    public static float DegreesOf(Vector2 spot) => MathF.Atan2(spot.X, -spot.Y) * 180f / MathF.PI;

    // `spot` as drawn with a boss at north, turned to where that boss is.
    public static Vector2 Turned(Vector2 spot, float degrees) => spot == Vector2.Zero ? spot : Polar(DegreesOf(spot) + degrees, spot.Length());

    public static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    public static Vector3 Ground(Vector2 spot) => new(spot.X, 0f, spot.Y);

    // Placement rotation facing from `from` toward `to`: 0 is south, π/2 east.
    public static float Facing(Vector2 from, Vector2 to)
    {
        var d = to - from;
        return d.LengthSquared() < 0.0001f ? MathF.PI : MathF.Atan2(d.X, d.Y);
    }

    // Within 180° either way.
    public static float Wrapped(float degrees) => MathF.IEEERemainder(degrees, 360f);
}

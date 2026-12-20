using System;
using System.Numerics;

namespace AnoMech.Core.Map;

// Axis-aligned rectangle, `HalfWidth` from the center along X and `HalfLength` along Z.
public sealed record RectArena(float HalfWidth, float HalfLength) : IArenaShape
{
    public bool IsOutside(Vector3 local) => MathF.Abs(local.X) > HalfWidth || MathF.Abs(local.Z) > HalfLength;
}

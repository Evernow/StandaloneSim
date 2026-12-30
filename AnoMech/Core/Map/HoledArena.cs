using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AnoMech.Core.Map;

// A round floor with round holes in it. Over a hole counts as outside.
public sealed record HoledArena(float Radius, IReadOnlyList<Vector3> Holes, float HoleRadius) : IArenaShape
{
    public bool IsOutside(Vector3 local) => new CircleArena(Radius).IsOutside(local) || IsOverAHole(local);

    public bool IsOverAHole(Vector3 local) => Holes.Any(hole => !new CircleArena(HoleRadius).IsOutside(local - hole));
}

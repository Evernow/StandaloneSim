using System.Collections.Generic;
using System.Linq;
using System.Numerics;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

// How soon a runner can be anywhere on the floor without being in a puddle once it burns.
internal sealed class WalkableFloor
{
    public const float RimLimit = 18.6f;

    private const float Spacing = 1.25f;
    private const float FarthestStep = 2.3f * Spacing;
    private const float BurnMargin = 0.25f;
    private const float EdgeMargin = 0.4f;

    private const int Reach = 15;
    private static readonly Vector3[] Spots = Enumerable.Range(-Reach, 2 * Reach + 1).SelectMany(x => Enumerable.Range(-Reach, 2 * Reach + 1).Select(z => new Vector3(x, 0, z) * Spacing))
        .Where(spot => spot.Length() <= RimLimit).ToArray();
    private static readonly int[][] Steps = Spots.Select(spot => Enumerable.Range(0, Spots.Length)
        .Where(i => Spots[i] != spot && Vector3.Distance(Spots[i], spot) < FarthestStep).ToArray()).ToArray();

    private static readonly Dictionary<(int, int), int> SpotAt = Enumerable.Range(0, Spots.Length).ToDictionary(i => Cell(Spots[i]));

    private readonly Vector3 from;
    private readonly float now, speed;
    private readonly IReadOnlyList<SeenHolyPuddles.Puddle> puddles;
    private readonly float[] arrivals = new float[Spots.Length];
    private readonly int[] cameFrom = new int[Spots.Length];
    private readonly bool leavesLate;

    public WalkableFloor(Vector3 from, float now, float speed, IReadOnlyList<SeenHolyPuddles.Puddle> puddles)
    {
        (this.from, this.now, this.speed, this.puddles) = (from, now, speed, puddles);
        Search();
        if (puddles.All(puddle => Vector3.Distance(puddle.Center, from) > SeenHolyPuddles.Radius + EdgeMargin) || HasAWayOut()) return;
        leavesLate = true;
        Search();
    }

    private void Search()
    {
        System.Array.Fill(arrivals, float.PositiveInfinity);
        System.Array.Fill(cameFrom, -1);
        var next = new PriorityQueue<int, float>();
        for (var i = 0; i < Spots.Length; i++)
            if (Vector3.Distance(from, Spots[i]) < FarthestStep) Step(-1, i, next);
        while (next.TryDequeue(out var spot, out var at))
            if (at <= arrivals[spot])
                foreach (var onward in Steps[spot]) Step(spot, onward, next);
    }

    private bool HasAWayOut()
        => Enumerable.Range(0, Spots.Length).Any(i => arrivals[i] < float.PositiveInfinity
            && puddles.All(puddle => Vector3.Distance(puddle.Center, Spots[i]) > SeenHolyPuddles.Radius + EdgeMargin));

    public static bool CanCross(Vector3 from, Vector3 to, float start, float speed, IReadOnlyList<SeenHolyPuddles.Puddle> puddles)
    {
        var length = Vector3.Distance(from, to);
        for (var along = 0f; along < length + 0.5f; along += 0.5f)
        {
            var reached = float.Min(along, length);
            if (!IsSafe(length > 0f ? Vector3.Lerp(from, to, reached / length) : from, start + reached / speed, puddles)) return false;
        }
        return true;
    }

    public float ArrivalAt(Vector3 spot)
    {
        if (CanCross(from, spot, now, speed, puddles)) return now + Vector3.Distance(from, spot) / speed;
        var last = LastStepBefore(spot);
        if (last < 0) return float.PositiveInfinity;
        var arrival = arrivals[last] + Vector3.Distance(Spots[last], spot) / speed;
        return IsSafeOrOnTheWayOut(Spots[last], spot, arrival) ? arrival : float.PositiveInfinity;
    }

    public Vector3? Nearest(Vector3 wanted, System.Func<Vector3, float, bool> mayStand)
    {
        var best = -1;
        for (var i = 0; i < Spots.Length; i++)
            if (arrivals[i] < float.PositiveInfinity && (best < 0 || Vector3.Distance(Spots[i], wanted) < Vector3.Distance(Spots[best], wanted)) && mayStand(Spots[i], arrivals[i]))
                best = i;
        return best < 0 ? null : Spots[best];
    }

    // The farthest point of the way there that can be run to in a straight line.
    public Vector3 FirstLegTo(Vector3 spot)
    {
        if (CanCross(from, spot, now, speed, puddles)) return spot;
        var leg = spot;
        for (var i = LastStepBefore(spot); i >= 0; i = cameFrom[i])
        {
            leg = Spots[i];
            if (CanCross(from, leg, now, speed, puddles)) return leg;
        }
        return leg;
    }

    private int LastStepBefore(Vector3 spot)
    {
        var best = -1;
        var (x, z) = Cell(spot);
        for (var dx = -3; dx <= 3; dx++)
            for (var dz = -3; dz <= 3; dz++)
                if (SpotAt.TryGetValue((x + dx, z + dz), out var i) && Vector3.Distance(Spots[i], spot) < FarthestStep && arrivals[i] < float.PositiveInfinity
                    && (best < 0 || arrivals[i] + Vector3.Distance(Spots[i], spot) / speed < arrivals[best] + Vector3.Distance(Spots[best], spot) / speed))
                    best = i;
        return best;
    }

    private static (int X, int Z) Cell(Vector3 spot) => ((int)System.MathF.Round(spot.X / Spacing), (int)System.MathF.Round(spot.Z / Spacing));

    private void Step(int last, int to, PriorityQueue<int, float> next)
    {
        var start = last < 0 ? from : Spots[last];
        var arrival = (last < 0 ? now : arrivals[last]) + Vector3.Distance(start, Spots[to]) / speed;
        if (arrival >= arrivals[to] || !IsSafeOrOnTheWayOut(start, Spots[to], arrival)) return;
        arrivals[to] = arrival;
        cameFrom[to] = last;
        next.Enqueue(to, arrival);
    }

    private bool IsSafeOrOnTheWayOut(Vector3 start, Vector3 to, float at)
    {
        foreach (var puddle in puddles)
            if (Burns(puddle, to, at) && !(leavesLate && LeadsOutOf(puddle, start, to))) return false;
        return true;
    }

    // Only out of a puddle the runner began in and can't be out of in time: never deeper first.
    private bool LeadsOutOf(SeenHolyPuddles.Puddle puddle, Vector3 start, Vector3 to)
    {
        var reached = Vector3.Distance(puddle.Center, to);
        return reached >= Vector3.Distance(puddle.Center, from) && reached >= Vector3.Distance(puddle.Center, start) + 0.5f;
    }

    private static bool IsSafe(Vector3 spot, float at, IReadOnlyList<SeenHolyPuddles.Puddle> puddles)
    {
        foreach (var puddle in puddles)
            if (Burns(puddle, spot, at)) return false;
        return true;
    }

    private static bool Burns(SeenHolyPuddles.Puddle puddle, Vector3 spot, float at)
        => at >= puddle.ArmsAt - BurnMargin && at <= puddle.FadesAt && Vector3.Distance(puddle.Center, spot) <= SeenHolyPuddles.Radius + EdgeMargin;
}

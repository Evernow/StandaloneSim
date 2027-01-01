using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

public interface IForsakenStrat
{
    Vector3 Gathering { get; }
    Vector3 SpotAfter(int set);
    Vector3 PlannedBeforeThePuddlesShow(int set);
}

public sealed class UmadP5ForsakenAi(bool startsNortheast) : IForsakenStrat
{
    private const float FromTheMiddle = 9.5f;
    private const float RoundTheHole = 9.3f;
    private const float WaypointsEvery = 22.5f;
    private const float StraightThere = 12f;
    private const float Together = 0.8f;
    private const float Quarter = 90f;
    private const float SameSet = 1f;
    private const int BreaksEachSet = 2;
    private const float Degrees = MathF.PI / 180f;

    private static readonly (float From, float To, float InPlaceBy)[] Moves =
        [(0.9f, 2.8f, 4.6f), (0.9f, 2.7f, 4.3f), (0.9f, 2.7f, 4.3f), (0.8f, 2.7f, 4.2f)];

    private readonly float[] stops = new float[UmadP5ForsakenState.Sets];
    private readonly HashSet<Vector3> goneFloor = [];
    private UmadP5ForsakenState state = null!;
    private SimWorld world = null!;
    private int chosen;

    internal void LayOut(UmadP5ForsakenState stateParam, SeatWalks walks, SimWorld worldParam)
    {
        (state, world, chosen) = (stateParam, worldParam, 0);
        goneFloor.Clear();
        GoOnClockwiseFrom(0, FirstCorner);
        var noise = new Rng(state.BotPacing).Fork("umad-p5-forsaken-ai");
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var walk = walks.Onward(role, noise.Fork(role.ToString()), state.StartsAt, RoundTheMiddle);
            walk.Leave(1.8f, 4.4f, () => Gathering, Together, inPlaceBy: 8.5f, stopsToCast: true);
            for (var each = 0; each < UmadP5ForsakenState.Sets; each++)
            {
                var (set, move) = (each, Moves[each]);
                var calledAt = UmadP5Forsaken.SetAt(set);
                walk.Leave(calledAt + move.From, calledAt + move.To, () => SpotAfter(set), Together, inPlaceBy: calledAt + move.InPlaceBy, notBefore: calledAt + 0.6f, stopsToCast: true);
            }
        }
    }

    public void Tick()
    {
        var elapsed = world.Events.Elapsed - state.StartsAt;
        while (chosen < stops.Length && elapsed > UmadP5Forsaken.PuddlesLandAt(chosen) + SameSet) chosen++;
        if (chosen >= stops.Length || elapsed < UmadP5Forsaken.SetAt(chosen)) return;
        var (harmless, breaking) = (Puddles(ActionId.ForsakenPuddle), Puddles(ActionId.ForsakenGround));
        if (harmless.Count == 0 || breaking.Count < BreaksEachSet) return;
        GoOnClockwiseFrom(chosen, ClosestFreeCorner([.. harmless, .. breaking]));
        goneFloor.UnionWith(breaking);
        chosen++;
    }

    public Vector3 Gathering => At(WhereTheyGather);

    public Vector3 SpotAfter(int set) => At(stops[set]);

    public Vector3 PlannedBeforeThePuddlesShow(int set) => At(set == 0 ? FirstCorner : stops[set - 1] + Quarter);

    private float WhereTheyGather => startsNortheast ? 45f : 180f;

    private float FirstCorner => startsNortheast ? 135f : 225f;

    private void GoOnClockwiseFrom(int set, float corner)
    {
        for (var next = set; next < stops.Length; next++) stops[next] = corner + Quarter * (next - set);
    }

    private float ClosestFreeCorner(IReadOnlyList<Vector3> puddles)
    {
        var planned = stops[chosen];
        var here = chosen == 0 ? WhereTheyGather : stops[chosen - 1];
        float[] choices = chosen == 0 && !startsNortheast ? [planned, planned - Quarter] : [planned, here, here - Quarter];
        return choices.Where(corner => puddles.All(puddle => Vector3.Distance(puddle, At(corner)) > UmadP5ForsakenFloor.HoleRadius) && CanWalk(here, corner))
            .Cast<float?>().FirstOrDefault() ?? planned;
    }

    private bool CanWalk(float from, float to)
        => MathF.Abs(to - from) < Quarter / 2f || goneFloor.All(hole => Vector3.Distance(hole, At((from + to) / 2f, RoundTheHole)) > UmadP5ForsakenFloor.HoleRadius);

    private List<Vector3> Puddles(uint action)
        => world.Children.OfType<SimEnemy>().Where(enemy => enemy.IsCasting && enemy.CastActionId == action).Select(enemy => enemy.CastTargetLocation ?? enemy.Position).ToList();

    private static Vector3 At(float clockwise, float away = FromTheMiddle) => new(MathF.Sin(clockwise * Degrees) * away, 0f, -MathF.Cos(clockwise * Degrees) * away);

    private static float Clockwise(Vector3 at) => MathF.Atan2(at.X, -at.Z) / Degrees;

    private static Vector3 RoundTheMiddle(Vector3 at, Vector3 spot)
    {
        var (from, turn) = (Clockwise(at), MathF.IEEERemainder(Clockwise(spot) - Clockwise(at), 360f));
        if (MathF.Abs(turn) <= StraightThere || ClosestToTheMiddle(at, spot) >= RoundTheHole - 0.6f || at.Length() < RoundTheHole - 2.5f) return spot;
        var next = turn > 0f ? MathF.Ceiling((from + 4f) / WaypointsEvery) : MathF.Floor((from - 4f) / WaypointsEvery);
        return At(next * WaypointsEvery, RoundTheHole);
    }

    private static float ClosestToTheMiddle(Vector3 at, Vector3 spot)
    {
        var way = spot - at;
        var along = way.LengthSquared() < 0.01f ? 0f : Math.Clamp(-Vector3.Dot(at, way) / way.LengthSquared(), 0f, 1f);
        return (at + way * along).Length();
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru;

internal sealed class SeatWalks(SimWorld world)
{
    private readonly Dictionary<PartyRole, SeatWalk> walks = [];

    public SeatWalk For(PartyRole role, Rng noise, Func<Vector3, Vector3, Vector3>? way = null) => walks[role] = new SeatWalk(world, noise, way);

    // The same walk on through another mechanic, whose moments count from `startsAt`.
    public SeatWalk Onward(PartyRole role, Rng noise, float startsAt, Func<Vector3, Vector3, Vector3>? way = null)
        => (walks.TryGetValue(role, out var walk) ? walk : For(role, noise)).From(startsAt, noise, way);

    public void Tick()
    {
        foreach (var member in world.Party.ActiveMembers().Where(world.Party.StratMoves).ToList())
            if (member is ISimPartyMember seat && walks.TryGetValue(seat.Role, out var walk)) walk.Tick(member, world.Events.Elapsed);
    }

    // Where the walk of someone who stopped at `from` would have taken them by then, for a review.
    public Vector3? GoesOnTo(PartyRole role, Vector3 from, float since, float until) => walks.TryGetValue(role, out var walk) ? walk.GoesOnTo(from, since, until) : null;
}

// One seat's way through a mechanic at a person's pace: it leaves for each spot at a moment of its own, runs on
// through the spots it has no reason to stop at, and waits for what it has to see first. Every moment and offset
// is drawn as the walk is laid out, so each client lays out the same one. `way` turns where it is and where it's
// going into where to run first, or into where it is when it can get no nearer, and is asked while it waits too;
// without one it runs straight there.
internal sealed class SeatWalk(SimWorld world, Rng noise, Func<Vector3, Vector3, Vector3>? way = null)
{
    // A person's, in yalms a second.
    public const float RunSpeed = 6f, SprintSpeed = RunSpeed * (1f + JobActions.SprintSpeed / 100f);
    private const float Arrived = 0.3f;
    private const float SprintLasts = 10f;

    private sealed record Stop(Func<Vector3>? Spot, float? LeavesAt = null, float NoSooner = 0f, float? InPlaceBy = null, Func<bool>? Seen = null, float Reaction = 0f, float HurriesFrom = float.MaxValue, float AtTheLatest = float.MaxValue, bool Sprints = false, Func<Vector3, Vector3, Vector3>? Way = null, bool StopsToCast = false)
    {
        public Stop After(float seconds) => this with
        {
            LeavesAt = LeavesAt + seconds, NoSooner = NoSooner + seconds, InPlaceBy = InPlaceBy + seconds, HurriesFrom = HurriesFrom + seconds, AtTheLatest = AtTheLatest + seconds,
        };
    }

    // Where a run that begins in the middle of a mechanic has them set off from.
    private const float FirstLook = 0.3f, LastLook = 1.5f;

    private float startsAt;
    private Func<Vector3, Vector3, Vector3>? wayNow;

    private readonly List<Stop> stops = [];
    private int current = -1;
    private float? seenAt;
    private Vector3? ordered;
    private bool orderedAtASprint;
    private readonly List<float> presses = [];
    private float sprintsUntil = float.MinValue;

    // `wayHere`: the way for the spots of this mechanic alone.
    internal SeatWalk From(float time, Rng pace, Func<Vector3, Vector3, Vector3>? wayHere = null)
    {
        (startsAt, noise, wayNow) = (time, pace, wayHere);
        return this;
    }

    // Leaves at some moment between the two, wherever it has got to by then; sooner if it wouldn't make it by inPlaceBy.
    // One that sprints does so when it wouldn't make it at a run. One that stops to cast finishes a spell first, or stops
    // on the way for one, as long as it still makes it by inPlaceBy.
    public SeatWalk Leave(float from, float to, Func<Vector3> spot, float scatter = 0f, float? inPlaceBy = null, float? notBefore = null, bool sprints = false, bool stopsToCast = false)
        => Add(new Stop(Around(spot, scatter), noise.NextSingle(from, to), notBefore ?? from, inPlaceBy, Sprints: sprints, StopsToCast: stopsToCast));

    // Runs on to it from the last spot.
    public SeatWalk Then(Func<Vector3> spot, float scatter = 0f) => Add(new Stop(Around(spot, scatter)));

    // Leaves once it has seen something, a reaction later, or gives up on seeing it at the latest. Seen later than it
    // should have been, it's gone at once. With inPlaceBy it goes sooner than notBefore if it wouldn't make it, and
    // sprints when a run is too slow by then.
    public SeatWalk Once(Func<bool> seen, float reactsFrom, float reactsTo, Func<Vector3> spot, float scatter = 0f, float notBefore = 0f, float hurriesFrom = float.MaxValue, float atTheLatest = float.MaxValue, float? inPlaceBy = null)
        => Add(new Stop(Around(spot, scatter), NoSooner: notBefore, InPlaceBy: inPlaceBy, Seen: seen, Reaction: noise.NextSingle(reactsFrom, reactsTo), HurriesFrom: hurriesFrom, AtTheLatest: atTheLatest, Sprints: inPlaceBy is not null));

    // Presses Sprint then, wherever it has got to, and is faster for as long as that lasts.
    public SeatWalk PressesSprint(float at)
    {
        if (at + startsAt >= 0f) presses.Add(at + startsAt);
        return this;
    }

    // Walks nowhere from then on: something else is about to move it.
    public SeatWalk Rest(float at) => Add(new Stop(null, at, at));

    private SeatWalk Add(Stop stop)
    {
        stop = stop.After(startsAt) with { Way = wayNow ?? way };
        if (stop.LeavesAt < 0f)
        {
            stops.Clear();
            stop = stop with { LeavesAt = noise.NextSingle(FirstLook, LastLook), NoSooner = 0f, InPlaceBy = null };
        }
        stops.Add(stop);
        return this;
    }

    private Func<Vector3> Around(Func<Vector3> spot, float scatter)
    {
        var offset = Somewhere(noise, scatter);
        return () => spot() + offset;
    }

    // Anywhere within that many yalms.
    public static Vector3 Somewhere(Rng noise, float within)
    {
        var (angle, away) = (noise.NextSingle(0f, MathF.Tau), within * MathF.Sqrt(noise.NextSingle()));
        return new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle)) * away;
    }

    public void Tick(SimCharacter member, float elapsed)
    {
        var at = world.Party.StratPosition(member);
        PressSprint(member, elapsed);
        if (world.Numbers is not null)
        {
            member.TimeToSpare = TimeToSpare(at, elapsed);
            if (member.StandsToCast && member.TimeToSpare > 0f)
            {
                ordered = null;
                return;
            }
        }
        Advance(at, elapsed);
        if (current < 0 || stops[current].Spot is not { } find) return;
        var (spot, way) = (find(), stops[current].Way);
        if (way is null && Apart(at, spot) <= Arrived) return;
        var leg = way?.Invoke(at, spot) ?? spot;
        var sprints = elapsed < sprintsUntil;
        if (Apart(at, leg) <= Arrived || (ordered == leg && orderedAtASprint == sprints && IsOnTheWay(member))) return;
        (ordered, orderedAtASprint) = (leg, sprints);
        member.MoveTo(leg, sprints ? SprintSpeed : SpeedFor(stops[current], Apart(at, spot), elapsed));
    }

    // What going around something adds to the way there.
    private const float Detour = 1.4f;

    // How long it could stand where it is and still make it, on a walk that lets it.
    private float TimeToSpare(Vector3 at, float elapsed)
    {
        float Until(Stop stop) => stop is { StopsToCast: true, InPlaceBy: { } by, Spot: { } spot } && elapsed >= stop.NoSooner
            ? by - elapsed - Apart(at, spot()) * (stop.Way is null ? 1f : Detour) / RunSpeed
            : MathF.Max(0f, stop.NoSooner - elapsed);
        var next = current + 1 < stops.Count ? Until(stops[current + 1]) : float.MaxValue;
        if (current < 0 || stops[current].Spot is not { } going || Apart(at, going()) <= Arrived) return current + 1 < stops.Count && stops[current + 1].StopsToCast ? next : 0f;
        return stops[current].StopsToCast ? MathF.Min(Until(stops[current]), next) : 0f;
    }

    private void PressSprint(SimCharacter member, float elapsed)
    {
        if (presses.RemoveAll(at => at <= elapsed) == 0) return;
        (member as ISimPartyMember)?.UseAction(JobActions.Sprint);
        sprintsUntil = elapsed + SprintLasts;
    }

    // A person's own motion never has the strat's order, only their strat path does.
    private bool IsOnTheWay(SimCharacter member)
        => (world.Party.IsDrivenHere(member) ? member.MoveDestination : member.StratPath?.Destination) is not null;

    private void Advance(Vector3 at, float elapsed)
    {
        for (var i = stops.Count - 1; i > current; i--)
            if (stops[i] is { LeavesAt: { } leaves } timed && elapsed >= timed.NoSooner && elapsed >= Earliest(timed, leaves, at))
            {
                Go(i);
                return;
            }
        if (current + 1 < stops.Count && stops[current + 1] is { LeavesAt: null } next && IsDue(next, at, elapsed)) Go(current + 1);
    }

    private static float Earliest(Stop stop, float leaves, Vector3 at)
        => stop.InPlaceBy is { } by ? MathF.Min(leaves, by - Apart(at, stop.Spot!()) / (stop.Sprints ? AiManager.SprintSpeed : RunSpeed)) : leaves;

    private static float SoonEnough(Stop next, Vector3 at)
        => next.InPlaceBy is { } by ? MathF.Min(next.NoSooner, by - Apart(at, next.Spot!()) / RunSpeed) : next.NoSooner;

    private static float SpeedFor(Stop stop, float away, float elapsed)
        => stop is { Sprints: true, InPlaceBy: { } by } && away > (by - elapsed) * RunSpeed ? AiManager.SprintSpeed : RunSpeed;

    private bool IsDue(Stop next, Vector3 at, float elapsed)
    {
        var way = current < 0 ? null : stops[current].Way;
        if (next.Seen is not { } seen) return current < 0 || stops[current].Spot is not { } spot || Apart(at, spot()) <= Arrived || (way is not null && Apart(at, way(at, spot())) <= Arrived);
        if (seenAt is null && (elapsed >= next.NoSooner || next.InPlaceBy is not null) && seen() && elapsed >= SoonEnough(next, at)) seenAt = elapsed;
        return elapsed >= (seenAt is { } saw ? saw + (saw >= next.HurriesFrom ? 0f : next.Reaction) : next.AtTheLatest);
    }

    internal Vector3 GoesOnTo(Vector3 at, float since, float until)
    {
        const float step = 0.1f;
        var before = (current, seenAt, ordered);
        for (var elapsed = since; elapsed < until; elapsed += step)
        {
            Advance(at, elapsed);
            if (current < 0 || stops[current].Spot is not { } find) continue;
            var spot = find();
            var leg = stops[current].Way?.Invoke(at, spot) ?? spot;
            var sprints = elapsed < sprintsUntil || presses.Exists(press => press <= elapsed && elapsed < press + SprintLasts);
            var (away, reach) = (Apart(at, leg), (sprints ? SprintSpeed : SpeedFor(stops[current], Apart(at, spot), elapsed)) * step);
            at = away <= reach ? leg : Vector3.Lerp(at, leg, reach / away);
        }
        (current, seenAt, ordered) = before;
        return at;
    }

    private void Go(int stop)
    {
        (current, seenAt, ordered) = (stop, null, null);
    }

    private static float Apart(Vector3 a, Vector3 b) => Vector2.Distance(new(a.X, a.Z), new(b.X, b.Z));
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

// Falling through the broken floor, which can still happen after the last set.
public abstract class UmadP5BrokenFloorReview(Pull pull, float startsAt, IReadOnlyList<BrokenFloor> broke) : UmadP5Review(pull)
{
    protected const float HoleRadius = UmadP5ForsakenFloor.HoleRadius;
    private const float JustNow = 1f;

    protected readonly IReadOnlyList<BrokenFloor> Broke = broke.Select(hole => hole with { Time = hole.Time - startsAt }).ToList();

    protected IEnumerable<MapMark> HolesBy(float time) => Broke.Where(hole => hole.Time <= time).Select(hole => new MapMark(MarkKind.Circle, 0f, 0f, hole.At, Grey) { Size = HoleRadius, Filled = true });

    protected void DrawHoles()
    {
        foreach (var hole in Broke) Circle(hole.Time, Pull.End + 1f, hole.At, HoleRadius, Grey, filled: true);
    }

    protected static string HoleName(Vector3 at) => at == Vector3.Zero ? "middle" : TrueDir(Flat(at));

    protected Finding Fell(Failure f, Func<PartyRole, BrokenFloor, bool, Fix> fix)
    {
        var at = At(f.Victim, f.Time - 0.05f);
        if (Broke.Where(hole => hole.Time <= f.Time + 0.05f).MinBy(hole => Vector2.Distance(Flat(hole.At), at)) is not { } nearest || Vector2.Distance(Flat(nearest.At), at) > HoleRadius + 0.6f) return Wall(f);
        var opened = f.Time - nearest.Time < JustNow;
        return Blame(f.Time, f.Victims, opened ? $"{You(f.Victims)} stood on the {HoleName(nearest.At)} part of the floor when it broke." : $"{You(f.Victims)} walked into the hole {(nearest.At == Vector3.Zero ? "in the middle" : $"in the {HoleName(nearest.At)}")}.",
            $"{You(f.Victims)} fell, and that kills. Every set of Forsaken breaks two parts of the floor, and they stay gone.", f.Victims.Select(v => fix(v, nearest, opened)));
    }
}

public sealed class UmadP5ForsakenReview(Pull pull, UmadP5ForsakenState state, IForsakenStrat strat, IReadOnlyList<BrokenFloor> broke) : UmadP5BrokenFloorReview(pull, state.StartsAt, broke)
{
    private const int Sets = UmadP5ForsakenState.Sets, Everybody = 8;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Forsaken", "A cast bar on Kefka that hits everybody. After it he calls four sets of puddles and stacks, and the floor breaks away under two puddles of each set."),
        Name("Forsaken Bonds", "The stack of each set, on one random person. It needs all eight people."),
        KefkaName,
    ];

    private Vector2 Spot(int set) => Flat(set < 0 ? strat.Gathering : strat.SpotAfter(set));
    private static Vector3 OnTheFloor(Vector2 at) => new(at.X, 0f, at.Y);
    private int SetOf(float time) => Enumerable.Range(0, Sets).LastOrDefault(set => time >= UmadP5Forsaken.SetAt(set) - 0.05f, 0);
    private bool Stayed(int set) => Vector2.Distance(Spot(set - 1), Spot(set)) < 1f;
    private bool WentBack(int set) => !Stayed(set) && Turned(Spot(set - 1), Spot(set)) < 0f;
    private static Vector2 NextClockwise(Vector2 corner) => new(-corner.Y, corner.X);
    private IReadOnlyList<PullHit> Puddles(int set) => Pull.HitsOf(ActionId.ForsakenGround, ActionId.ForsakenPuddle).Where(h => MathF.Abs(h.Time - UmadP5Forsaken.PuddlesLandAt(set)) < 0.5f).ToList();

    protected override Vector2? Planned(PartyRole role, float time)
        => Spot(time < UmadP5Forsaken.SetAt(0) ? -1 : SetOf(time));

    protected override void Describe()
    {
        DrawKefka();
        DrawHoles();
        Fact("Route", $"{Dir(Spot(-1))}, then {Join([.. Enumerable.Range(0, Sets).Select(set => Dir(Spot(set)))])}");
        Step("Forsaken", UmadP5Forsaken.SetAt(0), $"A hit on everybody. The party waits together {Dir(Spot(-1))}.", r => $"{You(r)} {Was(r)} {Place(At(r, UmadP5Forsaken.SetAt(0)))}.");
        for (var each = 0; each < Sets; each++)
        {
            var set = each;
            var lands = UmadP5Forsaken.StackLandsAt(set);
            Step($"Set {set + 1}", lands, $"Three puddles and a stack for all eight. Everyone {(Stayed(set) ? "stays" : "goes")} {Dir(Spot(set))} together.",
                r => $"{You(r)} {Was(r)} {Place(At(r, lands))}, {(StackOf(set) is { } stack ? stack.Hits.Contains(r) ? "in the stack" : "not in the stack" : "with no stack")}.");
            foreach (var puddle in Puddles(set)) Circle(UmadP5Forsaken.SetAt(set), puddle.Time, puddle.Centre, puddle.Radius, Orange);
            if (StackOf(set)?.Aimed is { } holder) Tag(UmadP5Forsaken.SetAt(set), lands, holder, Yellow, "stack");
        }
    }

    private PullHit? StackOf(int set) => Pull.HitsOf(ActionId.ForsakenBonds).FirstOrDefault(h => MathF.Abs(h.Time - UmadP5Forsaken.StackLandsAt(set)) < 0.5f);

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.ForsakenBonds => Yellow,
        ActionId.ForsakenGround or ActionId.ForsakenPuddle => Orange,
        _ => null,
    };

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Fell(f, (role, hole, opened) => Move(role, f.Time, opened ? Slip.OnBreakingFloor : Slip.IntoAHole));
        if (f.Is(ActionId.ForsakenP5Cast, ActionId.ForsakenP5Raidwide)) return OutOfHp(f) ? null : NotTogether(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.ForsakenGround, ActionId.ForsakenPuddle))
            return Stood(f, by => $"{You(by)} {(by.All(r => OnTheWay(r, f.HitTime)) ? $"{Was(by)} still on {Their(by)} way out of" : $"{Was(by)} in")} a puddle of the {Nth(SetOf(f.HitTime))} set.", r => Move(r, f.HitTime, Slip.InAPuddle), "Every one of them kills.");
        if (!f.Is(ActionId.ForsakenBonds)) return null;
        var found = SharedHit(f, Everybody, "Forsaken Bonds", r => Move(r, f.HitTime, Slip.OutOfTheStack));
        return found is Finding.Follows { Dead: var dead } ? Follows(dead, "Forsaken Bonds needs all eight people, so it killed the others too.") : found;
    }

    // The hit itself took more than they had.
    private bool OutOfHp(Failure f)
        => f.Victims.All(role => Pull.Mits.Any(m => m.ActionId == f.ActionId && MathF.Abs(m.Time - f.Time) < 0.6f && m.Fell.Any(fell => fell.Role == role)));

    private Finding NotTogether(Failure f)
    {
        var set = SetOf(f.Time);
        var (called, from) = (UmadP5Forsaken.SetAt(set), Spot(set - 1));
        var places = Enum.GetValues<PartyRole>().Where(r => Alive(r, called - 0.05f)).ToDictionary(r => r, r => OnTheFloor(At(r, called)));
        var party = UmadP5Forsaken.MiddleOf([.. places.Values]);
        var away = places.Keys.Where(r => !UmadP5Forsaken.IsWith(party, places[r])).ToList();
        if (away.Count is 0 or > Everybody / 2) away = places.Keys.Where(r => !UmadP5Forsaken.IsWith(OnTheFloor(from), places[r])).ToList();
        if (away.Count == 0) away = [places.Keys.MaxBy(r => Vector3.Distance(places[r], party))];
        var neverCame = set == 0 && !away.Any(CameToThePartyFirst);
        return Blame(called, away, neverCame ? $"{You(away)} {Verb(away, "weren't", "wasn't")} with the party when the first puddles were called." : $"{You(away)} left before the puddles of the {Nth(set)} set showed.",
            "One puddle of each set lands near a random person. If that person isn't with the party, it can land on the next corner, right where everyone has to go. In the real fight that's luck, and most of the time nothing happens. Here it wipes the party every time, so that nobody gets used to it.", away.Select(r => Wait(r, set, called)));
    }

    private bool CameToThePartyFirst(PartyRole role)
        => Enumerable.Range(1, 16).Any(quarter => UmadP5Forsaken.IsWith(strat.Gathering, OnTheFloor(At(role, UmadP5Forsaken.SetAt(0) - quarter / 4f))));

    private Fix Wait(PartyRole role, int set, float called)
    {
        var (from, to) = (Spot(set - 1), Flat(strat.PlannedBeforeThePuddlesShow(set)));
        var late = set == 0 && !CameToThePartyFirst(role);
        NoteKind(role, late ? Slip.NotThereYet : Slip.LeftEarly);
        var wait = late ? $"Go to the party while Kefka is still casting Forsaken. Everyone waits together, {Ground(from)}, until the first puddles are on the floor."
            : set == 0 ? $"Wait with the party, {Ground(from)}, until you see the first puddles on the floor."
            : $"After the stack, stay with the party, {Ground(from)}, until you see the next puddles on the floor. The stack going off isn't the signal to leave, and neither is the floor breaking.";
        return Do(role, called, $"{wait} Then all eight go to {Dir(to)} together.",
            $"{WhyTheRoute(set - 1)} You only find out where the third puddle lands once it's on the floor, so everyone waits for it.") with
        {
            Pictures = [WholeFloor($"Set {set + 1}", "Together until the puddles show.", from, HolesBy(called), [BigX(At(role, called))])],
        };
    }

    private enum Slip { InAPuddle, OutOfTheStack, OnBreakingFloor, IntoAHole, LeftEarly, NotThereYet }

    private Fix Move(PartyRole role, float time, Slip slip)
    {
        var set = SetOf(time);
        NoteKind(role, slip);
        var (from, to) = (Spot(set - 1), Spot(set));
        var go = $"from {Dir(from)} to {Ground(to)}";
        var middle = set == 0 ? "" : " Go around the hole in the middle, not across it.";
        var next = set + 1 < Sets ? $" Wait there until the floor has broken. When the next puddles show, everyone moves on, to {Dir(NextClockwise(to))}." : " That's the last one, so stay there for the rest of the fight.";
        return Do(role, time, slip switch
        {
            _ when Stayed(set) => $"{(WasAhead(role, set) ? "Wait with" : "Come back to")} the party{(WasAhead(role, set) ? "" : " as soon as you see the puddles")}, {Ground(to)}. {WhyNotTheNext(role, set)}, so everyone stayed where they were.{next}",
            _ when WentBack(set) => $"{(WasAhead(role, set) ? "Wait with the party until you see the puddles, and then go with it" : "Go with the party as soon as you see the puddles")}, {go}. {WhyNotTheNext(role, set)}, so everyone went the other way around.{middle}{next}",
            Slip.InAPuddle => $"Leave as soon as you see the puddles on the floor, because one of them always lands where the party is. Go {go}.{middle}{next}",
            Slip.OutOfTheStack => $"Go with the party. When the puddles show, all eight move {go}, and the stack lands there on one of you.{middle}{next}",
            Slip.OnBreakingFloor => $"Stop in the right place, not just outside the puddle: {go}. The floor breaks where two of the three puddles were, as wide as they were.{middle}{next}",
            _ => $"Keep {(set == 0 ? "to the way everyone takes" : "around the outside of the hole in the middle")}: {go}. There's a strip of floor between the hole in the middle and the ones at the wall, and it's only a few steps wide.{next}",
        }, WhyTheRoute(set)) with
        {
            Pictures = [WholeFloor($"Set {set + 1}", "Together, around the middle.", to, HolesBy(UmadP5Forsaken.SetAt(set)),
                Puddles(set).Select(p => new MapMark(MarkKind.Circle, 0f, 0f, p.Centre, Orange) { Size = p.Radius }), WalkAround(from, to), [BigX(At(role, time))])],
        };
    }

    // The harmless puddle came to them, away from the party.
    private bool WasAhead(PartyRole role, int set)
        => At(role, UmadP5Forsaken.SetAt(set)) is var at && Vector2.Distance(at, Spot(set - 1)) > HoleRadius / 2f
            && Puddles(set).Any(p => p.ActionId == ActionId.ForsakenPuddle && Vector2.Distance(p.Centre, at) < Vector2.Distance(p.Centre, Spot(set - 1)));

    private string WhyNotTheNext(PartyRole role, int set)
        => WasAhead(role, set) ? $"{You(role)} {Was(role)} ahead of everyone when they were called, and one of them landed near {Them(role)}, on the next corner" : "The next corner had one this time";

    // Only what had been seen by `set`: where the party goes after it can depend on who is still alive.
    private string WhyTheRoute(int set)
    {
        var stops = Enumerable.Range(0, set + 1).Select(Spot).ToList();
        if (stops.Count == 0) stops.Add(Flat(strat.PlannedBeforeThePuddlesShow(0)));
        var asUsual = Enumerable.Range(0, set + 1).All(each => !Stayed(each) && !WentBack(each));
        if (asUsual) while (stops.Count < Sets) stops.Add(NextClockwise(stops[^1]));
        var route = asUsual ? $"a quarter {Clockwise(true)} around the middle, and stops {Join([.. stops.Select(Dir)])}." : $"to the next corner {Clockwise(true)}. When there's a puddle on that one, it stays where it is, or goes the other way around if it can't stay.";
        return $"Each set has three puddles and a stack for all eight. Two of the puddles take the floor with them: the middle and a corner first, then the other corners, then the edges. The third one doesn't break anything. It lands near one random person, and that's where the party is as long as you're all together. So the party moves together every time, {route} The four places halfway between the hole in the middle and the corners are the only ones no hole ever reaches.";
    }
}

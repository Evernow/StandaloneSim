using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.UserActions;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// All three rounds and how he ends it.
public sealed class M12sSlaughtershedReview(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const int InAStack = 3;
    private const float BurstReach = 12f, ThrownFor = 30f, FliesAfter = 0.55f, InTheAir = 3.5f, OnTheHand = 9f, GrownBy = 16.15f, CirclesShow = 13.12f;
    private const float FistHits = 0.76f, HeadBites = 0.98f, JustBefore = 2.6f;
    private static readonly uint[] Circles = [ActionId.SlaughtershedSpread, ActionId.SlaughtershedStack];
    private static readonly ushort[] Immunities = [KnockbackImmunity.ArmsLength, KnockbackImmunity.Surecast, KnockbackImmunity.InnerStrength];
    private static readonly Vector2[] AlwaysThere = [new(0.8f, -8f), new(18.5f, 6.16f), new(2.5f, 6.4f), new(-13.5f, 5.9f)];
    private static readonly Vector2 TheFifth = new(10.75f, -3.5f);

    private enum Corner { Other, LeftEarly, Late, NotFarIn, Elsewhere }
    private enum Bite { WrongSide, TooSoon, Late }
    private enum Throw { WrongCorner, Late, TooFar, BadLine, StayedThere, RanOut }

    private IReadOnlyList<ReviewWaymark> placed = [];

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        this.placed = placed;
        return base.Build(scenario, strat, placed);
    }

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Lindwurm,
        Name("Slaughtershed", "It comes three times in a row: damage on everyone, five blobs, a spread and a stack, and then his two arms.", "Slaughtersheds"),
        Name("blob", "A lump of flesh he throws onto the floor. It bursts a little later, in a big circle.", "blobs"),
        Name("big corner", "Of the two corners beside him, the one without a blob next to it. There's room for the spread."),
        Name("small corner", "Of the two corners beside him, the one with a blob next to it. There's just enough room for the stack."),
        Name("dragon head", "One of his arms, grown back with a dragon's head on it. It bites the whole half of the arena it's on.", "dragon heads", "head", "heads"),
        Name("hand", "One of his arms, grown back with claws. It throws everyone far away from it.", "hands"),
        Name("Refreshing Overkill", "His last cast. The party has to have him down to his last hit point before it's over."),
        Name("The Fixer", "Damage on everyone. As his very last cast it kills everyone."),
    ];

    // -- The pattern --

    private static float From(int round) => M12sSlaughtershed.Rounds[round];
    private static float HitsAt(int round) => From(round) + M12sSlaughtershed.Hits;
    private static float BurstsAt(int round) => From(round) + M12sSlaughtershed.Bursts;
    private float ArmAt(int round, bool second) => From(round) + (second ? M12sSlaughtershed.SecondArm : M12sSlaughtershed.FirstArm) + (HasHands(round) ? FistHits : HeadBites);
    private static int RoundAt(float time) => Math.Max(0, Enumerable.Range(0, 3).LastOrDefault(r => From(r) <= time));
    private static bool IsSecond(int round, float time) => time - From(round) > 23f;

    private bool HasHands(int round) => Rolls.SlaughtershedArms(round).FistsFirst;
    private bool IsWest(int round, bool second) => Rolls.SlaughtershedArms(round).WestFirst != second;
    private bool SmallIsWest(int round) => Rolls.SlaughtershedOrb(round) == Direction.W;
    private static string Side(bool west) => west ? "west" : "east";
    private static float Sign(bool west) => west ? -1f : 1f;
    private string CornerOf(int round, bool small) => $"north{Side(SmallIsWest(round) == small)}";

    private SlaughtershedMarks MarksOf(int round) => SlaughtershedMarks.Among(Rolls, round, Living(From(round) + M12sSlaughtershed.Marks));
    private bool Spreads(PartyRole role, int round) => MarksOf(round).Spread.Contains(role);
    private string MarkerOf(PartyRole role, int round) => Spreads(role, round) ? "spread" : "stack";
    private string Arm(int round) => HasHands(round) ? "hand" : "head";
    private string ArmKind(int round) => HasHands(round) ? "hand" : "dragon head";

    // The spread stands in a square with one of the four right in the corner.
    private string PlaceOf(PartyRole role, int round)
    {
        var small = !Spreads(role, round);
        var (corner, side) = (CornerOf(round, small), Side(SmallIsWest(round) == small));
        if (small) return $"right in the {corner} corner";
        var spot = SpotOf(role, HitsAt(round));
        var (toSide, toNorth) = (Geometry.FloorHalfWidth - MathF.Abs(spot.X), Geometry.FloorHalfDepth - MathF.Abs(spot.Y));
        var place = (toSide < 3f, toNorth < 3f) switch
        {
            (true, true) => $"right in the {corner} corner",
            (false, true) => $"at the north edge, about 8 yalms {Side(side == "east")} of the corner",
            (true, false) => $"at the {side} edge, about 8 yalms south of the corner",
            _ => "diagonally in from the corner, about 8 yalms from both edges",
        };
        return Ground(spot) is var mark && mark.Contains("waymark") ? $"{place}, {mark}" : place;
    }

    private static string Set(string place) => place.Contains(',') ? $"{place}," : place;

    private string InFront(bool west)
    {
        var spot = InFrontOf(west);
        var near = placed.OrderBy(w => Vector2.Distance(new(w.X, w.Z), spot)).FirstOrDefault(w => Vector2.Distance(new(w.X, w.Z), spot) < 6f);
        return near is null ? Ground(spot) : $"a few steps {TrueDir(spot - new Vector2(near.X, near.Z))} of waymark {MarkName(near.Slot)}";
    }

    private string MiddleLine
        => new[] { WaymarkSlot.A, WaymarkSlot.C }.All(slot => placed.Any(w => w.Slot == slot && MathF.Abs(w.X) < 1f)) ? "the line from waymark A to waymark C" : "the line from him straight through the middle";

    private IEnumerable<Vector2> Blobs(int round) => AlwaysThere.Append(TheFifth with { X = TheFifth.X * Sign(SmallIsWest(round)) });
    private static Vector2 HandAt(bool west) => new(M12sSlaughtershed.Fist(west).X, M12sSlaughtershed.Fist(west).Z);

    // In front of a hand, for someone it throws.
    private Vector2 InFrontOf(bool west) => (Played.Region switch { M12sRegion.Na => new Vector2(13.3f, -10f), M12sRegion.Eu => new Vector2(13f, -9.9f), _ => new Vector2(12.3f, -8.9f) }) * new Vector2(Sign(west), 1f);

    // -- What happened --

    protected override void Describe()
    {
        for (var i = 0; i < 3; i++)
        {
            var round = i;
            var name = $"Slaughtershed {round + 1}";
            Fact(name, r => $"the {MarkerOf(r, round)}, {CornerOf(round, small: !Spreads(r, round))}");
            Fact($"{name}, arms", $"{(HasHands(round) ? "hands" : "dragon heads")}, {Side(IsWest(round, false))} first");
            Step($"{name}: corners", HitsAt(round), $"The spread {CornerOf(round, small: false)} and the stack {CornerOf(round, small: true)}. Right after that the blobs burst.", r => CornerResult(r, round));
            foreach (var second in new[] { false, true })
                Step($"{name}: {Side(IsWest(round, second))} {Arm(round)}", ArmAt(round, second), HasHands(round) ? "It throws everyone away from it." : $"It bites the {Side(IsWest(round, second))} half.", r => ArmResult(r, round, second));
            DrawRound(round);
        }
        if (Pull.HitsOf(ActionId.TheFixerEnrage).FirstOrDefault() is { } fixer)
            Step("The Fixer", fixer.Time, "He had too much HP left for Refreshing Overkill.", _ => "It killed everyone.");
        else
            Step("Refreshing Overkill", M12sSlaughtershed.OverkillEnds, "His last cast. He has to be down to his last hit point before it's over.",
                r => Pull.HitsOf(ActionId.RefreshingOverkillEnrage).Any() ? "He wasn't beaten in time." : $"He was beaten. {You(r)} {Was(r)} still alive.");
        Draw(new MapMark(MarkKind.Diamond, From(0) - 20f, Pull.End, new Vector2(0f, -14f), White) { Label = "Lindwurm" });
    }

    private string CornerResult(PartyRole role, int round)
    {
        var on = Around(HitsAt(round), Circles).Where(h => h.Hits.Contains(role)).ToList();
        var burst = Around(BurstsAt(round), ActionId.Burst).Any(h => h.Hits.Contains(role)) ? $" A blob burst on {Them(role)}." : "";
        return (on switch
        {
            [] => $"Neither the spread nor the stack hit {You(role)}.",
            [{ ActionId: ActionId.SlaughtershedStack } stack] => $"{You(role)} {Was(role)} in the stack, with {Count(stack.Hits.Count)} in it.",
            [_] => $"{You(role)} took the spread alone.",
            _ => $"{You(role)} {Was(role)} hit by {Count(on.Count)} at once.",
        }) + burst;
    }

    private string ArmResult(PartyRole role, int round, bool second)
    {
        var hit = Around(ArmAt(round, second), HasHands(round) ? ActionId.RaptorKnuckles : ActionId.SerpentineScourge).Any(h => h.Hits.Contains(role));
        if (!HasHands(round)) return hit ? $"It bit {You(role)}." : $"{You(role)} {Was(role)} on the other side.";
        return !hit ? $"It didn't reach {You(role)}." : IsImmune(role, ArmAt(round, second)) ? $"{You(role)} couldn't be thrown." : $"It threw {You(role)} from {Ground(At(role, ArmAt(round, second) + FliesAfter))}.";
    }

    private void DrawRound(int round)
    {
        var at = From(round);
        foreach (var blob in Blobs(round))
        {
            Circle(at + 6f, BurstsAt(round), blob, 1.6f, Red, filled: true);
            Circle(at + CirclesShow, BurstsAt(round), blob, BurstReach, Orange);
        }
        var marks = MarksOf(round);
        foreach (var role in marks.Spread)
        {
            Tag(at + M12sSlaughtershed.Marks, HitsAt(round) + 0.4f, role, Yellow, "spread");
            Circle(HitsAt(round) - 1.5f, HitsAt(round), role, 6f, Yellow);
        }
        if (marks.Stack is { } holder)
        {
            Tag(at + M12sSlaughtershed.Marks, HitsAt(round) + 0.4f, holder, Blue, "stack");
            Circle(HitsAt(round) - 1.5f, HitsAt(round), holder, 6f, Blue);
        }
        foreach (var second in new[] { false, true })
        {
            var west = IsWest(round, second);
            var label = $"{(second ? "2nd" : "1st")} {Arm(round)}";
            var (from, until) = (at + GrownBy, ArmAt(round, second));
            if (HasHands(round)) Circle(from, until, HandAt(west), 2f, White, label);
            else Circle(from, until, new Vector2(7f * Sign(west), -13f), 2f, White, label);
            if (!HasHands(round)) Draw(Half(west, Orange, from: second ? ArmAt(round, false) : from, until: until, filled: false));
        }
    }

    private static MapMark Half(bool west, uint color, float from = 0f, float until = 0f, bool filled = true)
        => new(MarkKind.Rect, from, until, new Vector2(10f * Sign(west), -Geometry.FloorHalfDepth), color) { Angle = 0f, Width = 20f, Size = 2f * Geometry.FloorHalfDepth, Filled = filled };

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.SlaughtershedSpread => Yellow,
        ActionId.SlaughtershedStack => Blue,
        ActionId.Burst or ActionId.SerpentineScourge => Orange,
        _ => null,
    };

    // -- What went wrong --

    protected override Finding? Fell(Failure f) => ThrownOff(f) ?? OverTheEdge(f);

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(ActionId.RefreshingOverkillEnrage))
            return Blame(f.HitTime, [], "Lindwurm wasn't beaten in time.", "He has to be down to his last hit point when the cast bar for Refreshing Overkill is full. He had more than that left, and then it kills everyone.");
        if (f.Is(ActionId.TheFixerEnrage))
            return Blame(f.HitTime, [], "Lindwurm had too much HP left after the third Slaughtershed.", "With about 15% or more left he skips Refreshing Overkill and casts The Fixer. Nobody lives through that one.");
        if (f.Is(ActionId.SlaughtershedStack) && f.Hits.Count == 0) return NotInTheStack(f);
        if (f.Is(Circles)) return InTwoAtOnce(f) ?? (f.Is(ActionId.SlaughtershedStack) ? TooFew(f) : null);
        if (f.Is(ActionId.Burst)) return InABurst(f);
        return f.Is(ActionId.SerpentineScourge) ? Bitten(f) : null;
    }

    private Finding? InTwoAtOnce(Failure f)
    {
        var round = RoundAt(f.HitTime);
        var circles = Around(f.HitTime, Circles).Where(h => h.Aimed is not null).ToList();
        IReadOnlyList<PartyRole> Over(PartyRole victim, Func<PartyRole, Vector2> p) => circles.Where(h => Vector2.Distance(p(h.Aimed!.Value), p(victim)) <= h.Radius + Edge).Select(h => h.Aimed!.Value).ToList();
        var by = WhoseFault(f.HitTime, circles.Select(h => h.Aimed!.Value).Concat(f.Victims), p => f.Victims.Any(v => Over(v, p).Count > 1));
        if (by.Count == 0) return null;
        var wrong = by.Where(r => InTheOtherCorner(r, f.HitTime)).ToList();
        var twice = $"{You(f.Victims)} {Was(f.Victims)} hit by two at once, and the second one kills.";
        if (wrong.Count == by.Count && by.All(r => Spreads(r, round) == Spreads(by[0], round)))
            return Blame(f.HitTime, by, InTheWrongCorner(by, round), $"That one was for the {(Spreads(by[0], round) ? "stack" : "spread")}. {twice}", by.Select(r => CornerMove(r, round, f.HitTime)));
        var near = f.Victims.SelectMany(v => Over(v, r => At(r, f.HitTime))).Concat(f.Victims).Except(by).OrderBy(r => Apart(by[0], r, f.HitTime)).Cast<PartyRole?>().FirstOrDefault();
        return Blame(f.HitTime, by, near is { } other ? $"{You(by)} {Was(by)} too close to {You(other)} for the {MarkerOf(by[0], round)}." : $"{You(by)} {Was(by)} too close to each other for the {MarkerOf(by[0], round)}.",
            $"It reaches {Yalms(f.Hit.Radius)} around {(Spreads(by[0], round) ? "each of the four who have it" : "whoever has it")}. {twice}", by.Select(r => CornerMove(r, round, f.HitTime)));
    }

    // The others lived, so no hit goes with it.
    private Finding NotInTheStack(Failure f)
    {
        var (by, at) = (f.Victims, HitsAt(RoundAt(f.Time)));
        var inIt = Around(at, ActionId.SlaughtershedStack).SelectMany(h => h.Hits).Distinct().Count();
        return Blame(at, by, by.All(r => InTheOtherCorner(r, at)) ? InTheWrongCorner(by, RoundAt(f.Time)) : $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack.",
            $"Everyone without the spread shares the stack. Only {Count(inIt)} did, and whoever is missing from it dies.", by.Select(r => CornerMove(r, RoundAt(f.Time), at)));
    }

    private Finding? TooFew(Failure f)
    {
        if (f.Hit.Aimed is not { } holder) return null;
        var (by, dead) = Short(f.Hit, holder, InAStack);
        if (dead.Count > 0) return Follows(dead, "That left too few people for the stack, which needs three.");
        if (by.Count == 0) by = Living(f.HitTime).Where(r => !Spreads(r, RoundAt(f.HitTime)) && !f.Hit.Hits.Contains(r)).ToList();
        if (by.Count == 0) return null;
        var what = by.All(r => InTheOtherCorner(r, f.HitTime)) ? InTheWrongCorner(by, RoundAt(f.HitTime))
            : by.Contains(holder) ? $"{You(by)} had the stack and {Verb(by, "weren't", "wasn't")} with {Their(by)} group."
            : by.All(r => LeftEarly(r, f.HitTime)) ? $"{You(by)} left before the stack had hit."
            : by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} still on {Their(by)} way when the stack hit."
            : $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack.";
        return Blame(f.HitTime, by, what, $"It needs {InAStack} people and got {f.Hit.Hits.Count}.", by.Select(r => CornerMove(r, RoundAt(f.HitTime), f.HitTime)));
    }

    private bool InTheOtherCorner(PartyRole role, float time)
        => At(role, time) is var at && at.X * SpotOf(role, time).X < 0f && MathF.Abs(at.X) > 9f && at.Y < -3f;

    private string InTheWrongCorner(IReadOnlyList<PartyRole> by, int round)
        => Spreads(by[0], round) ? $"{You(by)} had the spread and {Was(by)} in the small corner."
            : $"{You(by)} {(by.Contains(MarksOf(round).Stack ?? by[0]) && by.Count == 1 ? "had the stack" : "didn't have the spread")} and {Was(by)} in the big corner.";

    private Corner CornerSlip(PartyRole role, float time)
        => InTheOtherCorner(role, time) ? Corner.Other : LeftTheCorner(role, time) ? Corner.LeftEarly : OnTheWay(role, time) ? Corner.Late : Off(role, time) < 4.5f ? Corner.NotFarIn : Corner.Elsewhere;

    // Out of the blobs in the corner that was theirs, and then no longer.
    private bool LeftTheCorner(PartyRole role, float time)
    {
        var bursts = Blobs(RoundAt(time)).ToList();
        bool IsSafe(Vector2 at) => Vector2.Distance(at, SpotOf(role, time)) < 5f && bursts.All(b => Vector2.Distance(at, b) > BurstReach);
        return LeftEarly(role, time) || !IsSafe(At(role, time)) && WasThere(role, time, JustBefore, IsSafe);
    }

    private Finding? InABurst(Failure f)
    {
        var round = RoundAt(f.HitTime);
        var bursts = Around(f.HitTime, ActionId.Burst);
        var by = f.Victims.Where(v => !bursts.Any(h => h.Covers(SpotOf(v, f.HitTime)))).ToList();
        if (by.Count == 0) return null;
        var slips = by.Select(r => CornerSlip(r, f.HitTime)).Distinct().ToList();
        var corner = CornerOf(round, small: !Spreads(by[0], round));
        var together = by.All(r => Spreads(r, round) == Spreads(by[0], round));
        var what = slips.Count > 1 || !together ? $"{You(by)} stood where a blob burst." : slips[0] switch
        {
            Corner.Other => InTheWrongCorner(by, round),
            Corner.LeftEarly => $"{You(by)} left the {corner} corner before the blobs had burst.",
            Corner.Late => $"{You(by)} {Was(by)} still on {Their(by)} way to the {corner} corner when the blobs burst.",
            Corner.NotFarIn => $"{You(by)} {Verb(by, "weren't", "wasn't")} far enough into the {corner} corner when the blobs burst.",
            _ => $"{You(by)} {Was(by)} {Set(Ground(At(by[0], f.HitTime)))} when the blobs burst.",
        };
        return Blame(f.HitTime, by, what, $"Each of them reaches {Yalms(BurstReach)}, and only the two corners beside him are out of it.", by.Select(r => CornerMove(r, round, f.HitTime, byABlob: true)));
    }

    private Finding? Bitten(Failure f)
    {
        var round = RoundAt(f.HitTime);
        var second = IsSecond(round, f.HitTime);
        var west = IsWest(round, second);
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        if (by.Count == 0) return null;
        var slips = by.Select(r => BiteSlip(r, f.HitTime, second)).Distinct().ToList();
        var what = slips.Count > 1 ? $"{You(by)} {Was(by)} on the {Side(west)} side when the {Side(west)} head bit." : slips[0] switch
        {
            Bite.TooSoon => $"{You(by)} stepped over to the {Side(west)} side before the {Side(west)} head had bitten.",
            Bite.Late => $"{You(by)} {Was(by)} still on {Their(by)} way to the {Side(!west)} side when the {Side(west)} head bit.",
            _ => second ? $"{You(by)} stayed on the {Side(west)} side after the first head had bitten." : $"{You(by)} waited on the {Side(west)} side, and the {Side(west)} head was the first one.",
        };
        return Blame(f.HitTime, by, what, "A dragon head bites everything on its own half of the arena.", by.Select(r => HeadMove(r, round, second, BiteSlip(r, f.HitTime, second), At(r, f.HitTime))));
    }

    // Someone who misread the order crossed long before the first one bites.
    private Bite BiteSlip(PartyRole role, float time, bool second)
        => WasThere(role, time, JustBefore, at => at.X * SpotOf(role, time).X > 0f && MathF.Abs(at.X) > 0.5f) ? Bite.TooSoon : !second && OnTheWay(role, time) || second && IsCrossing(role, time) ? Bite.Late : Bite.WrongSide;

    private bool IsCrossing(PartyRole role, float time) => MathF.Abs(At(role, time - 0.4f).X) - MathF.Abs(At(role, time).X) > 1f;
    private bool WasThere(PartyRole role, float time, float before, Func<Vector2, bool> there) => Enumerable.Range(1, (int)(before / 0.2f)).Any(i => there(At(role, time - i * 0.2f)));

    // -- Thrown --

    private bool IsImmune(PartyRole role, float time) => Immunities.Any(id => Has(role, id, time));
    private ushort? PressedBefore(PartyRole role, float time)
        => Pull.Statuses.LastOrDefault(s => s.Role == role && Immunities.Contains(s.StatusId) && s.Stacks > 0 && s.Time < time && time - s.Time < 15f)?.StatusId;

    private static Vector2 LandsFrom(Vector2 at, bool west) => Landing(at, HandAt(west), ThrownFor);
    private static bool IsOnTheFloor(Vector2 at) => MathF.Abs(at.X) < Geometry.FloorHalfWidth && MathF.Abs(at.Y) < Geometry.FloorHalfDepth;

    // The edge they fly over first.
    private static string EdgeOnTheWay(Vector2 at, Vector2 lands)
    {
        var way = lands - at;
        var (x, y) = ((Geometry.FloorHalfWidth * MathF.Sign(way.X) - at.X) / way.X, (Geometry.FloorHalfDepth * MathF.Sign(way.Y) - at.Y) / way.Y);
        return (float.IsNaN(y) || x < y) ? Side(way.X < 0f) : way.Y < 0f ? "north" : "south";
    }

    private Finding? ThrownOff(Failure f)
    {
        var push = Pull.HitsOf(ActionId.RaptorKnuckles).LastOrDefault(h => h.Time < f.Time && f.Time - h.Time < InTheAir && f.Victims.Any(h.Hits.Contains));
        if (push is null) return null;
        var round = RoundAt(push.Time);
        var second = IsSecond(round, push.Time);
        var west = IsWest(round, second);
        Vector2 From(PartyRole role) => At(role, push.Time + FliesAfter);
        var by = f.Victims.Where(v => !IsImmune(v, push.Time) && !IsOnTheFloor(LandsFrom(From(v), west))).ToList();
        if (by.Count == 0) return null;
        var slips = by.Select(r => ThrowSlip(r, round, second, push.Time)).Distinct().ToList();
        var hand = $"the {Side(west)} hand";
        var what = slips.Count > 1 ? $"{You(by)} {Was(by)} in the wrong place for {hand}, and it threw {Them(by)} off." : slips[0] switch
        {
            Throw.WrongCorner => $"{You(by)} {Was(by)} on the {Side(!west)} side, and {hand} came first.",
            Throw.Late => $"{You(by)} {Was(by)} still on {Their(by)} way to {hand} when it hit.",
            Throw.StayedThere => $"{You(by)} stayed where the first hand had thrown {Them(by)}.",
            Throw.RanOut => $"{Your(by)} {Natives.Data.StatusName(PressedBefore(by[0], push.Time)!.Value)} was over before {hand} hit.",
            Throw.BadLine => $"{You(by)} {Was(by)} on the wrong side of {hand} when it hit.",
            _ => $"{You(by)} {Was(by)} too far away from {hand} when it hit.",
        };
        var at = From(by[0]);
        return Blame(push.Time, by, what, $"It throws everyone {Yalms(ThrownFor)} straight away from it, and from there that's over the {EdgeOnTheWay(at, LandsFrom(at, west))} edge.", by.Select(r => HandMove(r, round, second, ThrowSlip(r, round, second, push.Time), From(r))));
    }

    private Throw ThrowSlip(PartyRole role, int round, bool second, float time)
    {
        var west = IsWest(round, second);
        var at = At(role, time + FliesAfter);
        if (PressedBefore(role, time) is not null) return Throw.RanOut;
        if (second && Vector2.Distance(at, At(role, ArmAt(round, false) + 2f)) < 3f) return Throw.StayedThere;
        if (!second && at.X * Sign(west) < -4f) return Throw.WrongCorner;
        if (Vector2.Distance(At(role, time - 0.4f), InFrontOf(west)) - Vector2.Distance(at, InFrontOf(west)) > 1.5f) return Throw.Late;
        return Vector2.Distance(at, HandAt(west)) > OnTheHand ? Throw.TooFar : Throw.BadLine;
    }

    // -- What to do instead --

    private string CornersRule(int round)
        => $"Five blobs land on the floor, and four of them are always in the same places. The fifth lands next to one of the two corners beside him, this time the {CornerOf(round, small: true)} one. That's the small corner, and the stack goes there. The other one is the big corner, and the spread goes there, in a square: tanks and melee take the two places closer to him, healers and ranged the two at the {Side(!SmallIsWest(round))} edge. The Main Tank, Healer 1, Melee 1 and Ranged 1 are the ones in the north.";

    private Fix CornerMove(PartyRole role, int round, float time, bool byABlob = false)
    {
        var (spread, holder) = (Spreads(role, round), MarksOf(round).Stack == role);
        var (spot, at) = (SpotOf(role, HitsAt(round)), At(role, time));
        var (place, corner) = (PlaceOf(role, round), CornerOf(round, small: !spread));
        var slip = CornerSlip(role, time);
        NoteKind(role, slip);
        const string wait = "Stay until the blobs have burst. That's a moment after the spread and the stack have hit.";
        var signal = spread || holder ? "as soon as you see your marker" : "as soon as the markers show";
        var had = spread ? "You had the spread, so yours was the big corner" : $"You {(holder ? "had the stack" : "didn't have the spread")}, so yours was the small corner";
        var fix = slip switch
        {
            Corner.LeftEarly when !byABlob => $"You were already in your place and left it too soon. Stay {Set(place)} until the blobs have burst. That's a moment after the spread and the stack have hit.",
            Corner.LeftEarly => $"You were in the correct corner. The spread and the stack hit first, and the blobs burst right after that. Stay {Set(place)} until they have, and only then go on to his arms.",
            Corner.Late => $"You were on your way to the correct corner. Set off {signal}, and be there by the time the orange circles show around the blobs. Your place is {place}. {wait}",
            Corner.NotFarIn when !spread => $"You were in the correct corner. Go farther in, until there's only a step left to both edges. The blob next to it reaches almost all the way into the corner. {wait}",
            Corner.NotFarIn => $"You were in the correct corner. Go a little farther {TrueDir(spot - at)}. Your place is {place}. The blobs don't reach you there, and neither do the others with the spread. {wait}",
            _ => $"{had}, the {corner} one. Go there {signal}. Your place is {place}{(spread ? "" : ", with only a step left to both edges, together with the other three who don't have the spread")}. {wait}",
        };
        var others = spread ? MarksOf(round).Spread.Where(r => r != role).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(r, HitsAt(round)), Yellow) { Size = 0.8f }) : [];
        return Do(role, HitsAt(round), fix, CornersRule(round)) with
        {
            Pictures = [WholeFloor(spread ? "The big corner" : "The small corner", $"The orange circles show how far the blobs reach.{(spread ? " The small yellow ones are the other three with the spread." : "")} You were at the X.", spot,
                Blobs(round).Select(b => new MapMark(MarkKind.Circle, 0f, 0f, b, Orange) { Size = BurstReach, Filled = true }), others, [BigX(at)])],
        };
    }

    private const string OrderRule = "While you're in your corner, his arms grow back one after the other. Both are always the same kind, and they attack in the order they grew. If you missed which one came first, look up at him again: the one that's still growing is the second.";

    private string BesideTheMiddle(PartyRole role, bool west, int round)
        => $"two or three steps {Side(west)} of {MiddleLine}{(MathF.Abs(SpotOf(role, ArmAt(round, false)).Y) > 1.5f ? ", a little north of the middle" : "")}";

    private Fix HeadMove(PartyRole role, int round, bool second, Bite slip, Vector2 at)
    {
        NoteKind(role, slip);
        var (first, other) = (IsWest(round, false), IsWest(round, true));
        var (waits, then) = (SpotOf(role, ArmAt(round, false)), SpotOf(role, ArmAt(round, true)));
        var over = $"As soon as the {Side(first)} head has bitten, step over that line to the {Side(first)} side. The {Side(other)} head bites next.";
        var fix = (second, slip) switch
        {
            (true, Bite.TooSoon) => $"You were on the correct side. Stay on the {Side(first)} side until the {Side(other)} head has bitten too.",
            (true, Bite.Late) => $"You were going to the correct side. Set off the moment the {Side(first)} head has bitten, and wait close to the middle before that, so it's only a few steps: {BesideTheMiddle(role, other, round)}.",
            (true, _) => $"You were right for the first head. As soon as it has bitten, step over {MiddleLine}, to the {Side(first)} side, where it just bit. The {Side(other)} head bites the half you were on.",
            (_, Bite.TooSoon) => $"You were on the correct side. Stay there until you see the {Side(first)} head bite, and only then step over to the {Side(first)} side. It's just a few steps, and the {Side(other)} head takes a while.",
            (_, Bite.Late) => $"You were going to the correct side. Leave your corner as soon as the blobs have burst, and stop {BesideTheMiddle(role, other, round)}. {over}",
            _ => $"The {Side(first)} head grew first, so it bit first. When the blobs have burst, go to the other side of the middle, {BesideTheMiddle(role, other, round)}. {over}",
        };
        return Do(role, ArmAt(round, second), fix, OrderRule) with
        {
            Pictures =
            [
                WholeFloor($"First the {Side(first)} head", second ? "This one was fine." : "You were at the X.", waits, [Half(first, Orange)], second ? [] : [BigX(at)]),
                WholeFloor($"Then the {Side(other)} head", second ? "You were at the X." : "Step over once the first one has bitten.", then, [Half(other, Orange)], StepFrom(waits, then), second ? [BigX(at)] : []),
            ],
        };
    }

    private const string HandsRule = "A hand throws you straight away from it, most of the way across the arena. So stand close to it, on the side toward the middle, and you land on the other side with a few steps to spare. From the middle you'd fly off. Arm's Length or Surecast holds you in place for both hands, if you press it right before the first one hits.";

    private Fix HandMove(PartyRole role, int round, bool second, Throw slip, Vector2 at)
    {
        NoteKind(role, slip);
        var (first, other) = (IsWest(round, false), IsWest(round, true));
        var (start, then) = (InFrontOf(first), InFrontOf(other));
        var lands = LandsFrom(start, first);
        var next = $"You land near the {Side(other)} edge. From there go right up in front of the {Side(other)} hand, {InFront(other)}, and it throws you back.";
        var fix = (second, slip) switch
        {
            (true, Throw.RanOut) when IsImmune(role, ArmAt(round, false)) => $"You had it up for the first hand. Press it a little later, right before that one hits, and it lasts for both. If it's over by the second one, go in front of that hand like everyone else: {InFront(other)}.",
            (true, Throw.RanOut) => $"You pressed it too early. Wait with it until right before the {Side(first)} hand hits, and it lasts for both. Without it, go in front of the {Side(other)} hand too: {InFront(other)}.",
            (_, Throw.RanOut) => $"You pressed it too early. Wait with it until right before the {Side(first)} hand hits, and it lasts for both. Without it, go right in front of the hand: {InFront(first)}. {next}",
            (true, Throw.StayedThere) => $"You landed on the correct side. Don't stop there: go straight up in front of the {Side(other)} hand, {InFront(other)}. From there it throws you back across the arena.",
            (true, Throw.Late) => $"You were going to the right place. Set off as soon as you've landed, and be in front of the {Side(other)} hand, {InFront(other)}, before it hits. It throws you back across the arena.",
            (true, Throw.BadLine) => $"You were close enough to the {Side(other)} hand. Stand on the side of it that faces the middle, {InFront(other)}, so it throws you back across the arena.",
            (true, _) => $"When you've landed, go all the way up in front of the {Side(other)} hand, {InFront(other)}. It throws you back across the arena, and the closer you are to it, the more room there is behind you.",
            (_, Throw.WrongCorner) => $"The {Side(first)} hand grew first, so it hit first. When the blobs have burst, run over to that side, with Sprint if you have it, and stop right in front of it: {InFront(first)}. {next}",
            (_, Throw.Late) => $"You were going to the right place. Leave your corner as soon as the blobs have burst, with Sprint if you have to cross the arena, and stop right in front of the {Side(first)} hand: {InFront(first)}. {next}",
            (_, Throw.BadLine) => $"You were close enough to the {Side(first)} hand. Stand on the side of it that faces the middle, {InFront(first)}, so it throws you across the arena. {next}",
            _ => $"The {Side(first)} hand came first. When the blobs have burst, go right in front of it: {InFront(first)}. The closer you are to it, the more room there is behind you. {next}",
        };
        return (Do(role, ArmAt(round, second), fix, $"{OrderRule} {HandsRule}") with { Where = second ? then : start }) with
        {
            Pictures =
            [
                WholeFloor($"First the {Side(first)} hand", second ? "It throws you along the green arrow." : "It throws you along the green arrow. You were at the X.", start, ThrowsYou(first, start), second ? [] : Threw(first, at)),
                WholeFloor($"Then the {Side(other)} hand", second ? "Go up to it from where you landed. You were at the X." : "Go up to it from where you landed.", then, StepFrom(lands, then), ThrowsYou(other, null), second ? Threw(other, at) : []),
            ],
        };
    }

    private static IEnumerable<MapMark> ThrowsYou(bool west, Vector2? from)
    {
        yield return new MapMark(MarkKind.Circle, 0f, 0f, HandAt(west), White) { Size = 2f, Filled = true, Label = "hand" };
        if (from is { } at) yield return new MapMark(MarkKind.Arrow, 0f, 0f, at, Green) { To = LandsFrom(at, west) };
    }

    private static IEnumerable<MapMark> Threw(bool west, Vector2 at) => [new MapMark(MarkKind.Arrow, 0f, 0f, at, Red) { To = LandsFrom(at, west) }, BigX(at)];
}

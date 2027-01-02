using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P5Exaflares;

// A set of Exaflares, on its own or as a part of the phase.
public abstract class UcobExaflareReview(Pull pull, string region, float zero) : UcobReview(pull, region, zero)
{
    private const float HalfALane = 4f, OnTheBorder = 2.2f, LongEnough = 1.6f;

    protected static readonly IReadOnlyList<ReviewName> ExaflareNames =
    [
        Name("Exaflares", "Rows of explosions, 6 yalms around each. They roll across the arena in a straight line, and they kill.", "Exaflare"),
        Name("lanes", "Six strips side by side, 8 yalms from the middle of one to the middle of the next. All six roll the same way.", "lane"),
        Name("arrows", "They show where a lane starts and which way it rolls. They light up two at a time.", "arrow"),
    ];

    // `starts`: the set's own clock on the pull's.
    protected void DescribeSet(UcobP5ExaflaresState set, float starts, string name)
    {
        for (var pair = 0; pair < UcobP5ExaflaresState.PairCount; pair++)
        {
            var at = starts + set.Lines[pair * 2].TelegraphAt + UcobP5ExaflaresState.TelegraphSeconds;
            Step($"{name}, {Nth(pair)} two", at, $"The {Nth(pair)} two lanes start to burn, rolling {TrueDir(Flat(set.Travel))}.", r => $"{You(r)} {Was(r)} {Ground(At(r, at))}, in {LaneInWords(set, At(r, at))}.");
        }
        foreach (var line in set.Lines)
        {
            Arrow(starts + line.TelegraphAt, starts + line.Hits[0].Time, Flat(line.Start), Flat(line.Start + set.Travel * 5f), Orange);
            foreach (var hit in line.Hits) Circle(starts + hit.Time - 0.5f, starts + hit.Time + 0.5f, Flat(hit.Position), UcobP5ExaflaresState.HitRadius, Orange);
        }
    }

    private static float Across(UcobP5ExaflaresState set, Vector2 at) => Vector2.Dot(at, Flat(set.Lateral));
    private static float LaneOf(UcobP5ExaflaresState set, Vector2 at) => UcobP5ExaflaresState.LaneOffsets.MinBy(o => MathF.Abs(o - Across(set, at)));
    private static int PairOf(UcobP5ExaflaresState set, float lane) => set.LaneOrder.ToList().IndexOf(lane) / 2;
    private static string LaneInWords(UcobP5ExaflaresState set, Vector2 at) => $"one of the {Nth(PairOf(set, LaneOf(set, at)))} two lanes";

    // `next`: what he casts after the set, and where to go for it.
    protected Finding? Rolled(Failure f, UcobP5ExaflaresState set, float starts, string next)
    {
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        var who = by.Count > 0 ? by[0] : f.Victim;
        var (at, before) = (At(who, f.HitTime), At(who, f.HitTime - LongEnough));
        var hits = LaneOf(set, f.Hit.Centre);
        var (lane, last) = (LaneOf(set, at), LaneOf(set, before));
        var pair = PairOf(set, hits);
        var border = MathF.Abs(Across(set, at) - lane) > OnTheBorder || lane != hits;
        var (what, first) = border && last != hits && last != lane ? ($"{You(who)} stopped halfway between two lanes.", "Go all the way over, to the middle of the lane that has burned. ")
            : border ? ($"{You(who)} stood on the border between two lanes.", "Move off the border: stand in the middle of a lane. ")
            : last != hits ? ($"{You(who)} went over into a lane before the Exaflares had rolled past there.", "Going over was right, just wait until an explosion has gone off right beside you. ")
            : pair == 0 ? ($"{You(who)} stood in one of the first two lanes with an arrow.", "As soon as the first two arrows light up, get out of those two lanes. ")
            : ($"{You(who)} stayed in {Their(who)} lane too long.", "Waiting there was fine, but leave as soon as a lane next to you has burned. ");
        return Blame(f.HitTime, [who], what, "Each explosion reaches 6 yalms, which is more than half of the next lane.", RollMove(who, set, starts, f.HitTime, first, next));
    }

    private Fix RollMove(PartyRole role, UcobP5ExaflaresState set, float starts, float at, string first, string next)
    {
        var inner = new[] { -4f, 4f }.OrderByDescending(o => PairOf(set, o)).ToList();
        var (wait, other) = (inner[0], inner[1]);
        var over = UcobP5ExaflaresState.LaneOffsets.Where(o => MathF.Abs(o - wait) == 8f).OrderBy(o => PairOf(set, o)).First();
        string Side(float offset) => TrueDir(Flat(set.Lateral) * offset);
        var waits = PairOf(set, wait);
        var (from, to) = (Flat(set.Lateral) * wait, Flat(set.Lateral) * over);
        var moves = waits == 0 ? "" : PairOf(set, over) < waits ? $" The lane next to it on the {Side(over - wait)} side burned before that, in the {Nth(PairOf(set, over))} two. When an explosion there has gone off right beside you and the next one is farther along, step straight over to the middle of it and stay there." : " When the lanes next to it have burned, step over into the one that burned first.";
        return Do(role, at, $"{first}This set rolled {TrueDir(Flat(set.Travel))}. The two lanes to choose from are the ones next to the middle of the arena, one {Side(wait)} of it and one {Side(other)}. The {Side(wait)} one lit up {(PairOf(set, wait) == PairOf(set, other) ? "at the same time as the other" : "later")}, so wait there, in its middle, about 4 yalms from the middle of the arena.{moves}{(next.Length > 0 ? $" {next}" : "")}",
            "The arrows light up two at a time, and the lanes burn in that order. Every role waits in one of the two lanes next to the middle, and nobody has one of their own. Take the one that lights up later. The very middle of the arena is the border between those two, and there both of them hit you. Nothing comes back, so a lane that has burned is safe for the rest of the set.")
            with { Pictures = waits == 0 ? [] : [WholeFloor("Wait here", "The X is the border, where both lanes reach you.", from, [X(Vector2.Zero)]), WholeFloor("Then over here", "As soon as the explosions have gone past you there.", to, StepFrom(from, to))] };
    }
}

public sealed class UcobP5ExaflaresOnlyReview(Pull pull, UcobP5ExaflaresState set) : UcobExaflareReview(pull, "", 0f)
{
    protected override IReadOnlyList<ReviewName> Names => ExaflareNames;
    protected override void Describe() => DescribeSet(set, 0f, "Exaflares");
    protected override Finding? ExplainPhase(Failure f) => f.Is(ActionId.ExaflareFirst, ActionId.ExaflareRest) ? Rolled(f, set, 0f, "") : null;
}

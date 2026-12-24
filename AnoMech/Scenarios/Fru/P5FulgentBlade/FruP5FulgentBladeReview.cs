using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P5FulgentBlade.FruP5FulgentBladeState;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

public interface IFulgentStrat
{
    Vector3 DodgeSpot(int dodge);
    Vector3 AkhMornSpot(PartyRole role);
}

public sealed class FruP5FulgentBladeReview(Pull pull, FruP5FulgentBladeState state, IFulgentStrat strat) : FruReview(pull)
{
    private const int Dodges = 6, AkhMornStack = 4;
    private const float FirstStripsAt = 18.3f, AkhMornAt = 34.47f, DodgesFrom = 13.2f;
    private const float InTheSafeSpot = 4f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Fulgent Blade", "A cast bar on the boss. Six lines appear on the floor, in three pairs that each cross. They light up one pair at a time and send strips rolling across the arena."),
        Name("strip", "Long AoEs that start at a line and roll away from it, one step at a time. Ground that was just hit is safe until the next pair."),
        Name("safe spot", "The open place that the three crossings wrap around, on one side of the arena. No strip starts on it, so the whole party waits there."),
        Name("crossing", "Where the two lines of a pair cross. There are three of them, around the safe spot."),
        Name("Akh Morn", "A cast bar on the boss. It ends in two stacks for four."),
        Name("Pandora", "The boss of this phase."),
    ];

    private static readonly uint[] Strips = [ActionId.PathOfLightFirst, ActionId.PathOfDarknessFirst, ActionId.PathOfLightRest, ActionId.PathOfDarknessRest];
    private static readonly uint[] AkhMorns = [ActionId.AkhMornPandoraLeft, ActionId.AkhMornPandoraRight];

    // When the strips that dodge has to clear hit, and which dodge a hit falls in.
    private static float DodgeAt(int dodge) => HitAt(0, dodge + 1);
    private static int DodgeFor(float time) => Math.Clamp((int)MathF.Ceiling((time - HitAt(0, 0) - 0.1f) / (HitAt(0, 1) - HitAt(0, 0))) - 1, 0, Dodges - 1);

    private Vector2 SafeSpot => Flat(state.Origin);
    private Vector2 Spot(int dodge) => Flat(strat.DodgeSpot(dodge));
    private string Side(int dodge)
    {
        var from = Spot(dodge) - SafeSpot;
        return MathF.Abs(from.X) > MathF.Abs(from.Y) ? from.X > 0f ? "east" : "west" : from.Y > 0f ? "south" : "north";
    }

    // Every pair takes two dodges, away from its crossing and then back toward it, so the second one shows where the crossing is.
    private string CrossingOf(int pair) => Side(pair * 2 + 1);
    private bool StartsRight
    {
        get
        {
            var (ahead, first) = (Spot(3) - SafeSpot, Spot(1) - SafeSpot);
            return Vector2.Dot(first, new Vector2(-ahead.Y, ahead.X)) > 0f;
        }
    }
    private string InView(int pair) => pair == 1 ? "straight ahead" : pair == 0 == StartsRight ? "on your right" : "on your left";
    private static string Pair(int dodge) => $"the {Nth(dodge / 2)} pair";

    private Vector2 Stack(PartyRole role) => Flat(strat.AkhMornSpot(role));
    private IReadOnlyList<PartyRole> StackGroup(PartyRole role) => Everyone.Where(o => o != role && Vector2.Distance(Stack(o), Stack(role)) < 1f).ToList();

    protected override void Describe()
    {
        Fact("Safe spot", Ground(SafeSpot));
        Fact("Order", $"the {CrossingOf(0)} crossing, then the {CrossingOf(1)} one, then the {CrossingOf(2)} one");
        Fact("Akh Morn", r => $"{TrueDir(Stack(r))}, with {You(StackGroup(r))}");

        Step("Safe spot", FirstStripsAt, "The first strips hit, and everyone waits in the safe spot.", r => Vector2.Distance(At(r, FirstStripsAt), SafeSpot) <= InTheSafeSpot ? $"{You(r)} {Was(r)} in it." : $"{You(r)} {Was(r)} {Ground(At(r, FirstStripsAt))}.");
        for (var i = 0; i < Dodges; i++)
        {
            var n = i;
            Step($"Dodge {n + 1}", DodgeAt(n), n % 2 == 0 ? $"A small step away from the {CrossingOf(n / 2)} crossing, to the {Side(n)} side of the safe spot." : $"A small step back toward the {CrossingOf(n / 2)} crossing, onto the ground its strips just hit.",
                r => $"{You(r)} {Was(r)} {(Vector2.Distance(At(r, DodgeAt(n)), Spot(n)) is var off && off <= OnSpot ? "in the right place" : $"{Yalms(off)} from it")}.");
        }
        Step("Akh Morn", AkhMornAt, "Two stacks of 4.", AkhMornResult);
        DrawDodges();
        DrawStrips();
        DrawAkhMorn();
    }

    private string AkhMornResult(PartyRole role)
    {
        var mine = Pull.HitsOf(AkhMorns).Where(h => h.Hits.Contains(role)).ToList();
        return mine.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack.",
            1 => $"{You(role)} {Was(role)} in the {TrueDir(mine[0].Centre)} stack, with {mine[0].Hits.Count} in it.",
            _ => $"{You(role)} {Was(role)} in both stacks.",
        };
    }

    // -- The map --

    private void DrawDodges()
    {
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Vector2.Zero, White) { Label = "Pandora" });
        foreach (var same in Enumerable.Range(0, Dodges).GroupBy(Spot))
            Circle(DodgesFrom, DodgeAt(Dodges - 1), same.Key, 0.9f, Green, string.Join(", ", same.Select(n => n + 1)));
        for (var n = 0; n < Dodges; n++)
            Circle(n == 0 ? DodgesFrom : DodgeAt(n - 1) + 0.05f, DodgeAt(n), Spot(n), 0.9f, Green, filled: true);
    }

    private void DrawStrips()
    {
        for (var group = 0; group < GroupCount; group++)
            for (var seam = 0; seam < SeamsPerGroup; seam++)
                for (var hit = 0; hit < MaxHitCount; hit++)
                    foreach (var light in new[] { true, false })
                    {
                        if (state.Strip(group, seam, light, hit) is not { } strip) continue;
                        var at = HitAt(group, hit);
                        var color = light ? Light : Dark;
                        Rect(at - 1.6f, at, Flat(strip.Position), strip.Rotation, 40f, Step5, color);
                        Arrow(at - 1.6f, at, Flat(strip.Position), Flat(strip.MoveForward(Step5).Position), color);
                    }
    }

    private const float Step5 = FruP5FulgentBladeState.Step;

    private void DrawAkhMorn()
    {
        foreach (var stack in Pull.HitsOf(AkhMorns))
            if (stack.Aimed is { } on) Tag(stack.Time - 0.4f, stack.Time + 0.5f, on, Yellow, "stack");
        foreach (var side in Everyone.GroupBy(Stack))
            Circle(DodgeAt(Dodges - 1) + 0.1f, AkhMornAt + 0.5f, side.Key, 4f, Yellow, string.Join(" ", side.Select(ShortName)));
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.AkhMornPandoraLeft or ActionId.AkhMornPandoraRight => Yellow,
        ActionId.FulgentBlade or ActionId.PandoraAttack or ActionId.PandoraAutoAttack => null,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(Strips)) return InAStrip(f);
        return f.Is(AkhMorns) ? SharedHit(f, AkhMornStack, "Akh Morn", AkhMornMove, AkhMorns) : null;
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    private Fix AkhMornMove(PartyRole role)
    {
        var side = SafeSpot.X * Stack(role).Y - SafeSpot.Y * Stack(role).X > 0f ? "left" : "right";
        return Do(role, AkhMornAt, $"When the last strips hit, leave the safe spot and run to her. She faces the safe spot, so as you run up to her, go right next to her, to the {side} of the mark at the front of her target ring. Stack there with {You(StackGroup(role))}, and stay until both stacks have gone off.",
            $"It's two stacks of four. {Join(Everyone.Where(o => Stack(o) == Stack(PartyRole.MainTank)).ToList().Select(ShortName).ToList())} take one side and the other four take the other. If the two groups are too close together, each stack hits the other one. Her cast bar starts while you're still dodging, so there isn't much time.");
    }

    private Fix SafeSpotMove(PartyRole role)
        => Do(role, FirstStripsAt, $"When the six lines appear, look for the three places where two of them cross. They wrap around one open spot, like a crown. That's the safe spot, {Ground(SafeSpot)} this time. Go there and turn to face the middle crossing, to the {CrossingOf(1)}. Stay there when the first strips hit.",
            "It's always on a cardinal, a little inside the waymark. The first strips start at the lines and roll away, and none of them starts there.");

    private Fix DodgeMove(PartyRole role, int dodge)
    {
        var pair = dodge / 2;
        return Do(role, DodgeAt(dodge), $"From the safe spot, face the middle crossing, to the {CrossingOf(1)}. The {Nth(pair)} pair of lines crosses {InView(pair)}, to the {CrossingOf(pair)}. {(pair == 0 ? "As soon as it lights up" : $"When you've stepped back for the {Nth(pair - 1)} pair and the strips hit again")}, take a small step away from that crossing, to the {Side(pair * 2)}. When its strips hit right next to you, step back toward the crossing, onto the ground they just hit.",
            $"The first pair that lights up is the one on your left or on your right, never the middle one, and from there they go around in order. This time that was {InView(0)}, straight ahead, {InView(2)}. Every pair takes the same two small steps, about a yalm each: away from its crossing, then back toward it.");
    }

    // -- Which mistake it was --

    // The spots are a step apart, so being off by less than a yalm can be the whole mistake.
    private Finding? InAStrip(Failure f)
    {
        var dodge = DodgeFor(f.HitTime);
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        if (by.Count == 0) return null;
        var who = by[0];
        var at = At(who, f.HitTime);
        var near = Enumerable.Range(Math.Max(0, dodge - 1), Math.Min(Dodges, dodge + 2) - Math.Max(0, dodge - 1)).MinBy(n => Vector2.Distance(Spot(n), at));
        var kills = $"A {(f.Is(ActionId.PathOfLightFirst, ActionId.PathOfLightRest) ? "light" : "dark")} strip hit there, and any of them kills.";
        if (f.HitTime < FirstStripsAt + 0.3f)
            return In("Safe spot", Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left the safe spot before the first strips hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to the safe spot when the first strips hit.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} in the safe spot when the first strips hit.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the safe spot when the first strips hit."), kills, by.Select(SafeSpotMove)));
        var (away, where) = (dodge % 2 == 0, at - SafeSpot);
        var what = where.Length() > InTheSafeSpot ? $"{You(by)} {Was(by)} too far out of the safe spot for {Pair(dodge)} of lines."
            : near < dodge ? LateFor(by, dodge, f)
            : near > dodge ? away ? $"{You(by)} stepped back toward the crossing before the strips of {Pair(dodge)} had hit." : $"{You(by)} stepped away for the next pair before the strips had hit."
            : Vector2.Dot(where, Spot(dodge) - SafeSpot) < 0f ? away ? $"{You(by)} stepped the wrong way for {Pair(dodge)} of lines, toward its crossing." : $"{You(by)} stepped the wrong way, instead of back toward the crossing of {Pair(dodge)}."
            : away ? $"{You(by)} didn't step far enough away from the crossing of {Pair(dodge)}." : $"{You(by)} didn't step all the way back toward the crossing of {Pair(dodge)}.";
        return In($"Dodge {dodge + 1}", Blame(f.HitTime, by, what, kills, by.Select(r => DodgeMove(r, dodge))));
    }

    private string LateFor(IReadOnlyList<PartyRole> by, int dodge, Failure f)
    {
        var toward = dodge % 2 == 0 ? $"away from the crossing of {Pair(dodge)}" : $"back toward the crossing of {Pair(dodge)}";
        for (var t = DodgeAt(dodge - 1); t <= f.Time; t += 0.05f)
            if (Vector2.Distance(At(by[0], t), Spot(dodge)) < Vector2.Distance(At(by[0], t), Spot(dodge - 1))) return $"{You(by)} stepped {toward} too late.";
        return $"{You(by)} didn't step {toward}.";
    }
}

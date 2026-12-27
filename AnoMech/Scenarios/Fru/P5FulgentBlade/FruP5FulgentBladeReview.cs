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
    private const int Dodges = 4, AkhMornStack = 4;
    private const float FirstStripsAt = 18.3f, AkhMornAt = 34.47f, DodgesFrom = 13.2f;
    private const float InTheSafeSpot = 5.5f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Fulgent Blade", "A cast bar on the boss. Six lines appear on the floor. Two of them light up at a time, and strips roll away from them across the arena."),
        Name("strip", "Long AoEs that start at a line on the floor and roll away from it, hit by hit."),
        Name("safe spot", "The open place between the lines, on one side of the arena. No strip starts on it, so the whole party waits there."),
        Name("Akh Morn", "A cast bar on the boss. It ends in two stacks for four."),
        Name("Pandora", "The boss of this phase."),
    ];

    private static readonly uint[] Strips = [ActionId.PathOfLightFirst, ActionId.PathOfDarknessFirst, ActionId.PathOfLightRest, ActionId.PathOfDarknessRest];
    private static readonly uint[] AkhMorns = [ActionId.AkhMornPandoraLeft, ActionId.AkhMornPandoraRight];

    // Every place is good for two hits, counted from the first two lines'. The first one of all lands farther out.
    private static int FirstHit(int dodge) => dodge == 0 ? 1 : dodge * 2;
    private static int LastHit(int dodge) => dodge * 2 + 1;
    private static float DodgeAt(int dodge) => HitAt(0, FirstHit(dodge));
    private static float LeavesAt(int dodge) => HitAt(0, dodge == Dodges - 1 ? FirstHit(dodge) : LastHit(dodge));
    private static int HitNumber(float time) => Math.Clamp((int)MathF.Ceiling((time - HitAt(0, 0) - 0.1f) / (HitAt(0, 1) - HitAt(0, 0))), 1, LastHit(Dodges - 1));

    private Vector2 SafeSpot => Flat(state.Origin);
    private Vector2 Spot(int dodge) => Flat(strat.DodgeSpot(dodge));
    private static Vector2 Cardinal(Vector2 way)
        => MathF.Abs(way.X) > MathF.Abs(way.Y) ? new Vector2(MathF.Sign(way.X), 0f) : new Vector2(0f, MathF.Sign(way.Y));
    private string Side(int dodge) => TrueDir(dodge == 0 ? Spot(0) - SafeSpot : Cardinal(Spot(dodge) - SafeSpot));

    private Vector2 StepTaken(int dodge) => Spot(dodge) - Spot(dodge - 1);
    private static float DegreesOffCardinal(Vector2 way) => MathF.Atan2(MathF.Min(MathF.Abs(way.X), MathF.Abs(way.Y)), MathF.Max(MathF.Abs(way.X), MathF.Abs(way.Y))) * 180f / MathF.PI;

    private static string Named(Vector2 way) => TrueDir(DegreesOffCardinal(way) > 29f ? way : Cardinal(way));
    private string StepDir(int dodge) => dodge == 0 ? Side(0) : Named(StepTaken(dodge));

    private string Way(int dodge)
    {
        var way = StepTaken(dodge);
        return DegreesOffCardinal(way) is > 12f and <= 29f ? $"{StepDir(dodge)} and a little {TrueDir(way - Cardinal(way) * MathF.Max(MathF.Abs(way.X), MathF.Abs(way.Y)))}" : StepDir(dodge);
    }

    // Every step after the first goes toward where the two lines that just hit cross.
    private Vector2 WayToCrossing(int pair) => Cardinal(Spot(pair + 1) - SafeSpot);
    private string CrossingOf(int pair) => TrueDir(WayToCrossing(pair));

    private Vector2 Stack(PartyRole role) => Flat(strat.AkhMornSpot(role));
    private IReadOnlyList<PartyRole> StackGroup(PartyRole role) => Everyone.Where(o => o != role && Vector2.Distance(Stack(o), Stack(role)) < 1f).ToList();

    protected override void Describe()
    {
        Fact("Safe spot", Ground(SafeSpot));
        Fact("Lines light up", $"{CrossingOf(0)}, then {CrossingOf(1)}, then {CrossingOf(2)}");
        Fact("Steps", string.Join(", ", AllSteps));
        Fact("Akh Morn", r => $"{TrueDir(Stack(r))}, with {You(StackGroup(r))}");

        Step("Safe spot", FirstStripsAt, "The first strips hit, farther out than the safe spot.", r => Vector2.Distance(At(r, FirstStripsAt), SafeSpot) <= InTheSafeSpot ? $"{You(r)} {Was(r)} in it." : $"{You(r)} {Was(r)} {Ground(At(r, FirstStripsAt))}.");
        for (var i = 0; i < Dodges; i++)
        {
            var n = i;
            Step($"Dodge {n + 1}", DodgeAt(n), n == 0 ? $"The {Side(n)} side of the safe spot, away from where the first two lines cross." : $"A step {StepDir(n)}, onto the ground that was just hit{(n < Dodges - 1 ? ", and stay for two hits" : "")}.",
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
            Circle(DodgesFrom, LeavesAt(Dodges - 1), same.Key, 0.9f, Green, string.Join(", ", same.Select(n => n + 1)));
        for (var n = 0; n < Dodges; n++)
            Circle(n == 0 ? DodgesFrom : LeavesAt(n - 1) + 0.05f, LeavesAt(n), Spot(n), 0.9f, Green, filled: true);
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
            Circle(LeavesAt(Dodges - 1) + 0.1f, AkhMornAt + 0.5f, side.Key, 4f, Yellow, string.Join(" ", side.Select(ShortName)));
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
        return Do(role, AkhMornAt, $"Stack with {You(StackGroup(role))}, right next to Pandora and a little to the {side} of the mark at the front of her target ring. Run there as soon as the last strips hit. She faces you as you run up to her. Stay until both stacks have gone off.",
            $"Akh Morn comes right after the strips, and her cast bar starts while you're still dodging, so there isn't much time. It's two stacks of four next to each other in front of her. {Join(Everyone.Where(o => Stack(o) == Stack(PartyRole.MainTank)).ToList().Select(ShortName).ToList())} take one side and the other four take the other. If the two groups are too close together, each stack hits the other one.");
    }

    private Fix AfterAkhMorn(PartyRole role, float time)
        => Do(role, time, "When both stacks have gone off, stay in the middle, close to Pandora, until the last strips have rolled off the edge of the arena. They don't reach the middle anymore. After that you can go farther out again.",
            "Two lines light up at a time, three times in a row, so the strips from the last two are still on the move when Akh Morn hits. You can see them roll across the floor, so look for them before you leave the middle.")
            with { Pictures = [WholeFloor("After Akh Morn", "You were at the X.", SpotOf(role, time), Pull.HitsOf(Strips).Where(h => MathF.Abs(h.Time - time) < 0.3f).Select(h => Shape(h, 0f, 0f, Orange)).OfType<MapMark>(), [new MapMark(MarkKind.Diamond, 0f, 0f, Vector2.Zero, White) { Label = "Pandora" }, BigX(At(role, time))])] };

    private Fix SafeSpotMove(PartyRole role)
        => Do(role, FirstStripsAt, $"Be in the safe spot when the first strips hit. This time it was {Ground(SafeSpot)}. To find it, look for the three places where two of the six lines cross, as soon as the lines appear. The safe spot is the open floor between those three. From then on you only take a few steps of about 5 yalms.",
            "Six lines appear on the floor. Strips start at them and roll away across the arena, hit by hit. No line runs through the safe spot, so nothing starts there, and everyone waits there together. It's always on a cardinal, just inside the waymark.")
            with { Pictures = [WhereItIs] };

    private Fix StepMove(PartyRole role, int hit, Slip slip, Vector2 stoodAt)
    {
        var dodge = hit / 2;
        return Do(role, HitAt(0, hit), WhatToDo(dodge, slip), HowToTell(dodge, slip)) with { Pictures = [.. slip.Kind == Kind.Early && hit == LastHit(dodge) ? TooEarly(dodge, stoodAt) : dodge == 0 ? FirstStep(stoodAt) : NextStep(hit, slip, stoodAt)] };
    }

    private IEnumerable<string> AllSteps => Enumerable.Range(0, Dodges).Select(StepDir);

    private string WhatToDo(int dodge, Slip slip)
    {
        const string twoHits = "for two hits. The first one lands farther out, and the second one right next to you.";
        if (dodge == 0) return $"{(slip.Kind == Kind.Early ? $"Stay on the {Side(0)} side of the safe spot" : $"When the first two lines light up, go to the {Side(0)} side of the safe spot, away from where they cross. Stay there")} {twoHits} Then step {Way(1)}, onto the ground it just hit.";
        if (slip.Kind == Kind.Early) return $"After you step {StepDir(dodge)}, stay there{(dodge < Dodges - 1 ? $" for two hits. When the second one lands right next to you, step {Way(dodge + 1)}, onto the ground it just hit." : ".")}";
        var step = $"Stay on the {Side(dodge - 1)} side of the safe spot for two hits. When the second one lands right next to you, step {Way(dodge)}";
        return slip.Kind switch
        {
            Kind.Short => $"{step}, all the way onto the ground it just hit, not just to its edge.",
            Kind.Aside => $"{step}, onto the ground it just hit. It's a step of about 5 yalms, and you end up where the party stands.",
            Kind.FarOut => $"{step}, onto the ground it just hit. It's only a step of about 5 yalms, so you never leave the safe spot.",
            Kind.WrongWay => $"{step}, onto the ground it just hit. That's toward where the {dodge switch { 1 => "first", 2 => "second", _ => "last" }} two lines cross{(dodge < Dodges - 1 ? ", and a little away from where the next two do" : "")}.",
            _ => $"{step} right away, onto the ground it just hit. The next one lands on the spot you're leaving.",
        };
    }

    private string HowToTell(int dodge, Slip slip)
        => "Two lines light up at a time, three times in a row. Start away from where the first two cross. From then on, every place you stand in is safe for two hits, and the second one lands right where you step next. " + slip.Kind switch
        {
            Kind.Early => "Only step onto ground that was just hit, never onto ground that's about to be.",
            _ when dodge == 0 || slip.Kind == Kind.WrongWay => $"This time they crossed {CrossingOf(0)}, then {CrossingOf(1)}, then {CrossingOf(2)} of you, so you start {Side(0)} and step {Join(AllSteps.Skip(1).ToList())}.",
            Kind.Late or Kind.Never => "The hit after that lands on the spot you just left, so step as soon as the second one lands.",
            _ => "The hit after that lands on the spot you just left, so the only safe ground is the piece that was just hit.",
        };

    // -- The pictures --

    private const float CloseUp = 16f, WithTheCrossing = 20f;
    private const string JustHit = "Onto the ground that was just hit.";

    private IEnumerable<Picture> TooEarly(int dodge, Vector2 stoodAt)
    {
        yield return Close(dodge, "First hit: stay", dodge == 0 ? "It lands farther out." : "It lands where you just were.", Spot(dodge), StripsAt(dodge * 2, Orange));
        yield return Close(dodge, "Second hit: still stay", "You had stepped to the X.", Spot(dodge), StripsAt(LastHit(dodge), Orange), [X(stoodAt)]);
        yield return Close(dodge, $"Now step {StepDir(dodge + 1)}", JustHit, Spot(dodge + 1), StripsAt(LastHit(dodge), Grey), StepFrom(Spot(dodge), Spot(dodge + 1)));
    }

    private IEnumerable<Picture> FirstStep(Vector2 stoodAt)
    {
        yield return Around(0, WithTheCrossing, "Two lines light up", $"They cross {CrossingOf(0)} of you.", SafeSpot, Crossed(0));
        yield return Around(0, WithTheCrossing, $"Go {Side(0)}", "Away from where they cross.", Spot(0), Crossed(0), StepFrom(SafeSpot, Spot(0)));
        yield return Around(0, WithTheCrossing, "Second hit", WhereTheyWere(stoodAt), Spot(0), StripsAt(1, Orange), [X(stoodAt)]);
    }

    private IEnumerable<Picture> NextStep(int hit, Slip slip, Vector2 stoodAt)
    {
        var dodge = hit / 2;
        yield return Close(dodge, "The second hit", "Right next to you.", Spot(dodge - 1), StripsAt(LastHit(dodge - 1), Orange));
        yield return Close(dodge, $"Now step {StepDir(dodge)}", JustHit, Spot(dodge), StripsAt(LastHit(dodge - 1), Grey), StepFrom(Spot(dodge - 1), Spot(dodge)));
        yield return Close(dodge, hit == FirstHit(dodge) ? "The next hit" : "The hit after the next", slip.Kind is Kind.Late or Kind.Never ? "You were still at the X." : WhereTheyWere(stoodAt), Spot(dodge), StripsAt(hit, Orange), [X(stoodAt)]);
    }

    private string WhereTheyWere(Vector2 stoodAt)
        => Vector2.Distance(stoodAt, SafeSpot) <= InTheSafeSpot ? "You were at the X." : $"You were farther {TrueDir(stoodAt - SafeSpot)}.";

    private Picture WhereItIs => WholeFloor("Where the safe spot is", "The orange circles are where two lines cross.", SafeSpot,
        Enumerable.Range(0, GroupCount).SelectMany(Crossed), [new MapMark(MarkKind.Circle, 0f, 0f, SafeSpot, Green) { Size = 3.5f }]);

    private Picture Close(int dodge, string title, string caption, Vector2 you, params IEnumerable<IEnumerable<MapMark>> marks) => Around(dodge, CloseUp, title, caption, you, marks);

    // The safe spot and what's on the side that dodge steps to, or away from for the first.
    private Picture Around(int dodge, float across, string title, string caption, Vector2 you, params IEnumerable<IEnumerable<MapMark>> marks)
        => new(title, caption, you, SafeSpot + WayToCrossing(Math.Max(0, dodge - 1)) * across * 0.2f, across, [.. marks.SelectMany(m => m)]);

    // Everything that lands with the nth hit of the first two lines.
    private IEnumerable<MapMark> StripsAt(int n, uint color)
    {
        for (var pair = 0; pair < GroupCount && n >= pair * 2; pair++)
            for (var line = 0; line < SeamsPerGroup; line++)
                foreach (var light in new[] { true, false })
                    if (state.Strip(pair, line, light, n - pair * 2) is { } strip)
                        yield return new MapMark(MarkKind.Rect, 0f, 0f, Flat(strip.Position), color) { Angle = strip.Rotation, Width = 40f, Size = Step5, Filled = true };
    }

    private IEnumerable<MapMark> Crossed(int pair) => Lines(pair).Append(new MapMark(MarkKind.Circle, 0f, 0f, Crossing(pair), Orange) { Size = 2f });

    private IEnumerable<MapMark> Lines(int pair)
        => Enumerable.Range(0, SeamsPerGroup).Select(line => state.Seam(pair, line)).Select(seam =>
        {
            var along = new Vector2(MathF.Cos(seam.Rotation), -MathF.Sin(seam.Rotation)) * ArenaRadius * 2f;
            return new MapMark(MarkKind.Line, 0f, 0f, Flat(seam.Position) - along, Yellow) { To = Flat(seam.Position) + along };
        });

    private Vector2 Crossing(int pair)
    {
        var (a, b) = (state.Seam(pair, 0), state.Seam(pair, 1));
        var (na, nb) = (new Vector2(MathF.Sin(a.Rotation), MathF.Cos(a.Rotation)), new Vector2(MathF.Sin(b.Rotation), MathF.Cos(b.Rotation)));
        var (da, db) = (Vector2.Dot(Flat(a.Position), na), Vector2.Dot(Flat(b.Position), nb));
        return new Vector2(da * nb.Y - db * na.Y, db * na.X - da * nb.X) / (na.X * nb.Y - na.Y * nb.X);
    }

    // -- Which mistake it was --

    private enum Kind { Early, Late, Never, WrongWay, Short, Aside, FarOut }

    // Way: where they went, when that wasn't the step.
    private sealed record Slip(Kind Kind, string Way = "");

    // The spots are a step apart, so being off by less than a yalm can be the whole mistake.
    private Finding? InAStrip(Failure f)
    {
        var hit = HitNumber(f.HitTime);
        var dodge = hit / 2;
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        if (by.Count == 0) return null;
        if (f.HitTime > AkhMornAt)
            return In("Akh Morn", Blame(f.HitTime, by, $"{You(by)} {Was(by)} in the way of the last strips after Akh Morn.", "Those keep rolling out to the edge of the arena while everyone waits in the middle, and any strip kills.",
                by.Select(r => AfterAkhMorn(r, f.HitTime))));
        const string kills = "A strip landed there, and any strip kills.";
        if (f.HitTime < FirstStripsAt + 0.3f)
            return In("Safe spot", Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left the safe spot before the first strips hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to the safe spot when the first strips hit.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} in the safe spot when the first strips hit.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the safe spot when the first strips hit."), kills, by.Select(SafeSpotMove)));
        var slips = by.ToDictionary(r => r, r => SlipOf(r, dodge, f));
        foreach (var (role, its) in slips) NoteKind(role, $"{its.Kind} {its.Way}".Trim());
        var slip = slips.Values.Distinct().Count() == 1 ? slips[by[0]] : null;
        var what = slip?.Kind switch
        {
            Kind.Early => $"{You(by)} stepped {StepDir(dodge + 1)} {(hit == LastHit(dodge) ? "one hit " : "")}too early.",
            Kind.Late => $"{You(by)} stepped {StepDir(dodge)} too late.",
            Kind.Never => dodge == 0 ? $"{You(by)} didn't go to the {Side(0)} side of the safe spot when the first two lines lit up." : $"{You(by)} didn't step {StepDir(dodge)} when the strips hit next to {Them(by)}.",
            Kind.WrongWay => $"{You(by)} stepped {slip.Way} instead of {StepDir(dodge)}.",
            Kind.Short => $"{You(by)} didn't step far enough {StepDir(dodge)}.",
            Kind.Aside => $"{You(by)} stepped too far {slip.Way}.",
            Kind.FarOut => $"{You(by)} {Was(by)} too far out of the safe spot when the strips hit.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} where the party stepped when the strips hit.",
        };
        var how = slip?.Kind switch
        {
            Kind.Early => $"The next strips landed right where {You(by)} stepped, and any strip kills.",
            Kind.Late or Kind.Never when dodge > 0 => $"The next strips landed on the spot {You(by)} {Was(by)} still standing on, and any strip kills.",
            Kind.Never => "The second hit reaches the middle of the safe spot, and any strip kills.",
            _ => kills,
        };
        return In($"Dodge {dodge + 1}", Blame(f.HitTime, by, what, how, by.Select(r => StepMove(r, hit, slips[r], At(r, f.HitTime)))));
    }

    private Slip SlipOf(PartyRole role, int dodge, Failure f)
    {
        var at = At(role, f.HitTime);
        if (Vector2.Distance(at, SafeSpot) > InTheSafeSpot) return new Slip(Kind.FarOut);
        var nearest = Nearest(at);
        if (nearest is null) return new Slip(dodge == 0 ? Kind.Never : Kind.Short);
        if (nearest == Spot(dodge))
        {
            var past = Cardinal(at - Spot(dodge));
            return past == -Cardinal(Spot(dodge) - SafeSpot) ? new Slip(Kind.Short) : new Slip(Kind.Aside, TrueDir(past));
        }
        if (dodge > 0 && nearest == Spot(dodge - 1)) return new Slip(Reached(role, dodge, LeavesAt(dodge - 1), f.Time) ? Kind.Late : Kind.Never);
        return dodge + 1 < Dodges && nearest == Spot(dodge + 1) && Reached(role, dodge, dodge == 0 ? DodgesFrom : LeavesAt(dodge - 1), f.HitTime)
            ? new Slip(Kind.Early) : new Slip(Kind.WrongWay, Named(nearest.Value - (dodge == 0 ? SafeSpot : Spot(dodge - 1))));
    }

    // Of the four places the party steps between, or null for the middle of them.
    private Vector2? Nearest(Vector2 at)
    {
        var spot = Enumerable.Range(0, Dodges).Select(Spot).MinBy(s => Vector2.Distance(s, at));
        return Vector2.Distance(at, SafeSpot) < Vector2.Distance(at, spot) ? null : spot;
    }

    private bool Reached(PartyRole role, int dodge, float from, float until)
    {
        for (var t = from; t <= until; t += 0.05f)
            if (Nearest(At(role, t)) == Spot(dodge)) return true;
        return false;
    }
}

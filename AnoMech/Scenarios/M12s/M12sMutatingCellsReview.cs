using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// The letters, the shapes, the holes and Netherworld. Double Sobat after it is the base's.
public sealed class M12sMutatingCellsReview(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float FirstLetters = 175.07f, FirstRoundEnds = 192.04f, SecondLetters = 194.05f, SecondRoundEnds = 222.06f;
    private const float FliesOut = 183.8f, StartsMoving = 190.56f, MovesAt = 2f, HeldFor = 3f;
    private const float FirstAttack = 208.51f, SecondAttack = 213.59f, NetherworldShows = 212.93f, Netherworld = 219.2f, SobatBegins = 230.3f;
    private const float InsideTheRing = 5f, AtAHole = 9f, HimToTurn = 1.2f;
    private const int ForTheShape = 3, ForTheStack = 3;
    private static readonly uint[] Attacks = [ActionId.LindwurmsWater, ActionId.LindwurmsAero, ActionId.StraightforwardThunder, ActionId.SidewaysFire];
    private static readonly uint[] OwnExplosions = [ActionId.UnmitigatedExplosionWrong, ActionId.DramaticLysisRight];

    private enum Soaks { Late, LeftEarly, AtTheOther, StoodBeside, Elsewhere }
    private enum Holes { OtherOne, Stayed, LeftEarly, Late, TooFar, Beside, Elsewhere }
    private enum Stacks { LeftEarly, Late, Missing, InIt, Nearest, Farthest }
    private enum Swap { Never, TooLate, GaveHimAway }

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        LindwurmII,
        Name("Mutating Cells", "It gives four of you Mutation α and the other four Mutation β. Each of you explodes when it runs out, and whoever did theirs wrong dies of it."),
        Name("Mutation α", "While you have it, nothing may hit you, his auto-attacks included."),
        Name("Mutation β", "While you have it, something has to hit you, or you die when it runs out."),
        Name("shape", "What the two holes throw out, four each: a blue orb, a green ring, a purple bow tie and an orange bow tie. They drift back in, and later they come out again as attacks.", "shapes"),
        Name("blue orb", "One of the four shapes. Its attack is a circle around the hole."),
        Name("green ring", "One of the four shapes. Its attack is a donut around the hole, and only right next to the hole you're out of it."),
        Name("purple bow tie", "One of the four shapes. Its attack goes north and south from the hole."),
        Name("orange bow tie", "One of the four shapes. Its attack goes west and east from the hole."),
        Name("hole", "A black hole. One is in the west and one in the east.", "holes"),
        Name("Netherworld Near", "A stack on whoever is closest to him."),
        Name("Netherworld Far", "A stack on whoever is farthest away from him."),
        .. DoubleSobatNames,
    ];

    // -- The pattern --

    private IReadOnlyList<M12sHole>? laid;
    private IReadOnlyList<M12sHole> TheHoles => laid ??= M12sSpheres.Lay(Rolls);
    private M12sHole TheClosePairs => TheHoles[0];
    private M12sHole TheTouchedOnes => TheHoles[1];
    private bool IsAClosePair(SphereKind kind) => kind == Rolls.CloseKinds.North || kind == Rolls.CloseKinds.South;
    // Both of the close pair's kinds at the other hole: always a bow tie in the north and a round one in the south.
    private M12sSphere TheTanks => TheTouchedOnes.Spheres.Single(s => IsAClosePair(s.Kind) && s.Place.Z < 0f);
    private M12sSphere TheShared => TheTouchedOnes.Spheres.Single(s => IsAClosePair(s.Kind) && s.Place.Z > 0f);

    private M12sHole SafeAt(bool first) => Rolls.CloseKinds == CloseSpheres.WindAndFire == first ? TheClosePairs : TheTouchedOnes;
    private M12sHole DeadlyAt(bool first) => SafeAt(!first);
    private static bool IsFirst(float time) => time < (FirstAttack + SecondAttack) / 2f;
    private static float AttackAt(bool first) => first ? FirstAttack : SecondAttack;

    private bool HasAlpha(PartyRole role, bool second) => (Rolls.Mutation(role) == Mutation.Alpha) != second;
    private static string Letter(bool alpha) => alpha ? "Mutation α" : "Mutation β";
    private PartyRole TankWith(bool alpha, bool second) => HasAlpha(PartyRole.MainTank, second) == alpha ? PartyRole.MainTank : PartyRole.OffTank;
    private IReadOnlyList<PartyRole> Sharers => Everyone.Where(r => !r.IsTank() && !HasAlpha(r, second: false)).ToList();
    private bool IsNear => Rolls.Netherworld == Reach.Near;
    private bool GoesIn(PartyRole role) => HasAlpha(role, second: true) != IsNear;
    private string NetherworldName => IsNear ? "Netherworld Near" : "Netherworld Far";
    // The stack gathers right on him.
    private Vector2 HeStands => SpotOf(Everyone.Where(GoesIn).OrderBy(r => Alive(r, Netherworld) ? 0 : 1).First(), Netherworld);

    // -- Words --

    private static string Side(M12sHole hole) => hole.At.X < 0f ? "west" : "east";
    private static string The(M12sHole hole) => $"the {Side(hole)} hole";
    private static string Kind(SphereKind kind) => kind switch { SphereKind.Water => "blue orb", SphereKind.Wind => "green ring", SphereKind.Thunder => "purple bow tie", _ => "orange bow tie" };
    private static string The(M12sSphere shape) => $"the {Kind(shape.Kind)}";
    private static uint ColorOf(SphereKind kind) => kind switch { SphereKind.Water => Blue, SphereKind.Wind => Green, SphereKind.Thunder => Purple, _ => Fire };
    private string PlaceOf(M12sSphere shape)
        => $"{(shape.Place.Z < 0f ? "north" : "south")} of {The(TheTouchedOnes)}, on the side {(MathF.Abs(shape.Place.X) < MathF.Abs(TheTouchedOnes.At.X) ? "toward the middle" : "away from the middle")}";
    private string ClosePair => $"the {Kind(SphereKind.Wind == Rolls.CloseKinds.North ? SphereKind.Wind : SphereKind.Water)} and the {Kind(Rolls.CloseKinds.South)}";
    private static string NorthOrSouth(Vector2 spot) => spot.Y < 0f ? "north" : "south";

    // -- What was touched --

    private sealed record Touch(PullHit Hit, M12sHole Hole, M12sSphere Shape, bool Again)
    {
        public PartyRole By => Hit.Aimed!.Value;
    }

    private IReadOnlyList<Touch>? touched;
    private IReadOnlyList<Touch> Touches => touched ??= FindTouches();

    private List<Touch> FindTouches()
    {
        var found = new List<Touch>();
        foreach (var hit in Pull.HitsOf(ActionId.BloodyBurst).Where(h => h.Aimed is not null))
        {
            var at = At(hit.Aimed!.Value, hit.Time);
            var (hole, shape) = TheHoles.SelectMany(h => h.Spheres.Select(s => (Hole: h, Shape: s))).MinBy(x => Vector2.Distance(PlaceAt(x.Hole, x.Shape, hit.Time, found), at));
            found.Add(new Touch(hit, hole, shape, found.Any(t => t.Shape == shape)));
        }
        return found;
    }

    private static Vector2 PlaceAt(M12sHole hole, M12sSphere shape, float time, IReadOnlyList<Touch> touches)
    {
        var held = touches.FirstOrDefault(t => t.Shape == shape)?.Hit.Time ?? float.MaxValue;
        var moves = MathF.Max(0f, MathF.Min(time, held) - StartsMoving) + MathF.Max(0f, time - held - HeldFor);
        var (from, to) = (Flat(shape.Place), Flat(hole.At));
        var way = Vector2.Distance(from, to);
        return Vector2.Lerp(from, to, MathF.Min(1f, moves * MovesAt / way));
    }

    private float GoesInAt(M12sSphere shape) => M12sMutatingCells.Swallows(shape.Close, Touches.Any(t => t.Shape == shape));

    // -- What happened --

    protected override void Describe()
    {
        Fact("First", r => Letter(HasAlpha(r, second: false)));
        Fact("After that", r => Letter(HasAlpha(r, second: true)));
        Fact("Shapes to touch", $"{The(TheTanks)} for {You(TankWith(alpha: false, second: false))}, {The(TheShared)} for {You(Sharers)}");
        Fact("Safe hole", $"first the {Side(SafeAt(first: true))} one, then the {Side(SafeAt(first: false))} one");
        Fact("Netherworld", r => $"{(IsNear ? "Near" : "Far")}, so {Letter(alpha: GoesIn(r) == HasAlpha(r, second: true))} goes under him");

        Step("Mutating Cells", FirstLetters, "Four of you got Mutation α, and nothing may hit them until it runs out. The other four got Mutation β, and something has to.", r => $"{You(r)} got {Letter(HasAlpha(r, second: false))}.");
        Step("The shapes", StartsMoving, $"The two closest to {The(TheClosePairs)} were {ClosePair}, so those two had to be touched at {The(TheTouchedOnes)}. The tank with Mutation β takes the one in the north, the other three the one in the south.", ShapeResult);
        Step("The first letters run out", FirstRoundEnds, "Everyone explodes. It does nothing to whoever did theirs right.", r => LetterResult(r, second: false));
        Step("The first attack", FirstAttack, $"Each hole let out what went in first. Only right next to {The(SafeAt(first: true))} it was safe, straight north or south of it.", r => AttackResult(r, first: true));
        Step("The second attack", SecondAttack, $"Then the rest came out, and it was safe next to {The(SafeAt(first: false))}.", r => AttackResult(r, first: false));
        Step(NetherworldName, Netherworld, IsNear ? "A stack on whoever was closest to him, for the four who now had Mutation β." : "A stack on whoever was farthest away from him, for the four who now had Mutation β.", StackResult);
        Step("The second letters run out", SecondRoundEnds, "The same as before, with the letters the other way round.", r => LetterResult(r, second: true));
        DescribeDoubleSobat(SobatBegins);
        DrawIt();
    }

    private string ShapeResult(PartyRole role)
    {
        var bursts = Touches.Where(t => t.Hit.Time < FirstRoundEnds && t.Hit.Hits.Contains(role)).ToList();
        if (bursts.Count == 0) return HasAlpha(role, second: false) ? $"Neither hit {You(role)}." : $"{You(role)} {Verb(role, "weren't", "wasn't")} hit by either of them.";
        return string.Join(" ", bursts.Select(t => t.By == role ? $"{You(role)} touched {The(t.Shape)}{(t.Hit.Hits.Count > 1 ? $", with {Count(t.Hit.Hits.Count)} in it" : " alone")}." : $"{You(role)} {Was(role)} in the burst of {The(t.Shape)}, with {Count(t.Hit.Hits.Count)} in it."));
    }

    private string LetterResult(PartyRole role, bool second)
    {
        var alpha = HasAlpha(role, second);
        if (Around(second ? SecondRoundEnds : FirstRoundEnds, ActionId.UnmitigatedExplosionWrong).Any(h => h.Hits.Contains(role)))
            return alpha ? $"Something had hit {You(role)}, and that mustn't happen with Mutation α." : $"{You(role)} had Mutation β and hadn't done what it takes.";
        return alpha ? $"Nothing had hit {You(role)} while {They(role)} had Mutation α." : $"{You(role)} had been hit, as {They(role)} should with Mutation β.";
    }

    private string AttackResult(PartyRole role, bool first)
    {
        var hits = Around(AttackAt(first), Attacks).Where(h => h.Hits.Contains(role)).ToList();
        return hits.Count == 0 ? $"Nothing hit {You(role)}." : $"{You(role)} {Was(role)} in {Join(hits.Select(h => $"the {Kind(KindOf(h.ActionId))}'s attack").Distinct().ToList())}.";
    }

    private string StackResult(PartyRole role)
    {
        if (TheStack is not { } stack) return "It didn't come.";
        var alpha = HasAlpha(role, second: true);
        return stack.Hits.Contains(role) ? $"It hit {You(role)}, with {Count(stack.Hits.Count)} in it{(alpha ? $", and {They(role)} had Mutation α" : "")}." : $"It didn't hit {You(role)}{(alpha ? "" : $", and {They(role)} had Mutation β")}.";
    }

    private static SphereKind KindOf(uint attack) => attack switch { ActionId.LindwurmsWater => SphereKind.Water, ActionId.LindwurmsAero => SphereKind.Wind, ActionId.StraightforwardThunder => SphereKind.Thunder, _ => SphereKind.Fire };

    private void DrawIt()
    {
        foreach (var role in Everyone)
            foreach (var second in new[] { false, true })
            {
                var (from, until) = second ? (SecondLetters, SecondRoundEnds) : (FirstLetters, FirstRoundEnds);
                var alpha = HasAlpha(role, second);
                if (Pull.Statuses.Any(s => s.Role == role && s.StatusId == (alpha ? StatusId.MutationAlpha : StatusId.MutationBeta) && s.Stacks > 0 && MathF.Abs(s.Time - from) < Soon))
                    Tag(from, until, role, alpha ? Red : Green, alpha ? "α" : "β");
            }

        Draw(new MapMark(MarkKind.Diamond, FirstLetters - 5f, SecondLetters + 2f, Vector2.Zero, White) { Label = "Lindwurm II" });
        Draw(new MapMark(MarkKind.Diamond, NetherworldShows, SobatBegins, HeStands, White) { Label = "Lindwurm II" });
        foreach (var hole in TheHoles)
        {
            Circle(FliesOut - 3f, Netherworld, Flat(hole.At), 1.6f, Grey, "hole", filled: true);
            foreach (var shape in hole.Spheres)
            {
                const float step = 0.5f;
                var goesIn = GoesInAt(shape);
                for (var time = FliesOut; time < goesIn; time = time < StartsMoving - step ? StartsMoving : time + step)
                    Circle(time, MathF.Min(goesIn, time < StartsMoving - step ? StartsMoving : time + step), PlaceAt(hole, shape, time, Touches), 1.1f, ColorOf(shape.Kind), filled: true);
            }
        }
        Circle(FliesOut, StartsMoving, Flat(TheTanks.Place), 1.9f, White, "tank");
        Circle(FliesOut, StartsMoving, Flat(TheShared.Place), 1.9f, White, "three");
        foreach (var touch in Touches) Circle(touch.Hit.Time - 0.05f, touch.Hit.Time + Soon, At(touch.By, touch.Hit.Time), touch.Hit.Radius, Orange, filled: true);
        if (TheStack is { Aimed: { } target } stack) Circle(Netherworld - 0.8f, Netherworld + Soon, target, stack.Radius, Yellow);
    }

    protected override uint? HitColor(PullHit hit) => Attacks.Contains(hit.ActionId) ? ColorOf(KindOf(hit.ActionId)) : KickColor(hit);

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(ActionId.UnmitigatedExplosionWrong)) return Exploded(f);
        if (f.Is(ActionId.BloodyBurst)) return InABurst(f);
        if (f.Is(ActionId.WailingWave)) return BadStack(f, f.Victim);
        return f.Is(Attacks) ? InAnAttack(f) : null;
    }

    // -- The letters --

    private IEnumerable<PullHit> HitsWhile(PartyRole role, bool second)
    {
        var (from, until) = second ? (SecondLetters, SecondRoundEnds) : (FirstLetters, FirstRoundEnds);
        return Pull.Hits.Where(h => h.Time > from && h.Time <= until && h.Hits.Contains(role) && !OwnExplosions.Contains(h.ActionId));
    }

    private Finding? Exploded(Failure f)
    {
        var (victim, second) = (f.Victim, f.HitTime > SecondLetters);
        var hits = HitsWhile(victim, second).ToList();
        if (HasAlpha(victim, second))
        {
            var by = hits.LastOrDefault(h => h.ActionId != ActionId.LindwurmIIAutoAttack);
            if (by?.ActionId == ActionId.BloodyBurst) return HitByABurst(f, by);
            if (by is not null) return BadStack(f, victim);
            return hits.Count == 0 ? null : TookHim(victim, second, hits[0].Time);
        }
        if (victim.IsTank() && LeftHim(victim, second) is { } swing) return LeftToAlpha(victim, second, swing);
        if (second) return BadStack(f, victim);
        return victim.IsTank() ? SkippedTheTanks(victim) : MissedTheShape(victim);
    }

    // When the other one was swung at, with Mutation α and never having asked for it.
    private float? LeftHim(PartyRole tank, bool second)
    {
        var other = OtherTank(tank);
        var (from, until) = second ? (FirstRoundEnds, SecondRoundEnds) : (FirstLetters, FirstRoundEnds);
        if (!HasAlpha(other, second) || Played.Targets.Took(other, from + Played.Zero, until + Played.Zero)) return null;
        return HitsWhile(other, second).FirstOrDefault(h => h.ActionId == ActionId.LindwurmIIAutoAttack)?.Time;
    }

    private Finding LeftToAlpha(PartyRole tank, bool second, float swing)
    {
        var other = OtherTank(tank);
        var from = second ? FirstRoundEnds : FirstLetters;
        var pressed = Played.LastProvoke(tank, from - 1f, second ? SecondRoundEnds : FirstRoundEnds);
        var had = Played.On(swing - 0.1f) != tank && Enumerable.Range(0, 200).Select(i => from + HimToTurn + i * 0.1f).TakeWhile(t => t < swing).Any(t => Played.On(t) == tank);
        var slip = had ? Swap.GaveHimAway : pressed is not null ? Swap.TooLate : Swap.Never;
        NoteKind(tank, slip);
        var after = second ? "after the letters had swapped" : $"when {They(tank)} got Mutation β";
        return Blame(slip == Swap.TooLate ? pressed!.Value : swing, [tank], slip switch
        {
            Swap.GaveHimAway => $"{You(tank)} let the boss go back to {You(other)}, who had Mutation α.",
            Swap.TooLate => $"{You(tank)} provoked the boss too late {after}.",
            _ => $"{You(tank)} didn't provoke the boss {after}.",
        }, $"So his auto-attack hit {You(other)}, and with Mutation α nothing may. A tank who leaves him to the one with Mutation α dies for it.", SwapMove(tank, second, slip));
    }

    private Finding TookHim(PartyRole tank, bool second, float swing)
    {
        // Swung at with nobody left to take him.
        var other = tank.IsTank() ? OtherTank(tank) : TankWith(alpha: false, second);
        if (!Alive(other, swing)) return Follows([other], $"That left {You(tank)} with the boss and Mutation α.");
        var took = Played.LastProvoke(tank, (second ? FirstRoundEnds : FirstLetters) - 1f, swing) ?? swing;
        return Blame(took, [tank], $"{You(tank)} provoked the boss with Mutation α.", $"After that his auto-attacks hit {You(tank)}. They count as being hit, and with Mutation α that kills you when it runs out.",
            Do(tank, took, $"Leave the boss to {You(other)} for as long as you have Mutation α. {(second ? "You only need him again when it has run out." : "Your turn comes as soon as it runs out: then provoke him.")}", SwapRule));
    }

    // -- The shapes --

    private Finding HitByABurst(Failure f, PullHit burst)
    {
        var (victim, by) = (f.Victim, burst.Aimed!.Value);
        var shape = Touches.First(t => t.Hit == burst).Shape;
        const string how = "With Mutation α nothing may hit you, and the burst of a shape does. It reaches";
        if (by == victim) return Blame(burst.Time, [victim], $"{You(victim)} touched {The(shape)} with Mutation α.", $"{how} {Yalms(burst.Radius)} around whoever touches it. You die when Mutation α runs out.".Replace("You die", $"{You(victim)} {Verb(victim, "die", "dies")}"), StayAwayMove(victim, burst.Time));
        var whose = WhoseFault(burst.Time, [victim, by], p => Vector2.Distance(p(victim), p(by)) <= burst.Radius + Edge);
        if (whose.Count == 0) whose = [victim];
        return Blame(burst.Time, whose, whose.Contains(victim) ? $"{You(victim)} stood too close to {The(shape)} with Mutation α." : $"{You(by)} brought {The(shape)} to {You(victim)}, who had Mutation α.",
            $"{how} {Yalms(burst.Radius)} around whoever touches it, and {You(victim)} {Was(victim)} {Yalms(Apart(victim, by, burst.Time))} away.", whose.Select(r => HasAlpha(r, second: false) ? StayAwayMove(r, burst.Time) : ShapeMove(r, burst.Time, Soaks.StoodBeside)));
    }

    private Finding MissedTheShape(PartyRole victim)
    {
        var burst = Touches.FirstOrDefault(t => t.Shape == TheShared && t.Hit.Time < FirstRoundEnds)?.Hit;
        var by = burst is null ? Sharers.Where(r => Alive(r, FirstRoundEnds) && !HitsWhile(r, second: false).Any()).ToList() : [victim];
        return Missed(by, burst?.Time ?? StartsMoving, burst);
    }

    // `burst`: the shape's, when someone did touch it.
    private Finding Missed(IReadOnlyList<PartyRole> by, float time, PullHit? burst)
    {
        var slips = by.Select(r => ShapeSlip(r, time)).Distinct().ToList();
        var what = burst is null && by.Count > 1 ? $"Nobody touched {The(TheShared)}." : slips.Count > 1 ? $"{You(by)} {Verb(by, "weren't", "wasn't")} at {The(TheShared)}." : slips[0] switch
        {
            Soaks.LeftEarly => $"{You(by)} left {The(TheShared)} before it had burst.",
            Soaks.Late => $"{You(by)} {Was(by)} still on {Their(by)} way to {The(TheShared)} when it burst.",
            Soaks.AtTheOther => $"{You(by)} {Was(by)} at the tank's shape in the north.",
            Soaks.StoodBeside => burst is null ? $"{You(by)} stood next to {The(TheShared)} and didn't touch it." : $"{You(by)} {Was(by)} a little too far away from {The(TheShared)} when it burst.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} at {The(TheShared)}.",
        };
        var short_ = burst is not null && burst.Hits.Count < ForTheShape ? $" It takes three people and got only {Count(burst.Hits.Count)}, so it killed {(burst.Hits.Count == 1 ? "that one" : "those two")} as well." : "";
        return Blame(time, by, what, $"With Mutation β something has to hit {You(by)} before it runs out, and that's what this shape is for.{short_}", by.Select(r => ShapeMove(r, time, ShapeSlip(r, time))));
    }

    private Finding SkippedTheTanks(PartyRole tank)
        => Blame(StartsMoving, [tank], $"{You(tank)} didn't touch {The(TheTanks)}.", $"With Mutation β something has to hit {You(tank)} before it runs out. {You(tank)} {Verb(tank, "weren't", "wasn't")} hit by anything, not even by the boss.", TanksShapeMove(tank, StartsMoving));

    private Soaks ShapeSlip(PartyRole role, float time)
    {
        var at = At(role, time);
        if (Vector2.Distance(at, Flat(TheTanks.Place)) < InsideTheRing) return Soaks.AtTheOther;
        float Away(float when) => Vector2.Distance(At(role, when), Flat(TheShared.Place));
        if (LeftEarly(role, time) || Away(time) > InsideTheRing + 2f && Enumerable.Range(1, 15).Any(i => Away(time - i * 0.2f) < InsideTheRing + 1f)) return Soaks.LeftEarly;
        if (Away(time) < InsideTheRing + 2f) return Soaks.StoodBeside;
        return OnTheWay(role, time) ? Soaks.Late : Soaks.Elsewhere;
    }

    private Finding? InABurst(Failure f)
    {
        if (Touches.FirstOrDefault(t => t.Hit == f.Hit) is not { } touch) return null;
        var (by, time) = (touch.By, f.HitTime);
        if (touch.Again || time > FirstRoundEnds)
            return Blame(time, [by], $"{You(by)} walked into {The(touch.Shape)}{(touch.Again ? ", which had already burst once" : "")}.", $"It bursts every time someone touches it{(f.Victims.Any(v => v != by) ? $", and hits everyone within {Yalms(f.Hit.Radius)}" : "")}. By then nobody needs one any more.", WalkAroundThem(by, time));

        if (f.Victims.All(v => v.IsTank())) return Blame(time, f.Victims, $"{You(f.Victims)} took {The(touch.Shape)} with too little up.", "The burst is meant for three, and a tank who takes one alone needs a cooldown for it.", f.Victims.Select(v => TanksShapeMove(v, time, tooLittle: true)));

        var short_ = $"The burst takes three people. {(f.Hit.Hits.Count == 1 ? "Alone" : $"With only {Count(f.Hit.Hits.Count)} in it")}, it kills everyone who isn't a tank.";
        if (touch.Shape == TheTanks)
        {
            var lost = f.Victims.Where(v => Vector2.Distance(SpotOf(v, time), Flat(TheTanks.Place)) > f.Hit.Radius).ToList();
            if (lost.Count == 0) return null;
            return Blame(time, lost, $"{You(lost)} {Was(lost)} at the tank's shape in the north.", $"That's {The(TheTanks)}, and the tank with Mutation β takes it alone. {short_}", lost.Select(v => HasAlpha(v, second: false) ? StayAwayMove(v, time) : ShapeMove(v, time, Soaks.AtTheOther)));
        }
        if (touch.Shape != TheShared) return WrongShape(touch, short_);
        if (HasAlpha(by, second: false)) return Blame(time, [by], $"{You(by)} touched {The(touch.Shape)} with Mutation α.", $"It wasn't {Theirs(by)} to touch, and it burst before everyone was there. {short_}", StayAwayMove(by, time));

        var (missing, dead) = Short(f.Hit, by, ForTheShape);
        if (missing.Count == 0) missing = Sharers.Where(r => Alive(r, time) && !f.Hit.Hits.Contains(r) && Off(r, time) > OnSpot).ToList();
        if (missing.Count > 0) return Missed(missing, time, f.Hit);
        return dead.Count > 0 && Sharers.Any(dead.Contains) ? Follows(Sharers.Where(dead.Contains).ToList(), $"That left too few people for {The(touch.Shape)}, which takes three.")
            : Blame(time, [by], $"{You(by)} touched {The(touch.Shape)} before all three were there.", short_, ShapeMove(by, time, Soaks.LeftEarly, tooSoon: true));
    }

    private static string Theirs(PartyRole role) => $"{Their(role)} shape";

    private Finding WrongShape(Touch touch, string how)
    {
        var by = touch.Hit.Hits.Where(r => Alive(r, touch.Hit.Time) || touch.Hit.Killed.Contains(r)).DefaultIfEmpty(touch.By).ToList();
        if (HasAlpha(touch.By, second: false)) return Blame(touch.Hit.Time, [touch.By], $"{You(touch.By)} touched {The(touch.Shape)} with Mutation α.", how, StayAwayMove(touch.By, touch.Hit.Time));
        var meant = touch.By.IsTank() ? TheTanks : TheShared;
        by = by.Where(r => !HasAlpha(r, second: false) && r.IsTank() == touch.By.IsTank()).ToList();
        return Blame(touch.Hit.Time, by, $"{You(by)} took {The(touch.Shape)} at {The(touch.Hole)} instead of {The(meant)}.", how, by.Select(r => r.IsTank() ? TanksShapeMove(r, touch.Hit.Time) : ShapeMove(r, touch.Hit.Time, Soaks.Elsewhere)));
    }

    // -- The holes --

    private Finding? InAnAttack(Failure f)
    {
        var (time, first) = (f.HitTime, IsFirst(f.HitTime));
        var attacks = Around(time, Attacks);
        var by = f.Victims.Where(v => !attacks.Any(h => h.Covers(SpotOf(v, time)))).ToList();
        if (by.Count == 0) return OutOfOrder(f, first);
        var slips = by.Select(r => HoleSlip(r, time, first)).Distinct().ToList();
        var (safe, other) = (The(SafeAt(first)), The(DeadlyAt(first)));
        var nth = first ? "first" : "second";
        var what = slips.Count > 1 ? $"{You(by)} {Verb(by, "weren't", "wasn't")} in the safe place at {safe} for the {nth} attack." : slips[0] switch
        {
            Holes.OtherOne => $"{You(by)} {Was(by)} at {other} for the {nth} attack, and {safe} was the safe one.",
            Holes.Stayed => $"{You(by)} stayed at {other} after the first attack.",
            Holes.LeftEarly => $"{You(by)} left {safe} before the {nth} attack had come.",
            Holes.Late => $"{You(by)} {Was(by)} still on {Their(by)} way to {safe} when the {nth} attack came.",
            Holes.TooFar => $"{You(by)} stood too far away from {safe} for the {nth} attack.",
            Holes.Beside => $"{You(by)} stood {(At(by[0], time).X < SafeAt(first).At.X ? "west" : "east")} of {safe} for the {nth} attack.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} at {safe} for the {nth} attack.",
        };
        var how = slips is [Holes.TooFar] ? $"The green ring's attack covers everything farther than {Yalms(InsideTheRing)} from the hole."
            : slips is [Holes.Beside] ? "The orange bow tie's attack goes west and east from the hole."
            : $"This time {The(SafeAt(first))} let out the green ring and the orange bow tie, and right next to it, straight north or south, both miss. {Upper(The(DeadlyAt(first)))} let out {OutOf(DeadlyAt(first), first)}.";
        return Blame(time, by, what, how, by.Select(r => HoleMove(r, first, HoleSlip(r, time, first))));
    }

    private static string Upper(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    private string OutOf(M12sHole hole, bool first)
        => Join(CameOut(hole, first).Select(s => $"the {Kind(s.Kind)}").ToList());

    private IEnumerable<M12sSphere> CameOut(M12sHole hole, bool first)
    {
        var earliest = hole.Spheres.Min(GoesInAt);
        return hole.Spheres.Where(s => GoesInAt(s) - earliest < 0.01f == first);
    }

    private Holes HoleSlip(PartyRole role, float time, bool first)
    {
        var at = At(role, time);
        var (safe, other) = (Flat(SafeAt(first).At), Flat(DeadlyAt(first).At));
        if (Vector2.Distance(at, safe) < AtAHole)
        {
            if (first && LeftEarly(role, time)) return Holes.LeftEarly;
            if (OnTheWay(role, time)) return Holes.Late;
            var from = at - safe;
            return from.Length() <= InsideTheRing && MathF.Abs(from.X) > MathF.Abs(from.Y) * 0.5f ? Holes.Beside : Holes.TooFar;
        }
        if (OnTheWay(role, time)) return Holes.Late;
        if (first && LeftEarly(role, time)) return Holes.LeftEarly;
        if (Vector2.Distance(at, other) >= AtAHole) return Holes.Elsewhere;
        return first ? Holes.OtherOne : Holes.Stayed;
    }

    // They were where they should be, and it still came out there.
    private Finding? OutOfOrder(Failure f, bool first)
    {
        var how = $"So for the {(first ? "first" : "second")} attack {The(SafeAt(first))} let out {OutOf(SafeAt(first), first)}, and {You(f.Victims)} stood right there. A shape that's touched goes in with the last ones, and that decides the order they come out in.";
        var wrong = Touches.FirstOrDefault(t => !t.Again && t.Shape != TheTanks && t.Shape != TheShared);
        if (wrong is not null)
            return wrong.Hit.Time > FirstRoundEnds ? Blame(wrong.Hit.Time, [wrong.By], $"{You(wrong.By)} walked into {The(wrong.Shape)}.", how, WalkAroundThem(wrong.By, wrong.Hit.Time)) : WrongShape(wrong, how);
        if (Touches.All(t => t.Shape != TheTanks))
        {
            var tank = TankWith(alpha: false, second: false);
            return !Alive(tank, StartsMoving) ? Follows([tank], $"So nobody touched {The(TheTanks)}, and it came out of its hole too early.") : Blame(StartsMoving, [tank], $"{You(tank)} didn't touch {The(TheTanks)}.", how, TanksShapeMove(tank, StartsMoving));
        }
        if (Touches.Any(t => t.Shape == TheShared)) return null;
        var dead = Sharers.Where(r => !Alive(r, StartsMoving)).ToList();
        var alive = Sharers.Except(dead).ToList();
        return alive.Count == 0 ? Follows(dead, $"So nobody touched {The(TheShared)}, and it came out of its hole too early.") : Blame(StartsMoving, alive, $"Nobody touched {The(TheShared)}.", how, alive.Select(r => ShapeMove(r, StartsMoving, ShapeSlip(r, StartsMoving))));
    }

    // -- Netherworld --

    private PullHit? TheStack => Around(Netherworld, ActionId.WailingWave).FirstOrDefault();

    // Whose place would have kept the victim out of it, in it, or enough people in it.
    private Finding? BadStack(Failure f, PartyRole victim)
    {
        if (TheStack is not { } stack) return null;
        var living = Living(Netherworld - 0.1f);
        PartyRole Target(Func<PartyRole, Vector2> p) => IsNear ? living.MinBy(r => Vector2.Distance(p(r), HeStands)) : living.MaxBy(r => Vector2.Distance(p(r), HeStands));
        List<PartyRole> In(Func<PartyRole, Vector2> p) => living.Where(r => Vector2.Distance(p(r), p(Target(p))) <= stack.Radius + Edge).ToList();
        var (alpha, tooFew) = (HasAlpha(victim, second: true), f.Is(ActionId.WailingWave));
        var by = WhoseFault(Netherworld, living, p => tooFew ? In(p).Count < ForTheStack : In(p).Contains(victim) == alpha);
        var betas = Everyone.Where(r => !HasAlpha(r, second: true)).ToList();
        if (by.Count == 0 && tooFew)
        {
            var dead = betas.Where(r => !living.Contains(r)).ToList();
            var missing = betas.Where(r => living.Contains(r) && !stack.Hits.Contains(r)).ToList();
            if (missing.Count == 0) return dead.Count > 0 ? Follows(dead, $"That left too few people for {NetherworldName}, which takes three.") : null;
            by = missing;
        }
        if (by.Count == 0) return null;

        var target = stack.Aimed!.Value;
        var slips = by.Select(r => StackSlip(r, target)).Distinct().ToList();
        var place = IsNear ? "under him" : $"at {The(SafeAt(first: false))}";
        var what = slips.Count > 1 ? $"{You(by)} {Was(by)} in the wrong place for {NetherworldName}." : slips[0] switch
        {
            Stacks.Nearest => $"{You(by)} had Mutation α and {Was(by)} the closest to him for Netherworld Near.",
            Stacks.Farthest => $"{You(by)} had Mutation α and {Was(by)} the farthest away from him for Netherworld Far.",
            Stacks.InIt => $"{You(by)} had Mutation α and stood in the stack of {NetherworldName}.",
            Stacks.LeftEarly => $"{You(by)} left the stack of {NetherworldName} before it had hit.",
            Stacks.Late => $"{You(by)} {Was(by)} still on {Their(by)} way to the stack when {NetherworldName} hit.",
            _ => $"{You(by)} had Mutation β and {Verb(by, "weren't", "wasn't")} {place} for {NetherworldName}.",
        };
        var how = tooFew ? $"The stack takes at least three people and got only {Count(stack.Hits.Count)}."
            : alpha ? $"It's a stack, and with Mutation α nothing may hit {You(victim)}." : $"It's a stack for everyone with Mutation β, and something has to hit {You(victim)} before that runs out.";
        return Blame(Netherworld, by, what, $"{how} It goes to whoever is {(IsNear ? "closest to" : "farthest away from")} him, and that was {You(target)}.", by.Select(r => StackMove(r, StackSlip(r, target))));
    }

    private Stacks StackSlip(PartyRole role, PartyRole target)
    {
        if (HasAlpha(role, second: true)) return role != target ? Stacks.InIt : IsNear ? Stacks.Nearest : Stacks.Farthest;
        return LeftEarly(role, Netherworld) ? Stacks.LeftEarly : OnTheWay(role, Netherworld) ? Stacks.Late : Stacks.Missing;
    }

    // -- What to do instead --

    private const string SwapRule = "His auto-attacks count as being hit. The tank with Mutation α mustn't take any, so the tank with Mutation β always has him. The letters swap once, and then the tanks do too. If the other tank hands him over with Shirk, that's just as good.";

    private Fix SwapMove(PartyRole tank, bool second, Swap slip)
    {
        var other = OtherTank(tank);
        var when = second ? "when your Mutation α runs out" : "when you see Mutation β on yourself";
        var fix = slip switch
        {
            Swap.GaveHimAway => $"You already had him. Keep him until your Mutation β has run out, and don't use Shirk on {You(other)} before that.",
            Swap.TooLate => $"You were right to provoke him. Do it sooner, right {when}. It takes him a moment to turn, and his next auto-attack isn't far off.",
            _ => $"Provoke him right {when}, unless he's on you already.{(second ? " You get Mutation β a moment later, and he has to be on you from then on." : "")}",
        };
        return Do(tank, second ? SecondLetters : FirstLetters, fix, SwapRule);
    }

    private string TouchRule
        => $"Look for the hole that has two shapes much closer to it than the other two. This time that was {The(TheClosePairs)}, with {ClosePair}. The same two have to be touched at the other hole. The one in the north is always a bow tie, and the tank with Mutation β takes it alone. The one in the south is always a round one, and the other three with Mutation β take it together. That holds the two back, so each hole lets everything out in the same two pairs.";

    private Fix ShapeMove(PartyRole role, float time, Soaks slip, bool tooSoon = false)
    {
        NoteKind(role, slip);
        var (shape, place) = (The(TheShared), PlaceOf(TheShared));
        var others = Sharers.Where(r => r != role).ToList();
        const string wait = "You can wait right on it: it doesn't burst before the shapes start moving.";
        var back = $"As soon as it has burst, go back to the middle.{(MathF.Abs(TheShared.Place.X) > MathF.Abs(TheTouchedOnes.At.X) ? " The other round one at that hole is still between you and the middle, so go around it or let it pass." : "")}";
        var fix = tooSoon ? $"You were at the correct shape. Wait until {You(others)} {Verb(others, "are", "is")} right next to you before you step into it. It moves slowly, so there's time." : slip switch
        {
            Soaks.LeftEarly => $"You were at the correct shape. Stay right there with {You(others)}, {place}, until it has burst. {back}",
            Soaks.Late => $"You were on your way to the correct shape. Set off as soon as the shapes have flown out, and be there before they start moving: {shape}, {place}. {wait} {back}",
            Soaks.StoodBeside => $"You were at the correct shape. Go right up to it, close to {You(others)}. The burst only reaches {Yalms(5f)}. {wait} {back}",
            Soaks.AtTheOther => $"The one in the north is for the tank. Yours is the one in the south: {shape}, {place}. Take it together with {You(others)}. {wait} {back}",
            _ => $"You had Mutation β, so when the shapes have flown out, go to {shape}, {place}, together with {You(others)}. {wait} {back}",
        };
        return Do(role, time, fix, TouchRule) with { Where = Flat(TheShared.Place), Pictures = [TheShapes(role, time, TheShared)] };
    }

    private Fix TanksShapeMove(PartyRole tank, float time, bool tooLittle = false)
        => Do(tank, time, $"{(tooLittle ? $"You were at the correct shape. Press a cooldown right before you touch it: {The(TheTanks)}, {PlaceOf(TheTanks)}." : $"The one in the north is yours alone: {The(TheTanks)}, {PlaceOf(TheTanks)}. Go there when the shapes have flown out, and have a cooldown up for it.")} You can wait right on it: it doesn't burst before the shapes start moving. As soon as it has burst, go back to the middle.", TouchRule)
            with { Where = Flat(TheTanks.Place), Pictures = [TheShapes(tank, time, TheTanks)] };

    private Fix StayAwayMove(PartyRole role, float time)
        => Do(role, time, "You had Mutation α, so stay in the middle, close to him, until it has run out. The two shapes that get touched are far enough away from there, and the others drift into their holes without coming near you.", $"Mutation α and Mutation β are the opposite of each other: with α nothing may hit you, with β something has to. That's why only the four with β go out to the shapes. {TouchRule}")
            with { Pictures = [TheShapes(role, time, null)] };

    private Fix WalkAroundThem(PartyRole role, float time)
        => Do(role, time, "Go around the shapes until they've all gone into their holes. If one is in your way, wait for it to pass. They only move at a slow walk.", "Only two of the eight get touched, both by the ones with Mutation β, right when they start moving. A shape that has burst waits a moment and then moves on, and it can burst again.")
            with { Pictures = [WholeFloor("The shapes", "They all move straight to their hole. You were at the X.", SpotOf(role, time), Shapes(time), [BigX(At(role, time))])] };

    private const string HoleRule = "Each hole lets out what it swallowed, first the ones that went in first and then the rest. Always stand at the hole that's about to let out the green ring and the orange bow tie. Right next to it you're inside the ring, and straight north or south of it the bow tie misses you.";

    private string FirstHoleRule
        => $"Which hole is first depends on the two shapes that were so close to it. Green ring and orange bow tie: that hole is first. Blue orb and purple bow tie: the other one is, the one where shapes were touched. This time they were {ClosePair}, so {The(SafeAt(first: true))} was first. For the second attack it's always the other hole.";

    private Fix HoleMove(PartyRole role, bool first, Holes slip)
    {
        NoteKind(role, slip);
        var time = AttackAt(first);
        var (safe, spot) = (SafeAt(first), SpotOf(role, time));
        var place = $"straight {NorthOrSouth(spot)} of it, only a few steps away";
        var (from, over) = (SpotOf(role, FirstAttack), $"As soon as the first attack is over, run across to {The(SafeAt(first: false))}, and stop {NorthOrSouth(SpotOf(role, SecondAttack))} of it again.");
        var fix = (first, slip) switch
        {
            (_, Holes.TooFar) => $"You were at the correct hole. Go closer to it, {place}.{(first ? $" {over}" : "")}",
            (_, Holes.Beside) => $"You were at the correct hole. Stand {place}. West and east of it the orange bow tie gets you.{(first ? $" {over}" : "")}",
            (true, Holes.LeftEarly) => $"You were in the right place. Stay there until the first attack is over, and only then run across to {The(SafeAt(first: false))}. The second one takes a while.",
            (true, Holes.Late) => $"You were on your way to the correct hole. Set off when the last shapes have gone in, and stop {place}. {over}",
            (true, _) => $"Go to {The(safe)} when you've got your new letter, and stop {place}. {over}",
            (_, Holes.Late) => $"You were on your way to the correct hole. Set off the moment the first attack is over, and run straight across to {The(safe)}. Stop {place}.",
            (_, Holes.Stayed) => $"You were right for the first attack. As soon as it's over, run across to {The(safe)}, and stop {place}.",
            _ => $"As soon as the first attack is over, run across to {The(safe)}, and stop {place}.",
        };
        var at = At(role, time);
        return Do(role, time, fix, $"{HoleRule} {FirstHoleRule}") with
        {
            Pictures =
            [
                WholeFloor("The first attack", first ? "You were at the X." : "This one was fine.", from, Attack(first: true), first ? [BigX(at)] : []),
                WholeFloor("The second attack", first ? "Run across as soon as the first one is over." : "Run across as soon as the first one is over. You were at the X.", SpotOf(role, SecondAttack), Attack(first: false), StepFrom(from, SpotOf(role, SecondAttack)), first ? [] : [BigX(at)]),
            ],
        };
    }

    private Fix StackMove(PartyRole role, Stacks slip)
    {
        NoteKind(role, slip);
        var (alpha, goesIn) = (HasAlpha(role, second: true), GoesIn(role));
        var hole = The(SafeAt(first: false));
        const string cue = "When the second attack is over";
        var letter = alpha ? "Mutation α" : "Mutation β";
        var fix = slip switch
        {
            Stacks.LeftEarly => $"You were in the right place. Stay {(goesIn ? "right under him" : $"at {hole}")} with the other three until the stack has hit.",
            Stacks.Late => $"You were going to the right place. {(goesIn ? "Go right under him as soon as the second attack is over" : $"Stay near {hole} once the second attack is over, and be right at it before the cast bar is full")}. You can read off his cast bar which one it is before that.",
            _ when goesIn => $"{cue}, go right under him, together with everyone who has {letter}, and stay there until the stack has hit.",
            _ => $"{cue}, stay at {hole} with everyone who has {letter}, until the stack has hit.{(alpha ? " The four with Mutation β go under him." : " The four with Mutation α go under him.")}",
        };
        var at = At(role, Netherworld);
        return Do(role, Netherworld, fix, "His cast bar says Near or Far, and that's where the stack goes: to whoever is closest to him, or to whoever is farthest away. It's for the four with Mutation β, and by then the letters have swapped, so that's whoever had Mutation α first. With Near they go under him and the others stay out. With Far it's the other way round.") with
        {
            Pictures = [WholeFloor(NetherworldName, "The yellow circle is the stack. You were at the X.", SpotOf(role, Netherworld),
                [new MapMark(MarkKind.Diamond, 0f, 0f, HeStands, White) { Label = "him" }, new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(Everyone.First(r => !HasAlpha(r, second: true)), Netherworld), Yellow) { Size = TheStack?.Radius ?? 6f, Filled = true }], [BigX(at)])],
        };
    }

    // -- Pictures --

    private Picture TheShapes(PartyRole role, float time, M12sSphere? yours)
        => WholeFloor("The shapes", $"{(yours is null ? "The two in white rings get touched." : "Yours is in the white ring.")} You were at the X.", yours is null ? SpotOf(role, time) : Flat(yours.Place), Shapes(FliesOut), Rings(yours), [BigX(At(role, time))]);

    private IEnumerable<MapMark> Rings(M12sSphere? yours)
        => (yours is null ? new[] { TheTanks, TheShared } : [yours]).Select(s => new MapMark(MarkKind.Circle, 0f, 0f, Flat(s.Place), White) { Size = 2.4f });

    private IEnumerable<MapMark> Shapes(float time)
        => TheHoles.SelectMany(h => h.Spheres.Where(s => time < GoesInAt(s)).Select(s => new MapMark(MarkKind.Circle, 0f, 0f, PlaceAt(h, s, time, Touches), ColorOf(s.Kind)) { Size = 1.4f, Filled = true })
            .Append(new MapMark(MarkKind.Circle, 0f, 0f, Flat(h.At), Grey) { Size = 1.6f, Filled = true }));

    // As it goes when the correct two are touched.
    private IEnumerable<MapMark> Attack(bool first)
    {
        var (safe, deadly) = (Flat(SafeAt(first).At), Flat(DeadlyAt(first).At));
        yield return new MapMark(MarkKind.Ring, 0f, 0f, safe, Green) { Inner = InsideTheRing, Size = 13f, Filled = true };
        foreach (var (at, kind) in new[] { (safe, SphereKind.Fire), (deadly, SphereKind.Thunder) })
            foreach (var turned in new[] { 0f, MathF.PI })
                yield return new MapMark(MarkKind.Cone, 0f, 0f, at, ColorOf(kind)) { Size = 13f, Angle = turned + (kind == SphereKind.Fire ? MathF.PI / 2f : 0f), Width = MathF.PI / 3f, Filled = true };
        yield return new MapMark(MarkKind.Circle, 0f, 0f, deadly, Blue) { Size = 8f, Filled = true };
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1UtopianSkyReview(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruP1TankRecord tanks) : FruP1Review(pull, state, strat, tanks)
{
    public const float MarkExplodes = 33.06f;
    private const float ArmsUp = FruP1SkyWatch.ArmsUp, OutOfSight = 35.85f, Lines = 41.94f, Sinbound = 42.75f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Utopian Sky", "The boss's cast bar before he disappears. Red means two stacks for four at the end, and purple means a spread."),
        Name("image", "A copy of the Fatebreaker. Eight of them stand around the arena, and you only see the ones close to you. Three raise an arm.", "images"),
        Name("Blasting Zone", "A line straight across the arena from each image that raised its arm."),
        Name("Sinbound Fire", "Two stacks for four, on both tanks or on both healers."),
        Name("Sinbound Thunder", "A spread, one circle on each player."),
        BurnMarkName, PowderMarkTrailName, Fatebreaker,
    ];

    protected override string ConesSignal => "";
    private bool Stacks => Rolls.UtopianSky == UtopianSkyKind.Stacks;
    private string Last => Stacks ? "Sinbound Fire" : "Sinbound Thunder";
    private Direction Mine(PartyRole role) => Strat.SkyImage(role);
    private bool Swings(Direction at) => Rolls.SwingingImages.Any(d => d.Index() == at.Index());
    private static Vector2 Edge8(Direction at) => Bearing(at.Index() * 45f) * 20f;
    private static string Named(Direction at) => TrueDir(Edge8(at));
    private string SafeLine => Rolls.SafeLine.Index() % 4 == 0 ? "north to south" : $"{Named(Direction.All[Rolls.SafeLine.Index() % 4 + 4])} to {Named(Direction.All[Rolls.SafeLine.Index() % 4])}";
    private static bool FirstEnd(PartyRole role) => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;
    private IReadOnlyList<PartyRole> SameEnd(PartyRole role) => Everyone.Where(r => r != role && FirstEnd(r) == FirstEnd(role)).ToList();
    private string Arms(PartyRole role) => Swings(Mine(role)) ? "had its arm up" : Swings(Mine(role).Flip()) ? "had its arm down, and the one across from it had it up" : "had its arm down, and so did the one across";

    protected override void Describe()
    {
        Fact("Utopian Sky", Stacks ? "two stacks at the end" : "a spread at the end");
        Fact("Your image", r => $"{Named(Mine(r))}, it {Arms(r)}");
        Fact("Safe line", SafeLine);
        BurnMarkStep(FruP1CyclonicBreakReview.TrailLands, MarkExplodes);
        Step("Arms", OutOfSight, "Three of the eight images raised an arm. Each of those cuts a line across the arena, and one line stays free.", r => $"{Your(r)} image, {Named(Mine(r))}, {Arms(r)}. {You(r)} {Was(r)} {Ground(At(r, OutOfSight))}.");
        Step("Blasting Zone", Lines, $"Three lines across the arena. Only {SafeLine} is free.", r => Around(Lines, ActionId.BlastingZone).Any(h => h.Hits.Contains(r)) ? $"A line hit {You(r)}, {Ground(At(r, Lines))}." : $"{You(r)} {Was(r)} out of all three, {Ground(At(r, Lines))}.");
        Step(Last, Sinbound, Stacks ? "Two stacks for four, one at each end." : "A circle on everyone.", r => Around(Sinbound, ActionId.SinboundFire, ActionId.SinboundThunder).Where(h => h.Hits.Contains(r)).ToList() switch
        {
            [] => $"It didn't hit {You(r)}.",
            [var one] => Stacks ? $"{You(r)} {Was(r)} in a stack of {one.Hits.Count}." : $"Only {Your(r)} own hit {Them(r)}.",
            var more => $"{Count(more.Count)} hit {You(r)}.",
        });

        foreach (var at in Direction.All)
        {
            var up = Swings(at);
            Draw(new MapMark(MarkKind.Diamond, 30.7f, up ? ArmsUp : OutOfSight, Edge8(at) * 0.97f, Grey));
            if (up) Draw(new MapMark(MarkKind.Diamond, ArmsUp, 44.2f, Edge8(at) * 0.97f, Red) { Label = "arm up" });
        }
        foreach (var line in Pull.HitsOf(ActionId.BlastingZone))
            if (Shape(line, ArmsUp, line.Time, Orange) is { } warning) Draw(warning with { Filled = false });
        DrawTheMark(FruP1CyclonicBreakReview.TrailLands, MarkExplodes);
    }

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Is(ActionId.BlastingZone)) return InALine(f);
        if (f.Is(ActionId.SinboundFire)) return SharedHit(f, 4, "Sinbound Fire", SkyMove);
        if (f.Is(ActionId.SinboundThunder)) return TwoOnOne(f, "Sinbound Thunder", SkyMove);
        return TankMistake(f, FruP1CyclonicBreakReview.TrailLands, MarkExplodes);
    }

    private Finding? InALine(Failure f) => Misled(f) ?? Stood(f, by => Paced(by, f.HitTime,
        $"{You(by)} left the free line before Blasting Zone had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to the free line when Blasting Zone hit.",
        $"{You(by)} stood {Ground(At(by[0], f.HitTime))} for Blasting Zone, and that line wasn't free.", $"{You(by)} weren't on the free line for Blasting Zone."),
        SkyMove, "Every image with its arm up cuts straight across the arena to the image on the other side, and the line kills.");

    // They went to a line that only looked free, by who had stepped in and who hadn't.
    private Finding? Misled(Failure f)
    {
        var watch = new FruP1SkyWatch(State, Mine);
        foreach (var frame in Pull.Frames.Where(p => p.Time < Lines))
            watch.Look(frame.Time, Everyone.Where(r => frame.Seats[(int)r] is { Alive: true }).Select(r => (r, frame.Seats[(int)r]!.Value.At)));
        var free = Rolls.SafeLine.Index() % 4;
        if (watch.FreeLine(watch.LastMoment) is not { } looked || !Noted($"what looked free wasn't, it was the line of {Named(Direction.All[looked])}", looked != free)) return null;

        var wrong = watch.Taken(free) is { } step && step.At <= watch.LastMoment;
        var by = wrong ? watch.Taken(free)!.Value.By : Everyone.First(r => Swings(Mine(r)) && Mine(r).Index() % 4 == looked);
        var late = !wrong && watch.Taken(looked) is not null;
        var there = f.Victims.Where(v => v != by && Alive(by, ArmsUp) && (Lane(f.Hit) == looked || OnTheWay(v, f.HitTime))).ToList();
        if (there.Count == 0) return null;
        IReadOnlyList<PartyRole> whose = [by];
        return wrong
            ? BlameIn("Arms", watch.LastMoment, whose, $"{You(by)} stepped in, but {Your(by)} image had its arm down, and so did the one across.",
                $"That told everyone {Your(by)} line wasn't free, when it was the only free one. So they went to another line, and Blasting Zone cut through it.", StayMove(by))
            : BlameIn("Arms", watch.LastMoment, whose, late ? $"{You(by)} stepped in too late after {Your(by)} image raised its arm." : $"{You(by)} didn't step in when {Your(by)} image raised its arm.",
                late ? $"Nobody else could see that arm. By the time {You(by)} stepped in, the others had already picked {Your(by)} line, and they couldn't get off it before Blasting Zone."
                    : $"Nobody else could see that arm, so two lines looked free. The others went to {Your(by)} line, and Blasting Zone cut through it.", StepInMove(by));
    }

    private static int Lane(PullHit line) => (int)MathF.Round(float.RadiansToDegrees(MathF.Atan2(line.Caster.X, -line.Caster.Y)) / 45f + 8f) % 4;

    // -- What to do instead --

    private static readonly string EndsRule = $"MT, H1, M1 and R1 take the end that's farther west, or north when the line runs north to south. The other four take the other end.";

    private string SkyRule => $"Three images raise an arm, and each one cuts through the middle to the image across from it. That leaves one free line, and nobody can see all eight images alone. So everyone checks one, and whoever sees an arm go up steps in. {EndsRule} {(Stacks ? "The four at each end stack." : "The four at each end spread out.")}";

    private Fix StepInMove(PartyRole role)
        => Do(role, Lines, $"You were at your own image, {Toward(Edge8(Mine(role)))}. As soon as you see its arm go up, step in toward the middle, about halfway. That's the only way the others can tell that your line isn't free. Then look for the two people across from each other who both stayed at the wall. This time that was {SafeLine}, so go {Ground(SpotOf(role, Lines))}, and stay until {(Stacks ? "the stack" : "the spread")} has hit too.", SkyRule);

    private Fix StayMove(PartyRole role)
        => Do(role, Lines, $"You were at your own image, {Toward(Edge8(Mine(role)))}. Its arm stayed down, so stay at the wall and look at the person across from you. They stayed out too, so yours was the free line. Go {Ground(SpotOf(role, Lines))}, and stay until {(Stacks ? "the stack" : "the spread")} has hit too.", SkyRule);

    private Fix SkyMove(PartyRole role)
    {
        var (home, end) = (Edge8(Mine(role)), SpotOf(role, Lines));
        var look = Swings(Mine(role)) ? "Its arm was up, so step in toward the middle right away. That shows the others that your line isn't free."
            : Swings(Mine(role).Flip()) ? $"Its arm was down, but {You(Everyone.First(r => Mine(r).Index() == Mine(role).Flip().Index()))} came in from the other side, so your line wasn't free either."
            : $"Its arm was down, and {You(Everyone.First(r => Mine(r).Index() == Mine(role).Flip().Index()))} stayed out on the other side too. So yours was the free line.";
        return Do(role, Lines, $"When he disappears, go to the image at your own edge, {Toward(home)}, and look at its arm. {look} Then look for the two people across from each other who both stayed at the wall. This time that was {SafeLine}, so go {Ground(end)}, and stay until {(Stacks ? "the stack" : "the spread")} has hit too.",
            SkyRule);
    }
}

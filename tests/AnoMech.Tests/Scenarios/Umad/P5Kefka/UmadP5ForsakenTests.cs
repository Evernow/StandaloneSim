using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Umad.UmadConstants;
using static AnoMech.Tests.KefkaPart;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// The sets are called at 11.49 and every 8.16 after that; the puddles land 5.05 later, the stack 5.1 and the floor breaks at 5.65.
public class UmadP5ForsakenTests
{
    private const float HoleRadius = 8f, HalfWay = 6.75f, Out = 13.5f;
    private static float Called(int set) => 11.49f + 8.16f * set;

    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);

    private static NegativeRun<UmadP5KefkaScenario> Forsaken(PartyRole player, int strat = 0) => Negative<UmadP5KefkaScenario>(player, strat).Overrides<object>(From(UmadP5Part.Forsaken));

    private static bool IsEdge(Vector2 at) => MathF.Abs(at.X) < 0.1f != MathF.Abs(at.Y) < 0.1f;
    private static bool IsCorner(Vector2 at) => MathF.Abs(at.X) > 0.1f && MathF.Abs(at.Y) > 0.1f;

    [Test]
    public void TheMiddleThenTheCornersThenThreeEdgesBreakAndTheStacksStayOnTheFloor([ValueSource(nameof(Strats))] int strat, [Range(1, 8)] int seed)
    {
        var pull = KefkaPull.Play(strat, seed, UmadP5Part.Forsaken);
        Assert.That(pull.Run.Passed, pull.Run.ToString);
        var begins = StartOf(UmadP5Part.Forsaken);
        List<Vector2> Of(uint action, int set) => pull.HitsOf(action).Where(h => MathF.Abs(h.Time - begins - Called(set) - 5.05f) < 0.4f).Select(h => h.Hit.Centre).ToList();
        TestContext.Out.WriteLine(string.Join(", ", pull.HitsOf(ActionId.ForsakenGround, ActionId.ForsakenPuddle, ActionId.ForsakenBonds).Select(h => $"{h.Hit.ActionId} {h.Time - begins:F2}")));
        var broken = new List<Vector2>();
        Assert.Multiple(() =>
        {
            for (var set = 0; set < 4; set++)
            {
                var (holes, puddle) = (Of(ActionId.ForsakenGround, set), Of(ActionId.ForsakenPuddle, set).Single());
                Assert.That(holes, Has.Count.EqualTo(2), $"set {set + 1}");
                Assert.That(set switch
                {
                    0 => holes.Contains(Vector2.Zero) && holes.Count(IsCorner) == 1,
                    1 => holes.All(IsCorner),
                    2 => holes.Count(IsCorner) == 1 && holes.Count(IsEdge) == 1,
                    _ => holes.All(IsEdge),
                }, $"set {set + 1}: {string.Join(", ", holes)}");
                broken.AddRange(holes);
                var stack = pull.HitsOf(ActionId.ForsakenBonds).Single(h => MathF.Abs(h.Time - begins - Called(set) - 5.1f) < 0.4f).Hit;
                Assert.That(stack.Hits, Has.Count.EqualTo(8), $"set {set + 1}");
                foreach (var role in PerRole.All)
                {
                    var at = pull.At(role, begins + Called(set) + 5.05f);
                    Assert.That(broken.Append(puddle).Min(hole => Vector2.Distance(hole, at)), Is.GreaterThan(HoleRadius), $"{role} in set {set + 1}");
                }
            }
            Assert.That(broken.Distinct().Count(), Is.EqualTo(8));
        });
    }

    [Test]
    public void StayingWhereItWasCalledPutsThemInItsPuddle([ValueSource(nameof(Strats))] int strat)
        => Forsaken(CasterDps, strat).StrayFrom(Called(0), Called(0) + 5.3f, _ => strat == 2 ? new Vector2(HalfWay, -HalfWay) : new Vector2(0f, 9.5f))
            .ShouldKill(ActionId.ForsakenPuddle, CasterDps).WindowSays("a puddle of the first set").WindowSays("Leave as soon as you see the puddles");

    [Test]
    public void OnePersonElsewhereKillsTheOtherSeven()
        => Forsaken(PhysRangedDps).Overrides<object>(o =>
            {
                From(UmadP5Part.Forsaken)!(o);
                ((UmadP5KefkaStateOverrides)o).Forsaken.StackTarget = MainTank;
            }).StrayFrom(Called(0) + 0.5f, Called(0) + 6.6f, _ => new Vector2(-HalfWay, -HalfWay))
            .ShouldKill(ActionId.ForsakenBonds, AllBut(PhysRangedDps)).WindowSays("Forsaken Bonds").WindowSays("all eight move");

    // On the way to the next corner before the puddles show, in every seat and every strat, wherever they land.
    [Test]
    public void LeavingBeforeThePuddlesShowWipesEveryTime([ValueSource(nameof(Strats))] int strat, [Range(0, 3)] int set, [Values] PartyRole player)
    {
        const float leaves = 1.2f;
        for (var seed = 1; seed <= 3; seed++)
        {
            (Vector3 From, float Way)? start = null;
            var pull = KefkaPull.Play(strat, seed, UmadP5Part.Forsaken, person: player, does: p =>
            {
                if (p.Time < Called(set) - leaves) { KefkaPull.Walks(player)(p); return; }
                var broken = p.World.SimEvents.Recorder!.Pull.HitsOf(ActionId.ForsakenGround).Select(hit => new Vector3(hit.Centre.X, 0f, hit.Centre.Y));
                start ??= (p.Member(player)!.Position, AlongTheMiddle(p.Member(player)!.Position, 40f) is var next && broken.Any(hole => Vector3.Distance(hole, next) < HoleRadius) ? -1f : 1f);
                p.Member(player)!.SetPosition(AlongTheMiddle(start.Value.From, start.Value.Way * (p.Time - Called(set) + leaves) * 40f));
            }, stopAt: StartOf(UmadP5Part.Forsaken) + Called(set) + 1f);
            WipesAtTheCall(pull, set, player);
            var instead = Voice.Render(pull.Run.Review!.Mistakes[0].Fixes[0].Instead, player, pull.Run.Review.Seats);
            Assert.That(instead, Does.Contain("until you see the").And.Contain("puddles on the floor"));
            Assert.That(Voice.Render(pull.Run.Review.Mistakes[0].How, player, pull.Run.Review.Seats), Does.Contain("In the real fight"));
        }
    }

    // Clockwise, between the hole in the middle and the ones at the wall.
    private static Vector3 AlongTheMiddle(Vector3 from, float degrees)
        => Vector3.Transform(Vector3.Normalize(from) * 9.5f, Quaternion.CreateFromAxisAngle(Vector3.UnitY, -degrees * MathF.PI / 180f));

    [Test]
    public void WhoeverNeverCameToThePartyIsTold([Values(MainTank, CasterDps)] PartyRole player)
    {
        var pull = KefkaPull.Play(0, 1, UmadP5Part.Forsaken, person: player, does: p => p.Member(player)!.SetPosition(new Vector3(0f, 0f, -Out)), stopAt: StartOf(UmadP5Part.Forsaken) + Called(0) + 1f);
        WipesAtTheCall(pull, 0, player);
        Assert.That(Voice.Render(pull.Run.Review!.Mistakes[0].What, player, pull.Run.Review.Seats), Is.EqualTo("You weren't with the party when the first puddles were called."));
    }

    private static void WipesAtTheCall(KefkaPull pull, int set, PartyRole by)
    {
        Assert.That(pull.Run.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All), pull.Run.ToString());
        Assert.That(pull.Run.Deaths.Select(d => d.Time), Has.All.EqualTo(pull.ToRunClock(StartOf(UmadP5Part.Forsaken) + Called(set))).Within(0.1f));
        Assert.That(pull.Run.FirstReviewProblem(), Is.Null);
        Assert.That(pull.Run.Review!.Mistakes[0].By, Is.EqualTo(new[] { by }));
    }

    // A step or two ahead, as people are.
    [Test]
    public void AStepAheadOfThePartyIsFine([ValueSource(nameof(Strats))] int strat, [Range(1, 6)] int seed)
    {
        const float ahead = 3.5f, runsAhead = 0.6f, comesBack = 0.4f;
        var pull = KefkaPull.Play(strat, seed, UmadP5Part.Forsaken, person: PhysRangedDps, does: p =>
        {
            KefkaPull.Walks(PhysRangedDps)(p);
            if (p.Member(PhysRangedDps) is not { } me || !Enumerable.Range(0, 4).Any(set => p.Time > Called(set) - runsAhead && p.Time < Called(set) + comesBack)) return;
            me.SetPosition(me.Position + Vector3.Normalize(new Vector3(-me.Position.Z, 0f, me.Position.X)) * ahead);
        });
        Assert.That(pull.Run.Deaths, Is.Empty, pull.Run.ToString());
    }

    [Test]
    public void TheHoleInTheMiddleTakesWhoeverCutsAcrossIt([Values(MainTank, MeleeDpsB)] PartyRole player)
        => Forsaken(player).StrayFrom(Called(1) + 0.5f, Called(1) + 2.5f, _ => Vector2.Zero)
            .ShouldKill(TheEnvironment, player).WindowSays("into the hole in the middle").WindowSays("around the outside of the hole in the middle");

    [Test]
    public void WhoeverStillStandsThereWhenTheFloorBreaksFalls()
        => Forsaken(ShieldHealer).StrayFrom(Called(0) + 5.15f, Called(0) + 6.6f, _ => Vector2.Zero)
            .ShouldKill(TheEnvironment, ShieldHealer).WindowSays("in the middle");

    [Test]
    public void TheWallStillKillsAroundTheHoles()
        => Forsaken(CasterDps).StrayFrom(Called(3) + 6f, Called(3) + 8f, at => Vector2.Normalize(at) * 21f).ShouldKill(TheEnvironment, CasterDps);

    // A puddle in the open leaves both corners beside an edge, and never one across from it.
    [Test]
    public void TheFirstCornerIsBesideTheEdgeSomebodyStoodAt()
    {
        var corners = new HashSet<Vector2>();
        for (var seed = 1; seed <= 12; seed++)
        {
            var pull = KefkaPull.Play(0, seed, UmadP5Part.Forsaken, stopAt: StartOf(UmadP5Part.Forsaken) + Called(0) + 5.3f);
            Assert.That(pull.HitsOf(ActionId.ForsakenPuddle).Single().Hit.Centre, Is.EqualTo(new Vector2(0f, Out)).Using<Vector2>((a, b) => Vector2.Distance(a, b) < 0.1f));
            corners.Add(pull.HitsOf(ActionId.ForsakenGround).Select(h => h.Hit.Centre).Single(IsCorner));
        }
        Assert.That(corners.Select(c => c.Y), Has.All.GreaterThan(0f), "both in the south");
        Assert.That(corners.Select(c => MathF.Sign(c.X)).Distinct().Count(), Is.EqualTo(2), "either side");
    }
}

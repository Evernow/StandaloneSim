using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2LightRampant;

namespace AnoMech.Tests;

// The bots go where real players go, when they go. The expected places and moments are medians over real pulls.
public class FruP2LightRampantHumanBotsTests
{
    private const int Pulls = 24;
    private const float LineupDone = 9.2f, TowersHit = 19.02f, StacksHit = 25.02f, FirstOrbsBurst = 27.15f, LateOrbsBurst = 30.13f, OrbsAppear = 19.6f, BanishBallsAppear = 32f, MiddleTowerHits = 33.8f, BanishHits = 37.1f, HouseHits = 45.9f;
    private const float PuddleLandsBeforeTheHit = 0.35f, FirstHammer = 15.85f, BetweenHammers = 1.58f, PuddleRadius = 6f;

    private sealed record Seat(PartyRole Role, int? Tower, bool NorthStack, bool EarlyOrbStraightAhead, bool TakesTheMiddle, Func<float, Vector2> At, Func<float, float> LeavesAfter, Func<float, float> ArrivedBy);

    private static readonly Dictionary<int, List<List<Seat>>> played = [];

    private static IEnumerable<TestCaseData> Strats() => new FruP2LightRampantScenario().AiStrats.Select((ai, strat) => new TestCaseData(strat).SetArgDisplayNames(ai.Name));

    private static List<List<Seat>> Play(int strat)
    {
        if (played.TryGetValue(strat, out var known)) return known;
        var pulls = new List<List<Seat>>();
        for (var seed = 1; seed <= Pulls; seed++)
        {
            var (times, at) = (new List<float>(), PerRole.All.ToDictionary(r => r, _ => new List<Vector2>()));
            var (northOrbsFirst, pairs) = (seed % 2 == 0, seed % 4 < 2);
            var run = ScenarioRun.Execute(typeof(FruP2LightRampantScenario), strat, 7000 + seed, new ScenarioRunOptions
            {
                PlayerRole = (PartyRole)(seed % 8), WriteArtifactsOnFailure = false,
                Overrides = o => (((FruP2LightRampantStateOverrides)o).NorthOrbsFirst, ((FruP2LightRampantStateOverrides)o).Pairs) = (northOrbsFirst, pairs),
                Probe = p =>
                {
                    times.Add(p.Time);
                    foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position is { } where ? new(where.X, where.Z) : default);
                },
            });
            Assert.That(run.Passed, Is.True, $"seed {seed}: {run}");
            int Frame(float time) => times.FindIndex(t => t >= time) is >= 0 and var i ? i : times.Count - 1;
            pulls.Add(PerRole.All.Select(role =>
            {
                var walk = at[role];
                var north = walk[Frame(StacksHit)].Y < 0f;
                var tower = Enumerable.Range(0, 6).MinBy(i => Vector2.Distance(TowerAt(i), walk[Frame(TowersHit)]));
                return new Seat(role, Vector2.Distance(TowerAt(tower), walk[Frame(TowersHit)]) < FruP2LightRampantState.TowerRadius ? tower : null, north, north == northOrbsFirst, walk[Frame(MiddleTowerHits)].Length() < FruP2LightRampantState.TowerRadius, time => walk[Frame(time)],
                    time => walk.FindIndex(Frame(time), where => Vector2.Distance(where, walk[Frame(time)]) > 1f) is >= 0 and var gone ? times[gone] : times[^1],
                    time => times[walk.FindLastIndex(Frame(time), where => Vector2.Distance(where, walk[Frame(time)]) > 1.5f) + 1]);
            }).ToList());
        }
        return played[strat] = pulls;
    }

    private static Vector2 TowerAt(int tower) => new(FruP2LightRampantState.Tower(tower).X, FruP2LightRampantState.Tower(tower).Z);
    private static IEnumerable<Seat> Seats(int strat) => Play(strat).SelectMany(pull => pull);
    private static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;
    private static Vector2 InTheNorth(Seat seat, float time) => seat.At(time) * (seat.NorthStack ? 1f : -1f);

    [TestCaseSource(nameof(Strats))]
    public void TheyStandInTheOuterHalfOfTheirTowers(int strat)
        => Assert.That(Median(Seats(strat).Where(s => s.Tower is not null).Select(s => s.At(TowersHit - 0.1f).Length())), Is.EqualTo(18f).Within(0.5f));

    // The hammers' puddles, by how far out they land.
    [TestCase(0, 19f, 16.5f, 10.4f, 7.9f, 11.7f)]
    [TestCase(1, 3.6f, 6.4f, 9.6f, 9.1f, 10.5f)]
    [TestCase(2, 8f, 7.5f, 7.6f, 8.9f, 13.1f)]
    public void TheHammersWalkTheirPuddlesWhereRealPlayersDo(int strat, params float[] distances)
    {
        for (var drop = 0; drop < distances.Length; drop++)
            Assert.That(Median(Seats(strat).Where(s => s.Tower is null).Select(s => s.At(FirstHammer + BetweenHammers * drop - PuddleLandsBeforeTheHit).Length())), Is.EqualTo(distances[drop]).Within(1.5f), $"puddle {drop + 1}");
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyRunToTheStacksOneByOne(int strat)
    {
        var chained = Seats(strat).Where(s => s.Tower is not null).ToList();
        var leaves = chained.Select(s => s.LeavesAfter(TowersHit)).ToList();
        Assert.That(leaves.Min(), Is.GreaterThan(TowersHit + 0.4f), "gone before the towers were seen to go off");
        Assert.That(Median(chained.Where(s => s.Tower is 0 or 5).Select(s => s.LeavesAfter(TowersHit))), Is.EqualTo(20f).Within(0.35f));
        Assert.That(leaves.Max() - leaves.Min(), Is.GreaterThan(2f), "all at once");
        Assert.That(Median(chained.Select(s => s.ArrivedBy(StacksHit - 0.1f))), Is.EqualTo(23.4f).Within(0.7f));
        Assert.That(Median(Seats(strat).Select(s => Vector2.Distance(InTheNorth(s, StacksHit - 0.1f), new(5.8f, -17.3f)))), Is.LessThan(1f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyPassTheOrbsAsSoonAsTheFirstOnesBurst(int strat)
    {
        var leaves = Seats(strat).Select(s => s.LeavesAfter(FirstOrbsBurst - 0.1f)).ToList();
        Assert.That(leaves.Min(), Is.GreaterThan(FirstOrbsBurst + 0.2f), "gone before the burst was seen");
        Assert.That(Median(leaves), Is.EqualTo(27.9f).Within(0.3f));
        foreach (var straightAhead in new[] { true, false })
        {
            var (wait, passing) = straightAhead ? (new Vector2(11.7f, -14.4f), new Vector2(3.9f, -14.9f)) : (new Vector2(6f, -17.5f), new Vector2(11.2f, -11f));
            var group = Seats(strat).Where(s => s.EarlyOrbStraightAhead == straightAhead).ToList();
            Vector2 Usual(float time) => new(Median(group.Select(s => InTheNorth(s, time).X)), Median(group.Select(s => InTheNorth(s, time).Y)));
            Assert.That(Vector2.Distance(Usual(FirstOrbsBurst - 0.1f), wait), Is.LessThan(1f));
            Assert.That(Vector2.Distance(Usual(29.5f), passing), Is.LessThan(2f));
        }
    }

    [TestCaseSource(nameof(Strats))]
    public void TheFourWithTwoStacksAreInTheMiddleEarlyAndSpreadOverTheTower(int strat)
    {
        foreach (var pull in Play(strat)) Assert.That(pull.Count(s => s.TakesTheMiddle), Is.EqualTo(4));
        var four = Seats(strat).Where(s => s.TakesTheMiddle).ToList();
        Assert.That(Median(four.Select(s => s.At(32.5f).Length())), Is.LessThan(3f));
        Assert.That(Median(four.Select(s => s.At(MiddleTowerHits).Length())), Is.EqualTo(1.7f).Within(0.5f));
        Assert.That(Median(four.Select(s => s.LeavesAfter(MiddleTowerHits))), Is.EqualTo(34.9f).Within(0.4f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheOthersGoToTheirBanishSpotsWithoutWaitingForTheMiddleTower(int strat)
    {
        var others = Seats(strat).Where(s => !s.TakesTheMiddle).ToList();
        Assert.That(Median(others.Select(s => s.ArrivedBy(BanishHits))), Is.EqualTo(35f).Within(0.6f));
        Assert.That(Seats(strat).Select(s => Vector2.Distance(s.At(BanishHits - 0.25f), s.At(BanishHits))), Has.All.LessThan(0.3f), "still on the way when Banish hits");
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyreAtTheirHouseOfLightSpotsLongBeforeIt(int strat)
    {
        Assert.That(Median(Seats(strat).Select(s => s.LeavesAfter(BanishHits + 0.05f))), Is.EqualTo(38.8f).Within(0.9f));
        Assert.That(Median(Seats(strat).Select(s => s.ArrivedBy(HouseHits - 1f))), Is.EqualTo(39.9f).Within(0.9f));
        Assert.That(Seats(strat).Select(s => Vector2.Distance(s.At(43f), s.At(HouseHits))), Has.All.LessThan(0.1f));
    }

    // Their first puddle starts to burn while they walk past it.
    [TestCaseSource(nameof(Strats))]
    public void TheHammersKeepWellOutOfTheirOwnPuddles(int strat)
    {
        const float burnsAfterShowing = 1.5f, lastHammer = FirstHammer + 4 * BetweenHammers;
        var nearest = new Dictionary<int, float>();
        foreach (var seed in Enumerable.Range(1, 24).Append(479401939))
        {
            var (hammers, shown, near) = (new HashSet<PartyRole>(), new Dictionary<SimEventObject, float>(), float.MaxValue);
            ScenarioRun.Execute(typeof(FruP2LightRampantScenario), strat, seed, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false, StopAt = lastHammer,
                Probe = p =>
                {
                    if (p.Crossed(FirstHammer + BetweenHammers + 0.1f)) hammers.UnionWith(PerRole.All.Where(r => p.Member(r)!.HasStatus(FruConstants.StatusId.MagicVulnerabilityUp)));
                    foreach (var puddle in p.World.Children.OfType<SimEventObject>().Where(o => o.EObjRowId == FruConstants.EObjId.HolyPuddle)) shown.TryAdd(puddle, p.Time);
                    foreach (var (puddle, _) in shown.Where(s => p.Time >= s.Value + burnsAfterShowing))
                        near = hammers.Select(r => Vector3.Distance(p.Member(r)!.Position, puddle.Position)).Append(near).Min();
                },
            });
            Assert.That(hammers, Has.Count.EqualTo(2));
            nearest[seed] = near;
        }
        Assert.That(nearest.Where(n => n.Value < PuddleRadius + 0.3f), Is.Empty);
    }

    // The hammer player drops the last puddle by the wall, across the way to the stack.
    [TestCaseSource(nameof(Strats))]
    public void TheyGoAroundSomebodyElsesPuddles(int strat)
    {
        for (var seed = 1; seed <= 6; seed++)
        {
            var seat = (PartyRole)(seed % 8);
            var stray = Astray.Walk(seat, 20.9f, 22f, home => Vector2.Normalize(home) * MathF.Min(17f, home.Length() * 1.5f));
            var run = ScenarioRun.Execute(typeof(FruP2LightRampantScenario), strat, 7100 + seed, new ScenarioRunOptions
            {
                PlayerRole = seat, WriteArtifactsOnFailure = false, Takeovers = [new Takeover(20f, null)], Overrides = o => ((FruP2LightRampantStateOverrides)o).Duty[seat] = LightRampantDuty.Bait, Probe = stray,
            });
            Assert.That(run.Passed, Is.True, $"seed {seed}: {run}");
        }
    }

    // Each of these is dealt before the pull, and nobody can see it until later.
    [TestCase(OrbsAppear, TestName = "NoBotKnowsWhichOrbsAreFirstBeforeTheyShow")]
    [TestCase(BanishBallsAppear, TestName = "NoBotKnowsWhichBanishBeforeTheBallsShow")]
    public void NoBotKnowsBeforeItShows(float shows)
    {
        foreach (var strat in Strats().Select(s => (int)s.Arguments[0]!))
        {
            Dictionary<PartyRole, Vector3> At(bool other)
            {
                var at = new Dictionary<PartyRole, Vector3>();
                ScenarioRun.Execute(typeof(FruP2LightRampantScenario), strat, 77, new ScenarioRunOptions
                {
                    WriteArtifactsOnFailure = false, StopAt = shows,
                    Overrides = o => (((FruP2LightRampantStateOverrides)o).NorthOrbsFirst, ((FruP2LightRampantStateOverrides)o).Pairs) = (shows == OrbsAppear && other, shows == BanishBallsAppear && other),
                    Probe = p => { foreach (var r in PerRole.All) at[r] = p.Member(r)!.Position; },
                });
                return at;
            }

            var (one, another) = (At(false), At(true));
            Assert.That(PerRole.All.Select(r => Vector3.Distance(one[r], another[r])), Has.All.LessThan(0.01f), $"strat {strat}");
        }
    }
}

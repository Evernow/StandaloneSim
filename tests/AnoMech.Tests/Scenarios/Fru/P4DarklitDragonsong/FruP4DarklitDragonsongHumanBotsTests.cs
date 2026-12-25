using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The bots go where real players go, when they go. The expected places and moments are medians over real pulls.
public class FruP4DarklitDragonsongHumanBotsTests
{
    private const int Pulls = 24;
    private const float WingsBloom = 6.6f, ChainsAppear = 21.9f, TowersAppear = 24.1f, CursesStart = 28.9f, ConesHit = 33.05f, WingGlows = 35.3f, SpiritTakerJumps = 35.6f, WaterHits = 40.15f, FarDanceHits = 43.8f, NearDanceHits = 47f, AkhMornHits = 57.7f;

    private sealed record Seat(PartyRole Role, bool Chained, bool North, bool SafeHalfIsWest, Func<float, Vector2> At, Func<float, float> LeavesAfter);

    private static readonly Dictionary<int, List<Seat>> played = [];

    private static IEnumerable<TestCaseData> Strats()
    {
        var strats = new FruP4DarklitDragonsongScenario().AiStrats;
        for (var strat = 0; strat < strats.Count; strat++)
            if (strat != 1) yield return new TestCaseData(strat).SetArgDisplayNames(strats[strat].Name);
    }

    private static List<Seat> Play(int strat)
    {
        if (played.TryGetValue(strat, out var known)) return known;
        var seats = new List<Seat>();
        for (var seed = 1; seed <= Pulls; seed++)
        {
            var (times, at) = (new List<float>(), PerRole.All.ToDictionary(r => r, _ => new List<Vector2>()));
            var eastWing = seed % 2 == 0;
            var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), strat, 5000 + seed, new ScenarioRunOptions
            {
                PlayerRole = (PartyRole)(seed % 8), WriteArtifactsOnFailure = false,
                Overrides = o => ((FruP4DarklitDragonsongStateOverrides)o).EastWing = eastWing,
                Probe = p =>
                {
                    times.Add(p.Time);
                    foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position is { } where ? new(where.X, where.Z) : default);
                },
            });
            Assert.That(run.Passed, Is.True, $"seed {seed}: {run}");
            int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
            foreach (var role in PerRole.All)
            {
                var walk = at[role];
                var tower = walk[Frame(32.1f)];
                seats.Add(new Seat(role, MathF.Abs(tower.Y) > 5f, tower.Y < 0f, eastWing, time => walk[Frame(time)], time =>
                {
                    var gone = walk.FindIndex(Frame(time), where => Vector2.Distance(where, walk[Frame(time)]) > 0.1f);
                    return gone < 0 ? times[^1] : times[gone];
                }));
            }
        }
        return played[strat] = seats;
    }

    private static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;
    private static List<float> Leaves(int strat, float after) => Play(strat).Select(s => s.LeavesAfter(after)).ToList();

    [TestCaseSource(nameof(Strats))]
    public void EveryoneWaitsTogetherUntilTheWingsBloom(int strat)
    {
        var bait = ((IDarklitStrat)new FruP4DarklitDragonsongScenario().AiStrats[strat]).PuddleBait;
        Assert.That(Play(strat).Select(s => Vector2.Distance(s.At(WingsBloom - 0.1f), new(bait.X, bait.Z))), Has.All.LessThan(1f));
        var leaves = Leaves(strat, WingsBloom - 0.1f);
        Assert.That(leaves.Min(), Is.GreaterThan(WingsBloom), "gone before the puddles were down");
        Assert.That(Median(leaves), Is.EqualTo(7.2f).Within(0.3f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyreAtTheTowersAndConesBeforeTheChainsTurn(int strat)
    {
        Assert.That(Median(Leaves(strat, 22f)), Is.EqualTo(25.1f).Within(0.5f));
        Assert.That(Play(strat).Select(s => Vector2.Distance(s.At(CursesStart), s.At(32.1f))), Has.All.LessThan(0.5f));
    }

    [TestCaseSource(nameof(Strats))]
    public void ThoseWithoutAChainStandCloseToTheUsurper(int strat)
        => Assert.That(Median(Play(strat).Where(s => !s.Chained).Select(s => s.At(32.1f).Length())), Is.EqualTo(4.1f).Within(0.4f));

    [TestCaseSource(nameof(Strats))]
    public void TheySpreadOnceTheConesHaveHit(int strat)
    {
        var leaves = Leaves(strat, 32.5f);
        Assert.That(leaves.Min(), Is.GreaterThan(ConesHit + 0.3f), "too soon to have seen the cones");
        Assert.That(Median(leaves), Is.EqualTo(34f).Within(0.35f));
    }

    [TestCaseSource(nameof(Strats))]
    public void TheyStackASecondBeforeTheWaters(int strat)
    {
        Assert.That(Median(Leaves(strat, 36f)), Is.EqualTo(37.4f).Within(0.5f));
        Assert.That(Median(Play(strat).Select(s => s.At(39.8f).Length())), Is.EqualTo(8.2f).Within(0.7f));
    }

    // Once the tank has gone, the rest drift in one by one and gather in the middle after the second dance.
    [TestCaseSource(nameof(Strats))]
    public void TheyDriftBackInAfterTheWaters(int strat)
    {
        var rest = Play(strat).Where(s => s.At(FarDanceHits).Length() < 13f).ToList();
        Assert.That(Median(rest.Select(s => s.LeavesAfter(41f))), Is.EqualTo(44f).Within(0.6f));
        Assert.That(rest.Max(s => s.LeavesAfter(41f)) - rest.Min(s => s.LeavesAfter(41f)), Is.GreaterThan(3f), "all at once");
        Assert.That(rest.Select(s => s.LeavesAfter(NearDanceHits - 0.2f)), Has.All.GreaterThan(NearDanceHits));
        Assert.That(Median(rest.Select(s => s.LeavesAfter(NearDanceHits - 0.2f))), Is.LessThan(AkhMornHits - 5f));
    }

    // Real tanks cross the arena in about one pull in four.
    [TestCaseSource(nameof(Strats))]
    public void TheTankTakesSomberDanceAtTheNearWallUnlessOracleIsThere(int strat)
    {
        var tanks = Play(strat).Where(s => s.At(FarDanceHits).Length() >= 13f).ToList();
        Assert.That(tanks, Has.Count.EqualTo(Pulls));
        Assert.That(tanks.Count(s => s.At(FarDanceHits).X < 0f != s.SafeHalfIsWest), Is.InRange(Pulls / 10, Pulls / 2));
        Assert.That(Median(tanks.Select(s => s.LeavesAfter(40.2f))), Is.EqualTo(41.1f).Within(0.4f));
    }

    // Each of these is dealt before the pull, and nobody can see it until later.
    [TestCase(ChainsAppear, TestName = "NoBotKnowsWhoGetsAChainBeforeItShows")]
    [TestCase(SpiritTakerJumps, TestName = "NoBotKnowsWhoSpiritTakerIsForBeforeItLands")]
    [TestCase(WingGlows, TestName = "NoBotKnowsWhichWingBeforeItGlows")]
    public void NoBotKnowsBeforeItShows(float shows)
    {
        foreach (var strat in Strats().Select(s => (int)s.Arguments[0]!))
        {
            Dictionary<PartyRole, Vector3> At(bool other)
            {
                var at = new Dictionary<PartyRole, Vector3>();
                ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), strat, 77, new ScenarioRunOptions
                {
                    WriteArtifactsOnFailure = false, StopAt = shows,
                    Overrides = o =>
                    {
                        var pins = (FruP4DarklitDragonsongStateOverrides)o;
                        var swapped = shows == ChainsAppear && other;
                        (pins.ChainedTank, pins.ChainedHealer) = swapped ? (OffTank, ShieldHealer) : (MainTank, RegenHealer);
                        pins.DpsOrder = swapped ? [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps] : [PhysRangedDps, CasterDps, MeleeDpsA, MeleeDpsB];
                        (pins.Shape, pins.TetherWaterIndex, pins.FreeWaterIndex) = swapped ? (1, 2, 3) : (0, 0, 0);
                        pins.SpiritTakerTarget = shows == SpiritTakerJumps && other ? OffTank : MeleeDpsA;
                        pins.EastWing = shows == WingGlows && other;
                    },
                    Probe = p => { foreach (var r in PerRole.All) at[r] = p.Member(r)!.Position; },
                });
                return at;
            }

            var (one, another) = (At(false), At(true));
            Assert.That(PerRole.All.Select(r => Vector3.Distance(one[r], another[r])), Has.All.LessThan(0.01f), $"strat {strat}");
        }
    }
}

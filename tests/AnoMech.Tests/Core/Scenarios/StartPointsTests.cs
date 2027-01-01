using System.Collections.Concurrent;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using AnoMech.Scenarios.Top.P6AlphaOmega;

namespace AnoMech.Tests;

// A whole phase played from any of its starts: that part alone, or on to the phase's end.
public class StartPointsTests
{
    // How far one part's last hits reach past the next one's start: TOP's second exaflares, 8.5 seconds into Cosmo Dive 2.
    private const float Tail = 10f;

    // How long each whole phase lasts, by scenario and strat.
    private static readonly ConcurrentDictionary<(Type, int), float> wholePhases = new();

    private static IEnumerable<TestCaseData> Starts()
        => from scenario in ScenarioCatalog.Create().Scenarios
           where scenario.StartPoints is not null
           from strat in scenario.AiStrats.Select((ai, index) => (ai, index))
           from start in Enumerable.Range(1, scenario.StartPoints!.All.Count - 1)
           select new TestCaseData(scenario.GetType(), strat.index, start).SetArgDisplayNames(scenario.FullName(), strat.ai.Name, scenario.StartPoints!.All[start].Label);

    private static ScenarioRun Play(Type scenario, int strat, int start, AfterStart then, int seed)
        => ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            Start = new StartPick(start, then),
        });

    [TestCaseSource(nameof(Starts))]
    public void KeepingGoingClearsAndReachesThePhasesEnd(Type scenario, int strat, int start)
    {
        var end = wholePhases.GetOrAdd((scenario, strat), _ => Play(scenario, strat, 0, AfterStart.Stop, 1).Length);
        var from = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenario).StartPoints!.All[start].Start;
        foreach (var seed in Enumerable.Range(start, TestContext.Parameters.Get("PracticeSeeds", 2)))
        {
            var run = Play(scenario, strat, start, AfterStart.KeepGoing, seed);
            Assert.That(run.Passed, run.ToString);
            Assert.That(from + run.Length, Is.EqualTo(end).Within(2f), run.ToString);
        }
    }

    [TestCaseSource(nameof(Starts))]
    public void OnePartAloneIsOverBeforeTheNextOneGetsGoing(Type scenario, int strat, int start)
    {
        var starts = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenario).StartPoints!.All;
        var run = Play(scenario, strat, start, AfterStart.Stop, 1);
        Assert.That(run.Passed, run.ToString);
        Assert.That(run.Length, Is.GreaterThan(10f), run.ToString);
        var next = start + 1 + (PlaysTheNextOneToo(scenario, start) ? 1 : 0);
        if (next < starts.Count) Assert.That(starts[start].Start + run.Length, Is.LessThan(starts[next].Start + Tail), run.ToString);
    }

    private static IEnumerable<TestCaseData> WholePhases()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.StartPoints is not null).Select(s => new TestCaseData(s.GetType()).SetArgDisplayNames(s.FullName()));

    // Whatever stands in the arena well into a part stands there too when a run starts at that part, or has since the phase began.
    [TestCaseSource(nameof(WholePhases))]
    public void NothingOfAnEarlierPartStaysInTheArena(Type scenario)
    {
        var starts = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenario).StartPoints!.All;
        var later = Enumerable.Range(2, starts.Count - 2).ToList();
        const float asItBegins = 0.5f;
        var whole = InTheArena(scenario, 0, [asItBegins, .. later.Select(start => starts[start].Start + Tail)]);
        var left = new List<string>();
        foreach (var (start, there) in later.Zip(whole.Skip(1)))
        {
            var fresh = InTheArena(scenario, start, [Tail])[0];
            left.AddRange(there.Where(kind => kind.Value > Math.Max(fresh.GetValueOrDefault(kind.Key), whole[0].GetValueOrDefault(kind.Key))).Select(kind => $"{starts[start].Label}: {kind.Value} of {kind.Key}, not {fresh.GetValueOrDefault(kind.Key)}"));
        }
        Assert.That(left, Is.Empty, () => string.Join("; ", left));
    }

    private static List<Dictionary<string, int>> InTheArena(Type scenario, int start, List<float> times)
    {
        var seen = new List<Dictionary<string, int>>();
        var now = new Dictionary<string, int>();
        ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, StopAt = times[^1] + 0.5f,
            Start = new StartPick(start, AfterStart.KeepGoing),
            Probe = p =>
            {
                if (seen.Count == times.Count) return;
                now = p.World.Children.OfType<SimEventObject>().Where(o => o.IsAlive).GroupBy(o => $"object {o.EObjRowId:X}").ToDictionary(kind => kind.Key, kind => kind.Count());
                if (p.Time >= times[seen.Count]) seen.Add(now);
            },
        });
        // The last part may be over sooner.
        while (seen.Count < times.Count) seen.Add(now);
        return seen;
    }

    // Paradise Regained is practiced with the Polarizing Strikes that come out of its last tower.
    private static bool PlaysTheNextOneToo(Type scenario, int start)
        => scenario == typeof(FruP5PandoraScenario) && (P5Practice)start is P5Practice.ParadiseRegainedOne or P5Practice.ParadiseRegainedTwo;

    [TestCase(typeof(FruP5PandoraScenario), 5, AfterStart.KeepGoing, "Start: Fulgent Blade 2 (1:57), then keep going")]
    [TestCase(typeof(TeaP3AlexanderPrimeScenario), 4, AfterStart.Stop, "Start: Wormhole (1:53), then stop")]
    [TestCase(typeof(TeaP4PerfectAlexanderScenario), 2, AfterStart.KeepGoing, "Start: Optical Sight (0:36), then keep going")]
    [TestCase(typeof(TopP6AlphaOmegaScenario), 8, AfterStart.KeepGoing, "Start: Cosmo Meteor (2:50), then keep going")]
    [TestCase(typeof(AssZelessScenario), 3, AfterStart.Stop, "Start: Banishment (2:03), then stop")]
    // Each repeat is a run that stops.
    [TestCase(typeof(TopP6AlphaOmegaScenario), 8, AfterStart.Repeat, "Start: Cosmo Meteor (2:50), then stop")]
    [TestCase(typeof(TopP6AlphaOmegaScenario), 0, AfterStart.KeepGoing, "Start: Whole phase")]
    public void TheLobbySaysWhereItStartsAndWhatFollows(Type type, int picked, AfterStart then, string line)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == type);
        (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = (picked, then);
        Assert.That(scenario.SettingsSummary[0], Is.EqualTo(line));
    }

    [Test]
    public void TheLobbySaysItOnceAndInWords()
    {
        foreach (var scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.StartPoints is not null))
        {
            (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = (1, AfterStart.KeepGoing);
            Assert.That(scenario.SettingsSummary.Where(line => line.StartsWith("Start:")).ToList(), Has.Count.EqualTo(1), scenario.FullName());
            Assert.That(scenario.SettingsSummary.Where(line => line.Contains("KeepGoing") || line.StartsWith("Practice")), Is.Empty, scenario.FullName());
        }
    }

    [Test]
    public void ARunIsNamedAfterItsStart()
    {
        var scenario = new TopP6AlphaOmegaScenario();
        var starts = scenario.StartPoints!;
        Assert.That(scenario.NameWithStart("P6"), Is.EqualTo("P6"));
        starts.Picked = 8;
        Assert.That(scenario.NameWithStart("P6"), Is.EqualTo("P6: Cosmo Meteor"));
        starts.Then = AfterStart.KeepGoing;
        Assert.That(scenario.NameWithStart("P6"), Is.EqualTo("P6 from Cosmo Meteor"));
    }

    private static IEnumerable<TestCaseData> Lists()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.StartPoints is not null).Select(s => new TestCaseData(s.StartPoints!.All).SetArgDisplayNames(s.FullName()));

    [TestCaseSource(nameof(Lists))]
    public void TheListOpensWithTheWholeThingThenWhatItOpensWith(IReadOnlyList<StartPoint> starts)
    {
        Assert.Multiple(() =>
        {
            Assert.That((starts[0].Label, starts[0].Start), Is.EqualTo(("Whole phase", 0f)).Or.EqualTo(("Whole fight", 0f)));
            Assert.That(starts[1].Start, Is.Zero, $"{starts[1].Label} is not what it opens with");
            Assert.That(starts.Skip(1).Select(s => s.Start), Is.Ordered.And.Unique);
            Assert.That(starts.Select(s => s.Label), Is.Unique);
            Assert.That(starts.Select(s => s.Covers), Has.All.EndsWith("."));
        });
    }
}

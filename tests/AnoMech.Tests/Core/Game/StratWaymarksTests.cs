using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P1TeleTrouncing;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Scenarios.Uwu.P3TitanGaols;
using AnoMech.Scenarios.Uwu.UltimateAnnihilation;
using AnoMech.Scenarios.Uwu.UltimateSuppression;

namespace AnoMech.Tests;

// A strat whose party lays down its own waymark preset places that preset when it runs, whatever the
// player picked in the dropdown; any other strat places the player's pick.
public class StratWaymarksTests
{
    private const float Tolerance = 0.006f;

    // LPDU's posted UWU preset "LPDU v2.0", in world coordinates.
    private static readonly Dictionary<string, Vector2> LpduV2 = new()
    {
        ["A"] = new(99.875f, 93f), ["B"] = new(106.875f, 100f), ["C"] = new(99.875f, 107f), ["D"] = new(92.875f, 100f),
        ["One"] = new(99.875f, 82f), ["Two"] = new(86.875f, 87f), ["Three"] = new(107.817f, 106.197f), ["Four"] = new(99.875f, 100f),
    };

    private static IEnumerable<TestCaseData> StratsWithTheirOwnWaymarks()
        => from scenario in ScenarioCatalog.Create().Scenarios
           from strat in scenario.AiStrats.Select((ai, index) => (ai, index))
           where strat.ai.Waymarks is not null
           from picked in Enumerable.Range(0, scenario.Phase.Zone.WaymarkPresets.Count)
           select new TestCaseData(scenario.GetType(), strat.index, picked)
               .SetArgDisplayNames(scenario.FullName(), strat.ai.Name, $"picked {scenario.Phase.Zone.WaymarkPresets[picked].Name}");

    [TestCaseSource(nameof(StratsWithTheirOwnWaymarks))]
    public void AStratWithItsOwnWaymarksLaysThemDownWhateverThePlayerPicked(Type scenarioType, int strat, int picked)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenarioType);
        var own = scenario.Phase.Zone.WaymarkPresets.SingleOrDefault(p => p.Name == scenario.AiStrats[strat].Waymarks);
        Assert.That(own, Is.Not.Null, $"the zone has no preset {scenario.AiStrats[strat].Waymarks}");
        AssertPlaced(Placed(scenarioType, strat, picked), InWorld(scenario.Phase.Zone, own!));
    }

    private static IEnumerable<TestCaseData> UwuEuStrats()
        => from type in new[] { typeof(UwuP3TitanGaolsScenario), typeof(UltimateAnnihilationScenario), typeof(UltimateSuppressionScenario) }
           from picked in new[] { 0, 1 }
           select new TestCaseData(type, picked).SetArgDisplayNames(type.Name, $"picked {picked}");

    // UWU's EU strats lay down LPDU's own markers: 1 north, 2 north-west, 3 south-east, 4 centre.
    [TestCaseSource(nameof(UwuEuStrats))]
    public void UwusLpduStratsLayDownLpdusPostedWaymarks(Type scenarioType, int picked)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenarioType);
        var eu = scenario.AiStrats.Select((ai, index) => (ai, index)).Single(s => s.ai.Group == "EU").index;
        AssertPlaced(Placed(scenarioType, eu, picked), LpduV2);
    }

    // LPDU's posted UMAD preset "Dancing Mad LPDU", in world coordinates.
    private static readonly Dictionary<string, Vector2> DancingMadLpdu = new()
    {
        ["A"] = new(100f, 88f), ["B"] = new(112f, 100f), ["C"] = new(100f, 112f), ["D"] = new(88f, 100f),
        ["One"] = new(88f, 88f), ["Two"] = new(112f, 88f), ["Three"] = new(112f, 112f), ["Four"] = new(88f, 112f),
    };

    [Test]
    public void UmadsLpduStratsLayDownLpdusPostedWaymarks(
        [Values(typeof(UmadP1TeleTrouncingScenario), typeof(UmadP3BlackHoleScenario))] Type scenarioType, [Values(0, 1)] int picked)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenarioType);
        var eu = scenario.AiStrats.Select((ai, index) => (ai, index)).Single(s => s.ai.Group == "EU").index;
        AssertPlaced(Placed(scenarioType, eu, picked), DancingMadLpdu);
    }

    // The NA gaol strat brings no preset of its own: each pick, LPDU's included, is what it lays down.
    [TestCase(0)]
    [TestCase(1)]
    [TestCase(2)]
    public void AStratWithoutItsOwnWaymarksLaysDownThePlayersPick(int picked)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s is UwuP3TitanGaolsScenario);
        var na = scenario.AiStrats.Select((ai, index) => (ai, index)).First(s => s.ai.Group == "NA").index;
        AssertPlaced(Placed(typeof(UwuP3TitanGaolsScenario), na, picked), InWorld(scenario.Phase.Zone, scenario.Phase.Zone.WaymarkPresets[picked]));
    }

    private static Dictionary<string, Vector2> InWorld(IZone zone, WaymarkLayout layout)
        => layout.Markers.ToDictionary(m => m.Slot.ToString(), m => new Vector2(zone.Origin.X + m.Offset.X, zone.Origin.Z + m.Offset.Z));

    private static void AssertPlaced(Dictionary<string, Vector2> placed, Dictionary<string, Vector2> expected)
    {
        Assert.That(placed.Keys, Is.EquivalentTo(expected.Keys), "the waymarks placed");
        Assert.Multiple(() =>
        {
            foreach (var (slot, at) in expected)
                Assert.That(Vector2.Distance(placed[slot], at), Is.LessThan(Tolerance), $"waymark {slot} at {placed[slot]}, expected {at}");
        });
    }

    // Starts the scenario from the main window's picks and returns the waymarks the run placed.
    private static Dictionary<string, Vector2> Placed(Type scenarioType, int strat, int picked)
    {
        var fake = FakeGame.Install();
        Game? game = null;
        var log = TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f);
        fake.Timeline.Clock = () => game?.World.Events.Elapsed ?? 0f;
        DalamudServices.Install(nameof(Plugin.Log), log);
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        PerRole.ForceSeats = true;
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        try
        {
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            var before = fake.Timeline.Rows.Count;
            game.StartScenario(RunController.Params(new ScenarioSelection(scenario, strat, picked, 1, null), solo: false)!);
            for (var frame = 0; frame < 10 && !fake.Timeline.Rows.Skip(before).Any(r => r["kind"] == "waymarks"); frame++)
                fake.Frame(ScenarioRun.FrameSeconds, game.Tick);
            var detail = fake.Timeline.Rows.Skip(before).Last(r => r["kind"] == "waymarks")["detail"];
            return detail.Split(' ').ToDictionary(m => m[..m.IndexOf('=')], m =>
            {
                var xz = m[(m.IndexOf('(') + 1)..m.IndexOf(')')].Split(',');
                return new Vector2(float.Parse(xz[0], CultureInfo.InvariantCulture), float.Parse(xz[1], CultureInfo.InvariantCulture));
            });
        }
        finally
        {
            PerRole.ForceSeats = false;
            game.Dispose();
        }
    }
}

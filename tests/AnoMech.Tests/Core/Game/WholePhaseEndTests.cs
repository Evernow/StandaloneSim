using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// A whole phase ends where it was fought: the next one's arena, weather and music never come up.
public class WholePhaseEndTests
{
    private static IEnumerable<TestCaseData> WholePhases()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.StartPoints is not null).Select(s => new TestCaseData(s.GetType()).SetName($"ItEndsWhereItWasFought({s.FullName()})"));

    [TestCaseSource(nameof(WholePhases))]
    public void ItEndsWhereItWasFought(Type type)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == type);
        var last = scenario.StartPoints!.All.Count - 1;
        IReadOnlyList<(float At, IReadOnlyDictionary<string, string> Look)> looks = [];
        IReadOnlyList<ushort> tracks = [];
        var run = ScenarioRun.Execute(type, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, GodMode = true, Start = new StartPick(last, AfterStart.Stop),
            Finished = game => (looks, tracks) = ([.. game.Arena.History], [.. game.Music.Heard.Select(h => h.Track)]),
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(looks[^1].Look.GetValueOrDefault("weather"), Is.EqualTo(scenario.Phase.Weather?.ToString()), "the weather at the end");
            Assert.That(tracks, Is.SubsetOf(new[] { scenario.Phase.Bgm }), "the music");
        });
    }
}

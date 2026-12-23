using System.Text.Json;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Writes everything each scenario gave the client, as JSON rows, for comparing with what a plugin reads.
// Parameters: Out (folder), Seeds.
public class PluginSignalExportTests
{
    private static IEnumerable<TestCaseData> All()
        => ScenarioCatalog.Create().Scenarios.Select(s => new TestCaseData(s.GetType()).SetName($"Signals {s.FullName()}"));

    [Explicit]
    [TestCaseSource(nameof(All))]
    public void Export(Type scenarioType)
    {
        var folder = TestContext.Parameters.Get("Out");
        Assert.That(folder, Is.Not.Null.And.Not.Empty, "Out parameter (folder) is required.");
        Directory.CreateDirectory(folder!);
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenarioType);
        var runs = new List<object>();
        for (var seed = 1; seed <= TestContext.Parameters.Get("Seeds", 3); seed++)
        {
            FakeGame? game = null;
            var run = ScenarioRun.Execute(scenarioType, 0, seed, new ScenarioRunOptions { Finished = f => game = f });
            runs.Add(new { seed, elapsed = run.Elapsed, failure = run.Failure, rows = game!.Timeline.Rows });
        }
        File.WriteAllText(Path.Combine(folder!, scenarioType.Name + ".json"),
            JsonSerializer.Serialize(new { type = scenarioType.FullName, name = scenario.FullName(), territory = scenario.Phase.Zone.TerritoryId, runs }));
    }
}

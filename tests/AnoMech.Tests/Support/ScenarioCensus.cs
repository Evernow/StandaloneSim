using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Every strat of every scenario played solo, each once on the same seed, for a test that has to
// cover all the sim gives a client.
internal static class ScenarioCensus
{
    // played: the run's name, and its fake game once it's over. probe: the run's per-frame probe,
    // given its name.
    public static void EveryStrat(Action<string, FakeGame> played, Func<string, Action<ScenarioProbe>>? probe = null)
    {
        foreach (var scenario in ScenarioCatalog.Create().Scenarios)
        for (var strat = 0; strat < scenario.AiStrats.Count; strat++)
        {
            var run = $"{scenario.FullName()} [{scenario.AiStrats[strat].Name}]";
            ScenarioRun.Execute(scenario.GetType(), strat, 1, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false,
                Probe = probe?.Invoke(run),
                Finished = fake => played(run, fake),
            });
        }
    }
}

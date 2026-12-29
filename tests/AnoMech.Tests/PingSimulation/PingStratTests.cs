using AnoMech.Core.Game.Party;
using AnoMech.Core.Ping;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests.PingSimulation;

// Every strat with its hits decided as a simulated ping needs them to be, and which strats a slow
// connection kills: a bot on one still walks as the strat times it.
public class PingStratTests
{
    private static IEnumerable<(Type Scenario, int Strat)> All()
        => from scenario in ScenarioCatalog.Create().Scenarios
           from strat in scenario.AiStrats.Select((ai, index) => (ai, index))
           select (scenario.GetType(), strat.index);

    private static IEnumerable<TestCaseData> Strats() => All().Select(s => new TestCaseData(s.Scenario, s.Strat).SetArgDisplayNames(s.Scenario.Name, s.Strat.ToString()));

    private static ScenarioRun Play(Type scenario, int strat, PartyRole seat, int seed, Action<ScenarioProbe> probe)
        => ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions { PlayerRole = seat, WriteArtifactsOnFailure = false, Probe = probe });

    // For everyone without a ping it has to come out as ever.
    [TestCaseSource(nameof(Strats))]
    public void DecidingEveryHitLaterChangesNoOutcome(Type scenario, int strat)
    {
        var run = Play(scenario, strat, (PartyRole)(strat * 3 % 8), 3, p => p.World.Party.DecidesLate = true);
        Assert.That(run.Passed, run.ToString);
    }

    // Which strats leave a slow connection no room: for a person to read, not to pass. ANOMECH_PINGS: "0,76".
    // ANOMECH_PING_OUT: the file to add to.
    [Explicit]
    [TestCaseSource(nameof(Strats))]
    public void Sweep(Type scenario, int strat)
    {
        foreach (var ping in (Environment.GetEnvironmentVariable("ANOMECH_PINGS") ?? "76").Split(',').Select(int.Parse))
            foreach (var seat in Enum.GetValues<PartyRole>())
            {
                var run = Play(scenario, strat, seat, 1, p =>
                {
                    if (p.World.Party.Player is { Ping: null } player && p.Game.ActiveScenario is not null) player.SimulatePing(PingTiming.Of(ping));
                });
                var lines = run.Deaths.Select(d => $"{d.Role};{d.Time:F2};{d.Cause}").Append(run.Failure is { } failure ? $"FAIL;0;{failure}" : $"ran;{run.Elapsed:F0};")
                    .Select(l => $"{ping};{scenario.Name};{strat};{seat};{l}");
                File.AppendAllLines(Environment.GetEnvironmentVariable("ANOMECH_PING_OUT") ?? "ping-sweep.csv", lines);
            }
    }
}

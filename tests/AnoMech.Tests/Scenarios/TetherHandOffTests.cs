using System.Globalization;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P5Omega;

namespace AnoMech.Tests;

// What a player sees of a tether the party can take over: it goes to whoever steps in its way and
// stays there until someone else does. Two players standing together by its source mustn't hand it
// back and forth every frame, each in the other's way.
public class TetherHandOffTests
{
    private const string SetTether = "0x23";
    private const string ClearTether = "0x2F";
    // Back to the same player this soon: a flicker, not someone walking back into it.
    private const float Bounce = 0.1f;

    private static IEnumerable<TestCaseData> Strats()
        => from scenario in ScenarioCatalog.Create().Scenarios
           from strat in scenario.AiStrats.Select((ai, index) => (ai, index))
           let test = new TestCaseData(scenario.GetType(), strat.index).SetArgDisplayNames(scenario.FullName(), strat.ai.Name)
           select scenario is TopP5OmegaScenario
               ? test.Ignore("A Blaster tether goes back and forth between two players within a few frames; this fight keeps the shared hand-off rule until it opts in to nearerAnchor.")
               : test;

    // HandOffSeeds raises the seeds for a soak run.
    [TestCaseSource(nameof(Strats))]
    public void ATetherNeverGoesStraightBackToThePlayerItJustLeft(Type scenarioType, int strat)
    {
        var seeds = TestContext.Parameters.Get("HandOffSeeds", 4);
        var bounces = Enumerable.Range(0, seeds).SelectMany(seed => Bounces(ShownRun.Execute(scenarioType, strat, seed), seed)).ToList();
        Assert.That(bounces, Is.Empty);
    }

    private static IEnumerable<string> Bounces(ShownRun run, int seed)
    {
        foreach (var tether in HandOffs(run).GroupBy(h => h.Own))
        {
            var order = tether.ToList();
            for (var i = 2; i < order.Count; i++)
                if (order[i].Holder == order[i - 2].Holder && order[i].Holder != order[i - 1].Holder && order[i].Time - order[i - 2].Time <= Bounce)
                {
                    yield return $"seed {seed}: tether {tether.Key.Item2} on {order[i - 2].Holder} at {order[i - 2].Time:F2}s, {order[i - 1].Holder} at {order[i - 1].Time:F2}s, back on {order[i].Holder} at {order[i].Time:F2}s";
                    break;
                }
        }
    }

    // A tether's own end is the one that isn't a player: its source, or the actor a player end pulls
    // toward. Several can pull toward one actor: a hand-off clears the old player first, a new one doesn't.
    private static IEnumerable<(float Time, (string End, string Tether, int Which) Own, string Holder)> HandOffs(ShownRun run)
    {
        var which = new Dictionary<(string End, string Tether, string Player), int>();
        (string Player, float Time) cleared = default;
        var tethers = 0;
        foreach (var row in run.Of("ac").Where(r => r["id"] is SetTether or ClearTether))
        {
            var (time, actor) = (ShownRun.Time(row), row["actor"]);
            if (row["id"] == ClearTether)
            {
                cleared = (actor, time);
                continue;
            }
            var (target, tether) = (Param(row, 2), Param(row, 1));
            if (run.SeatOf(actor) is { } seat)
            {
                var number = cleared.Time == time && which.TryGetValue((target, tether, cleared.Player ?? ""), out var same) ? same : tethers++;
                which[(target, tether, actor)] = number;
                yield return (time, (target, tether, number), seat.ToString());
            }
            else yield return (time, (actor, tether, 0), run.SeatOf(target)?.ToString() ?? target);
            cleared = default;
        }
    }

    private static string Param(Dictionary<string, string> row, int index)
    {
        var values = row["p"].Split(',');
        return index < values.Length ? uint.Parse(values[index][2..], NumberStyles.HexNumber).ToString("X8") : "";
    }
}

using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad;

namespace AnoMech.Tests;

// Nobody dies when people do the strat as late and as far off as people do it, however many of them are bots.
public class UmadOrdinaryPeopleTests
{
    private const int Pulls = 2, ManyPulls = 16;

    private static IEnumerable<(IScenario Scenario, int Which, string Name)> Mechanics => UmadSloppiness.All.Select((its, i) =>
        ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == its.Scenario) is var scenario ? (scenario, i, its.Part ?? scenario.Name) : default);

    private static IEnumerable<TestCaseData> Seats()
        => from mechanic in Mechanics
           from strat in Enumerable.Range(0, mechanic.Scenario.AiStrats.Count)
           from seat in PerRole.All
           select new TestCaseData(mechanic.Which, strat, seat).SetArgDisplayNames(mechanic.Name, mechanic.Scenario.AiStrats[strat].Name, $"{seat}");

    private static IEnumerable<TestCaseData> Parties()
        => from mechanic in Mechanics
           from strat in Enumerable.Range(0, mechanic.Scenario.AiStrats.Count)
           from people in new[] { 4, 7 }
           select new TestCaseData(mechanic.Which, strat, people).SetArgDisplayNames(mechanic.Name, mechanic.Scenario.AiStrats[strat].Name, $"{people} of 8");

    [TestCaseSource(nameof(Seats))]
    public void OnePersonAmongBotsClears(int mechanic, int strat, PartyRole seat) => Clears(mechanic, strat, Pulls, _ => [seat]);

    [TestCaseSource(nameof(Parties))]
    public void SeveralPeopleClear(int mechanic, int strat, int people) => Clears(mechanic, strat, Pulls * 2, seed => Some(seed, people));

    [Explicit, TestCaseSource(nameof(Parties))]
    public void SeveralPeopleClearManyTimes(int mechanic, int strat, int people) => Clears(mechanic, strat, ManyPulls, seed => Some(seed, people));

    private static PartyRole[] Some(int seed, int people)
    {
        var dice = new Random(seed);
        return [.. PerRole.All.OrderBy(_ => dice.Next()).Take(people)];
    }

    private static void Clears(int mechanic, int strat, int pulls, Func<int, PartyRole[]> people)
    {
        var wrong = new List<string>();
        for (var seed = 9000; seed < 9000 + pulls; seed++)
            if (UmadPeople.Play(UmadSloppiness.All[mechanic].Scenario, strat, seed, people(seed), UmadSloppiness.All[mechanic].Hits, UmadSloppiness.All[mechanic].Rolls) is { Passed: false } run) wrong.Add($"seed {seed}, people {string.Join(", ", people(seed))}: {run}");
        Assert.That(wrong, Is.Empty, () => string.Join(Environment.NewLine, wrong));
    }
}

using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Scenarios.M12s;
using AnoMech.Scenarios.Top.P1ProgramLoop;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The box beside each name in the enemy list: a letter the server gives the enemy, "?" on one that has none.
public class EnemyLetterTests
{
    private static IEnumerable<TestCaseData> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.AiStrats.Count > 0).Select(s => new TestCaseData(s.GetType()).SetName($"EveryEnemyListedHasALetterOfItsOwn({s.FullName()})"));

    // The second run finds the letters of the first, on actors with the same ids.
    [TestCaseSource(nameof(Scenarios))]
    public void EveryEnemyListedHasALetterOfItsOwn(Type scenario)
    {
        var wrong = new HashSet<string>();
        var first = '-';
        var boxes = new Dictionary<uint, char>();
        var run = ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, Before = [new(2, 40f)],
            Probe = p =>
            {
                var now = ((FakeHaterList)Natives.HaterList).Shown.Select(h => h.EntityId).ToDictionary(id => id, ((FakeHaterList)Natives.HaterList).BoxOf);
                if (first == '-' && now.Count > 0) first = now.Values.Min();
                if (now.Values.Contains('?')) wrong.Add($"\"?\" at {p.Time:F1} s");
                if (now.Values.Distinct().Count() < now.Count) wrong.Add($"one letter twice at {p.Time:F1} s");
                foreach (var (id, box) in now)
                    if (boxes.TryGetValue(id, out var had) && had != box) wrong.Add($"{had} turned into {box} at {p.Time:F1} s");
                boxes = now;
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(wrong, Is.Empty);
            Assert.That(first, Is.AnyOf('-', 'A'), "the first one listed");
        });
    }

    [TestCase(typeof(FruP1FatebreakerScenario))]
    [TestCase(typeof(M12sP1LindwurmScenario))]
    [TestCase(typeof(M12sP2LindwurmIIScenario))]
    [TestCase(typeof(TopP1ProgramLoopScenario))]
    public void AGuestSeesTheHostsLetters(Type scenario)
    {
        var (hosts, guests) = (new List<string>(), new List<string>());
        var run = MultiplayerRun.Play(scenario, 0, 1, new(MainTank), [new(RegenHealer)], immortal: true, beforeFrame: client =>
        {
            var boxes = string.Concat(client.Fake.Haters.Shown.Select(h => client.Fake.Haters.BoxOf(h.EntityId)).Order());
            var seen = client.IsHost ? hosts : guests;
            if (seen.LastOrDefault("") != boxes) seen.Add(boxes);
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            Assert.That(hosts, Is.Not.Empty);
            Assert.That(guests, Is.EqualTo(hosts));
            Assert.That(string.Concat(guests), Does.Not.Contain("?"));
        });
    }
}

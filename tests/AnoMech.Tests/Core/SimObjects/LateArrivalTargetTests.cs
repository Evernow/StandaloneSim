using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// The client creates a spawned enemy a few frames late, and what it was told before that is lost.
public class LateArrivalTargetTests
{
    private const float Settles = 0.1f;

    private static IEnumerable<TestCaseData> Runs()
        => from scenario in ScenarioCatalog.Create().Scenarios
           where scenario.AiStrats.Count > 0
           from start in Enumerable.Range(0, scenario.StartPoints?.All.Count ?? 1)
           select new TestCaseData(scenario.GetType(), scenario.StartPoints is null ? (int?)null : start).SetArgDisplayNames(scenario.FullName(), scenario.StartPoints?.All[start].Label ?? "");

    // In the fights that show whom an enemy is on.
    [TestCaseSource(nameof(Runs))]
    public void EveryEnemyShowsWhomItIsOnOnceItIsThere(Type scenario, int? start)
    {
        var (since, hides) = (new Dictionary<uint, (ulong? On, float Time)>(), new HashSet<string>());
        var run = ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, PacketSpawnFrames = (10, 10), StopAt = start is null or 0 ? null : 5f,
            Start = start is { } picked ? new StartPick(picked, AfterStart.KeepGoing) : null,
            Probe = p =>
            {
                foreach (var enemy in p.World.Children.OfType<SimEnemy>().Where(e => e is { ShowsWhoHasIt: true, PacketSpawnPending: false, PacketSpawnFailed: false, Dead: false }))
                {
                    ulong? on = enemy.Target?.GameObjectId;
                    if (!since.TryGetValue(enemy.EntityId, out var last) || last.On != on) since[enemy.EntityId] = last = (on, p.Time);
                    if (on is { } target && p.Time > last.Time + Settles && (ulong)enemy.Proxy!.TargetId != target) hides.Add($"{enemy.DisplayName} at {p.Time:F1}");
                }
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(hides.Take(5), Is.Empty);
    }
}

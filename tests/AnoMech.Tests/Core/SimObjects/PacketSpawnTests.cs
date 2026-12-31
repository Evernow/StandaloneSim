using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// An enemy spawned in a seated party's zone, whose actor the engine creates a few frames after the
// spawn packet, as in game; a status put on it at once goes out in a status list while the actor
// is still on its way.
public class PacketSpawnTests
{
    private const uint OmegaHelper = 9020;
    private const ushort Medicated = 49;
    private const int ArrivalFrames = 5;

    [Test]
    public void AStatusAddedBeforeTheActorArrivesShowsOnceItHas()
    {
        using var party = new SeatedParty();
        party.Fake.BattleCharas.PacketSpawnFrames = (ArrivalFrames, ArrivalFrames);
        var enemy = party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper))
                    ?? throw new InvalidOperationException("The enemy didn't spawn.");
        enemy.AddStatus(Medicated, 30f);
        party.Frame();
        Assume.That(enemy.PacketSpawnPending, Is.True);

        party.RunFor(0.2f);
        Assert.That(enemy.PacketSpawnPending, Is.False);
        Assert.That(enemy.ShowsStatus(Medicated), Is.True);
    }

    private const float Fps60 = 1f / 60f;
    // The first run after the app starts.
    private const float Stutters = 0.086f;
    private const byte TargetableBits = 0x3;

    private static IEnumerable<TestCaseData> Runs()
        => from scenario in ScenarioCatalog.Create().Scenarios
           where scenario.AiStrats.Count > 0
           from start in Enumerable.Range(0, scenario.StartPoints?.All.Count ?? 1)
           from frame in new[] { Fps60, Stutters }
           select new TestCaseData(scenario.GetType(), scenario.StartPoints is null ? (int?)null : start, frame).SetArgDisplayNames(scenario.FullName(), scenario.StartPoints?.All[start].Label ?? "", $"{1f / frame:F0} fps");

    // Whatever a fight makes targetable, the player can click on, however late the actor arrives; and every actor does.
    [TestCaseSource(nameof(Runs))]
    public void EveryoneComesAndEveryTargetableEnemyCanBeTargetedThen(Type scenario, int? start, float frame)
    {
        var wholeFight = start is (null or 0) && frame == Fps60;
        var (seen, cannot) = (new HashSet<uint>(), new HashSet<string>());
        var waited = new Dictionary<SimNpc, int>();
        var run = ScenarioRun.Execute(scenario, 0, 1, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, FrameSeconds = frame, SpawnsAtTheGamesPace = true, StopAt = wholeFight ? null : 5f,
            Start = start is { } picked ? new StartPick(picked, AfterStart.KeepGoing) : null,
            Probe = p =>
            {
                foreach (var coming in p.World.Children.OfType<SimNpc>().Where(n => n.PacketSpawnPending)) waited[coming] = waited.GetValueOrDefault(coming) + 1;
                foreach (var enemy in p.World.Children.OfType<SimEnemy>().Where(e => e is { Targetable: true, PacketSpawnPending: false, PacketSpawnFailed: false, Dead: false }))
                {
                    seen.Add(enemy.EntityId);
                    if ((enemy.Proxy!.TargetableStatus & TargetableBits) != TargetableBits) cannot.Add(enemy.DisplayName);
                }
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Warnings.Where(w => w.Contains("dropped the spawn")), Is.Empty);
        Assert.That(waited.Values.DefaultIfEmpty().Max(), Is.LessThan(SimNpc.PacketSpawnTimeoutFrames / 2), "frames the last one took, with room to spare");
        TestContext.Out.WriteLine($"the last one took {waited.Values.DefaultIfEmpty().Max()} frames");
        Assert.That(cannot, Is.Empty);
        if (wholeFight) Assert.That(seen, Is.Not.Empty, "nothing to click on in the whole fight");
    }
}

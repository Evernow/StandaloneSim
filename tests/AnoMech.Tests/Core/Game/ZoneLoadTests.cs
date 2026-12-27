using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;

namespace AnoMech.Tests;

// Start pressed in the inn, by the path the button takes. A zone's first load off the disk takes
// seconds (up to 4 s in the logs of a fast PC), and every run has to find its arena up.
public class ZoneLoadTests
{
    private const float SlowLoad = 4f;
    private const float FrameSeconds = 1f / 60f;
    // Past what a run raises a second in.
    private const float Opened = 1.5f;

    private static IEnumerable<TestCaseData> All()
        => ScenarioCatalog.Create().Scenarios.Select(s => new TestCaseData(s.GetType()).SetName($"Zone load {s.FullName()}"));

    [TestCaseSource(nameof(All))]
    public void ASlowZoneLoadLeavesTheSameArenaAsAnInstantOne(Type scenarioType)
    {
        var instant = Start(scenarioType, 0f);
        var slow = Start(scenarioType, SlowLoad);

        Assert.Multiple(() =>
        {
            Assert.That(instant.StartedAt, Is.EqualTo(2f).Within(0.1f), "loaded at once: seconds from the zone-in to the run");
            Assert.That(slow.StartedAt, Is.InRange(SlowLoad + 0.5f, SlowLoad + 2f), "loaded slowly: seconds from the zone-in to the run");
            Assert.That(slow.Arena, Is.EqualTo(instant.Arena), "what the run did to the arena");
            Assert.That(FakeArena.Difference(slow.Look, instant.Look), Is.Null, $"the arena {Opened} s in");
        });
    }

    [TestCase(0f, SlowLoad)]
    [TestCase(SlowLoad, 0f)]
    public void AMultiplayerRunWaitsForTheSlowestPlayersZone(float hostLoad, float peerLoad)
    {
        var loadedWhenUp = new Dictionary<string, bool>();
        var clients = new List<TestClient>();
        var run = MultiplayerRun.Play(typeof(TeaP4PerfectAlexanderScenario), 0, 1, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.CasterDps)],
            immortal: true,
            configure: client =>
            {
                clients.Add(client);
                client.Fake.Zone.LoadSeconds = client.IsHost ? hostLoad : peerLoad;
                client.Game.RunStarted += (_, _) => loadedWhenUp[client.Name] = client.Fake.Zone.HasLoaded;
            },
            beforeFrame: client =>
            {
                if (client.IsHost && client.Game.ActiveScenario != null && client.Game.Events.Elapsed > 5f) client.Game.Reset();
            });
        Assert.That(run.Failure, Is.Null);
        Assert.Multiple(() =>
        {
            foreach (var client in clients)
            {
                Assert.That(loadedWhenUp.GetValueOrDefault(client.Name), Is.True, $"{client.Name}: its zone was loaded when its run came up");
                Assert.That(Rows(client.Fake, "map_effect_lost"), Is.Empty, $"{client.Name}: arena changes lost to the load");
                Assert.That(Rows(client.Fake, "map_effect"), Is.Not.Empty, $"{client.Name}: arena changes");
            }
        });
    }

    private static List<string> Rows(FakeGame fake, string kind)
        => fake.Timeline.Rows.Where(r => r["kind"] == kind).Select(r => $"{r["kind"]} {r["id"]} {r["detail"]}").ToList();

    private static (float StartedAt, List<string> Arena, IReadOnlyDictionary<string, string> Look) Start(Type scenarioType, float loadSeconds)
    {
        var fake = FakeGame.Install();
        fake.Zone.LoadSeconds = loadSeconds;
        Game? game = null;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.Events.Elapsed ?? 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        fake.Timeline.Clock = () => game?.Events.Elapsed ?? 0f;
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        PerRole.ForceSeats = true;
        try
        {
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            var parameters = new RunScenarioParams(scenario, new LocalPartyProvider(), 0, 0, 1);
            string? refusal = null;
            game.EnterAndStart(parameters, SessionMode.Local, r => refusal = r);
            var elapsed = 0f;
            while (game.ActiveScenario == null && refusal == null && elapsed < 30f)
            {
                fake.Frame(FrameSeconds, game.Tick);
                elapsed += FrameSeconds;
            }
            Assert.That(refusal, Is.Null);
            Assert.That(game.ActiveScenario, Is.Not.Null, "the run came up");
            while (game.Events.Elapsed < Opened) fake.Frame(FrameSeconds, game.Tick);
            return (elapsed, fake.Timeline.Rows.Where(r => r["kind"].StartsWith("map_effect")).Select(r => $"{r["kind"]} {r["id"]} {r["detail"]}").ToList(),
                fake.Arena.Look);
        }
        finally
        {
            PerRole.ForceSeats = false;
            game.Dispose();
        }
    }
}

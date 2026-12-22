using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Nobody is warned about standing still in a sim, or put out of it, however long they do. A real
// duty's inactivity rule stays.
public class InactivityTimerTests
{
    private const float StandStill = FakeInactivityTimer.Limit + 60f;
    private const float FrameSeconds = 0.1f;

    private const float DeathAt = 4f;
    // Two waits in the zone, a wiped run frozen on screen and then no run, add up to StandStill.
    private const double Between = StandStill / 2;
    private const double LowFps = 10;

    [TestCase(SessionStatus.Running)]
    [TestCase(SessionStatus.Frozen)]
    [TestCase(SessionStatus.InZone)]
    public void StandingStillInASoloSimIsNeverInactivity(SessionStatus during)
    {
        var fake = FakeGame.Install();
        Game? game = null;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.Events.Elapsed ?? 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        fake.Timeline.Clock = () => game?.Events.Elapsed ?? 0f;
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        void Frames(float seconds)
        {
            for (var i = 0; i < seconds / FrameSeconds; i++)
                fake.Frame(FrameSeconds, delta =>
                {
                    Natives.Tick(delta);
                    game.Tick(delta);
                });
        }

        try
        {
            var scenario = game.Catalog.Scenarios.Single(s => s is UmadP3BlackHoleScenario);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            if (during != SessionStatus.InZone)
            {
                game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider(), 0, 0, 1));
                // Slow enough that the run outlasts the wait.
                game.EventTimeScale = 0.01f;
            }
            Frames(1f);
            if (during == SessionStatus.Frozen)
            {
                game.EventTimeScale = 1f;
                game.Player!.Die(SimCharacterDeathExtensions.Environment, "walked into the wall");
                Frames(10f);
            }
            Assert.That(game.Status, Is.EqualTo(during));
            Frames(StandStill);
            Assert.That(game.Status, Is.EqualTo(during));
        }
        finally
        {
            game.Dispose();
        }
        AssertNeverInactive(fake, "the player");
    }

    [Test]
    public void StandingStillInAMultiplayerSimIsNeverInactivityForHostOrGuest()
    {
        var link = TestRelay.Perfect with { HostFps = LowFps, PeerFps = LowFps };
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.CasterDps)],
            hostLink: link, peerLink: link, runs: 2, between: Between, beforeFrame: WipeEachRunEarly);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.HostOutcome, Is.EqualTo(SessionStatus.Frozen));
        Assert.That(run.Fights[1].StartedAt - run.Fights[0].StartedAt, Is.GreaterThan(StandStill));
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host)) AssertNeverInactive(client.Fake, client.Name);
        });
    }

    [Test]
    public void ARealDutyStillExpelsAnInactivePlayer()
    {
        var fake = FakeGame.Install();
        fake.InactivityTimer.InRealDuty = true;
        for (var i = 0; i < StandStill / FrameSeconds; i++) fake.Frame(FrameSeconds, Natives.Tick);
        Assert.That(fake.InactivityTimer.Log.Select(line => line[..9]), Is.EqualTo(new[] { "5 minutes", "7 minutes", "9 minutes" }));
        Assert.That(fake.InactivityTimer.ExpulsionsRequested, Is.EqualTo(1));
    }

    private static void AssertNeverInactive(FakeGame fake, string who)
    {
        Assert.That(fake.InactivityTimer.Log, Is.Empty, $"{who} was warned");
        Assert.That(fake.InactivityTimer.ExpulsionsRequested, Is.Zero, $"{who} was to be expelled");
    }

    private static void WipeEachRunEarly(TestClient client)
    {
        if (client.IsHost && client.Game.Status == SessionStatus.Running && client.Game.Events.Elapsed > DeathAt)
            client.Game.World.Party.Get(PartyRole.RegenHealer)!.Die(SimCharacterDeathExtensions.Environment, "walked into the wall");
    }
}

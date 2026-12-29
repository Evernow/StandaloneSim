using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.PingSimulation;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P2LightRampant;

namespace AnoMech.Tests.PingSimulation;

// The setting, from the window to a pull and off it again.
public class PingPullTests
{
    private readonly record struct Pull(FakeGame Fake, Game Game, Configuration Config, RunScenarioParams Run)
    {
        public int? Ms => Game.World.Party.Player?.Ping?.Ms;

        public void Play(float seconds)
        {
            for (var t = 0f; t < seconds; t += ScenarioRun.FrameSeconds) Fake.Frame(ScenarioRun.FrameSeconds, Game.Tick);
        }
    }

    private PluginServicesState services = null!;
    private Pull pull;

    [SetUp]
    public void SetUp()
    {
        services = new PluginServicesState();
        var fake = FakeGame.Install();
        fake.BattleCharas.Player.ClassJob = (byte)JobId.Bard;
        var config = new Configuration();
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
        DalamudServices.Install(nameof(Plugin.Config), config);
        DalamudServices.Install(nameof(Plugin.Ping), new PingSetting(config, new Unasked()));
        DebugBotControl.Enabled = false;
        PerRole.ForceSeats = true;
        var game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        var scenario = game.Catalog.Scenarios.OfType<FruP2LightRampantScenario>().Single();
        game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        pull = new(fake, game, config, RunController.Params(new ScenarioSelection(scenario, 0, 0, 1, PartyRole.PhysRangedDps, false), solo: false)!);
    }

    [TearDown]
    public void TearDown()
    {
        PerRole.ForceSeats = false;
        pull.Game.Dispose();
        Plugin.Ping.Dispose();
        services.Dispose();
    }

    private void SwitchOn(int ms)
        => (pull.Config.SimulatePing, pull.Config.SimulatedPingSource, pull.Config.CustomPingMs) = (true, PingSetting.Custom, ms);

    [Test]
    public void APullIsPlayedOnThePingAndNothingAfterItIs()
    {
        SwitchOn(120);
        pull.Game.StartScenario(pull.Run);
        pull.Play(2f);
        Assert.That(pull.Ms, Is.EqualTo(120));
        pull.Game.Reset();
        pull.Play(0.1f);
        Assert.That(pull.Ms, Is.Null, "once it's stopped");
    }

    [Test]
    public void WithItOffAPullHasNone()
    {
        pull.Game.StartScenario(pull.Run);
        pull.Play(2f);
        Assert.That(pull.Ms, Is.Null);
    }

    [Test]
    public void SwitchedOffTheNextPullHasNoneAgain()
    {
        SwitchOn(120);
        pull.Game.StartScenario(pull.Run);
        pull.Play(2f);
        pull.Config.SimulatePing = false;
        pull.Game.StartScenario(pull.Run);
        pull.Play(2f);
        Assert.That(pull.Ms, Is.Null);
    }

    [Test]
    public void ABotThatPlaysTheirSeatHasNoneUntilTheyTakeOver()
    {
        SwitchOn(120);
        pull.Game.StartScenario(pull.Run with { Spectate = true });
        pull.Play(2f);
        Assert.That(pull.Ms, Is.Null);
        pull.Game.Spectate(false);
        pull.Play(0.1f);
        Assert.That(pull.Ms, Is.EqualTo(120), "after taking over");
    }

    private sealed class Unasked : IPingProbe
    {
        public Task<double?> Once(string host, CancellationToken cancel) => throw new InvalidOperationException("nobody asked for a measurement");
    }
}

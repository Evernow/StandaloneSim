using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Ping;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Umad.P4KefkaSays;
using ActionId = AnoMech.Scenarios.Umad.UmadConstants.ActionId;

namespace AnoMech.Tests.PingSimulation;

// Kefka Says' Acceleration Bomb with a simulated ping, for the player and for a guest: the Main
// Tank's real one goes off at 71.36 and kills whoever the server saw act shortly before.
public class PingFightTests
{
    private const PartyRole Bombed = PartyRole.MainTank;
    private const float GoesOff = 71.36f;

    // One short step that long before it goes off.
    [TestCase(null, 0.4f, false)]
    [TestCase(76, 0.4f, true)]
    [TestCase(76, 1.5f, false)]
    // Too late for the server to have heard.
    [TestCase(300, 0.2f, false)]
    public void AStepShortlyBeforeTheBombCountsWithPing(int? ping, float before, bool dies)
    {
        Vector3? stood = null;
        var run = ScenarioRun.Execute(typeof(UmadP4KefkaSaysScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = Bombed, WriteArtifactsOnFailure = false, StopAt = GoesOff + 2f, Takeovers = [new Takeover(69f, null)],
            Overrides = o => UmadP4KefkaSaysScenarioTests.Pin((UmadP4KefkaSaysStateOverrides)o),
            Probe = p =>
            {
                if (p.World.Party.Player is not { } player || !player.IsAlive()) return;
                if (p.Time < 69f) return;
                if (ping is { } ms && player.Ping is null) player.SimulatePing(PingTiming.Of(ms));
                stood ??= player.Position;
                player.SetPosition(stood.Value + (p.Time >= GoesOff - before ? new Vector3(0.3f, 0f, 0f) : Vector3.Zero));
            },
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Deaths.Any(d => d.Role == Bombed && d.ActionId == ActionId.DeathBomb), Is.EqualTo(dies));
    }

    [TestCase(null, 0.5, false)]
    [TestCase(76, 0.5, true)]
    [TestCase(76, 1.5, false)]
    public void AGuestsBombGoesByWhatTheirClientTold(int? ping, double before, bool dies)
    {
        Vector3? stood = null;
        var link = TestRelay.Perfect with { UploadLatency = 0.03, DownloadLatency = 0.03 };
        var run = MultiplayerRun.Play(typeof(UmadP4KefkaSaysScenario), 0, 1, new PlayerSeat(PartyRole.OffTank), [new PlayerSeat(Bombed, BotControlled: false)],
            link, link, immortal: true, stopAt: GoesOff + 2f,
            configure: c =>
            {
                var scenario = c.Game.Catalog.Scenarios.OfType<UmadP4KefkaSaysScenario>().Single();
                UmadP4KefkaSaysScenarioTests.Pin((UmadP4KefkaSaysStateOverrides)scenario.SettingsOverrides);
            },
            beforeFrame: c =>
            {
                if (c.IsHost || c.Game.Player is not { Dead: false } player || c.Game.Events.Elapsed < 69f) return;
                if (ping is { } ms && player.Ping is null) player.SimulatePing(PingTiming.Of(ms), here: false);
                var character = c.Fake.BattleCharas.Player;
                stood ??= character.Position;
                character.Position = stood.Value + (c.Game.Events.Elapsed >= GoesOff - before ? new Vector3(0.3f, 0f, 0f) : Vector3.Zero);
            });
        Assert.That(run.Failure, Is.Null);
        // In god mode nobody dies, but the bomb still shows.
        Assert.That(run.Host.Fake.Timeline.Rows.Any(r => r["kind"] == "ability" && r["id"] == $"{ActionId.DeathBomb}"), Is.EqualTo(dies));
    }
}

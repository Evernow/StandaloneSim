using System.Text.Json;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Top.P3HelloWorld;

namespace AnoMech.Tests.PingSimulation;

// What a session's clients tell each other about a simulated ping: nothing unless somebody has one.
public class PingWireTests
{
    private static List<Carried> Sent(int? hostPing, int? guestPing)
    {
        ISessionNetwork network = null!;
        var link = TestRelay.Perfect with { UploadLatency = 0.03, DownloadLatency = 0.03 };
        var run = MultiplayerRun.Play(typeof(TopP3HelloWorldScenario), 0, 1, new PlayerSeat(PartyRole.OffTank), [new PlayerSeat(PartyRole.MainTank, BotControlled: false)],
            link, link, immortal: true, stopAt: 5f, network: n => network = n,
            configure: c => c.Do(() =>
            {
                c.Fake.PlayerActionState.HasJobGauge = true;
                Natives.UserActions = new UserActions(Natives.PlayerInput);
                Natives.UserActions.Enable();
            }),
            inputs: [(2, 1, c => c.Fake.PlayerInput.Execute(7531u, (ulong)c.Game.Player!.GameObjectId))],
            beforeFrame: c =>
            {
                if (c.Game.ActiveScenario is not null && (c.IsHost ? hostPing : guestPing) is { } ms && c.Game.Player is { Ping: null } player) player.SimulatePing(PingTiming.Of(ms), here: c.IsHost);
            });
        Assert.That(run.Failure, Is.Null);
        return network.Sends;
    }


    [Test]
    public void WithTheSettingOffNothingIsSaidOfIt()
    {
        var sends = Sent(null, null);
        Assert.Multiple(() =>
        {
            Assert.That(sends.Select(s => s.Message).OfType<PeerAppliedRoleStatusMessage>(), Is.Not.Empty, "the guest's Rampart was told");
            Assert.That(sends.Select(s => s.Message).OfType<SelfPoseMessage>(), Is.Not.Empty);
            Assert.That(sends.Where(s => s.Message is GamePacketsMessage or SelfPoseMessage or PeerAppliedRoleStatusMessage or PeerDispelledMessage)
                .Select(s => JsonSerializer.Serialize(s.Message, s.Message.GetType())).Where(j => j.Contains("\"Clock\":") || j.Contains("\"Ping\":") || j.Contains("\"LandsIn\":")), Is.Empty);
        });
    }

    [Test]
    public void AGuestsPingIsToldWithEveryPoseAndTheirMitigation()
    {
        var sends = Sent(null, 76);
        var poses = sends.Select(s => s.Message).OfType<SelfPoseMessage>().Where(p => p.Ping is not null).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(poses, Is.Not.Empty.And.All.Matches<SelfPoseMessage>(p => p.Ping!.Ms == 76));
            Assert.That(poses.Count(p => p.Ping!.Acted), Is.EqualTo(1), "one press");
            Assert.That(poses.Last().Ping!.Shown, Is.EqualTo(5f).Within(0.2f), "the run time on their screen");
            Assert.That(sends.Select(s => s.Message).OfType<PeerAppliedRoleStatusMessage>().Single().LandsIn, Is.Not.Null);
        });
    }

    // Judged by the host itself: the others hear only the clock, which nobody without a ping reads.
    [Test]
    public void TheHostsOwnPingIsItsOwnBusiness()
    {
        var sends = Sent(76, null);
        Assert.That(sends.Select(s => s.Message).OfType<SelfPoseMessage>().Where(p => p.Ping is not null), Is.Empty);
    }
}

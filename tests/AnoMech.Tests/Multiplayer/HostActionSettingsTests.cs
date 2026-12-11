using System.Text.Json;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// The host's "Resolve your own actions" and "Require tank mitigation" hold for everyone in its
// session. A peer whose own are the other way plays by the host's from the lobby on, follows each
// change the host makes mid-fight, and has its own back once it leaves.
public class HostActionSettingsTests
{
    private const int Peer = 1;

    [Test]
    public void APeerPlaysByTheHostsActionSettingsUntilItLeaves()
    {
        var seen = new List<string>();
        void Look(string when) => seen.Add($"{when}: {Describe()}");
        void Resolve(TestClient host, bool on)
        {
            host.Config.EnableUserActions = on;
            if (on) Natives.UserActions.Enable();
            else Natives.UserActions.Disable();
        }

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.MainTank)],
            immortal: true, configure: Own, inputs:
            [
                (1, Peer, _ => Look("from the lobby")),
                (2, 0, host => Resolve(host, true)),
                (4, Peer, _ => Look("host turned it on")),
                (5, 0, host => Resolve(host, false)),
                (7, Peer, _ => Look("host turned it off")),
            ]);
        var peer = run.Peers[0];
        peer.Do(() =>
        {
            peer.Multiplayer.LeaveSession();
            Look("left");
        });

        Assert.That(run.Failure, Is.Null);
        Assert.That(seen, Is.EqualTo(new[]
        {
            "from the lobby: resolves nothing, no tank checks",
            "host turned it on: resolves its actions, tank checks",
            "host turned it off: resolves nothing, no tank checks",
            "left: resolves its actions, no tank checks",
        }));
    }

    // From a host that never sends them, both stay on: the peer goes on resolving and reporting
    // its own presses.
    [Test]
    public void ALobbyStateWithoutThemLeavesBothOn()
    {
        var session = new MultiplayerSession { ResolveOwnActions = false, RequireTankMitigation = false };
        var sent = JsonSerializer.SerializeToNode<MpMessage>(session.ToMessage())!.AsObject();
        sent.Remove(nameof(LobbyStateMessage.ResolveOwnActions));
        sent.Remove(nameof(LobbyStateMessage.RequireTankMitigation));
        var received = (LobbyStateMessage)JsonSerializer.Deserialize<MpMessage>(sent.ToJsonString())!;
        Assert.That((received.ResolveOwnActions, received.RequireTankMitigation), Is.EqualTo((true, true)));
    }

    // The host's: no actions resolved, tank checks on. The peer's: its actions resolved, no tank
    // checks.
    private static void Own(TestClient client)
    {
        client.Fake.UserActions.Enabled = !client.IsHost;
        client.Config.EnableUserActions = !client.IsHost;
        client.Config.EnableTankMitigation = client.IsHost;
    }

    private static string Describe()
        => $"{(Natives.UserActions.Enabled ? "resolves its actions" : "resolves nothing")}, {(Mitigation.Required ? "tank checks" : "no tank checks")}";
}

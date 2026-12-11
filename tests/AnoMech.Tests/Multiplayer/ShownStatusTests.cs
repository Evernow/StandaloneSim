using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// What a bot reads off its own client (SimCharacter.ShowsStatus): a status the host's sim puts on
// every seat shows on each client's copy of each seat, though a peer's world holds none of the
// host's statuses. The host's own client shows it once the sim has sent its status list.
public class ShownStatusTests
{
    private const double ApplyAt = 5;
    private const double ReadAt = 6;
    // A status that nothing in the fight touches.
    private const ushort InnerQuiet = 251;

    [Test]
    public void EveryClientShowsWhatTheHostPutsOnEachSeat()
    {
        var shownBeforeTheList = new List<PartyRole>();
        var shown = new Dictionary<string, List<PartyRole>>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA), [new PlayerSeat(PartyRole.CasterDps)],
            immortal: true, inputs:
            [
                (ApplyAt, 0, host =>
                {
                    foreach (var seat in Enum.GetValues<PartyRole>())
                    {
                        var member = host.Game.World.Party.Get(seat)!;
                        member.AddStatus(InnerQuiet, 30f);
                        if (member.ShowsStatus(InnerQuiet)) shownBeforeTheList.Add(seat);
                    }
                }),
                (ReadAt, 0, host => shown[host.Name] = Shown(host)),
                (ReadAt, 1, peer => shown[peer.Name] = Shown(peer)),
            ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero);
        Assert.That(shownBeforeTheList, Is.Empty);
        Assert.That(shown[run.Host.Name], Is.EqualTo(Enum.GetValues<PartyRole>()));
        Assert.That(shown[run.Peers[0].Name], Is.EqualTo(Enum.GetValues<PartyRole>()));
    }

    private static List<PartyRole> Shown(TestClient client)
        => Enum.GetValues<PartyRole>().Where(seat => client.Game.World.Party.Get(seat)?.ShowsStatus(InnerQuiet) == true).ToList();
}

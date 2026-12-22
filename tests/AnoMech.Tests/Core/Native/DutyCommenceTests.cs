using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Every start tells each client the duty has begun, as retail's commence does, and never that a
// first-timer bonus is on offer: the client prints its tomestone bonus line for every 0x4000000C
// it hears, so a restart would print it again each time.
public class DutyCommenceTests
{
    private const string Begun = "0x40000001";
    private const string FirstTimerBonus = "0x4000000C";
    private const float StopAfter = 4f;

    [Test]
    public void EveryStartAndRestartBeginsTheDutyWithNoFirstTimerBonus()
    {
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.CasterDps)],
            runs: 2, beforeFrame: StopEachRunEarly);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Fights, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                var heard = client.Fake.Timeline.Rows.Where(r => r["kind"] == "commence").Select(r => r["id"]).ToList();
                Assert.That(heard.Count(id => id == Begun), Is.EqualTo(run.Fights.Count), $"{client.Name}: the duty begun at each start");
                Assert.That(heard, Has.No.Member(FirstTimerBonus), $"{client.Name}: the first-timer bonus line");
            }
        });
    }

    // The host's Stop a few seconds into each run.
    private static void StopEachRunEarly(TestClient client)
    {
        if (client.IsHost && client.Game.ActiveScenario != null && client.Game.Events.Elapsed > StopAfter) client.Game.Reset();
    }
}

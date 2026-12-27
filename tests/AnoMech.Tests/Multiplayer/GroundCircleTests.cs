using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// The circle a player's own action leaves on the ground, in a multiplayer fight: whoever laid it sees it,
// the host or a peer, until it ends.
public class GroundCircleTests
{
    [Test]
    public void WhoeverLaysACircleSeesIt([Values] bool hostLays)
    {
        var seen = new List<string>();
        var circle = new GroundCircle(areaId: 0x179, radius: 3f, appears: 0.7f);
        var (caster, other) = hostLays ? (0, 1) : (1, 0);
        void Look(TestClient client, string who) => seen.Add($"{who}: {string.Join(", ", client.Fake.EventObjects.Areas.Select(a => $"{a.AreaId:X} {a.Radius}"))}");

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.CasterDps),
            [new PlayerSeat(PartyRole.MeleeDpsA)], immortal: true, inputs:
            [
                (1, caster, c =>
                {
                    circle.Lay(c.Game.Player!.Position);
                    circle.Tick(c.Game.Player!, 0.8f);
                }),
                (2, caster, c => Look(c, "laid")),
                (2, other, c => Look(c, "the other")),
                (3, caster, _ => circle.Lift()),
                (4, caster, c => Look(c, "over")),
            ]);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero, "the fight ended before the inputs");
        Assert.That(seen, Is.EquivalentTo(new[] { "laid: 179 3", "the other: ", "over: " }));
    }
}

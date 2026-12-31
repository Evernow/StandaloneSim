using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// A star or a bell somebody puts down goes off for everyone in the session as an action of its own, where it
// was put.
public class GuestStarTests
{
    private const uint EarthlyStar = 7439, StellarDetonation = 8324, StellarBurst = 7440, StellarExplosion = 7441;
    private const uint Liturgy = 25862, BellHeal = 25864;
    private const uint StarBody = 7245, BellBody = 13961;
    private const double Placed = 2;

    [TestCase(EarthlyStar, 0u, 0.0, StellarExplosion, StarBody, 22.13)]
    [TestCase(EarthlyStar, StellarDetonation, 7.0, StellarBurst, StarBody, 7.09)]
    [TestCase(EarthlyStar, StellarDetonation, 14.0, StellarExplosion, StarBody, 14.09)]
    [TestCase(Liturgy, 0u, 0.0, BellHeal, BellBody, 22.1)]
    public void AGuestsGoesOffByItselfForEveryone(uint placed, uint again, double pressedAt, uint blast, uint body, double goesOffAt)
    {
        var spot = new Vector3(3f, 0f, 5f);
        var sent = new List<(int Client, uint Base, bool APlayers, Vector3 At, double Time)>();
        var hooked = new HashSet<int>();
        var clock = 0.0;
        void Hook(int index, TestClient client)
        {
            if (!hooked.Add(index)) return;
            var fake = client.Fake.BattleCharas;
            fake.EffectSent += (caster, e) =>
            {
                if (e.ActionId is not (StellarBurst or StellarExplosion or BellHeal)) return;
                Assert.That(e.ActionId, Is.EqualTo(blast));
                var from = fake.Find(caster)!;
                sent.Add((index, from.BaseId, ReferenceEquals(from, fake.Player), client.Game.World.Coordinates.ToLocal(from.Position), clock));
            };
        }
        var inputs = new List<(double, int, Action<TestClient>)>();
        for (var i = 0; i < 3; i++)
        {
            var index = i;
            inputs.Add((1, index, c => Hook(index, c)));
        }
        inputs.Add((Placed, 1, c => Assert.That(c.Fake.PlayerInput.Press(placed, 0xE0000000, c.Game.World.Coordinates.ToGlobal(spot)), Is.True)));
        if (again != 0) inputs.Add((pressedAt, 1, c => Assert.That(c.Fake.PlayerInput.Press(again, (ulong)c.Game.Player!.GameObjectId), Is.True)));
        for (var t = 1.0; t < 25; t += 0.05)
        {
            var now = t;
            inputs.Add((now, 0, _ => clock = now));
        }
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, new PlayerSeat(PartyRole.MeleeDpsA),
            [new PlayerSeat(PartyRole.RegenHealer), new PlayerSeat(PartyRole.CasterDps)], immortal: true, timeout: 26, inputs: inputs);
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        Assert.Multiple(() =>
        {
            Assert.That(sent.Select(s => s.Client).Order(), Is.EqualTo(new[] { 0, 1, 2 }), "once on every client");
            Assert.That(sent.Select(s => s.Base), Is.All.EqualTo(body));
            Assert.That(sent.Select(s => s.APlayers), Is.All.False);
            Assert.That(sent.Select(s => Vector3.Distance(s.At, spot)), Is.All.LessThan(0.1f));
            Assert.That(sent.Select(s => s.Time), Is.All.EqualTo(goesOffAt).Within(0.4));
        });
    }
}

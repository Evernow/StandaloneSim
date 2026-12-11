using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P3LimitCut;
using static AnoMech.Core.Game.Party.PartyRole;
using Umad = AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Tests;

// A peer's own limit break is the party's, resolved on the host: the host's gauge pays for it, every
// client's gauge empties with it, every client shows its ActorControls once on each seat, the
// presser's own from its own client, every client is told the same of it, and the host's run hears
// it once, aimed where the peer placed it, if it is placed at all. An order to a player's seat is
// that player's to press. UMAD P3 Limit Cut starts on a full gauge; at 2s into the fight the peer
// in the caster's seat (a BLM) places Meteor, or the host orders that seat's limit break; the peer
// in the regen healer's seat (a WHM) looks on, or sends a point with its Pulse of Life, which is
// placed nowhere.
public class PeerLimitBreakTests
{
    private const uint Meteor = 205;
    private const uint PulseOfLife = 208;
    private const ushort FullGauge = 30000;
    private const int Host = 0, Caster = 1, Healer = 2;
    private static readonly Vector3 GroundPoint = new(-2f, 0f, 6f);
    private static readonly PartyRole[] Seats = [MeleeDpsA, CasterDps, RegenHealer];

    [Test]
    public void PeersLimitBreakIsResolvedOnceByTheHost()
    {
        var pressedFrom = Vector3.Zero;
        var pressed = false;
        var run = Play(Caster, c =>
        {
            var player = c.Game.World.Party.Player!;
            pressedFrom = player.Position;
            pressed = c.Fake.PlayerInput.PressLimitBreakThree((ulong)player.GameObjectId, c.Game.World.Coordinates.ToGlobal(GroundPoint));
        });

        Assert.That(pressed, Is.True);
        var landing = run.Landings.Single();
        Assert.That((landing.Role, landing.ActionId, landing.Level), Is.EqualTo((CasterDps, Meteor, 3)));
        Assert.That(Vector3.Distance(landing.Aim.Location!.Value, GroundPoint), Is.LessThan(1e-3f));
        Assert.That(Vector3.Distance(landing.Aim.Origin, pressedFrom), Is.LessThan(0.05f));
        Assert.That(run.HostBarsAfter, Is.Zero);
        Assert.That(run.GaugeBefore, Is.All.EqualTo(FullGauge));
        Assert.That(run.GaugeAfter, Is.All.Zero);
        foreach (var client in run.Clients)
        foreach (var category in new[] { "0x47", "0x48" })
            Assert.That(Shown(client, category, Meteor), Is.EquivalentTo(Enum.GetValues<PartyRole>()), $"{client.Name}'s {category} rows");
        AssertParity(run.Run);
    }

    [Test]
    public void APointSentWithALimitBreakPlacedNowhereIsLeftOut()
    {
        var run = Play(Healer, c => c.Fake.PlayerInput.PressLimitBreakThree((ulong)c.Game.World.Party.Player!.GameObjectId,
            c.Game.World.Coordinates.ToGlobal(GroundPoint)));

        var landing = run.Landings.Single();
        Assert.That((landing.Role, landing.ActionId), Is.EqualTo((RegenHealer, PulseOfLife)));
        Assert.That(landing.Aim.Location, Is.Null);
    }

    [Test]
    public void HostsOrderToAPlayersSeatIsLeftToThatPlayer()
    {
        var ordered = true;
        var run = Play(Host, c => ordered = c.Game.World.Party.UseLimitBreak(CasterDps, GroundPoint, mechanic: true));

        Assert.That(ordered, Is.False);
        Assert.That(run.Landings, Is.Empty);
        Assert.That(run.HostBarsAfter, Is.EqualTo(3));
        Assert.That(run.GaugeAfter, Is.All.EqualTo(FullGauge));
        foreach (var client in run.Clients)
        foreach (var category in new[] { "0x47", "0x48" })
            Assert.That(Shown(client, category, Meteor), Is.Empty, $"{client.Name}'s {category} rows");
    }

    // A bot's limit break on an enemy names that enemy with no effects of its own, and every peer's
    // game is told it just so.
    [Test]
    public void HostsBotLimitBreakOnAnEnemyReachesThePeersAsIs()
    {
        var ordered = false;
        var run = Play(Host, c => ordered = c.Game.World.Party.UseLimitBreak(MeleeDpsB, Chaos(c), mechanic: true));

        Assert.That(ordered, Is.True);
        Assert.That(run.Landings.Single().Role, Is.EqualTo(MeleeDpsB));
        AssertParity(run.Run);
    }

    private static SimEnemy? Chaos(TestClient client)
        => client.Game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && e.BNpcBaseId == Umad.BNpcBaseId.ChaosP3);

    private sealed record Played(MultiplayerRun Run, List<LimitBreakLanding> Landings, ushort[] GaugeBefore, ushort[] GaugeAfter, int HostBarsAfter)
    {
        public IEnumerable<TestClient> Clients => Run.Peers.Prepend(Run.Host);
    }

    private static Played Play(int presser, Action<TestClient> press)
    {
        var landings = new List<LimitBreakLanding>();
        var gaugeBefore = new ushort[Seats.Length];
        var gaugeAfter = new ushort[Seats.Length];
        var hostBarsAfter = -1;
        var inputs = new List<(double At, int Client, Action<TestClient> Input)>
        {
            (1, 0, c => c.Game.World.OnLimitBreakLanded(landings.Add)),
            (2, presser, press),
            (9, 0, c => hostBarsAfter = c.Game.World.Party.LimitBreak.FilledBars),
        };
        for (var i = 0; i < Seats.Length; i++)
        {
            var client = i;
            inputs.Add((1.5, client, c => gaugeBefore[client] = c.Fake.BattleCharas.Player.LimitBreak.CurrentUnits));
            inputs.Add((9, client, c => gaugeAfter[client] = c.Fake.BattleCharas.Player.LimitBreak.CurrentUnits));
        }
        var run = MultiplayerRun.Play(typeof(UmadP3LimitCutScenario), 0, 1, new PlayerSeat(Seats[0]),
            [new PlayerSeat(Seats[Caster], BotControlled: false), new PlayerSeat(Seats[Healer], BotControlled: false)], immortal: true,
            inputs: inputs.OrderBy(i => i.At));
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.InputsLeft, Is.Zero, "inputs the fight ended before");
        return new Played(run, landings, gaugeBefore, gaugeAfter, hostBarsAfter);
    }

    private static void AssertParity(MultiplayerRun run)
    {
        foreach (var peer in run.Peers)
            Assert.That(ClientParity.Compare(run, peer), Is.Empty, $"what {peer.Name}'s game was told against the host's");
    }

    // The seat each of the action's limit break ActorControls was shown on, once per showing.
    private static List<PartyRole> Shown(TestClient client, string category, uint actionId)
    {
        var seats = new List<PartyRole>();
        foreach (var row in client.Fake.Timeline.Rows)
        {
            if (row["kind"] is not ("ac" or "ac_self") || row["id"] != category || row["p"].Split(',')[0] != $"0x{actionId:X}") continue;
            var at = double.Parse(row["t"], CultureInfo.InvariantCulture);
            var name = client.NameAt(uint.Parse(row["actor"], NumberStyles.HexNumber), at);
            if (Enum.TryParse<PartyRole>(name, out var seat)) seats.Add(seat);
        }
        return seats;
    }
}

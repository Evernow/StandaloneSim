using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Top.P5Sigma;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Markers come from the host's client and every client shows the same ones on the same players:
// the fight's head markers and the signs its automarker places, as the host's game was told them
// and at the same moment, and the signs and waymarks any player places, whoever placed them. A
// host and two peers.
public class SharedMarkerTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank, BotControlled: false), new(PartyRole.CasterDps, BotControlled: false)];

    // A perfect link: a frame to send it, the host's frame to pass it on, one to show it.
    private const double Settle = 1;
    private const float WaymarkTolerance = 0.01f;
    // Past the automarker's signs at 43.5 s.
    private const double StopSigmaAt = 46;

    // Sigma's Playstation and Wave Cannon head markers on the players, and the automarker's signs
    // after them, on every client as on the host's.
    [Test]
    public void EveryClientShowsTheFightsHeadMarkersAndSignsAsTheHostDoes()
    {
        var tables = new Dictionary<string, List<(double At, string Signs)>>();
        var run = MultiplayerRun.Play(typeof(TopP5SigmaScenario), 0, 1, Host, Peers, immortal: true,
            beforeFrame: client =>
            {
                Add(tables, client.Name).Add((client.Fake.Timeline.Clock(), SignsAsShown(client)));
                if (client.IsHost && client.Game.ActiveScenario != null && client.Game.Events.Elapsed >= StopSigmaAt) client.Game.Reset();
            });
        Assert.That(run.Failure, Is.Null);

        var problems = new List<string>();
        var hostMarkers = HeadMarkers(run.Host);
        var seats = Enum.GetNames<PartyRole>();
        Assert.That(hostMarkers.Count(m => seats.Contains(m.On)), Is.GreaterThanOrEqualTo(8), "head markers on the players on the host's game");
        foreach (var peer in run.Peers)
        {
            var gaps = ClientParity.Compare(run, peer).Where(g => g.What.Contains(" 0x22 ") || g.What.Contains(" 0x1F6 ")).ToList();
            problems.AddRange(gaps.Select(g => $"{peer.Name}: {g}"));
            TestContext.Out.WriteLine($"{peer.Name} showed {HeadMarkers(peer).Count} head markers, the host {hostMarkers.Count}.");
        }

        // Each sign table the host showed, on every peer within the settle time.
        var hostTables = tables[run.Host.Name];
        var changes = hostTables.Where((t, i) => i == 0 || t.Signs != hostTables[i - 1].Signs).ToList();
        Assert.That(changes.Select(c => c.Signs).Distinct().Count(), Is.GreaterThan(1), "the automarker's signs on the host");
        foreach (var (at, signs) in changes.Where(c => c.At >= run.Fights[0].StartedAt && c.At <= run.Fights[0].EndedAt - Settle))
        foreach (var peer in run.Peers)
        {
            var shown = tables[peer.Name].Where(t => t.At >= at && t.At <= at + Settle).Select(t => t.Signs);
            if (!shown.Contains(signs)) problems.Add($"{peer.Name} never showed the host's signs [{signs}] from {at - run.Fights[0].StartedAt:F2}s into the run");
        }
        TestContext.Out.WriteLine($"The host's signs changed {changes.Count} times.");
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems.Take(30)));
    }

    // In the fight, a peer marks an enemy; between runs, each player marks another and places a
    // waymark, one moves their sign and one takes their waymark back.
    [Test]
    public void EveryClientShowsTheSignsAndWaymarksAnyPlayerPlaces()
    {
        var seen = new Dictionary<string, (string Signs, string Waymarks)>();
        var seenInRun = new Dictionary<string, string>();
        Vector3 Spot(TestClient c, float x, float z) => c.Game.World.Coordinates.ToGlobal(new Vector3(x, 0f, z));
        uint Seat(TestClient c, PartyRole role) => c.Game.World.Party.Get(role)!.EntityId;
        string? markedEnemy = null;
        var script = new StayScript(4)
            .InRun(2, Peers[1].Role, c =>
            {
                var enemy = c.Game.World.Children.OfType<SimEnemy>().First(e => e.IsActive && e.EntityId != 0);
                c.Fake.Markings.PlayerSign(Sign.Attack2, enemy.EntityId);
                markedEnemy = c.NameAt(enemy.EntityId, c.Fake.Timeline.Clock());
            })
            .InRun(3, Host.Role, c => seenInRun[c.Name] = SignsAsShown(c))
            .InRun(3, Peers[0].Role, c => seenInRun[c.Name] = SignsAsShown(c))
            .InRun(3, Peers[1].Role, c => seenInRun[c.Name] = SignsAsShown(c))
            .AfterStop(1, Peers[0].Role, c =>
            {
                c.Fake.Markings.PlayerSign(Sign.Attack1, Seat(c, Host.Role));
                c.Fake.Markings.PlayerWaymark(WaymarkSlot.A, Spot(c, 0, -8));
            })
            .AfterStop(1.5, Host.Role, c =>
            {
                c.Fake.Markings.PlayerSign(Sign.Circle, Seat(c, Peers[1].Role));
                c.Fake.Markings.PlayerWaymark(WaymarkSlot.One, Spot(c, 8, 0));
            })
            .AfterStop(2, Peers[1].Role, c =>
            {
                c.Fake.Markings.PlayerSign(Sign.Square, Seat(c, Peers[0].Role));
                c.Fake.Markings.PlayerWaymark(WaymarkSlot.B, Spot(c, 0, 8));
            })
            .AfterStop(3, Peers[0].Role, c => c.Fake.Markings.PlayerSign(Sign.Attack1, Seat(c, PartyRole.RegenHealer)))
            .AfterStop(3.5, Peers[1].Role, c => c.Fake.Markings.PlayerWaymark(WaymarkSlot.B, null));
        foreach (var seat in Peers.Select(p => p.Role).Prepend(Host.Role))
            script.AfterStop(3.5 + Settle, seat, c => seen[c.Name] = (SignsAsShown(c), WaymarksAsShown(c)));

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: 6, immortal: true, beforeFrame: script.BeforeFrame);
        Assert.That(run.Failure, Is.Null);
        Assert.That(script.Left, Is.Zero, "steps the run ended before");

        var center = run.Host.Game.World.Coordinates.ToGlobal(Vector3.Zero);
        var expectedSigns = $"Attack1={PartyRole.RegenHealer} Square={Peers[0].Role} Circle={Peers[1].Role}";
        var expectedWaymarks = $"A={W(center + new Vector3(0, 0, -8))} One={W(center + new Vector3(8, 0, 0))}";
        var problems = new List<string>();
        foreach (var client in run.Peers.Prepend(run.Host))
        {
            TestContext.Out.WriteLine($"{client.Name}: in the run [{seenInRun.GetValueOrDefault(client.Name)}]; between runs [{seen.GetValueOrDefault(client.Name).Signs}] [{seen.GetValueOrDefault(client.Name).Waymarks}]");
            if (seenInRun.GetValueOrDefault(client.Name) != $"Attack2={markedEnemy}") problems.Add($"{client.Name} showed [{seenInRun.GetValueOrDefault(client.Name)}] in the run, not Attack2 on {markedEnemy}");
            if (seen.GetValueOrDefault(client.Name).Signs != expectedSigns) problems.Add($"{client.Name} showed signs [{seen.GetValueOrDefault(client.Name).Signs}], not [{expectedSigns}]");
            if (seen.GetValueOrDefault(client.Name).Waymarks != expectedWaymarks) problems.Add($"{client.Name} showed waymarks [{seen.GetValueOrDefault(client.Name).Waymarks}], not [{expectedWaymarks}]");
        }
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }

    // A "/mk" macro pressed again takes the sign off everyone's screen, as in game, and a third press
    // brings it back: a guest's own in the fight, the host's on a guest between runs.
    [Test]
    public void APlayersMacroPressedAgainTakesTheSignOffEveryClient()
    {
        void Press(TestClient c, Sign sign, PartyRole on) => PlayerMacro.Press(c.Game.World.Party.Get(on)!, sign);
        var guest = Peers[0].Role;
        var seen = new List<(string When, string Client, string Signs)>();
        var expected = new Dictionary<string, string>
        {
            ["guest pressed"] = $"Triangle={guest}", ["guest pressed again"] = "", ["guest pressed a third time"] = $"Triangle={guest}",
            ["host moved it"] = $"Triangle={Host.Role}", ["host pressed again"] = "",
        };
        var script = new StayScript(8);
        void Look(Func<double, PartyRole, Action<TestClient>, StayScript> at, double seconds, string when)
        {
            foreach (var seat in Peers.Select(p => p.Role).Prepend(Host.Role))
                at(seconds, seat, c => seen.Add((when, c.Name, SignsAsShown(c))));
        }
        script.InRun(1, guest, c => Press(c, Sign.Triangle, guest));
        Look(script.InRun, 2.5, "guest pressed");
        script.InRun(3, guest, c => Press(c, Sign.Triangle, guest));
        Look(script.InRun, 4.5, "guest pressed again");
        script.InRun(5, guest, c => Press(c, Sign.Triangle, guest));
        Look(script.InRun, 6.5, "guest pressed a third time");
        script.AfterStop(1, Host.Role, c => Press(c, Sign.Triangle, Host.Role));
        Look(script.AfterStop, 2.5, "host moved it");
        script.AfterStop(3, Host.Role, c => Press(c, Sign.Triangle, Host.Role));
        Look(script.AfterStop, 4.5, "host pressed again");

        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: 6, immortal: true, beforeFrame: script.BeforeFrame,
            configure: client => client.Do(() => Natives.UserActions = new UserActions(Natives.PlayerInput)));
        Assert.That(run.Failure, Is.Null);
        Assert.That(script.Left, Is.Zero, "steps the run ended before");
        Assert.That(seen, Has.Count.EqualTo(expected.Count * 3));
        Assert.Multiple(() =>
        {
            foreach (var (when, client, signs) in seen) Assert.That(signs, Is.EqualTo(expected[when]), $"{client}, {when}");
        });
    }

    // The offline inn has no server either; in a real duty the server answers, not the sim.
    [TestCase(true)]
    [TestCase(false)]
    public void AMacroPressedAgainIsAnsweredOnlyWhereNoServerIs(bool offlineInn)
    {
        using var outside = new PluginServicesState();
        var fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        DalamudServices.Install(nameof(Plugin.Game), new Game());
        using var module = new UserActions(fake.PlayerInput) { OutsideSim = offlineInn };
        const uint me = 0x10000001;
        fake.Markings.PlayerSign(Sign.Triangle, me);
        Assert.That(fake.Markings.SignTarget(Sign.Triangle), Is.EqualTo(me), "the first press");
        fake.Markings.PlayerSign(Sign.Triangle, me);
        Assert.That(fake.Markings.SignTarget(Sign.Triangle), Is.EqualTo(offlineInn ? 0 : me), "the second");
    }

    private static List<(double At, uint Lockon, string On)> HeadMarkers(TestClient client)
        => client.Fake.Timeline.Rows.Where(r => r["kind"] is "ac" or "ac_self" && r["id"] == "0x22")
            .Select(r =>
            {
                var at = double.Parse(r["t"], System.Globalization.CultureInfo.InvariantCulture);
                return (at, Convert.ToUInt32(r["p"].Split(',')[0], 16), client.NameAt(uint.Parse(r["actor"], System.Globalization.NumberStyles.HexNumber), at));
            }).ToList();

    // Each sign as the client's party list shows it, on whom as both clients name them.
    private static string SignsAsShown(TestClient client)
    {
        var at = (double)client.Fake.Timeline.Clock();
        return string.Join(" ", Enum.GetValues<Sign>()
            .Select(s => (Sign: s, On: client.Fake.Markings.SignTarget(s)))
            .Where(s => s.On != 0)
            .Select(s => $"{s.Sign}={client.NameAt(s.On, at)}"));
    }

    private static string WaymarksAsShown(TestClient client)
        => string.Join(" ", Enum.GetValues<WaymarkSlot>()
            .Select(w => (Slot: w, At: client.Fake.Markings.Waymark(w)))
            .Where(w => w.At != null)
            .Select(w => $"{w.Slot}={W(w.At!.Value)}"));

    private static string W(Vector3 p) => $"({MathF.Round(p.X / WaymarkTolerance) * WaymarkTolerance:F2},{MathF.Round(p.Z / WaymarkTolerance) * WaymarkTolerance:F2})";

    private static List<T> Add<T>(Dictionary<string, List<T>> into, string key)
    {
        if (!into.TryGetValue(key, out var list)) into[key] = list = [];
        return list;
    }
}

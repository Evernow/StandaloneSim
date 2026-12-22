using AnoMech.Core.Game.Party;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// In offline mode a ready check any player begins in the stay reaches every client: each one's chat
// says who began it, everyone else is asked, the bots answer, and every client gives the same result.
// In the inn, where the client may have no party to begin one with, the session's ready check works the
// same offline and in the game: every client's window shows each seated player's answer as it comes,
// asks everyone but the starter, gives the same result and goes a few seconds later, and whoever
// never answers counts as not ready once it runs out. The client's own ready check stays out of it.
// In the game a client's own ready check goes to the server as before, and the session stays out of it.
public class ReadyCheckTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MainTank);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.CasterDps), new(PartyRole.RegenHealer)];
    // Answers not ready when asked; everyone else answers ready.
    private const string Declines = "Peer2";
    private const float StopAfter = 4f;
    // Into the stay after the first run, when the starter begins it.
    private const double BeginAfter = 1;
    // Long enough in the inn for a check nobody finishes to run out and its window to go.
    private const double InnLobby = MultiplayerManager.ReadyCheckSeconds + MultiplayerManager.ReadyCheckResultSeconds + 3;

    private sealed class Stay
    {
        public double? FirstRunEndedAt;
        public bool Begun;
        public readonly Dictionary<string, int> Asked = [];
        public readonly HashSet<string> WindowShown = [];
        private bool hostRan;

        public void Watch(TestClient host, double now)
        {
            if (host.Game.ActiveScenario != null) hostRan = true;
            else if (hostRan && FirstRunEndedAt == null) FirstRunEndedAt = now;
        }
    }

    private sealed class Inn
    {
        public double? BegunAt;
        public readonly Dictionary<string, int> Asked = [];
        public readonly HashSet<string> AskedNow = [];
        public readonly Dictionary<string, MultiplayerManager.InnReadyCheckView> Result = [];
        public readonly Dictionary<string, double> DoneAt = [];
        public readonly Dictionary<string, double> GoneAt = [];
    }

    [TestCase(0)]
    [TestCase(1)]
    public void AReadyCheckAnyPlayerBeginsReachesEveryClientWithOneResult(int starterIndex)
    {
        var stay = new Stay();
        Func<double>? now = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: 8,
            network: net => now = () => net.Now,
            configure: client => client.Multiplayer.IsOfflineMode = () => true,
            beforeFrame: client => Drive(client, starterIndex, stay, now!()));
        Assert.That(run.Failure, Is.Null);
        Assert.That(stay.Begun, "the starter began a ready check");

        var clients = run.Peers.Prepend(run.Host).ToList();
        var starter = clients[starterIndex];
        var results = clients.Select(c => c.Fake.ReadyCheck.Log.LastOrDefault(l => l.StartsWith("Ready check complete"))).ToList();
        Assert.Multiple(() =>
        {
            foreach (var client in clients)
            {
                var log = client.Fake.ReadyCheck.Log;
                TestContext.Out.WriteLine($"{client.Name}: {string.Join(" | ", log)}");
                Assert.That(log.FirstOrDefault(), Is.EqualTo(client == starter ? "You have commenced a ready check." : $"{starter.Seat} initiated a ready check."),
                    $"{client.Name}: who began it");
                Assert.That(stay.Asked.GetValueOrDefault(client.Name), Is.EqualTo(client == starter ? 0 : 1), $"{client.Name}: asked");
                Assert.That(client.Fake.ReadyCheck.SentToServer, Is.Zero, $"{client.Name}: sent to a server");
            }
            Assert.That(results[0], Does.Contain("Not Ready: 1/"), "the host's result");
            Assert.That(results, Is.All.EqualTo(results[0]), "every client's result");
            Assert.That(stay.WindowShown, Is.Empty, "clients that showed the inn's ready check window in the stay");
        });
    }

    // Peer1 begins it; the host answers ready, Peer2 not ready or never.
    [TestCase(false, true)]
    [TestCase(null, true)]
    [TestCase(false, false)]
    public void InTheInnEveryClientsWindowShowsWhoIsReady(bool? peer2Answers, bool offline)
    {
        var inn = new Inn();
        Func<double>? now = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, lobby: InnLobby,
            network: net => now = () => net.Now,
            configure: client => client.Multiplayer.IsOfflineMode = () => offline,
            beforeFrame: client => DriveInn(client, peer2Answers, inn, now!()));
        Assert.That(run.Failure, Is.Null);
        Assert.That(inn.BegunAt, Is.Not.Null, "Peer1 began a ready check");

        var clients = run.Peers.Prepend(run.Host).ToList();
        var starter = run.Peers[0];
        var expected = clients.Select(c => (c.Seat, (bool?)(c.Name != Declines))).ToList();
        Assert.Multiple(() =>
        {
            foreach (var client in clients)
            {
                var name = client.Name;
                if (!inn.Result.TryGetValue(name, out var result))
                {
                    Assert.Fail($"{name}: no window with the result");
                    continue;
                }
                TestContext.Out.WriteLine($"{name}: begun by {result.Starter}, {string.Join(", ", result.Seats)}, done at {inn.DoneAt[name] - inn.BegunAt:F2}s");
                Assert.That(result.Starter, Is.EqualTo(starter.Seat), $"{name}: who began it");
                Assert.That(result.Seats, Is.EquivalentTo(expected), $"{name}: each seat's answer");
                Assert.That(inn.Asked.GetValueOrDefault(name), Is.EqualTo(client == starter ? 0 : 1), $"{name}: asked");
                Assert.That(client.Fake.ReadyCheck.Log, Is.Empty, $"{name}: the client's own ready check");
                Assert.That(client.Fake.ReadyCheck.SentToServer, Is.Zero, $"{name}: sent to a server");
                Assert.That(inn.GoneAt.GetValueOrDefault(name, double.NaN) - inn.DoneAt[name],
                    Is.EqualTo(MultiplayerManager.ReadyCheckResultSeconds).Within(0.2), $"{name}: the window went after");
                if (peer2Answers == null)
                    Assert.That(inn.DoneAt[name] - inn.BegunAt!.Value, Is.EqualTo(MultiplayerManager.ReadyCheckSeconds).Within(0.5), $"{name}: done once it ran out");
            }
        });
    }

    [Test]
    public void InTheGameAReadyCheckGoesToTheServerAndNoOtherClientShowsIt()
    {
        var stay = new Stay();
        Func<double>? now = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: 8,
            network: net => now = () => net.Now,
            configure: client => client.Multiplayer.IsOfflineMode = () => false,
            beforeFrame: client => Drive(client, 1, stay, now!()));
        Assert.That(run.Failure, Is.Null);
        Assert.That(stay.Begun, "the starter began a ready check");
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                Assert.That(client.Fake.ReadyCheck.Log, Is.Empty, $"{client.Name}: shown");
                Assert.That(client.Fake.ReadyCheck.SentToServer, Is.EqualTo(client == run.Peers[0] ? 1 : 0), $"{client.Name}: sent to the server");
            }
            Assert.That(stay.WindowShown, Is.Empty, "clients that showed the inn's ready check window");
        });
    }

    private static void Drive(TestClient client, int starterIndex, Stay stay, double now)
    {
        if (client.Multiplayer.InnReadyCheck != null) stay.WindowShown.Add(client.Name);
        if (client.IsHost)
        {
            stay.Watch(client, now);
            if (client.Game.ActiveScenario != null && client.Game.Events.Elapsed > StopAfter) client.Game.Reset();
        }
        var isStarter = starterIndex == 0 ? client.IsHost : client.Name == $"Peer{starterIndex}";
        if (isStarter && !stay.Begun && stay.FirstRunEndedAt is { } ended && now >= ended + BeginAfter)
        {
            stay.Begun = true;
            client.Fake.ReadyCheck.Begin();
        }
        if (!client.Fake.ReadyCheck.Asked) return;
        stay.Asked[client.Name] = stay.Asked.GetValueOrDefault(client.Name) + 1;
        client.Fake.ReadyCheck.Answer(client.Name != Declines);
    }

    private static void DriveInn(TestClient client, bool? peer2Answers, Inn inn, double now)
    {
        var mp = client.Multiplayer;
        var name = client.Name;
        if (client.IsHost && client.Game.ActiveScenario != null && client.Game.Events.Elapsed > StopAfter) client.Game.Reset();
        // Once everyone has a seat, as players would wait to.
        if (name == "Peer1" && inn.BegunAt == null && mp.Session.ClaimedBy.Count == Peers.Length + 1 && mp.InnReadyCheckOffered)
        {
            inn.BegunAt = now;
            mp.BeginInnReadyCheck();
        }
        if (mp.InnReadyCheck is not { } check)
        {
            if (inn.DoneAt.ContainsKey(name)) inn.GoneAt.TryAdd(name, now);
            return;
        }
        if (check.Done && inn.DoneAt.TryAdd(name, now)) inn.Result[name] = check;
        if (!check.AsksYou)
        {
            inn.AskedNow.Remove(name);
            return;
        }
        if (inn.AskedNow.Add(name)) inn.Asked[name] = inn.Asked.GetValueOrDefault(name) + 1;
        if (name != Declines) mp.AnswerInnReadyCheck(true);
        else if (peer2Answers is { } ready) mp.AnswerInnReadyCheck(ready);
    }
}

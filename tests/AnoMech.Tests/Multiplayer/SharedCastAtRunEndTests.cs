using System.Globalization;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3Apocalypse;

namespace AnoMech.Tests;

// Players cast right up to the end of a shared run, however it ends: once a client's run is over it
// shows nobody casting, not its own player, another's, a bot or an enemy, and nothing those casts would
// have done comes after. The next run starts the same way with players casting through the wait.
public class SharedCastAtRunEndTests
{
    public enum Ending
    {
        HostStops,
        HostRetries,
        GuestAsksToStop,
        HostLeavesTheFight,
        HostLeavesTheSession,
        HostVanishes,
        GuestLeavesTheSession,
        GuestIsKicked,
    }

    // The host's own bar as the ending comes.
    public enum Moment { Pressed, Half, Landed }

    private const uint Medica = 124, FireThree = 152;
    private static readonly Type OneFight = typeof(FruP3ApocalypseScenario);
    private static readonly PlayerSeat Host = new(PartyRole.RegenHealer);
    // The second only watches.
    private static readonly PlayerSeat[] Guests = [new(PartyRole.CasterDps), new(PartyRole.MainTank)];
    private const PartyRole Bot = PartyRole.ShieldHealer;
    private static readonly ConnectionProfile OverTheInternet = TestRelay.Perfect with { UploadLatency = 0.06, DownloadLatency = 0.06 };

    // Into a run, once every client's is up: a bar seen as one starts is from before it.
    private const float FirstPress = 1f;
    private const float NotBefore = 3f, NotAfter = 20f;
    private const float LandedWithLeft = 0.25f;
    // Longer than any link is waited for.
    private const double Forever = 1e6;

    private static IEnumerable<TestCaseData> EveryFight()
        => from scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer)
           from ending in new[] { Ending.HostStops, Ending.GuestLeavesTheSession }
           select new TestCaseData(scenario.GetType(), ending).SetArgDisplayNames(scenario.FullName(), ending.ToString());

    [TestCaseSource(nameof(EveryFight))]
    public void NobodyIsShownCastingOnceTheRunIsOver(Type scenarioType, Ending ending) => Check(new Pull(ending, Moment.Half), scenarioType);

    [Test]
    public void NobodyIsShownCastingHoweverTheRunEnds([Values] Ending ending, [Values] Moment moment) => Check(new Pull(ending, moment), OneFight);

    [Test]
    public void ACastPressedAsTheEndIsOnItsWayIsShownToNobody([Values] Moment moment)
        => Check(new Pull(Ending.HostStops, moment), OneFight, OverTheInternet);

    [Test]
    public void ABotsLimitBreakEndsWithTheRun([Values(Ending.HostStops, Ending.GuestLeavesTheSession)] Ending ending)
        => Check(new Pull(ending, Moment.Half) { BotLimitBreak = true }, OneFight);

    [Test]
    public void CastingThroughTheWaitLeavesNothingInTheNextRun()
    {
        var pull = new Pull(Ending.HostStops, Moment.Half) { CastThroughTheWait = true };
        Check(pull, OneFight, OverTheInternet, runs: 2);
        Assert.That(pull.Starts, Is.EqualTo(6), "starts seen, two runs on three clients");
    }

    // The replay window's Retry, one click over the standing run.
    [Test]
    public void CastingThroughARetryLeavesNothingInTheNextRun([Values] Moment moment)
    {
        var pull = new Pull(Ending.HostRetries, moment) { CastThroughTheWait = true };
        Check(pull, OneFight, OverTheInternet, after: 15);
        Assert.That(pull.Starts, Is.EqualTo(6), "starts seen, two runs on three clients");
    }

    private static void Check(Pull pull, Type scenarioType, ConnectionProfile? link = null, int runs = 1, double after = 0)
    {
        TestRelay? relay = null;
        pull.Relay = () => relay!;
        var clients = new List<TestClient>();
        var run = MultiplayerRun.Play(scenarioType, 0, 1, Host, Guests, hostLink: link, peerLink: link, immortal: true, runs: runs, after: after, interrupt: r => relay = r,
            configure: client =>
            {
                clients.Add(client);
                client.Do(() =>
                {
                    var module = new UserActions(Natives.PlayerInput);
                    module.Enable();
                    Natives.UserActions = module;
                });
            },
            beforeFrame: client => pull.BeforeFrame(client, clients));
        foreach (var client in clients) pull.Look(client);
        Assert.That(run.Failure, Is.Null);
        Assert.That(pull.Bars, Is.Not.Null, "the run ended before the ending");
        TestContext.Out.WriteLine($"{pull.Ending} at {pull.EndedAt:F1}s with bars up: {pull.Bars}");
        Assert.That(pull.Ends, Is.GreaterThanOrEqualTo(3 * runs), "ends seen, one for each client");
        foreach (var client in clients)
        foreach (var row in client.Fake.Timeline.Rows.Where(r => r["kind"] == "despawn" && r["detail"] == "mid-cast"))
            pull.Problems.Add($"{client.Name}'s game had {row["actor_name"]} taken away mid-cast at {row["t"]}");
        Assert.That(pull.Problems, Is.Empty, () => string.Join(Environment.NewLine, pull.Problems.Distinct().Take(20)));
    }

    // Two players who start their spell again as soon as the bar is free, and the ending once the host's
    // is as far as it should be with an enemy casting too, if one does in time.
    private sealed class Pull(Ending ending, Moment moment)
    {
        private readonly HashSet<string> inRun = [];
        private readonly Dictionary<string, double> overSince = new();
        // The watching guest's own ending, for its next frame: one client acts at a time.
        private Action<TestClient>? guestsEnding;
        private int ends;

        public Ending Ending => ending;
        public bool BotLimitBreak { get; init; }
        public bool CastThroughTheWait { get; init; }
        public Func<TestRelay> Relay { get; set; } = null!;
        public string? Bars { get; private set; }
        public float EndedAt { get; private set; }
        public int Starts { get; private set; }
        public int Ends { get; private set; }
        public List<string> Problems { get; } = [];

        public void BeforeFrame(TestClient client, List<TestClient> clients)
        {
            if (guestsEnding is { } end && client.Seat == Guests[1].Role)
            {
                guestsEnding = null;
                end(client);
            }
            Look(client);
            var running = client.Game.ActiveScenario != null;
            if (running && client.IsHost && client.Game.Events.Elapsed >= NotBefore && ends < (ending is Ending.HostRetries ? 1 : Starts / 3)) TryEnd(client, clients);
            if (running ? client.Game.Events.Elapsed >= FirstPress : CastThroughTheWait && overSince.ContainsKey(client.Name)) Press(client);
        }

        // What the client's last frame left on its screen.
        public void Look(TestClient client)
        {
            var now = (double)client.Fake.Timeline.Clock();
            var running = client.Game.ActiveScenario != null;
            if (running && inRun.Add(client.Name))
            {
                Starts++;
                overSince.Remove(client.Name);
                foreach (var who in Casting(client)) Problems.Add($"{client.Name} starts run {Starts} showing {who} casting");
            }
            else if (!running && inRun.Remove(client.Name))
            {
                Ends++;
                overSince[client.Name] = now;
                foreach (var who in Casting(client)) Problems.Add($"{client.Name} shows {who} casting once the run is over");
            }
            else if (overSince.TryGetValue(client.Name, out var since))
            {
                foreach (var who in Casting(client).Where(who => !CastThroughTheWait || who != client.Seat.ToString()))
                    Problems.Add($"{client.Name} shows {who} casting {now - since:F1}s after the run");
                if (!CastThroughTheWait)
                    foreach (var row in client.Fake.Timeline.Rows.Where(r => r["kind"] == "ability" && r["id"] is "124" or "152"
                                 && double.Parse(r["t"], CultureInfo.InvariantCulture) > since + 1e-3))
                        Problems.Add($"{client.Name} shows {row["actor_name"]}'s {row["name"]} land after the run");
            }
        }

        private void Press(TestClient client)
        {
            uint? spell = client.Seat == Host.Role ? Medica : client.Seat == Guests[0].Role ? FireThree : null;
            if (spell is { } id) client.Fake.PlayerInput.ExecuteCast(id, client.Fake.BattleCharas.Player.GameObjectId);
        }

        private void TryEnd(TestClient host, List<TestClient> clients)
        {
            var player = host.Fake.BattleCharas.Player;
            if (!player.IsCasting) return;
            var left = player.TotalCastTime - player.CurrentCastTime;
            if (moment switch
                {
                    Moment.Pressed => player.CurrentCastTime > 0.05f,
                    Moment.Half => MathF.Abs(left - player.TotalCastTime / 2) > 0.1f,
                    _ => left is > LandedWithLeft or < 0.1f,
                }) return;
            var watcher = clients.Single(c => c.Seat == Guests[1].Role);
            var enemyCasts = watcher.Fake.BattleCharas.LiveNpcs.Any(e => e.IsCasting && e.TotalCastTime - e.CurrentCastTime > 0.5f);
            if (!enemyCasts && host.Game.Events.Elapsed < NotAfter) return;
            if (BotLimitBreak)
            {
                var bot = (SimPartyNpc)host.Game.World.Party.Get(Bot)!;
                if (!host.Fake.BattleCharas.Find(bot.EntityId)!.IsCasting)
                {
                    bot.CastLimitBreak(host.Game.World, 3, bot);
                    return;
                }
                if (!Casting(watcher).Contains(Bot.ToString())) return;
            }
            Bars = string.Join(", ", clients.Select(c => $"{c.Name}: {string.Join(" ", Casting(c))}"));
            EndedAt = host.Game.Events.Elapsed;
            ends++;
            End(host, watcher);
        }

        private void End(TestClient host, TestClient guest)
        {
            switch (ending)
            {
                case Ending.HostStops: host.Game.Reset(); break;
                case Ending.HostRetries: host.Multiplayer.StopAndStart(new AnoMech.ScenarioSelection(host.Game.ActiveScenario!, 0, 0, 1, null)); break;
                case Ending.GuestAsksToStop: guestsEnding = g => g.Multiplayer.RequestReset(); break;
                case Ending.HostLeavesTheFight: host.Game.Leave(); break;
                case Ending.HostLeavesTheSession: LeaveSession(host); break;
                case Ending.HostVanishes: Relay().Schedule(0, Relay().Now, new LinkDrops(Forever)); break;
                case Ending.GuestLeavesTheSession: guestsEnding = LeaveSession; break;
                case Ending.GuestIsKicked: host.Multiplayer.KickPeer(guest.PeerId); break;
            }
        }

        // As the window's Disconnect button.
        private static void LeaveSession(TestClient client)
        {
            client.Multiplayer.LeaveSession();
            if (client.Game.World.Map.IsInInstance) client.Game.Leave();
        }

        private static List<string> Casting(TestClient client)
        {
            var charas = client.Fake.BattleCharas;
            return charas.LiveEntityIds.Select(id => charas.Find(id)!).Append(charas.Player).Where(c => c.IsCasting)
                .Select(c => client.NameAt(c.EntityId, client.Fake.Timeline.Clock())).ToList();
        }
    }
}

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Dsr.P3Nidhogg;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using AnoMech.Scenarios.Tea.I1LimitCut;
using AnoMech.Scenarios.Tea.P1LivingLiquid;
using AnoMech.Scenarios.Top.P5Delta;
using AnoMech.Scenarios.Umad.P2Forsaken;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Scenarios.Uwu.UltimatePredation;

namespace AnoMech.Tests;

// Every seat but the host's played by a bot-controlled peer, each client rolling its own seed: a
// peer's Ai runs on the rolls the host broadcast, never on its own RNG, and on its own copy of the
// world, built from what its client was shown. Each has to head for the spot the host's Ai
// planned for that seat, and like any strat clear the fight. Every multiplayer scenario and strat,
// so a roll a replay message leaves out or garbles, or an actor a peer was never shown, shows up
// in whichever seat reads it. Every client plays with the plugin's defaults, user actions and tank
// mitigation on, so a hit that judges a player differently from a bot judges these seats too: a
// bot is a bot on whichever client it runs. Over a long line too, where a peer is shown each change
// a round trip after the host's own bots would act on it: a strat that reads one sooner than a
// person could react plays its seat on what that peer hasn't been shown yet.
public partial class DebugBotReplayTests
{
    private const PartyRole HostSeat = PartyRole.MeleeDpsA;
    // The spot before AiManager's jitter, which each client rolls itself; logged to 0.01y.
    private const float SpotTolerance = 0.05f;

    private static readonly ConnectionProfile LongLine = TestRelay.Perfect with
    {
        Name = "250 ms ping", UploadLatency = 0.125, DownloadLatency = 0.125, DownloadJitter = 0.03,
    };

    private static IEnumerable<TestCaseData> Strats() =>
        from scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer)
        from strat in scenario.AiStrats.Select((ai, index) => (ai, index))
        select new TestCaseData(scenario.GetType(), strat.index).SetArgDisplayNames(scenario.FullName(), strat.ai.Name);

    [TestCaseSource(nameof(Strats))]
    public void EveryBotPeerWalksWhereTheHostsAiSendsItsSeat(Type scenarioType, int strat) => Verify(scenarioType, strat, runs: 1);

    private static IEnumerable<TestCaseData> FirstStrats() =>
        from scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer)
        select new TestCaseData(scenario.GetType()).SetArgDisplayNames(scenario.FullName());

    // The stay's next run: each peer's bot starts over on that run's rolls and clock.
    [TestCaseSource(nameof(FirstStrats))]
    public void EveryBotPeerWalksWhereTheHostsAiSendsItsSeatAfterAReset(Type scenarioType) => Verify(scenarioType, 0, runs: 2);

    [TestCaseSource(nameof(FirstStrats))]
    public void EveryBotPeerWalksWhereTheHostsAiSendsItsSeatOverALongLine(Type scenarioType) => Verify(scenarioType, 0, runs: 1, LongLine);

    // A poor line: a peer is shown each change a round trip or more after the host's bots act on
    // it, so a strat reacting to one has to wait until its own client shows it. Each case is a
    // strat and seed whose reaction falls in that window, and that plays the same on every run.
    private static readonly (Type Scenario, int Strat, int PingMs, int Seed)[] HarshLineCases =
    [
        .. Pings(typeof(FruP3ApocalypseScenario), 0, [300, 400], [1, 2, 3]),
        .. Pings(typeof(FruP3ApocalypseScenario), 1, [300, 400], [1, 2, 3]),
        .. Pings(typeof(FruP4DarklitDragonsongScenario), 2, [300, 400], [1, 2, 3]),
        .. Pings(typeof(TopP5DeltaScenario), 0, [300, 400], [1, 2, 3]),
        .. Pings(typeof(TopP5DeltaScenario), 1, [300, 400], [1, 2, 3]),
        .. Pings(typeof(UltimatePredationScenario), 0, [300, 400], [1, 2, 3]),
        .. Pings(typeof(UmadP2ForsakenScenario), 5, [300, 400], [1, 2, 3]),
        .. Pings(typeof(TeaI1LimitCutScenario), 0, [300, 400], [1, 2, 3]),
        .. Pings(typeof(DsrP3NidhoggScenario), 0, [300], [1, 2, 3]),
        (typeof(DsrP3NidhoggScenario), 0, 400, 1),
        (typeof(DsrP3NidhoggScenario), 1, 300, 2),
        (typeof(DsrP3NidhoggScenario), 1, 400, 2),
        (typeof(DsrP3NidhoggScenario), 1, 400, 3),
        .. Pings(typeof(TeaP1LivingLiquidScenario), 0, [300], [1, 2, 3]),
        (typeof(TeaP1LivingLiquidScenario), 0, 400, 1),
        (typeof(TeaP1LivingLiquidScenario), 0, 400, 2),
        .. Pings(typeof(UmadP3BlackHoleScenario), 0, [300], [1, 2, 3]),
        (typeof(UmadP3BlackHoleScenario), 0, 400, 2),
        (typeof(UmadP3BlackHoleScenario), 0, 400, 3),
        .. Pings(typeof(UmadP3BlackHoleScenario), 3, [300, 400], [1, 2, 3]),
    ];

    private static IEnumerable<(Type, int, int, int)> Pings(Type scenario, int strat, int[] pings, int[] seeds)
        => from ping in pings from seed in seeds select (scenario, strat, ping, seed);

    private static IEnumerable<TestCaseData> HarshLines()
    {
        var catalog = ScenarioCatalog.Create().Scenarios;
        foreach (var (type, strat, ping, seed) in HarshLineCases)
        {
            var scenario = catalog.Single(s => s.GetType() == type);
            yield return new TestCaseData(type, strat, ping, seed)
                .SetArgDisplayNames(scenario.FullName(), scenario.AiStrats[strat].Name, $"{ping} ms", $"seed {seed}");
        }
    }

    // Jitter at 0.4 of a one-way trip, still in order.
    [TestCaseSource(nameof(HarshLines))]
    public void EveryBotPeerWalksWhereTheHostsAiSendsItsSeatOverAHarshLine(Type scenarioType, int strat, int pingMs, int seed)
    {
        var oneWay = pingMs / 2000.0;
        var link = TestRelay.Perfect with { Name = $"{pingMs} ms ping", UploadLatency = oneWay, DownloadLatency = oneWay, DownloadJitter = oneWay * 0.4 };
        Verify(scenarioType, strat, runs: 1, link, seed);
    }

    private static IEnumerable<TestCaseData> PhasesWithStarts() =>
        from scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer && s.StartPoints != null)
        from then in new[] { AfterStart.Stop, AfterStart.KeepGoing }
        select new TestCaseData(scenario.GetType(), then).SetArgDisplayNames(scenario.FullName(), then.ToString());

    // Each peer's own picks are the whole phase: where to start and what follows are the host's.
    [TestCaseSource(nameof(PhasesWithStarts))]
    public void EveryBotPeerStartsWhereTheHostPickedAndGoesOnAsLong(Type scenarioType, AfterStart then)
    {
        var starts = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenarioType).StartPoints!.All;
        var picked = starts.Count / 2;
        var shown = new Dictionary<PartyRole, (int, AfterStart)>();
        var run = Verify(scenarioType, 0, runs: 1, beforeFrame: client =>
        {
            var scenario = client.Game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            if (client.IsHost)
            {
                (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = (picked, then);
                client.Multiplayer.PublishScenarioSettings(scenario);
            }
            else if (client.Game.ActiveScenario != null) shown[client.Seat] = (scenario.StartPoints!.Picked, scenario.StartPoints.Then);
        });
        Assert.That(shown, Has.Count.EqualTo(run.Peers.Count));
        Assert.That(shown.Values, Has.All.EqualTo((picked, then)), "the start each peer's window shows");
        var lasted = run.EndedAt - run.StartedAt;
        if (then == AfterStart.KeepGoing) Assert.That(lasted, Is.GreaterThan(starts[^1].Start - starts[picked].Start), "the run stopped before the last part");
        else Assert.That(lasted, Is.LessThan(starts[picked + 1].Start - starts[picked].Start + 12f), "the run went on past the picked part");
    }

    private static MultiplayerRun Verify(Type scenarioType, int strat, int runs, ConnectionProfile? peerLink = null, int seed = 1, Action<TestClient>? beforeFrame = null)
    {
        var peers = Enum.GetValues<PartyRole>().Where(r => r != HostSeat).Select(r => new PlayerSeat(r)).ToList();
        var run = MultiplayerRun.Play(scenarioType, strat, seed, new PlayerSeat(HostSeat), peers, peerLink: peerLink, runs: runs,
            configure: client => client.Fake.UserActions.Enabled = true, beforeFrame: beforeFrame);
        Assert.That(run.Failure, Is.Null);

        var wrong = new List<string>();
        foreach (var peer in run.Peers)
        {
            var planned = Moves(run.Host, peer.Seat);
            var walked = Moves(peer, peer.Seat);
            if (planned.Count != walked.Count)
                wrong.Add($"{peer.Seat}: the host's Ai moved it {planned.Count} times, its own peer {walked.Count}");
            for (var i = 0; i < Math.Min(planned.Count, walked.Count); i++)
                if (planned[i].At != walked[i].At || Vector2.Distance(planned[i].To, walked[i].To) > SpotTolerance)
                    wrong.Add($"{peer.Seat}: the host's Ai sent it to {planned[i]}, its peer went to {walked[i]}");
        }
        foreach (var line in wrong.Take(20)) TestContext.Out.WriteLine(line);
        Assert.That(wrong, Is.Empty, "seats a peer's Ai played differently from the host's");
        Assert.That(run.Deaths, Is.Empty, () => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s")));
        return run;
    }

    private sealed record Move(string At, Vector2 To)
    {
        public override string ToString() => $"({To.X:F2},{To.Y:F2}) at {At}s";
    }

    // The scheduled time as AiManager logs it, so both clients' lines for one move name it alike.
    // A move made at once after the start is a reaction to what that client was shown (a doll
    // near a boss), which a peer sees a delivery later than the host, so only the scheduled ones
    // have to match.
    private static List<Move> Moves(TestClient client, PartyRole seat)
    {
        var moves = new List<Move>();
        foreach (var line in client.Log.Lines)
            if (AiMove().Match(line) is { Success: true } move && move.Groups["role"].Value == seat.ToString()
                && !(move.Groups["at"].Value == "0.0" && double.Parse(move.Groups["t"].Value, CultureInfo.InvariantCulture) > ReactionAfter))
                moves.Add(new Move(move.Groups["at"].Value,
                    new Vector2(float.Parse(move.Groups["x"].Value, CultureInfo.InvariantCulture), float.Parse(move.Groups["z"].Value, CultureInfo.InvariantCulture))));
        return moves;
    }

    private const double ReactionAfter = 1.0;

    [GeneratedRegex(@"t=\s*(?<t>[\d.]+) .*\[AiManager\] Move@(?<at>[\d.]+): (?<role>\w+) \([-\d.]+,[-\d.]+\) -> \([-\d.]+,[-\d.]+\) for \((?<x>-?[\d.]+),(?<z>-?[\d.]+)\)")]
    private static partial Regex AiMove();
}

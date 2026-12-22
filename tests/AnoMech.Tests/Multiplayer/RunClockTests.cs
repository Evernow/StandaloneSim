using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P3LimitCut;

namespace AnoMech.Tests;

// A peer's run clock against the host's (SessionChecks): set at the run's start, it stays where it
// was put, ahead of the host's by the peer's poses' own delay, whatever one ping went through or
// however long either game took over its frame as the run started.
public class RunClockTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank)];

    // A lost packet holding the peer's upload up, mid-fight.
    private const double StalledAfter = 10, Stall = 0.3;

    // A hitch or a slow setup as the run starts: longer than the lead a peer's clock is set ahead
    // by, shorter than a ping's catch-up.
    private const double StartDelay = 0.05;

    [Test]
    public void OneSlowPingLeavesAPeersRunClockOnTheHosts()
    {
        var run = MultiplayerRun.Play(typeof(UmadP3LimitCutScenario), 0, 1, Host, Peers, immortal: true,
            interrupt: relay => relay.StallAfterSending(1, carried => carried.Message is PongMessage && carried.At > StalledAfter, Stall));
        var reported = run.Relay.Sends.Select(c => c.Message).OfType<PeerStatusMessage>()
            .Select(s => s.Statuses.GetValueOrDefault(run.Peers[0].PeerId)?.LatencyMs ?? 0f);
        Assert.That(reported, Has.Some.GreaterThanOrEqualTo(Stall * 1000), "the host told the peer of the slow round trip");
        Assert.That(SessionChecks.Problems(run), Is.Empty);
    }

    private static IEnumerable<TestCaseData> EachScenario() =>
        ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer)
            .Select(s => new TestCaseData(s.GetType()).SetArgDisplayNames(s.FullName()));

    // What each client plays on its own clock (the fight's music changes) comes before what the
    // host's client was shown after it, on the peer's as on the host's.
    [TestCaseSource(nameof(EachScenario))]
    public void APeerWhoseGameHitchesAsTheRunStartsStaysOnTheHostsClock(Type scenarioType)
    {
        var run = MultiplayerRun.Play(scenarioType, 0, 1, Host, Peers, immortal: true, startHitch: (1, StartDelay));
        Assert.That(SessionChecks.Problems(run), Is.Empty);
    }

    // A run's first frame is its slowest: the frame's queued work sets the run up, then its tick
    // sends the Start.
    [TestCaseSource(nameof(EachScenario))]
    public void APeerStaysOnTheHostsClockHoweverLongTheHostTakesToSetTheRunUp(Type scenarioType)
    {
        var run = MultiplayerRun.Play(scenarioType, 0, 1, Host, Peers, immortal: true, slowSetup: (0, StartDelay));
        Assert.That(SessionChecks.Problems(run), Is.Empty);
    }
}

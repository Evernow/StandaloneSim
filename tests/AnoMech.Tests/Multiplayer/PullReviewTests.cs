using System.Text.Json;
using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Tests;

// What went wrong in a pull, as everyone in the session is told it.
public class PullReviewTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MainTank);
    // Melee 1 never moves.
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MeleeDpsA, BotControlled: false), new(PartyRole.RegenHealer)];

    [Test]
    public void EveryoneGetsTheHostsReviewAndReadsItFromTheirOwnSeat()
    {
        var run = MultiplayerRun.Play(typeof(FruP3UltimateRelativityScenario), 0, 1, Host, Peers);
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Host.Pulls.Pulls, Has.Count.EqualTo(1));
        var mine = run.Host.Pulls.Pulls[0];
        Assert.That(mine.View.Review.Mistakes[0].By, Is.EqualTo(new[] { PartyRole.MeleeDpsA }));
        Assert.That(mine.SameAgain, Is.Not.Null, "the host can play the pull again");
        foreach (var peer in run.Peers)
        {
            Assert.That(peer.Pulls.Pulls, Has.Count.EqualTo(1), peer.Name);
            var theirs = peer.Pulls.Pulls[0];
            Assert.That(theirs.View.Review.Seats[(int)Host.Role]!.Name, Is.EqualTo(run.Host.Multiplayer.DisplayName), "the host's name in the session, not their character's");
            Assert.That(JsonSerializer.Serialize(theirs.View.Review with { Seats = [] }), Is.EqualTo(JsonSerializer.Serialize(mine.View.Review with { Seats = [] })), $"{peer.Name}'s copy");
            Assert.That(theirs.View.Viewer, Is.EqualTo(peer.Seat));
            Assert.That(theirs.SameAgain, Is.Null, "a peer can't start a run");
            var told = Voice.Render(mine.View.Review.Mistakes[0].Fixes[0].Instead, PartyRole.MeleeDpsA, new PullSeat?[8]);
            Assert.That(DiagnosticLog.Snapshot(), Has.Some.Match($@"as {Voice.ShortName(peer.Seat)}, [^\n]*from the host").And.Contains(told), $"{peer.Name}'s log");
        }
        // Every client here logs to the same place.
        Assert.That(ReviewLogTests.NamesIn([.. run.Peers.Append(run.Host).Select(c => c.Multiplayer.DisplayName), .. mine.View.Review.Seats.Select(s => s?.Name)]), Is.Empty);
        string Told(TestClient client) => Voice.Render(mine.View.Review.Mistakes[0].What, client.Seat, mine.View.Review.Seats);
        Assert.That(Told(run.Peers[0]), Does.StartWith("You "));
        Assert.That(Told(run.Peers[1]), Does.StartWith("Melee 1 (").And.Contains("Peer1"));
    }

    [Test]
    public void AHostResettingRightAfterADeathStillTellsEveryone()
    {
        var died = false;
        var run = MultiplayerRun.Play(typeof(FruP3UltimateRelativityScenario), 0, 1, Host, Peers,
            configure: client => client.Game.PartyMemberKilled += (_, _, _, _) => died |= client.IsHost,
            beforeFrame: client =>
            {
                if (client.IsHost && died && client.Game.ActiveScenario != null) client.Game.Reset();
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.HostOutcome, Is.Null, "the host left before the wipe settled");
        foreach (var client in run.Peers.Prepend(run.Host))
            Assert.That(client.Pulls.Pulls.Single().View.Review.Mistakes[0].By, Is.EqualTo(new[] { PartyRole.MeleeDpsA }), client.Name);
    }

    [Test]
    public void TheHostPlayingAPullAgainStartsEveryoneWhereItDid()
    {
        var pick = new StartPick((int)P5Practice.ParadiseRegainedOne, AfterStart.Stop);
        var run = MultiplayerRun.Play(typeof(FruP5PandoraScenario), 0, 1, Host, Peers, start: pick);
        Assert.That(run.Failure, Is.Null);
        foreach (var client in run.Peers.Prepend(run.Host))
            Assert.That(client.Pulls.Pulls.Single().View.Review.Scenario, Does.EndWith("Paradise Regained 1"), client.Name);
        Assert.That(run.Host.Pulls.Pulls[0].SameAgain!.Start, Is.EqualTo(pick));
    }

    // In god mode the same two people can die dozens of times each.
    [Test]
    public void AWholePhaseInGodModeIsExplainedToEveryoneHoweverManyDied()
    {
        PlayerSeat[] idle = [new(PartyRole.MeleeDpsA, BotControlled: false), new(PartyRole.RegenHealer, BotControlled: false)];
        var run = MultiplayerRun.Play(typeof(FruP5PandoraScenario), 0, 1, Host, idle, immortal: true);
        Assert.That(run.Failure, Is.Null);
        var mine = run.Host.Pulls.Pulls.Single().View.Review;
        Assert.That(mine.Deaths, Has.Count.GreaterThan(100));
        foreach (var peer in run.Peers)
            Assert.That(peer.Pulls.Pulls.Select(p => p.View.Review.Mistakes.Count), Is.EqualTo(new[] { mine.Mistakes.Count }), peer.Name);
    }

    // Every one of them explains the whole pull again, seconds of a connection this slow.
    [Test]
    public void ASlowConnectionKeepsUpWithEverythingThatGoesWrongInGodMode()
    {
        PlayerSeat[] idle = [new(PartyRole.MeleeDpsA, BotControlled: false), new(PartyRole.RegenHealer, BotControlled: false)];
        var run = MultiplayerRun.Play(typeof(FruP5PandoraScenario), 0, 1, Host, idle, immortal: true,
            peerLink: TestRelay.Perfect with { Name = "20 KB/s download", DownloadRate = 20_000 });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Host.Multiplayer.RunEndReason, Is.Null, "the run went on to its end");
        var mine = run.Host.Pulls.Pulls.Single().View.Review;
        Assert.That(mine.Mistakes, Has.Count.GreaterThan(20));
        foreach (var peer in run.Peers)
            Assert.That(peer.Pulls.Pulls.Select(p => p.View.Review.Mistakes.Count), Is.EqualTo(new[] { mine.Mistakes.Count }), peer.Name);
    }

    private static readonly PullReview Good = new()
    {
        Scenario = "", Strat = "", Length = 10f, ArenaRadius = 20f, Track = new PullTrack("", ""),
        Seats = new PullSeat?[8], Facts = Enumerable.Range(0, 8).Select(_ => Array.Empty<ReviewFact>()).ToArray(),
        Steps = [new ReviewStep("Step", 1f, "", Enumerable.Repeat("", 8).ToArray())],
        Mistakes = [new Mistake(1f, 0, [PartyRole.MainTank], "{0} moved.", "", [new Fix(PartyRole.MainTank, "", "", default) { Pictures = [new Picture("", "", default, default, 14f, [])] }])],
        Marks = [new MapMark(MarkKind.Circle, 0f, 1f, PartyRole.MainTank, 0)],
    };

    private static IEnumerable<TestCaseData> Undrawable()
    {
        var mistake = Good.Mistakes[0];
        var mark = Good.Marks[0];
        yield return new TestCaseData(Good with { Track = null! }).SetArgDisplayNames("no track");
        yield return new TestCaseData(Good with { Seats = [] }).SetArgDisplayNames("no seats");
        yield return new TestCaseData(Good with { Facts = null! }).SetArgDisplayNames("no facts");
        yield return new TestCaseData(Good with { Steps = [] }).SetArgDisplayNames("no steps");
        yield return new TestCaseData(Good with { Steps = [Good.Steps[0] with { Results = [""] }] }).SetArgDisplayNames("results for one seat");
        yield return new TestCaseData(Good with { Length = float.PositiveInfinity }).SetArgDisplayNames("endless");
        yield return new TestCaseData(Good with { Mistakes = [mistake with { Step = 1 }] }).SetArgDisplayNames("a step that isn't there");
        yield return new TestCaseData(Good with { Mistakes = [mistake with { By = [(PartyRole)8] }] }).SetArgDisplayNames("a ninth seat's mistake");
        yield return new TestCaseData(Good with { Marks = [mark with { Size = float.NaN }] }).SetArgDisplayNames("a circle of no size");
        yield return new TestCaseData(Good with { Floors = [new ReviewFloor(0f, float.NaN, 10f)] }).SetArgDisplayNames("a floor of no size");
        var picture = mistake.Fixes[0].Pictures[0];
        PullReview Showing(params Picture[] pictures) => Good with { Mistakes = [mistake with { Fixes = [mistake.Fixes[0] with { Pictures = pictures }] }] };
        yield return new TestCaseData(Showing(null!)).SetArgDisplayNames("no pictures at all");
        yield return new TestCaseData(Showing([null!])).SetArgDisplayNames("a picture that isn't there");
        yield return new TestCaseData(Showing(picture with { Across = 0f })).SetArgDisplayNames("a picture of nothing");
        yield return new TestCaseData(Showing(picture with { Middle = new Spot(float.NaN, 0f) })).SetArgDisplayNames("a picture of nowhere");
        yield return new TestCaseData(Showing(picture with { Marks = [mark with { At = (PartyRole)9 }] })).SetArgDisplayNames("a mark on nobody in a picture");
        yield return new TestCaseData(Showing(Enumerable.Repeat(picture, 500).ToArray())).SetArgDisplayNames("five hundred pictures");
        yield return new TestCaseData(Good with { Names = null! }).SetArgDisplayNames("no names");
        yield return new TestCaseData(Good with { Names = [new ReviewName("Stone", "", null!)] }).SetArgDisplayNames("a name without its other forms");
        yield return new TestCaseData(Good with { Names = Enumerable.Range(0, 500).Select(i => new ReviewName($"Name {i}", "", [])).ToArray() }).SetArgDisplayNames("five hundred names");
        yield return new TestCaseData(Good with { Marks = [mark with { At = (PartyRole)9 }] }).SetArgDisplayNames("a mark on nobody");
    }

    [TestCaseSource(nameof(Undrawable))]
    public void AReviewThatCantBeDrawnIsDropped(PullReview review)
    {
        Assert.That(ReviewGuard.Checked(Good), Is.Not.Null);
        Assert.That(ReviewGuard.Checked(review), Is.Null);
    }

    [Test]
    public void ReceivedTextsCantBreakALine()
    {
        var seen = ReviewGuard.Checked(Good with { Mistakes = [Good.Mistakes[0] with { What = "{0} fell\noff.", How = "{9} {0:nonsense} {" }] })!.Mistakes[0];
        Assert.That(Voice.Render(seen.What, PartyRole.MainTank, Good.Seats), Is.EqualTo("You felloff."));
        Assert.That(() => Voice.Render(seen.How, PartyRole.MainTank, Good.Seats), Throws.Nothing);
    }

    [Test]
    public void ReceivedNamesCantBreakTheWindow()
    {
        var names = ReviewGuard.Checked(Good with { Names = [new ReviewName("Fri\ngid (Stone", "A\nmarker.", [null!, "", "["])] })!.Names;
        var view = new ReviewView(Good with { Names = names }, PartyRole.MainTank);
        Assert.That(view.Parts("The Frigid (Stone hit you.").Where(p => p.Name is not null).Select(p => (p.Text, p.Name!.Meaning)), Is.EqualTo(new[] { ("Frigid (Stone", "Amarker.") }));
    }
}

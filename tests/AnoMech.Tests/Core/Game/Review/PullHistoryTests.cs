using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Tests;

// Which pulls the replay window has, and playing one of them again.
public class PullHistoryTests
{
    private const PartyRole Seat = PartyRole.MainTank;

    [Test]
    public void OnlyPullsSomethingWentWrongInAreKept()
    {
        using var table = new Table();
        table.Play(1, fall: false);
        Assert.That(table.Pulls.Pulls, Is.Empty, "a clean pull");
        table.Play(1, fall: true);
        Assert.That(table.Pulls.Pulls, Has.Count.EqualTo(1));
        Assert.That(table.Pulls.Latest, Is.SameAs(table.Pulls.Pulls[0]));
        Assert.That(table.Pulls.Pulls[0].View.Viewer, Is.EqualTo(Seat));
        Assert.That(table.Pulls.Pulls[0].View.Review.Wiped);
    }

    [Test]
    public void AWipeCanBeSeenWithinASecondOfTheDeathAndGrowsAsThePullGoesOn()
    {
        using var table = new Table();
        table.Start(1);
        table.Fall();
        table.Wait(1f);
        var early = table.Pulls.Latest;
        Assert.That(early, Is.Not.Null);
        Assert.That(table.Status, Is.EqualTo(SessionStatus.Failed), "the pull still plays");
        table.FinishTheNext(fall: false);
        Assert.That(table.Pulls.Pulls, Has.Count.EqualTo(1), "still one pull");
        var whole = table.Pulls.Latest!;
        Assert.That(table.Pulls.NewestOf(early!.View.Review.Id), Is.SameAs(whole), "an open replay window goes on with it");
        Assert.That(whole.View.Review.Length, Is.GreaterThan(early.View.Review.Length + 3f));
    }

    [Test]
    public void AWipeCanStillBeSeenAfterARestart()
    {
        using var table = new Table();
        table.Start(1);
        table.Fall();
        table.Wait(0.1f);
        Assert.That(table.Pulls.Latest, Is.Null);
        table.Start(2);
        var wiped = table.Pulls.Latest;
        Assert.That(wiped?.View.Review.Wiped, Is.True, "restarting right away");
        Assert.That(table.Pulls.LatestIsOnScreen, Is.False);
        table.FinishTheNext(fall: false);
        Assert.That(table.Pulls.Latest, Is.SameAs(wiped), "after a clean pull");
        table.Play(3, fall: true);
        Assert.That(table.Pulls.Latest, Is.Not.SameAs(wiped));
        Assert.That(table.Pulls.LatestIsOnScreen);
        table.Leave();
        Assert.That(table.Pulls.Latest, Is.Null);
        Assert.That(table.Pulls.Pulls, Has.Count.EqualTo(2));
    }

    [Test]
    public void AMistakeInGodModeIsReviewedWhenThePullEnds()
    {
        using var table = new Table(godMode: true);
        table.Play(1, fall: true);
        var review = table.Pulls.Pulls.Single().View.Review;
        Assert.That(review.Wiped, Is.False);
        Assert.That(review.Length, Is.GreaterThan(30f), "the pull went on");
        Assert.That(review.Mistakes[0].By, Is.EqualTo(new[] { Seat }));
        Assert.That(review.Deaths.Count(d => d.ActionId == NegativeRun.TheEnvironment), Is.EqualTo(1), "standing outside is one death however long it lasts");
        Assert.That(review.Track.At(Seat, review.Length).Alive, "nobody dies in god mode");
    }

    [Test]
    public void PlayingAPullAgainPlaysItTheSameAndThenGoesBackToNewOnes()
    {
        using var table = new Table();
        table.Play(table.Picked(null), fall: true);
        var first = table.Pulls.Pulls[0];
        do table.Play(table.Picked(null), fall: true);
        while (table.Pulls.Pulls[0].View.Review.Facts[0].SequenceEqual(first.View.Review.Facts[0]));
        table.Loop.Picks = () => RunController.Params(table.Picked(null), solo: false);
        table.Loop.AutoRestart = true;
        table.Play(first.SameAgain!, fall: true);
        var again = table.Pulls.Pulls[0];
        Assert.That(again.View.Review.Facts, Is.EqualTo(first.View.Review.Facts));
        table.FinishTheNext(fall: true);
        Assert.That(table.Pulls.Pulls[0].Run!.Seed, Is.Not.EqualTo(first.Run!.Seed), "the restart after it");
    }

    [Test]
    public void PlayingAPullAgainStartsWhereItDidAndTheRestartAfterItWhereThePlayerPicks()
    {
        using var table = new Table();
        table.Play(table.Picked(null), fall: true);
        var first = table.Pulls.Pulls[0];
        var starts = table.Starts;
        starts.Pick = new StartPick((int)P5Practice.FulgentBladeTwo, AfterStart.KeepGoing);
        var picks = RunController.Params(table.Picked(null), solo: false);
        table.Loop.Picks = () => picks;
        table.Start(first.SameAgain!);
        Assert.That(starts.Pick, Is.EqualTo(new StartPick((int)P5Practice.ParadiseRegainedOne, AfterStart.Repeat)), "what the menu shows");
        starts.Picked = (int)P5Practice.FulgentBladeTwo;
        table.FinishTheNext(fall: true);
        Assert.That(table.Pulls.Pulls[0].View.Review.Scenario, Is.EqualTo(first.View.Review.Scenario));
        Assert.That(table.Pulls.Pulls[0].View.Review.Facts, Is.EqualTo(first.View.Review.Facts));
        table.FinishTheNext(fall: true);
        Assert.That(table.Pulls.Pulls[0].View.Review.Scenario, Does.EndWith("Fulgent Blade 2"));
    }

    [Test]
    public void TheLastFivePullsAreKeptNewestFirst()
    {
        var review = new PullReview { Scenario = "", Strat = "", Length = 0f, Track = new PullTrack("", "") };
        using var table = new Table();
        foreach (var n in Enumerable.Range(1, 7)) table.Pulls.Add(review with { Id = Guid.NewGuid(), Strat = $"{n}" }, Seat, run: null);
        Assert.That(table.Pulls.Pulls.Select(p => p.View.Review.Strat), Is.EqualTo(new[] { "7", "6", "5", "4", "3" }));
    }

    // Paradise Regained with everyone on the strat, except that the player can drop out of the arena.
    private sealed class Table : IDisposable
    {
        private const float FallsAt = 14f;

        private readonly FakeGame fake = FakeGame.Install();
        private readonly Game game;
        private readonly IScenario scenario;
        private int ended, started;

        public PullHistory Pulls { get; }
        public PracticeLoop Loop { get; }
        public IStartPoints Starts => scenario.StartPoints!;

        public Table(bool godMode = false)
        {
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
            DalamudServices.Install(nameof(Plugin.Config), new Configuration());
            DebugBotControl.Enabled = true;
            PerRole.ForceSeats = true;
            game = new Game { GodMode = godMode };
            DalamudServices.Install(nameof(Plugin.Game), game);
            Pulls = new PullHistory(game);
            Loop = new PracticeLoop(game) { AutoDisableAutoRestart = false };
            game.RunStarted += (_, _) => started++;
            game.RunFinished += _ => ended++;
            game.RunFailed += () => ended++;
            scenario = game.Catalog.Scenarios.Single(s => s is FruP5PandoraScenario);
            (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = ((int)P5Practice.ParadiseRegainedOne, AfterStart.Repeat);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        }

        public ScenarioSelection Picked(int? seed) => new(scenario, 0, 0, seed, Seat);

        public void Start(int? seed) => Start(Picked(seed));

        public void Play(int? seed, bool fall) => Play(Picked(seed), fall);

        public void Play(ScenarioSelection selection, bool fall)
        {
            Start(selection);
            FinishTheNext(fall);
        }

        public void Start(ScenarioSelection selection)
        {
            var before = started;
            DebugBotControl.Enabled = true;
            game.StartScenario(RunController.Params(selection, solo: false)!);
            Until(() => started > before, "the run never started");
        }

        public void FinishTheNext(bool fall)
        {
            var before = ended;
            Until(() => started > ended, "the run never started");
            if (fall) Fall();
            Until(() => ended > before, "the run never ended");
            DebugBotControl.Enabled = true;
        }

        public void Fall()
        {
            Until(() => game.World.Events.Elapsed >= FallsAt, "the run never got going");
            DebugBotControl.Enabled = false;
            game.World.Party.Player!.SetPosition(new Vector3(0f, 0f, 21f));
        }

        public SessionStatus Status => game.Status;

        public void Wait(float seconds)
        {
            var until = game.World.Events.Elapsed + seconds;
            Until(() => game.World.Events.Elapsed >= until, "the run never went on");
        }

        public void Leave() => game.LeaveNow();

        private void Until(Func<bool> done, string otherwise)
        {
            for (var frame = 0; !done(); frame++)
            {
                Assert.That(frame * ScenarioRun.FrameSeconds, Is.LessThan(120f), otherwise);
                fake.Frame(ScenarioRun.FrameSeconds, game.Tick);
            }
        }

        public void Dispose()
        {
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = false;
            game.Dispose();
        }
    }
}

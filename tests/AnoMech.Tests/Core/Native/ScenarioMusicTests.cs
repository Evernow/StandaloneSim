using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Top.P3Intermission;
using AnoMech.Scenarios.Top.P5Delta;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// A mechanic's music is what the real fight has there, on every run and for as long as the player
// stays in it. Some of the game's tracks have no loop, since retail is done with them before they end.
public class ScenarioMusicTests
{
    private const float FrameSeconds = 1f / 60f;
    private const ushort NextTrack = 9999;

    private static IEnumerable<IScenario> ScenariosWithMusic() => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Bgm != 0);

    private static IEnumerable<TestCaseData> EveryScenarioWithMusic()
        => from scenario in ScenariosWithMusic()
           from loops in new[] { true, false }
           select new TestCaseData(scenario.GetType(), loops).SetName($"Music restarts {scenario.FullName()}, {(loops ? "looping" : "no loop")}");

    // Before any fight's own first change of track, and longer in all than the track.
    [TestCaseSource(nameof(EveryScenarioWithMusic))]
    public void EveryRunStartsTheMusicWhereTheFightIs(Type scenarioType, bool loops)
    {
        const float RunSeconds = 1.5f;
        using var stay = new Stay(scenarioType, music => (music.TracksLoop, music.TrackSeconds) = (loops, 4f));
        var phase = stay.Scenario.Phase;
        for (var run = 1; run <= 7; run++)
        {
            stay.Start();
            var requests = stay.TrackChanges;
            var at = stay.Scenario.BgmSecondsAtStart;
            for (var elapsed = 0f; elapsed < RunSeconds; elapsed += FrameSeconds, at += FrameSeconds)
            {
                stay.Frame();
                if (stay.TrackChanges > requests) continue;
                if (at < 0.1f)
                {
                    if (at < -0.1f) Assert.That(stay.Music.Heard, Is.Empty, $"run {run}, {elapsed:F2} s in: the track is still to start");
                    continue;
                }
                var expected = stay.Music.Wrapped(at);
                Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { phase.Bgm }), $"run {run}, {elapsed:F2} s in: the tracks heard");
                var off = MathF.Abs(stay.Music.Heard[0].At - expected);
                Assert.That(MathF.Min(off, stay.Music.TrackSeconds - off), Is.LessThan(0.1f), $"run {run}, {elapsed:F2} s in: at {stay.Music.Heard[0].At:F2} s of the track, not {expected:F2} s");
            }
        }
    }

    [Test]
    public void OnlyThePullStartsAtTheTopOfItsTrack()
        => Assert.That(ScenariosWithMusic().Where(s => s.BgmSecondsAtStart == 0f && s.Moment is not { IsPull: true }).Select(s => s.FullName()), Is.Empty,
            "scenarios with no place in their track (IScenario.BgmSecondsAtStart)");

    // Two mechanics of one phase are as far apart in its track as they are in the fight.
    [Test]
    public void ThePhasesMechanicsAgreeOnItsMusic()
    {
        var phases = from s in ScenariosWithMusic()
                     where s.Moment is { IsPull: false }
                     // It starts where the party ends the phase before, sooner or later than BossMod's timeline has it.
                     where s is not TopP3IntermissionScenario
                     group s by (s.Moment!.Opening, s.Moment.Phase, s.Phase.Bgm);
        var checkedPairs = 0;
        Assert.Multiple(() =>
        {
            foreach (var phase in phases)
            {
                var first = phase.First();
                foreach (var other in phase.Skip(1))
                {
                    checkedPairs++;
                    var inTheFight = other.Moment!.SecondsIntoPhase - first.Moment!.SecondsIntoPhase;
                    Assert.That(other.BgmSecondsAtStart - first.BgmSecondsAtStart, Is.EqualTo(inTheFight).Within(1f), $"{first.FullName()} to {other.FullName()}");
                }
            }
        });
        Assert.That(checkedPairs, Is.GreaterThan(5));
    }

    [Test]
    public void EveryStartOfAPhaseIsAtItsOwnPlaceInTheMusicAndTheFight()
    {
        Assert.Multiple(() =>
        {
            foreach (var scenario in ScenariosWithMusic().Where(s => s.StartPoints is not null))
            {
                var starts = scenario.StartPoints!;
                var (music, moment) = (scenario.BgmSecondsAtStart, scenario.Moment!.SecondsIntoPhase);
                for (var start = 1; start < starts.All.Count; start++)
                {
                    starts.Picked = start;
                    Assert.That(scenario.BgmSecondsAtStart - music, Is.EqualTo(starts.Start.Start).Within(0.01f), $"{scenario.FullName()}, {starts.Start.Label}: the music");
                    Assert.That(scenario.Moment!.SecondsIntoPhase - moment, Is.EqualTo(starts.Start.Start).Within(0.01f), $"{scenario.FullName()}, {starts.Start.Label}: the fight");
                }
            }
        });
    }

    // Timed against retail: what a track change sounds like there.
    [TestCase(0f, 1.5f)]
    [TestCase(1f, 1.5f)]
    [TestCase(3f, 1.5f)]
    [TestCase(4f, 0f)]
    public void TheFightsNextTrackStartsAsItDoesInRetail(float silentBefore, float startsAfter)
    {
        using var stay = new Stay(typeof(TopP5DeltaScenario), _ => { });
        var first = stay.Scenario.Phase.Bgm;
        stay.Start();
        stay.Play(3f);
        if (silentBefore > 0f)
        {
            stay.Game.World.SilenceBgm();
            stay.Play(silentBefore);
        }
        stay.Game.World.SwitchBgm(NextTrack);
        for (var since = FrameSeconds; since < 10f; since += FrameSeconds)
        {
            stay.Frame();
            var heard = stay.Music.Heard.ToDictionary(h => h.Track, h => h.At);
            var fadedOut = 3.5f - silentBefore;
            if (MathF.Abs(since - startsAfter) > 0.1f) Assert.That(heard.ContainsKey(NextTrack), Is.EqualTo(since > startsAfter), $"{since:F2} s after the change: the next track");
            if (MathF.Abs(since - fadedOut) > 0.1f) Assert.That(heard.ContainsKey(first), Is.EqualTo(since < fadedOut), $"{since:F2} s after the change: the one before");
            if (heard.TryGetValue(NextTrack, out var at)) Assert.That(at, Is.EqualTo(since - startsAfter).Within(0.1f), "from its top");
        }
    }

    [Test]
    public void ATrackTheFightChangesToPlaysOnceIfItHasNoLoop([Values] bool loops)
    {
        using var stay = new Stay(typeof(TopP5DeltaScenario), music => (music.TracksLoop, music.TrackSeconds) = (loops, 30f));
        stay.Start();
        stay.Play(3f);
        stay.Game.World.SwitchBgm(NextTrack);
        stay.Play(1.5f + 25f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { NextTrack }));
        stay.Play(10f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(loops ? new[] { NextTrack } : []), "past its end");

        // Nothing sounds any more, so the next one doesn't wait.
        stay.Game.World.SwitchBgm(NextTrack + 1);
        stay.Play(0.5f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { loops ? NextTrack : NextTrack + 1 }));
    }

    // No sound device, or a dll missing from the plugin folder: from its top, on the game's output.
    [Test]
    public void TheGameItselfPlaysWhatOurOutputCannot()
    {
        using var stay = new Stay(typeof(TopP5DeltaScenario), music => music.PlayerFails = true);
        for (var run = 1; run <= 3; run++)
        {
            stay.Start();
            stay.Play(3f);
            Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { stay.Scenario.Phase.Bgm }), $"run {run}");
        }
        stay.Game.World.SwitchBgm(NextTrack);
        stay.Play(1f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { NextTrack }));
        stay.Game.Leave();
        stay.Play(0.1f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { FakeMusicOutput.ZoneMusic }));
    }

    [Test]
    public void AutoRestartNeverRunsOutOfMusic()
    {
        using var stay = new Stay(typeof(FruP5PandoraScenario), music => (music.TracksLoop, music.TrackSeconds) = (false, 60f), solo: true, P5Practice.FulgentBladeOne);
        _ = new PracticeLoop(stay.Game) { AutoRestart = true, AutoDisableAutoRestart = false };
        var starts = 0;
        stay.Game.RunStarted += (_, _) => starts++;
        stay.Start();
        for (var time = 0f; time < 3 * stay.Music.TrackSeconds; time += FrameSeconds)
        {
            stay.Frame();
            Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { stay.Scenario.Phase.Bgm }), $"{time:F1} s in, run {starts}");
        }
        Assert.That(starts, Is.GreaterThan(3), "runs");
    }

    [TestCase(typeof(FruP5PandoraScenario), false)]
    [TestCase(typeof(UmadP5KefkaScenario), false)]
    [TestCase(typeof(TopP5DeltaScenario), true)]
    public void AFailedRunLeftOnScreenKeepsItsMusicAndTheVolumeSetting(Type scenarioType, bool loops)
    {
        using var stay = new Stay(scenarioType, music => (music.TracksLoop, music.TrackSeconds) = (loops, 60f));
        ushort[] music = [stay.Scenario.Phase.Bgm];
        stay.Start();
        stay.Play(1f);
        stay.Game.Player!.Die(SimCharacterDeathExtensions.Environment, "test");
        stay.Play(6f);
        Assert.That(stay.Game.Paused, "the failed run stands still");
        for (var i = 0; i < 15; i++)
        {
            stay.Play(10f);
            Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(music), $"{(i + 1) * 10} s after it stopped");
        }

        stay.Music.Volume = 0f;
        stay.Play(0.1f);
        Assert.That(stay.Music.Heard, Is.Empty, "muted");
        stay.Music.Volume = 0.5f;
        stay.Play(0.1f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(music), "unmuted");
    }

    [Test]
    public void TheZonesOwnMusicIsBackOnceTheScenariosStops([Values] bool loops, [Values("leave", "stop", "suppress")] string how)
    {
        using var stay = new Stay(typeof(FruP5PandoraScenario), music => music.TracksLoop = loops);
        stay.Start();
        stay.Play(3f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { stay.Scenario.Phase.Bgm }));

        switch (how)
        {
            case "leave": stay.Game.Leave(); break;
            case "stop": stay.Game.Reset(); break;
            default:
                Plugin.Config.SuppressBgm = true;
                stay.Start();
                break;
        }
        stay.Play(0.1f);
        Assert.That(stay.Music.Heard.Select(h => h.Track), Is.EqualTo(new[] { FakeMusicOutput.ZoneMusic }));
    }

    [Test]
    public void AFightsOwnSilenceLastsUntilTheRestart([Values] bool loops)
    {
        using var stay = new Stay(typeof(FruP5PandoraScenario), music => music.TracksLoop = loops);
        stay.Start();
        stay.Play(3f);
        stay.Game.World.SilenceBgm();
        stay.Play(5f);
        Assert.That(stay.Music.Heard, Is.Empty, "after the fade");

        stay.Start();
        stay.Play(1f);
        var heard = stay.Music.Heard.Single();
        Assert.That(heard.Track, Is.EqualTo(stay.Scenario.Phase.Bgm));
        Assert.That(heard.At, Is.EqualTo(stay.Scenario.BgmSecondsAtStart + 1f).Within(0.1f), "where the fight is");
    }

    // One player's stay in a scenario's zone, a restart being another Start.
    private sealed class Stay : IDisposable
    {
        private readonly FakeGame fake = FakeGame.Install();
        private readonly RunScenarioParams run;

        public Game Game { get; }
        public IScenario Scenario { get; }
        public FakeMusicOutput Music => fake.Music;
        // The fight's own so far.
        public int TrackChanges => fake.Timeline.Rows.Count(r => r["kind"] == "bgm" && r["detail"] is "switch" or "silence");

        public Stay(Type scenarioType, Action<FakeMusicOutput> music, bool solo = false, P5Practice? part = null)
        {
            music(fake.Music);
            Game? game = null;
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.Events.Elapsed ?? 0f));
            DalamudServices.Install(nameof(Plugin.Config), new Configuration { SuppressBgm = false });
            fake.Timeline.Clock = () => game?.Events.Elapsed ?? 0f;
            DebugBotControl.Enabled = true;
            PerRole.ForceSeats = true;
            Game = game = new Game();
            DalamudServices.Install(nameof(Plugin.Game), game);
            Scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            if (part is { } picked) (Scenario.StartPoints!.Picked, Scenario.StartPoints.Then) = ((int)picked, AfterStart.Repeat);
            run = RunController.Params(new ScenarioSelection(Scenario, 0, 0, 1, PartyRole.MeleeDpsB), solo)!;
            game.ZoneIn(Scenario.Phase.Zone, SessionMode.Local);
            Frame();
        }

        public void Start() => Game.StartScenario(run);

        public void Frame() => fake.Frame(FrameSeconds, delta =>
        {
            Natives.Tick(delta);
            Game.Tick(delta);
        });

        public void Play(float seconds)
        {
            for (var t = 0f; t < seconds; t += FrameSeconds) Frame();
        }

        public void Dispose()
        {
            Game.Dispose();
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = false;
        }
    }
}

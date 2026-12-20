using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using AnoMech.Scenarios.Fru.P5FulgentBlade;

namespace AnoMech.Tests;

// Auto-restart plays the main window's picks as they stand at each restart: a role, Solo, strat,
// waymarks or seed changed mid-loop plays exactly like a fresh start with them (the player's own
// position aside: a restart leaves them where they stood). Picks nobody touched leave a loop
// started some other way (/ano start solo) as it was.
public class PracticeLoopTests
{
    private const float RunTimeoutSeconds = 300f;
    private const float PositionTolerance = 0.25f;
    // Apocalypse's NA and JP strats part ways early; Fulgent Blade (which has Solo) runs about 24 s solo.
    private static readonly float[] ApocalypseSamples = Enumerable.Range(1, 25).Select(s => 2f * s).ToArray();
    private static readonly float[] FulgentBladeSamples = [4f, 8f, 12f, 16f, 20f];

    private sealed record Picks(PartyRole? Role, bool Solo, int Strat, int Waymark, int Seed);

    private sealed record Observed(PartyRole Seat, string Waymarks, IReadOnlyList<Dictionary<PartyRole, Vector2>> Positions);

    // A Dragoon, so Auto seats them in M2. Each step changes one pick from the one before.
    private static readonly Picks[] ApocalypseSteps =
    [
        new(null, false, 0, 0, 1),
        new(PartyRole.MeleeDpsA, false, 0, 0, 1),
        new(PartyRole.MeleeDpsA, false, 1, 0, 1),
        new(PartyRole.MeleeDpsA, false, 1, 1, 1),
        new(PartyRole.MeleeDpsA, false, 1, 1, 7),
        new(null, false, 1, 1, 7),
    ];

    private static readonly Picks[] SoloSteps =
    [
        new(null, false, 0, 0, 1),
        new(null, true, 0, 0, 1),
        new(null, false, 0, 0, 1),
    ];

    [Test]
    public void RoleStratWaymarksAndSeedChangedMidLoopPlayLikeAFreshStart()
        => AssertLoopPlaysLikeFreshStarts(typeof(FruP3ApocalypseScenario), ApocalypseSamples, ApocalypseSteps);

    [Test]
    public void SoloChangedMidLoopPlaysLikeAFreshStart()
        => AssertLoopPlaysLikeFreshStarts(typeof(FruP5FulgentBladeScenario), FulgentBladeSamples, SoloSteps);

    [Test]
    public void UntouchedPicksKeepALoopStartedByCommand()
    {
        var looped = Loop(typeof(FruP5FulgentBladeScenario), FulgentBladeSamples, [SoloSteps[0]], 2, soloByCommand: true);
        Assert.That(looped[0].Positions[0].Keys, Is.EqualTo(new[] { PartyRole.MeleeDpsB }), "the command's Solo start");
        AssertSame(looped[1], looped[0], "the restart");
    }

    private static void AssertLoopPlaysLikeFreshStarts(Type scenarioType, float[] samples, Picks[] steps)
    {
        var looped = Loop(scenarioType, samples, steps, steps.Length);
        var fresh = steps.Select(step => Loop(scenarioType, samples, [step], 1)[0]).ToList();
        for (var i = 0; i < steps.Length; i++)
            AssertSame(looped[i], fresh[i], $"run {i + 1} ({steps[i]})");
        for (var i = 1; i < steps.Length; i++)
            Assert.That(Differs(fresh[i], fresh[i - 1]), $"{steps[i]} plays like {steps[i - 1]}");
    }

    // Starts with the window's first picks (or Solo by command), moves the window to the next picks
    // once each run is sampled, and returns what each run showed.
    private static List<Observed> Loop(Type scenarioType, float[] samples, IReadOnlyList<Picks> window, int runs, bool soloByCommand = false)
    {
        var fake = FakeGame.Install();
        fake.BattleCharas.Player.ClassJob = (byte)JobId.Dragoon;
        Game? game = null;
        var log = TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f);
        fake.Timeline.Clock = () => game?.World.Events.Elapsed ?? 0f;
        DalamudServices.Install(nameof(Plugin.Log), log);
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        DebugBotControl.Enabled = true;
        PerRole.ForceSeats = true;
        game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), game);
        var observed = new List<Observed>();
        try
        {
            var scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            var shown = window[0];
            ScenarioSelection Selection(Picks p) => new(scenario, p.Strat, p.Waymark, p.Seed, p.Role);
            _ = new PracticeLoop(game)
            {
                AutoRestart = true,
                AutoDisableAutoRestart = false,
                Picks = () => RunController.Params(Selection(shown), shown.Solo),
            };
            var starts = 0;
            game.RunStarted += (_, _) => starts++;
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
            game.StartScenario(RunController.Params(Selection(shown), soloByCommand || shown.Solo)!);

            for (var run = 1; run <= runs; run++)
            {
                var frames = 0;
                void Step(string waitingFor)
                {
                    Assert.That(frames++ * ScenarioRun.FrameSeconds, Is.LessThan(RunTimeoutSeconds), waitingFor);
                    fake.Frame(ScenarioRun.FrameSeconds, game.Tick);
                }

                while (starts < run) Step($"run {run} never started");
                var positions = new List<Dictionary<PartyRole, Vector2>>();
                foreach (var time in samples)
                {
                    while (game.World.Events.Elapsed < time)
                    {
                        Assert.That(starts, Is.EqualTo(run), $"run {run} ended before {time} s");
                        Step($"run {run} never reached {time} s");
                    }
                    positions.Add(Enum.GetValues<PartyRole>()
                        .Where(role => game.World.Party.Get(role) is not null)
                        .ToDictionary(role => role, role => Flat(game.World.Party.Get(role)!.Position)));
                }
                var waymarks = fake.Timeline.Rows.Last(row => row["kind"] == "waymarks")["detail"];
                observed.Add(new Observed(game.World.Party.PlayerRole, waymarks, positions));
                shown = window[Math.Min(run, window.Count - 1)];
            }
        }
        finally
        {
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = false;
            game.Dispose();
        }
        return observed;
    }

    private static Vector2 Flat(Vector3 position) => new(position.X, position.Z);

    private static void AssertSame(Observed actual, Observed expected, string what)
    {
        Assert.That(actual.Seat, Is.EqualTo(expected.Seat), $"{what}: player's seat");
        Assert.That(actual.Waymarks, Is.EqualTo(expected.Waymarks), $"{what}: waymarks");
        for (var i = 0; i < expected.Positions.Count; i++)
        {
            Assert.That(actual.Positions[i].Keys, Is.EquivalentTo(expected.Positions[i].Keys), $"{what}: seats filled at sample {i + 1}");
            foreach (var (role, at) in expected.Positions[i].Where(kv => kv.Key != expected.Seat))
                Assert.That(Vector2.Distance(actual.Positions[i][role], at), Is.LessThan(PositionTolerance),
                    $"{what}: {role} at sample {i + 1}");
        }
    }

    private static bool Differs(Observed a, Observed b)
        => a.Seat != b.Seat || a.Waymarks != b.Waymarks
           || a.Positions.Zip(b.Positions).Any(pair => !pair.First.Keys.ToHashSet().SetEquals(pair.Second.Keys)
                                                     || pair.First.Any(kv => kv.Key != a.Seat && Vector2.Distance(kv.Value, pair.Second[kv.Key]) >= PositionTolerance));
}

using System.Globalization;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Scenarios.Umad.P3LimitCut;

namespace AnoMech.Tests;

// What the player's own plugins need from every scenario to follow it: where in the real fight it
// starts, a cast that shows it, and the actors the real fight has standing from its pull.
public class PluginSignalTests
{
    private const float CueTolerance = 0.3f;
    // How long a plugin's link waits for the run's boss (FightFollower).
    private const float BossDeadline = 10f;
    private const float StandingDeadline = 0.1f;

    private static IEnumerable<TestCaseData> All()
        => ScenarioCatalog.Create().Scenarios.Select(s => new TestCaseData(s.GetType()).SetName($"Plugin signals {s.FullName()}"));

    [TestCaseSource(nameof(All))]
    public void ARunShowsPluginsTheFightItStartsIn(Type scenarioType)
    {
        var scenario = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenarioType);
        Assert.That(scenario.Moment, Is.Not.Null, "Moment: where in the real fight the run starts");
        var moment = scenario.Moment!;
        for (var seed = 1; seed <= 4; seed++)
        {
            var rows = Play(scenarioType, seed, seed == 1 ? null : MathF.Max(moment.Cue?.At ?? 0f, BossDeadline) + 1f);
            Assert.Multiple(() =>
            {
                if (moment.Cue is { } cue)
                    Assert.That(TimesOf(rows, "cast", cue.ActionId), Has.Some.EqualTo(cue.At).Within(CueTolerance), $"seed {seed}: the cue, action {cue.ActionId}");
                if (moment.FirstBossIsHere)
                    Assert.That(TimesOf(rows, "spawn", moment.Opening.FirstBoss), Has.Some.LessThan(BossDeadline), $"seed {seed}: the boss the fight is pulled with");
                foreach (var standing in scenario.Phase.Zone.StandingActors)
                {
                    var spawns = rows.Where(r => r["kind"] == "spawn" && r["id"] == Text(standing.BNpcBaseId)).ToList();
                    Assert.That(spawns.Select(Time), Has.Some.LessThan(StandingDeadline), $"seed {seed}: {standing.BNpcBaseId:X} standing in the arena");
                    if (spawns.Any(r => r["source"].StartsWith(nameof(ScenarioSession))))
                        Assert.That(spawns, Has.Count.EqualTo(1), $"seed {seed}: {standing.BNpcBaseId:X} spawned again instead of taken from world.StandingActor");
                }
            });
        }
    }

    // BossMod takes the first enemy it sees with the boss's id for the boss, in no fixed order, and
    // follows nothing when that is a copy waiting out of sight.
    [TestCaseSource(nameof(All))]
    public void ABossHasNoCopiesAroundWhilePluginsLookForIt(Type scenarioType)
    {
        for (var seed = 1; seed <= 2; seed++)
        {
            var rows = Play(scenarioType, seed, null);
            var targetable = rows.Where(r => r["kind"] == "spawn" && r["detail"].Contains(" targetable=1") || r["kind"] == "ac" && r["id"] == "0x36" && r["p"].StartsWith("0x1"))
                .Select(r => r["actor"]).ToHashSet();
            var early = rows.Where(r => r["kind"] == "spawn" && Time(r) < BossDeadline).ToList();
            var bosses = early.Where(r => targetable.Contains(r["actor"])).Select(r => r["id"]).ToHashSet();
            Assert.That(early.Where(r => bosses.Contains(r["id"]) && !targetable.Contains(r["actor"])).Select(r => $"{r["actor_name"]} {r["id"]} at {r["t"]} s"), Is.Empty, $"seed {seed}");
        }
    }

    // A change its opening tells plugins of is one the run's arena really shows.
    [Test]
    public void EveryArenaChangePluginsHearOfIsInTheArena()
    {
        Assert.Multiple(() =>
        {
            foreach (var scenario in ScenarioCatalog.Create().Scenarios)
                for (var start = 0; start < (scenario.StartPoints?.All.Count ?? 1); start++)
                {
                    if (scenario.StartPoints is { } starts) starts.Picked = start;
                    var name = scenario.NameWithStart(scenario.FullName());
                    foreach (var change in scenario.Moment?.Opening.ArenaChanges ?? [])
                    {
                        var arena = scenario.ArenaAtStart?.ContainsKey(change.Slot) == true ? scenario.ArenaAtStart : scenario.Phase.ArenaMapEffectOverrides;
                        Assert.That(arena.GetValueOrDefault(change.Slot), Is.EqualTo((ushort)change.State), $"{name}: slot {change.Slot}");
                        Assert.That(change.State >> 16, Is.Not.Zero, $"{name}: slot {change.Slot} as retail sent it, with what it played");
                    }
                }
        });
    }

    // Chibi Chaos finds the two by these, and its size only takes on a body that hasn't loaded yet.
    [TestCase(typeof(UmadP3LimitCutScenario))]
    [TestCase(typeof(UmadP3BlackHoleScenario))]
    public void ChibiChaosFindsChaosAndExdeathNewInEachRun(Type scenarioType)
    {
        var spawns = Play(scenarioType, 1, null).Where(r => r["kind"] == "spawn").ToList();
        Assert.Multiple(() =>
        {
            Assert.That(spawns.Where(r => r["id"] == "19508").Select(r => r["actor_name"]), Is.Not.Empty.And.All.EqualTo("Chaos"));
            Assert.That(spawns.Where(r => r["actor_name"] == "Exdeath"), Is.Not.Empty);
        });
    }

    private static IReadOnlyList<Dictionary<string, string>> Play(Type scenarioType, int seed, float? stopAt)
    {
        FakeGame? game = null;
        var run = ScenarioRun.Execute(scenarioType, 0, seed, new ScenarioRunOptions { StopAt = stopAt, Finished = f => game = f });
        Assert.That(run.Failure, Is.Null, $"seed {seed}");
        return game!.Timeline.Rows;
    }

    private static List<float> TimesOf(IEnumerable<Dictionary<string, string>> rows, string kind, uint id)
        => rows.Where(r => r["kind"] == kind && r["id"] == Text(id)).Select(Time).ToList();

    private static float Time(Dictionary<string, string> row) => float.Parse(row["t"], CultureInfo.InvariantCulture);

    private static string Text(uint id) => id.ToString(CultureInfo.InvariantCulture);
}

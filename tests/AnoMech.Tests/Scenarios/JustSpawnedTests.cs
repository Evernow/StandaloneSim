using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Uwu.UltimatePredation;

namespace AnoMech.Tests;

// The client creates an actor a few frames after the packet that spawns it, and loses whatever it is
// told about that actor before then: an animation never plays, a tether never shows.
public class JustSpawnedTests
{
    private const float FramesToExist = 0.05f;

    // Weapon, combat, targetable: SimEnemy sends these once the actor exists.
    private static readonly string[] OnArrival = ["0x0", "0x4", "0x36"];

    private static IEnumerable<TestCaseData> All()
        => ScenarioCatalog.Create().Scenarios.Select(s =>
        {
            var test = new TestCaseData(s.GetType()).SetName($"Just spawned {s.FullName()}");
            return s is UltimatePredationScenario ? test.Ignore("Garuda's sisters are told to show in the frame they spawn.") : test;
        });

    [TestCaseSource(nameof(All))]
    public void NothingIsToldOfAnActorBeforeItExists(Type scenarioType)
    {
        var shown = ShownRun.Execute(scenarioType, 0, 1);
        var spawned = new Dictionary<string, float>();
        var lost = new List<string>();
        var clock = 0f;
        foreach (var row in shown.Rows)
        {
            // Past the end of the run its clock starts over.
            if (ShownRun.Time(row) < clock) break;
            clock = ShownRun.Time(row);
            if (row["kind"] == "spawn") spawned[row["actor"]] = clock;
            else if (row["kind"] is "ac" or "cast" or "ability" or "npc_yell" && !(row["kind"] == "ac" && OnArrival.Contains(row["id"]))
                     && spawned.TryGetValue(row["actor"], out var at) && clock - at < FramesToExist)
                lost.Add($"{row["t"]} {row["actor_name"]} {shown.BaseOf(row)}: {row["kind"]} {row["id"]} {row["p"]} ({row["source"]})");
        }
        Assert.That(lost, Is.Empty);
    }
}

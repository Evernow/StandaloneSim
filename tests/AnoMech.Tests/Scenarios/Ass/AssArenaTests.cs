using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ass;

namespace AnoMech.Tests;

// The Zeless room: the fire around the arena (MapEffect slot 2) is down at the pull and goes up as the room
// seals, so it's up already (state 4) wherever a run starts later. The dungeon's exit north of it
// (EObj 2000139) spawns in event state 7, hidden.
public class AssArenaTests
{
    private const int FireWallSlot = 2;
    private const string FireWallUp = "4", FireWallDown = "1";
    private const float RoomSealsAt = 16.03f;
    private const uint ExitEObj = 2000139;

    private static readonly int[] Starts = Enumerable.Range(0, new AssZelessScenario().StartPoints!.All.Count).ToArray();

    [TestCaseSource(nameof(Starts))]
    public void TheFireWallIsWhereTheStartHasItAndTheExitHidden(int start)
    {
        var later = start > (int)ZelessPractice.CrypticPortal;
        var shown = Show(start, stopAt: 1f);
        var exits = shown.Of("eobj_spawn", ExitEObj).ToList();
        var scenario = new AssZelessScenario();
        scenario.StartPoints!.Picked = start;
        // Leaving the zone after the run takes everything away, with the clock back at 0.
        var rows = shown.Rows.ToList();
        var during = rows.Take(rows.FindLastIndex(row => ShownRun.Time(row) > 0f) + 1);
        Assert.Multiple(() =>
        {
            Assert.That(FireWalls(shown), Is.Not.Empty.And.All.EqualTo(later ? FireWallUp : FireWallDown), "the fire around the arena");
            Assert.That(scenario.Moment!.Opening.ArenaChanges, later ? Does.Contain(new ArenaChange(FireWallSlot, 0x00080004)) : Is.Empty, "BossMod Reborn's room shrinks as the fire goes up");
            Assert.That(exits, Has.Count.EqualTo(1), "the exit's spawn");
            Assert.That(exits.Select(row => row["detail"]), Is.All.Contains("event_state=7 "), "the exit's state at spawn");
            Assert.That(during.Where(row => exits.Any(e => e["actor"] == row["actor"]) && row["kind"] != "eobj_spawn")
                .Select(row => $"{row["t"]} {row["kind"]} {row["detail"]}"), Is.Empty, "what was sent the exit later");
        });
    }

    [Test]
    public void TheFireWallGoesUpAsTheRoomSealsEvenAfterARunThatHadItUp()
    {
        var shown = Show((int)ZelessPractice.WholeFight, stopAt: 18f, [new EarlierRun(1, 20f, Start: ZelessRuns.Only(ZelessPractice.MirrorPortals))]);
        var goesUp = shown.Of("map_effect").Where(row => ShownRun.Time(row) > 0f).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(FireWalls(shown)[^1], Is.EqualTo(FireWallDown), "at the pull");
            Assert.That(goesUp, Has.Count.EqualTo(1), "what changes the arena before the first Infern Brand");
            Assert.That(ShownRun.Time(goesUp[0]), Is.EqualTo(RoomSealsAt).Within(0.05f));
        });
    }

    private static List<string> FireWalls(ShownRun shown)
        => shown.Of("map_effect_snapshot").Select(row => row["detail"]["states=".Length..].Split(',')[FireWallSlot]).ToList();

    private static ShownRun Show(int start, float stopAt, IReadOnlyList<EarlierRun>? before = null)
        => ShownRun.Execute(typeof(AssZelessScenario), strat: 0, seed: 1, new ScenarioRunOptions
        {
            Start = new StartPick(start, AfterStart.Stop),
            StopAt = stopAt,
            Before = before ?? [],
            Probe = _ => ((FakeMapEffects)Natives.MapEffects).Loaded = true,
        });
}

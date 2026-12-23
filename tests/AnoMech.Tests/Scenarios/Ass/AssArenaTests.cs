using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ass.Banishment;
using AnoMech.Scenarios.Ass.CrypticFlames;
using AnoMech.Scenarios.Ass.CrypticPortal;
using AnoMech.Scenarios.Ass.FinalBrand;
using AnoMech.Scenarios.Ass.MirrorPortals;

namespace AnoMech.Tests;

// The Zeless room as every scenario shows it, from the replays: the fire around the arena (MapEffect
// slot 2, state 4) is up 7.4 s before the first Infern Brand, and the dungeon's exit north of it
// (EObj 2000139) spawns in event state 7, hidden until a kill no scenario reaches.
public class AssArenaTests
{
    private const int FireWallSlot = 2;
    private const string FireWallUp = "4";
    private const uint ExitEObj = 2000139;

    private static readonly Type[] Scenarios =
    [
        typeof(AssCrypticPortalScenario), typeof(AssCrypticFlamesScenario), typeof(AssBanishmentScenario),
        typeof(AssMirrorPortalsScenario), typeof(AssFinalBrandScenario),
    ];

    [TestCaseSource(nameof(Scenarios))]
    public void TheFireWallIsUpAndTheExitHidden(Type scenario)
    {
        var shown = ShownRun.Execute(scenario, strat: 0, seed: 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            Probe = _ => ((FakeMapEffects)Natives.MapEffects).Loaded = true,
        });
        var arenas = shown.Of("map_effect_snapshot").Select(row => row["detail"]["states=".Length..].Split(',')).ToList();
        var exits = shown.Of("eobj_spawn", ExitEObj).ToList();
        var opening = ScenarioCatalog.Create().Scenarios.Single(s => s.GetType() == scenario).Moment!.Opening;
        // Leaving the zone after the run takes everything away, with the clock back at 0.
        var rows = shown.Rows.ToList();
        var during = rows.Take(rows.FindLastIndex(row => ShownRun.Time(row) > 0f) + 1);
        Assert.Multiple(() =>
        {
            Assert.That(arenas, Is.Not.Empty, "the arena's MapEffects were never given");
            Assert.That(arenas.Select(states => states[FireWallSlot]), Is.All.EqualTo(FireWallUp), "the fire around the arena");
            Assert.That(opening.ArenaChanges, Does.Contain(new ArenaChange(FireWallSlot, 0x00080004)), "BossMod Reborn's room shrinks as the fire goes up");
            Assert.That(exits, Has.Count.EqualTo(1), "the exit's spawn");
            Assert.That(exits.Select(row => row["detail"]), Is.All.Contains("event_state=7 "), "the exit's state at spawn");
            Assert.That(during.Where(row => exits.Any(e => e["actor"] == row["actor"]) && row["kind"] != "eobj_spawn")
                .Select(row => $"{row["t"]} {row["kind"]} {row["detail"]}"), Is.Empty, "what was sent the exit later");
        });
    }
}

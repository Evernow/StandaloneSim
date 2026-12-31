using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Some attacks show where they go only a good way into their bar, so there is something to read until then.
public class M12sGroundMarkingTests
{
    private static readonly Dictionary<uint, float> HeldBack = new()
    {
        [ActionId.RavenousReachCone] = 9.6f, [ActionId.Burst] = 1f, [ActionId.RoilingMassAlpha] = 1f, [ActionId.RoilingMassBeta] = 1f, [ActionId.GrandEntranceRise] = 0.5f,
        [ActionId.WingedScourge] = 2.5f,
    };

    private static uint[] In(M12sPart part) => part switch
    {
        M12sPart.Act1 or M12sPart.CurtainCall => [ActionId.RavenousReachCone, ActionId.Burst],
        M12sPart.Act2 => [ActionId.RoilingMassAlpha, ActionId.RoilingMassBeta],
        M12sPart.Act3 => [ActionId.GrandEntranceRise],
        M12sPart.Slaughtershed => [ActionId.Burst],
        M12sPart.Replication1 => [ActionId.WingedScourge],
        _ => [],
    };

    private static IEnumerable<M12sPart> Parts => Enum.GetValues<M12sPart>().Where(part => part is not (M12sPart.FirstPhase or M12sPart.SecondPhase));

    [TestCaseSource(nameof(Parts))]
    public void EveryMarkingComesUpWhenItShould(M12sPart part)
    {
        var shown = ShownRun.Execute(Fight(part), Na, 1, new ScenarioRunOptions { Start = StartAt(part), PacketSpawnFrames = (10, 10), WriteArtifactsOnFailure = false });
        var casts = shown.Of("cast").Select(row => (Id: uint.Parse(row["id"]), Name: row["name"], Waits: ShownRun.Number(row, "omen_delay"))).Distinct().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(casts.Where(c => c.Waits > 0f || HeldBack.ContainsKey(c.Id)).Select(c => c.Id), Is.EquivalentTo(In(part)));
            foreach (var (id, name, waits) in casts) Assert.That(waits, Is.EqualTo(HeldBack.GetValueOrDefault(id)).Within(0.01f), name);
        });
    }
}

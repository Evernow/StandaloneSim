using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU: healers line up north of the middle, tanks west, melees south-east and ranged east. Unchained supports stand
// west and unchained DPS east; RH MT R1 R2 chained leave SH OT M1 M2 free. With both Waters north
// (RH chained, SH free), SH swaps with OT on the west side on the way there. Of the free DPS,
// the one lined up further north (R2, R1, M2, M1) takes north-east unless the setting says otherwise.
public class FruP4DarklitDragonsongLpduAiTests
{
    private const float LinedUp = 23.7f;
    private const float Seated = 28.8f;
    private const int WaterOnTheFreeHealer = 0, WaterOnTheFreeTank = 1;

    private static readonly int Lpdu = new FruP4DarklitDragonsongScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Name == "LPDU")
        .index;

    [Test]
    public void FreeSupportsSeatWestAndFreeDpsEastAndTheFreeWaterSwapsOnItsSide()
    {
        var (linedUp, seated) = LineupAndSeats(WaterOnTheFreeTank);
        var (_, swapped) = LineupAndSeats(WaterOnTheFreeHealer);

        Assert.Multiple(() =>
        {
            foreach (var healer in new[] { RegenHealer, ShieldHealer })
                Assert.That(linedUp[healer].Z, Is.LessThan(-1f), $"{healer} lines up north of the middle");
            foreach (var tank in new[] { MainTank, OffTank })
                Assert.That(linedUp[tank].X, Is.LessThan(-2f), $"{tank} lines up west");
            foreach (var melee in new[] { MeleeDpsA, MeleeDpsB })
                Assert.That(linedUp[melee].X > 1.5f && linedUp[melee].Z > 4.5f, Is.True, $"{melee} lines up south-east");
            foreach (var ranged in new[] { PhysRangedDps, CasterDps })
                Assert.That(linedUp[ranged].X, Is.GreaterThan(3.5f), $"{ranged} lines up east");
            ExpectQuadrant(seated, ShieldHealer, west: true, north: true);
            ExpectQuadrant(seated, OffTank, west: true, north: false);
            ExpectQuadrant(seated, MeleeDpsB, west: false, north: true);
            ExpectQuadrant(seated, MeleeDpsA, west: false, north: false);
            ExpectQuadrant(swapped, ShieldHealer, west: true, north: false);
            ExpectQuadrant(swapped, OffTank, west: true, north: true);
        });
    }

    private static (Dictionary<PartyRole, Vector3> LinedUp, Dictionary<PartyRole, Vector3> Seated) LineupAndSeats(int freeWater)
    {
        var linedUp = new Dictionary<PartyRole, Vector3>();
        var seated = new Dictionary<PartyRole, Vector3>();
        var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), Lpdu, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o =>
            {
                var overrides = (FruP4DarklitDragonsongStateOverrides)o;
                overrides.ChainedTank = MainTank;
                overrides.ChainedHealer = RegenHealer;
                overrides.DpsOrder = [PhysRangedDps, CasterDps, MeleeDpsA, MeleeDpsB];
                overrides.Shape = 0;
                overrides.TetherWaterIndex = 0;
                overrides.FreeWaterIndex = freeWater;
                overrides.EastWing = true;
                overrides.SpiritTakerTarget = MeleeDpsA;
            },
            Probe = p =>
            {
                if (p.Crossed(LinedUp)) Capture(p, linedUp);
                if (p.Crossed(Seated)) Capture(p, seated);
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        return (linedUp, seated);
    }

    [TestCase(null, PhysRangedDps, CasterDps, MeleeDpsB, MeleeDpsA)]
    [TestCase(DarklitFreeDpsNorth.MeleeFirst, PhysRangedDps, CasterDps, MeleeDpsA, MeleeDpsB)]
    [TestCase(null, MeleeDpsA, CasterDps, PhysRangedDps, MeleeDpsB)]
    [TestCase(DarklitFreeDpsNorth.MeleeFirst, MeleeDpsA, CasterDps, MeleeDpsB, PhysRangedDps)]
    [TestCase(null, MeleeDpsA, MeleeDpsB, CasterDps, PhysRangedDps)]
    [TestCase(DarklitFreeDpsNorth.PhysRangedFirst, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps)]
    public void FreeDpsNorthEastFollowsTheSetting(DarklitFreeDpsNorth? setting, PartyRole chainedA, PartyRole chainedB, PartyRole north, PartyRole south)
    {
        var seated = new Dictionary<PartyRole, Vector3>();
        var free = new[] { MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps }.Except([chainedA, chainedB]);
        var options = new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o =>
            {
                var overrides = (FruP4DarklitDragonsongStateOverrides)o;
                overrides.ChainedTank = MainTank;
                overrides.ChainedHealer = RegenHealer;
                overrides.DpsOrder = [chainedA, chainedB, .. free];
                overrides.Shape = 0;
                overrides.TetherWaterIndex = 0;
                overrides.FreeWaterIndex = WaterOnTheFreeTank;
                overrides.EastWing = true;
                overrides.FreeDpsNorth = setting;
            },
            Probe = p =>
            {
                if (p.Crossed(Seated)) Capture(p, seated);
            },
        };
        var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), Lpdu, seed: 1, options);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            ExpectQuadrant(seated, north, west: false, north: true);
            ExpectQuadrant(seated, south, west: false, north: false);
        });
    }

    private static void Capture(ScenarioProbe probe, Dictionary<PartyRole, Vector3> into)
    {
        foreach (var role in PerRole.All)
            if (probe.Member(role) is { } member)
                into[role] = member.Position;
    }

    private static void ExpectQuadrant(Dictionary<PartyRole, Vector3> positions, PartyRole role, bool west, bool north)
    {
        var p = positions[role];
        Assert.That(p.X < 0, Is.EqualTo(west), $"{role} at ({p.X:F1}, {p.Z:F1}) should be {(west ? "west" : "east")}");
        Assert.That(p.Z < 0, Is.EqualTo(north), $"{role} at ({p.X:F1}, {p.Z:F1}) should be {(north ? "north" : "south")}");
    }
}

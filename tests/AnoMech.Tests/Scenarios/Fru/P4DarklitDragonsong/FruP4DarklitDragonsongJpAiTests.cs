using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The JP Mana strat, the guide's example: H1 OT D1 D2 chained, so the free D3 stands west and D4
// east between the towers, the free healer H2 north-west and the free tank MT north-east. With both
// Waters north (H1 chained, H2 free), H2 swaps with their partner D3 on the way there.
public class FruP4DarklitDragonsongJpAiTests
{
    private const float InPlace = 28.7f;
    private const int WaterOnTheFreeHealer = 0, WaterOnTheOtherSide = 2;

    private static readonly int Mana = new FruP4DarklitDragonsongScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai is FruP4DarklitDragonsongJpAi)
        .index;

    [Test]
    public void FreePlayersSeatWestToEastAndTheFreeWaterSwapsWithItsPartner()
    {
        var seated = At(WaterOnTheOtherSide);
        var swapped = At(WaterOnTheFreeHealer);

        Assert.Multiple(() =>
        {
            ExpectQuadrant(seated, ShieldHealer, west: true, north: true);
            ExpectQuadrant(seated, MainTank, west: false, north: true);
            ExpectQuadrant(seated, PhysRangedDps, west: true, north: false);
            ExpectQuadrant(seated, CasterDps, west: false, north: false);
            ExpectQuadrant(swapped, ShieldHealer, west: true, north: false);
            ExpectQuadrant(swapped, PhysRangedDps, west: true, north: true);
        });
    }

    private static Dictionary<PartyRole, Vector3> At(int freeWater)
    {
        var at = new Dictionary<PartyRole, Vector3>();
        var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), Mana, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o =>
            {
                var overrides = (FruP4DarklitDragonsongStateOverrides)o;
                overrides.ChainedTank = OffTank;
                overrides.ChainedHealer = RegenHealer;
                overrides.DpsOrder = [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];
                overrides.Shape = 0;
                overrides.TetherWaterIndex = 0;
                overrides.FreeWaterIndex = freeWater;
                overrides.EastWing = true;
                overrides.SpiritTakerTarget = CasterDps;
            },
            Probe = p =>
            {
                if (!p.Crossed(InPlace)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) at[role] = member.Position;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        return at;
    }

    private static void ExpectQuadrant(Dictionary<PartyRole, Vector3> positions, PartyRole role, bool west, bool north)
    {
        var p = positions[role];
        Assert.That(p.X < 0, Is.EqualTo(west), $"{role} at ({p.X:F1}, {p.Z:F1}) should be {(west ? "west" : "east")}");
        Assert.That(p.Z < 0, Is.EqualTo(north), $"{role} at ({p.X:F1}, {p.Z:F1}) should be {(north ? "north" : "south")}");
    }
}

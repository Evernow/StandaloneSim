using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// LPDU: whoever is chained to the healer takes the south tower, the tank on its west side. For Spirit
// Taker the four chained go to the intercards they stand nearest; the unchained healer goes far west,
// the unchained tank near west, a melee onto the Usurper and a ranged east. Two unchained DPS of a
// kind go by seat: the northern one takes the Usurper.
public class FruP4DarklitDragonsongLpduSpreadTests
{
    private const float TowersFilled = 32.1f;
    private const float JustBeforeSpiritTaker = 35.55f;
    private const float SpiritTakerResolved = 37.8f;
    private const float Near = 2.5f;

    private static readonly Vector2 SouthTower = new(0, 8);
    private static readonly Vector2 FreeHealerSpot = new(-15.4f, 0);
    private static readonly Vector2 FreeTankSpot = new(-8.2f, 0);
    private static readonly Vector2 FreeMeleeSpot = new(0.3f, 0.2f);
    private static readonly Vector2 FreeRangedSpot = new(9.1f, 0);
    private static readonly PartyRole[] Dps = [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private static readonly int Lpdu = new FruP4DarklitDragonsongScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Name == "LPDU")
        .index;

    [Test]
    public void SpiritTakerSpreadGoesByRole(
        [Values(0, 1, 2)] int shape,
        [Values(null, DarklitFreeDpsNorth.MeleeFirst, DarklitFreeDpsNorth.PhysRangedFirst)] DarklitFreeDpsNorth? setting)
    {
        foreach (var (a, b) in DpsPairs())
        foreach (var tetherWater in new[] { 0, 2 })
        for (var freeWater = 0; freeWater < 4; freeWater++)
        {
            var chainedTank = ((int)a + (int)b + tetherWater / 2) % 2 == 0 ? MainTank : OffTank;
            var chainedHealer = chainedTank == MainTank ? ShieldHealer : RegenHealer;
            var (run, at) = Play(MainTank, shape, chainedTank, chainedHealer, a, b, setting, tetherWater, freeWater);
            var label = $"{a}+{b} chained, waters {tetherWater}/{freeWater}";
            Assert.That(run.Passed, Is.True, () => $"{label}: {run}");

            var towers = at[TowersFilled];
            var spread = at[JustBeforeSpiritTaker];
            var free = Dps.Except([a, b]).ToArray();
            var freeSpots = IsMelee(free[0]) == IsMelee(free[1])
                ? free.OrderBy(role => towers[role].Y).Zip([FreeMeleeSpot, FreeRangedSpot])
                : free.Select(role => (First: role, Second: IsMelee(role) ? FreeMeleeSpot : FreeRangedSpot));
            Assert.Multiple(() =>
            {
                ExpectNear(spread, Other(chainedHealer), FreeHealerSpot, label);
                ExpectNear(spread, Other(chainedTank), FreeTankSpot, label);
                foreach (var (role, spot) in freeSpots) ExpectNear(spread, role, spot, label);
            });
        }
    }

    [Test]
    public void TankInTheSouthTowerKeepsItsWestSide(
        [Values(1, 2)] int shape,
        [Values(MainTank, OffTank)] PartyRole chainedTank,
        [Values(RegenHealer, ShieldHealer)] PartyRole chainedHealer)
    {
        foreach (var (a, b) in DpsPairs())
        {
            var (run, at) = Play(MeleeDpsA, shape, chainedTank, chainedHealer, a, b, null, tetherWater: 0, freeWater: 0);
            var label = $"{a}+{b} chained";
            Assert.That(run.Passed, Is.True, () => $"{label}: {run}");

            var towers = at[TowersFilled];
            var southDps = new[] { a, b }.Single(role => towers[role].Y > 0);
            Assert.Multiple(() =>
            {
                Assert.That(towers[chainedHealer].Y, Is.LessThan(0), $"{label}: {chainedHealer} plants north");
                foreach (var role in new[] { chainedTank, southDps })
                    Assert.That(Vector2.Distance(towers[role], SouthTower), Is.LessThan(4f), $"{label}: {role} soaks south from {towers[role]}");
                Assert.That(towers[chainedTank].X, Is.LessThan(towers[southDps].X), $"{label}: {chainedTank} soaks west of {southDps}");
                var (tankSpread, dpsSpread) = (at[JustBeforeSpiritTaker][chainedTank], at[JustBeforeSpiritTaker][southDps]);
                Assert.That(tankSpread is { X: < -4, Y: > 6 }, Is.True, $"{label}: {chainedTank} spreads south-west, not {tankSpread}");
                Assert.That(dpsSpread is { X: > 4, Y: > 6 }, Is.True, $"{label}: {southDps} spreads south-east, not {dpsSpread}");
            });
        }
    }

    // Shape 0 chains leave the tank north; 1 and 2 put it south. The chained water is north and free
    // waters 0-3 sit on H2, OT, M2 and R2, so 0 makes the free supports swap seats and 3 the free DPS.
    [TestCase(ShieldHealer, 0, 0, -15.4f, 0f, TestName = "Free healer, supports swapped")]
    [TestCase(ShieldHealer, 0, 1, -15.4f, 0f, TestName = "Free healer, supports not swapped")]
    [TestCase(OffTank, 0, 0, -8.2f, 0f, TestName = "Free tank, supports swapped")]
    [TestCase(OffTank, 0, 1, -8.2f, 0f, TestName = "Free tank, supports not swapped")]
    [TestCase(MeleeDpsB, 0, 3, 0.3f, 0.2f, TestName = "Free melee, DPS swapped")]
    [TestCase(MeleeDpsB, 0, 2, 0.3f, 0.2f, TestName = "Free melee, DPS not swapped")]
    [TestCase(CasterDps, 0, 3, 9.1f, 0f, TestName = "Free ranged, DPS swapped")]
    [TestCase(CasterDps, 0, 2, 9.1f, 0f, TestName = "Free ranged, DPS not swapped")]
    [TestCase(MainTank, 1, 0, -5f, 8.6f, TestName = "Chained tank south, box")]
    [TestCase(MainTank, 2, 0, -5f, 8.6f, TestName = "Chained tank south, hourglass")]
    public void SpiritTakerOnAPlayerAtTheGuidesSpotKillsNoOne(PartyRole player, int shape, int freeWater, float x, float z)
    {
        var (run, _) = Play(player, shape, MainTank, RegenHealer, MeleeDpsA, PhysRangedDps, null, tetherWater: 0, freeWater,
            new Takeover(35.3f, new(x, z)), target: player);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    private static (ScenarioRun Run, Dictionary<float, Dictionary<PartyRole, Vector2>> At) Play(PartyRole player, int shape, PartyRole chainedTank,
        PartyRole chainedHealer, PartyRole chainedDpsA, PartyRole chainedDpsB, DarklitFreeDpsNorth? setting, int tetherWater, int freeWater,
        Takeover? takeover = null, PartyRole? target = null)
    {
        var at = new Dictionary<float, Dictionary<PartyRole, Vector2>>();
        var run = ScenarioRun.Execute(typeof(FruP4DarklitDragonsongScenario), Lpdu, 1, new ScenarioRunOptions
        {
            PlayerRole = player,
            StopAt = SpiritTakerResolved,
            WriteArtifactsOnFailure = false,
            Takeovers = takeover is null ? [] : [takeover],
            Overrides = o =>
            {
                var overrides = (FruP4DarklitDragonsongStateOverrides)o;
                overrides.ChainedTank = chainedTank;
                overrides.ChainedHealer = chainedHealer;
                overrides.DpsOrder = [chainedDpsA, chainedDpsB, .. Dps.Except([chainedDpsA, chainedDpsB])];
                overrides.Shape = shape;
                overrides.TetherWaterIndex = tetherWater;
                overrides.FreeWaterIndex = freeWater;
                overrides.FreeDpsNorth = setting;
                overrides.SpiritTakerTarget = target;
            },
            Probe = p =>
            {
                foreach (var time in new[] { TowersFilled, JustBeforeSpiritTaker })
                    if (p.Crossed(time))
                        at[time] = PerRole.All.ToDictionary(role => role, role => Flat(p.Member(role)!.Position));
            },
        });
        return (run, at);
    }

    private static IEnumerable<(PartyRole A, PartyRole B)> DpsPairs()
        => Dps.SelectMany((a, i) => Dps.Skip(i + 1).Select(b => (a, b)));

    private static bool IsMelee(PartyRole role) => role is MeleeDpsA or MeleeDpsB;

    private static PartyRole Other(PartyRole support) => support switch
    {
        MainTank => OffTank,
        OffTank => MainTank,
        RegenHealer => ShieldHealer,
        _ => RegenHealer,
    };

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static void ExpectNear(Dictionary<PartyRole, Vector2> positions, PartyRole role, Vector2 spot, string label)
        => Assert.That(Vector2.Distance(positions[role], spot), Is.LessThan(Near), $"{label}: {role} at {positions[role]}, expected {spot}");
}

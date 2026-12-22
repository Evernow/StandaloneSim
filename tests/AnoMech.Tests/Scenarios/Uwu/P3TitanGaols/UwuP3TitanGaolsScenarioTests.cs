using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Uwu.P3TitanGaols;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Uwu.UwuConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pinned: Titan jumps east to (14, 0), so the AI's jump-frame coordinates are the world's; safe side
// south; gaols on MeleeDpsB, OffTank, CasterDps (chain order 0, 1, 2); both Landslides on MT.
//   8.38  Geocrush from (14, 0); party at (-13.5, 0). 9.70 floor shrinks to 16y.
//  14.15  Bury (3y) on bombs (-11, 11), (-11, -11), (-5, 5), (-5, -5), (-12, -5).
//  16.93  Upheaval from (14, 0): party at (10.2, 0.6) flies 24y to (-13.5, 4).
//  19.45  Burst (5y) on the same five bombs.
//  22.17  Bury on bomb 5 at (-12, 5). 23.42 Landslide from (14, 0) aimed at MT; the five non-gaol
//         players bait it stacked at (-11, 0) and leave.
//  24.26  Jail: MeleeDpsB (5.3, 0.9), OffTank (0, 0.9), CasterDps (-6.9, 1.7).
//  27.48  Bomb 5's Burst breaks CasterDps's gaol. 27.88 Landslide aimed at MT, the five stacked
//         again at (-11, 0), then dodging to (-8, -6).
//         Freefire 28.10, 28.73, 29.37, gaol 2 to gaol 0.
//  39.09  Titan follows MT to (8, -6), charging on MeleeDpsB's sludge; Woken 44.07.
//  44.40  Granite Impact from any unbroken gaol. 45.00 awakening check.
public class UwuP3TitanGaolsScenarioTests
{
    private static NegativeRun<UwuP3TitanGaolsScenario> Gaols(PartyRole player)
        => Negative<UwuP3TitanGaolsScenario>(player).Overrides<UwuP3TitanGaolsStateOverrides>(Pin);

    private static void Pin(UwuP3TitanGaolsStateOverrides o)
    {
        o.FirstJump = Direction.E;
        o.SafeSide = 1;
        o.GaolTargets = [OffTank, MeleeDpsB, CasterDps];
        o.FirstLandslideBait = MainTank;
        o.SecondLandslideBait = MainTank;
    }

    [Test]
    public void StayingInTheMiddleDiesToTheJumpGeocrush()
        => Gaols(RegenHealer)
            .TeleportAt(7f, to: Vector2.Zero)
            .ShouldKill(ActionId.GeocrushJump, RegenHealer);

    [Test]
    public void StandingOffTheShrunkenFloorFalls()
        => Gaols(RegenHealer)
            .TeleportAt(9.8f, to: new(-17, 0))
            .ShouldKill(TheEnvironment, RegenHealer);

    [TestCase(-11f, 11f, 14f)]
    [TestCase(-11f, -11f, 14f)]
    [TestCase(-5f, 5f, 14f)]
    [TestCase(-5f, -5f, 14f)]
    [TestCase(-12f, -5f, 14f)]
    [TestCase(-12f, 5f, 22f)]
    public void StandingOnABombDiesToBury(float x, float z, float at)
        => Gaols(RegenHealer)
            .TeleportAt(at, to: new(x, z))
            .ShouldKill(ActionId.Bury, RegenHealer);

    // After Upheaval's knockback has landed.
    [TestCase(-11f, 11f, 19.2f)]
    [TestCase(-11f, -11f, 19.2f)]
    [TestCase(-5f, 5f, 19.2f)]
    [TestCase(-5f, -5f, 19.2f)]
    [TestCase(-12f, -5f, 19.2f)]
    [TestCase(-12f, 5f, 26f)]
    public void StandingOnABombDiesToBurst(float x, float z, float at)
        => Gaols(RegenHealer)
            .TeleportAt(at, to: new(x, z))
            .ShouldKill(ActionId.Burst, RegenHealer);

    [Test]
    public void UpheavalFromTheWrongSideThrowsYouIntoABurst()
        => Gaols(RegenHealer)
            .TeleportAt(16.5f, to: new(10.2f, -0.6f))
            .ShouldKill(ActionId.Burst, RegenHealer);

    [Test]
    public void UpheavalFromFarAwayThrowsYouOffTheFloor()
        => Gaols(RegenHealer)
            .TeleportAt(16.5f, to: new(6, 0))
            .ShouldKill(TheEnvironment, RegenHealer);

    [Test]
    public void StayingOnTheLandslideBaitSpotFalls()
        => Gaols(RegenHealer)
            .TeleportAt(22f, to: new(-11, 0))
            .ShouldKill(TheEnvironment, RegenHealer);

    // Backed up along the line, clear of bomb 5's Burst and gaol 2's Freefire.
    [Test]
    public void MainTankStayingInTheAimedLandslideFalls()
        => Gaols(MainTank)
            .TeleportAt(26f, to: new(-15.5f, -1))
            .ShouldKill(TheEnvironment, MainTank);

    [TestCase(-6.9f)]
    [TestCase(0f)]
    [TestCase(5.3f)]
    public void StandingBesideABreakingGaolDiesToFreefire(float gaolX)
        => Gaols(RegenHealer)
            .TeleportAt(27.95f, to: new(gaolX, -4))
            .ShouldKill(ActionId.Freefire, RegenHealer);

    [TestCase(MeleeDpsB, 5.4f)]
    [TestCase(OffTank, 0f)]
    public void PrisonerOutOfTheChainWipesToGraniteImpact(PartyRole prisoner, float x)
        => Gaols(prisoner)
            .TeleportAt(23.8f, to: new(x, 8))
            .ShouldKill(ActionId.GraniteImpactLong, PerRole.All);

    [Test]
    public void SixthBombMissingTheChainWipesToGraniteImpact()
        => Gaols(CasterDps)
            .TeleportAt(23.8f, to: new(-6.7f, -6))
            .ShouldKill(ActionId.GraniteImpactLong, PerRole.All);

    [Test]
    public void FreedPrisonerStayingInTheSludgeDies()
        => Gaols(CasterDps)
            .FreezeAt(25f)
            .ShouldKill(TheEnvironment, CasterDps);

    private static readonly PartyRole[] FromTitanOutwards = [MeleeDpsA, MeleeDpsB, OffTank, PhysRangedDps, CasterDps, RegenHealer, ShieldHealer];

    // Every two roles are gaoled together in one of these, in no particular order.
    private static readonly PartyRole[][] GaolTrios =
    [
        [RegenHealer, MeleeDpsB, MeleeDpsA], [CasterDps, MeleeDpsA, PhysRangedDps], [ShieldHealer, OffTank, MeleeDpsA], [ShieldHealer, PhysRangedDps, MeleeDpsB],
        [CasterDps, OffTank, MeleeDpsB], [RegenHealer, PhysRangedDps, OffTank], [ShieldHealer, RegenHealer, CasterDps],
    ];

    // Attack 1, 2 and 3 go from the gaol nearest Titan to the farthest, each on a waymark along his axis.
    [Test]
    public void GaolsLineUpFromTitanMeleeThenOffTankThenRangedThenHealers(
        [Values(0, 1, 2)] int strat, [Values(0f, 90f, 180f, 270f)] float titanBearing, [Values(1, -1)] int safeSide)
    {
        var titan = Compass(titanBearing, 14f);
        Vector2[] waymarks = [Compass(titanBearing, 6.7f), Vector2.Zero, Compass(titanBearing + 180f, 6.7f)];
        Assert.Multiple(() =>
        {
            foreach (var trio in GaolTrios)
            {
                var gaoled = new Dictionary<PartyRole, Vector2>();
                var marked = new List<PartyRole>();
                var run = ScenarioRun.Execute(typeof(UwuP3TitanGaolsScenario), strat, 1, new ScenarioRunOptions
                {
                    PlayerRole = trio[0],
                    StopAt = 25f,
                    WriteArtifactsOnFailure = false,
                    Overrides = o =>
                    {
                        var overrides = (UwuP3TitanGaolsStateOverrides)o;
                        overrides.FirstJump = titanBearing switch { 0f => Direction.N, 90f => Direction.E, 180f => Direction.S, _ => Direction.W };
                        overrides.SafeSide = safeSide;
                        overrides.GaolTargets = trio;
                    },
                    Probe = p =>
                    {
                        if (p.Crossed(20.5f))
                            foreach (var sign in new[] { Sign.Attack1, Sign.Attack2, Sign.Attack3 })
                                marked.AddRange(trio.Where(role => p.Member(role)!.EntityId == Natives.Markings.SignTarget(sign)));
                        if (p.Crossed(24.5f))
                            foreach (var role in trio)
                                gaoled[role] = new Vector2(p.Member(role)!.Position.X, p.Member(role)!.Position.Z);
                    },
                });
                Assert.That(run.Passed, Is.True, run.ToString);
                var expected = FromTitanOutwards.Where(trio.Contains).ToArray();
                Assert.That(gaoled.OrderBy(g => Vector2.Distance(g.Value, titan)).Select(g => g.Key), Is.EqualTo(expected), "gaols from Titan outwards");
                Assert.That(marked, Is.EqualTo(expected), "Attack 1 to 3");
                for (var i = 0; i < expected.Length; i++)
                    Assert.That(Vector2.Distance(gaoled[expected[i]], waymarks[i]), Is.LessThan(2.5f), $"{expected[i]}'s gaol at {gaoled[expected[i]]}, waymark at {waymarks[i]}");
            }
        });
    }

    private static Vector2 Compass(float bearing, float radius)
        => new Vector2(MathF.Sin(float.DegreesToRadians(bearing)), -MathF.Cos(float.DegreesToRadians(bearing))) * radius;

    // Titan picks up his third charge on the way but stops clear of every sludge before the tick that wakes him.
    [Test]
    public void MainTankPullingTitanOutOfTheSludgeFailsTheAwakening()
        => Gaols(MainTank)
            .TeleportAt(39.2f, to: new(0, -15))
            .ShouldFail();
}

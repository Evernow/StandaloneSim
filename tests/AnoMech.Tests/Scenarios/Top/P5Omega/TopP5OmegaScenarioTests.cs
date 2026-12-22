using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P5Omega;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Every roll is pinned: first F/M pair NE/SW as Staff + Sword, second SE/NW as Legs + Shield, first
// Diffuse Wave Cannon front/back, monitors on the left, beetle north. Hello World goes Near OT, Far SH,
// then Near M1, Far M2; OT SH M1 M2 start with the extra Dynamis, so M1 M2 take the monitors and OT SH
// reach 3 stacks and take the Blaster tethers.
//
//   24.21 Optimized Blizzard III from F at (7.1,-7.1), Efficient Bladework from M at (-7.1,7.1); party at (-17,0).
//   24.28 Diffuse Wave Cannon north and south.
//   28.16 Superliminal Steel from F at (7.1,7.1), its side rects leaving the 8y lane along its axis, and Beyond
//         Strength from M at (-7.1,-7.1); party at (0,-2.5).
//   28.28 Diffuse Wave Cannon east and west.
//   41.25 Near on OT (10,0) -> RH (19,-4) and R (19,4) in either order; Far on SH (1.5,-10) -> C (1.5,19) -> MT (1.5,-19).
//   41.74 monitors on everyone in the west half: M1 (-10,-10), M2 (-10,10).
//   57.58 Blaster on OT (-9.5,-16.5) and SH (9.5,-16.5).
//   59.27 Near on M1 (0,10) -> RH (-4,19) and R (4,19) in either order; Far on M2 (10,0) -> MT (-19,0) -> C (19,0).
//   72.43 Solar Ray on MT (-2.1,-5.08), OT out at (5.9,-1.2); 75.94 its follow-up on OT.
//   95.26 Blind Faith from the boss's spot, everyone lined up south of it at x ~ 0.
public class TopP5OmegaScenarioTests
{
    private static readonly Vector2 OutsideArena = new(0, 20.5f);

    internal static void Pin(TopP5OmegaStateOverrides o)
    {
        o.FirstAttackDirection = Direction.NE;
        o.SecondAttackDirection = Direction.SE;
        o.FirstFAttack = OmegaAttack.Staff;
        o.FirstMAttack = OmegaAttack.Sword;
        o.SecondFAttack = OmegaAttack.Legs;
        o.SecondMAttack = OmegaAttack.Shield;
        o.FirstWaveCannonFront = true;
        o.MonitorSide = MonitorSide.Left;
        o.BettleSpawnDirection = Direction.N;
        HelloWorld(o, OffTank, HelloWorldOrderOption.First, HelloWorldTypeOption.Near);
        HelloWorld(o, ShieldHealer, HelloWorldOrderOption.First, HelloWorldTypeOption.Far);
        HelloWorld(o, MeleeDpsA, HelloWorldOrderOption.Second, HelloWorldTypeOption.Near);
        HelloWorld(o, MeleeDpsB, HelloWorldOrderOption.Second, HelloWorldTypeOption.Far);
        foreach (var role in new[] { OffTank, ShieldHealer, MeleeDpsA, MeleeDpsB })
            o.ExtraDynamis[role] = true;
        o.MonitorTargets = [MeleeDpsA, MeleeDpsB];
        o.HelloWorld1JumpOrder = [MainTank, RegenHealer, PhysRangedDps, CasterDps];
        o.BlasterTethers = [OffTank, ShieldHealer];
        o.HelloWorld2 = [MeleeDpsA, MeleeDpsB, OffTank, ShieldHealer, MainTank, RegenHealer, PhysRangedDps, CasterDps];
    }

    private static NegativeRun<TopP5OmegaScenario> Omega(PartyRole player, Action<TopP5OmegaStateOverrides>? tweak = null)
        => Negative<TopP5OmegaScenario>(player)
            .Overrides<TopP5OmegaStateOverrides>(o =>
            {
                Pin(o);
                tweak?.Invoke(o);
            });

    private static void HelloWorld(TopP5OmegaStateOverrides o, PartyRole role, HelloWorldOrderOption order, HelloWorldTypeOption type)
    {
        o.HelloWorldOrder[role] = order;
        o.HelloWorldType[role] = type;
    }

    // In the frame of an attack pair: F at (0,-10), M at (0,10), turned to `direction`. The F faces
    // +y, so its right is -x.
    private static Vector2 Around(Direction direction, float x, float y)
    {
        var p = direction.Apply(new Vector3(x, 0, y));
        return new(p.X, p.Z);
    }

    [Test]
    public void DiesWalkingIntoWall()
        => Omega(RegenHealer)
            .TeleportAt(5f, to: OutsideArena)
            .ShouldKill(TheEnvironment, RegenHealer);

    [TestCase(OffTank)]
    [TestCase(MeleeDpsA)]
    public void DyingWithNearWorldWipes(PartyRole holder)
        => Omega(holder)
            .TeleportAt(12f, to: OutsideArena)
            .ShouldKill(TheEnvironment, holder)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(holder));

    [TestCase(ShieldHealer)]
    [TestCase(MeleeDpsB)]
    public void DyingWithDistantWorldWipes(PartyRole holder)
        => Omega(holder)
            .TeleportAt(12f, to: OutsideArena)
            .ShouldKill(TheEnvironment, holder)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(holder));

    // On the cross's arm square to F's diagonal, 4y from F on the east or west side, clear of the
    // north and south Diffuse Wave Cannons.
    [TestCase(1, 9.8f, -4.1f)]
    [TestCase(3, 9.8f, 4.1f)]
    [TestCase(5, -9.8f, 4.1f)]
    [TestCase(7, -9.8f, -4.1f)]
    public void DiesToOptimizedBlizzard(int first, float x, float z)
    {
        var direction = Direction.All[first];
        Omega(MainTank, o =>
            {
                o.FirstAttackDirection = direction;
                o.SecondAttackDirection = direction.Rotate(2);
            })
            .TeleportAt(23.5f, to: new(x, z))
            .ShouldKill(ActionId.OptimizedBlizzardIII, MainTank);
    }

    // Beside M, clear of the cross, and west, between the north and south Diffuse Wave Cannons.
    [Test]
    public void DiesToEfficientBladework()
        => Omega(MainTank)
            .TeleportAt(23.5f, to: new(-11, 1))
            .ShouldKill(ActionId.EfficientBladework, MainTank);

    // Beside M, so Beyond Strength misses, but off F's line.
    [Test]
    public void DiesToSuperliminalSteel()
        => Omega(MainTank)
            .TeleportAt(27.5f, to: Around(Direction.SE, 6, 9.8f))
            .ShouldKill(ActionId.SuperliminalSteelOmenL, MainTank);

    // 3.6y off F's axis, within 10y of M, and in the north wedge the second cones leave.
    [Test]
    public void SurvivesInSuperliminalLane()
        => Omega(MainTank)
            .TeleportAt(27.5f, to: Around(Direction.SE, -3.6f, 7f))
            .TeleportAt(29f, to: OutsideArena)
            .ShouldKill(TheEnvironment, MainTank);

    // The same, 4.4y off the axis on F's right.
    [Test]
    public void DiesAtSuperliminalLaneEdge()
        => Omega(MainTank)
            .TeleportAt(27.5f, to: Around(Direction.SE, -4.4f, 7f))
            .ShouldKill(ActionId.SuperliminalSteelOmenR, MainTank);

    // A legs F in the first pair: on its right, inside Beyond Strength's safe circle and in the west
    // wedge the first cones leave.
    [Test]
    public void DiesToFirstSuperliminalSteelOnTheRight()
        => Omega(MainTank, o =>
            {
                o.FirstFAttack = OmegaAttack.Legs;
                o.FirstMAttack = OmegaAttack.Shield;
                o.SecondFAttack = OmegaAttack.Staff;
                o.SecondMAttack = OmegaAttack.Sword;
            })
            .TeleportAt(23.5f, to: Around(Direction.NE, -6, 6))
            .ShouldKill(ActionId.SuperliminalSteelOmenR, MainTank);

    // Near F's line, so Superliminal Steel misses, far from M, and between the east and west Diffuse Wave Cannons.
    [Test]
    public void DiesToBeyondStrength()
        => Omega(MainTank)
            .TeleportAt(27.5f, to: new(2.5f, 5))
            .ShouldKill(ActionId.BeyondStrength, MainTank);

    // Clear of the first Omega attacks, 26.6° off the middle of a first cone.
    [TestCase(true)]
    [TestCase(false)]
    public void DiesToFirstDiffuseWaveCannon(bool front)
        => Omega(MainTank, o => o.FirstWaveCannonFront = front)
            .TeleportAt(23.5f, to: front ? new(-6, -12) : new(-12, -6))
            .ShouldKill(ActionId.OmegaDiffuseWaveCannonAOE, MainTank);

    // Clear of the second Omega attacks, 36.9° off the middle of a second cone.
    [TestCase(true)]
    [TestCase(false)]
    public void DiesToSecondDiffuseWaveCannon(bool firstFront)
        => Omega(MainTank, o => o.FirstWaveCannonFront = firstFront)
            .TeleportAt(27.5f, to: firstFront ? new(-8, -6) : new(-6, -8))
            .ShouldKill(ActionId.OmegaDiffuseWaveCannonAOE, MainTank);

    private static readonly int Lpdu = new TopP5OmegaScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Group == "EU")
        .index;

    // LPDU with Omega's monitors west and the beetle north; the first set mirrors with the monitors, the
    // second turns with the beetle.
    [Test]
    public void LpduTakesItsHelloWorldSpots([Values] bool monitorsLeft, [Values("N", "E", "S", "W")] string beetle)
    {
        var first = new Dictionary<PartyRole, Vector2>
        {
            [OffTank] = new(11.6f, 0.6f), [ShieldHealer] = new(2.3f, -10.1f), [MeleeDpsA] = new(-8.9f, -9f), [MeleeDpsB] = new(-9f, 10.3f),
            [MainTank] = new(2.1f, -18.5f), [RegenHealer] = new(19.6f, -4.8f), [PhysRangedDps] = new(19.7f, 5.6f), [CasterDps] = new(1.9f, 19.7f),
        };
        var second = new Dictionary<PartyRole, Vector2>
        {
            [MeleeDpsA] = new(-0.8f, 9.3f), [MeleeDpsB] = new(9f, -0.4f), [OffTank] = new(-9.7f, -18.1f), [ShieldHealer] = new(7.2f, -18.5f),
            [MainTank] = new(-20.1f, -0.2f), [RegenHealer] = new(-5.7f, 18.5f), [PhysRangedDps] = new(4.5f, 18.5f), [CasterDps] = new(18.5f, -0.5f),
        };
        var north = Direction.Cardinal.Single(d => d.Name() == beetle);
        var wrong = new List<string>();
        var run = ScenarioRun.Execute(typeof(TopP5OmegaScenario), Lpdu, 1, new ScenarioRunOptions
        {
            PlayerRole = PhysRangedDps,
            Overrides = o =>
            {
                var overrides = (TopP5OmegaStateOverrides)o;
                Pin(overrides);
                overrides.MonitorSide = monitorsLeft ? MonitorSide.Left : MonitorSide.Right;
                overrides.BettleSpawnDirection = north;
            },
            Probe = p =>
            {
                void Check(Dictionary<PartyRole, Vector2> spots, Func<Vector2, Vector2> turn)
                {
                    foreach (var (role, spot) in spots)
                    {
                        var member = p.Member(role)!;
                        var at = new Vector2(member.Position.X, member.Position.Z);
                        if (Vector2.Distance(at, turn(spot)) > 3.5f) wrong.Add($"{p.Time:F1}: {role} at {at}, expected {turn(spot)}");
                    }
                }
                if (p.Crossed(41f)) Check(first, spot => monitorsLeft ? spot : spot with { X = -spot.X });
                if (p.Crossed(57f)) Check(second, spot =>
                {
                    var turned = north.Apply(new Vector3(spot.X, 0f, spot.Y));
                    return new Vector2(turned.X, turned.Z);
                });
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.That(wrong, Is.Empty);
    }

    private static readonly int JpElemental = new TopP5OmegaScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Single(s => s.ai.Group == "JP")
        .index;

    // Elemental's chains jump in their sign order. The first Distant World waits just south of the centre,
    // so it jumps north first: SH (1.5,10) -> Ignore 1 MT (1.5,-19) -> Ignore 2 C (1.5,19); Near World
    // steps off the line between its two jumps, OT (9,-3) -> Bind 1 RH (19,-4) -> Bind 2 R (19,4).
    // The second set: M2 (8,1) -> MT (-19,0) -> C (19,0); M1 (-4,8) -> RH (-4,19) -> R (4,19).
    [TestCase(true, 1)]
    [TestCase(true, 2)]
    [TestCase(true, 3)]
    [TestCase(false, 1)]
    [TestCase(false, 2)]
    [TestCase(false, 3)]
    public void JpElementalHelloWorldChainsJumpInTheirSignOrder(bool monitorsLeft, int seed)
    {
        var shown = ShownRun.Execute(typeof(TopP5OmegaScenario), JpElemental, seed, new ScenarioRunOptions
        {
            PlayerRole = PhysRangedDps,
            StopAt = 64f,
            Overrides = o =>
            {
                var overrides = (TopP5OmegaStateOverrides)o;
                Pin(overrides);
                overrides.MonitorSide = monitorsLeft ? MonitorSide.Left : MonitorSide.Right;
            },
        });
        List<PartyRole?> Chain(uint first, uint jump, float from, float to)
            => shown.Of("ability", first).Concat(shown.Of("ability", jump))
                .Where(r => ShownRun.Time(r) > from && ShownRun.Time(r) < to)
                .OrderBy(ShownRun.Time)
                .SelectMany(ShownRun.Hits)
                .Select(shown.SeatOf)
                .ToList();
        Assert.That(shown.Run.Passed, Is.True, shown.Run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(Chain(ActionId.HelloDistantWorld, ActionId.HelloDistantWorldJump, 0f, 50f), Is.EqualTo(new PartyRole?[] { ShieldHealer, MainTank, CasterDps }), "first Distant World");
            Assert.That(Chain(ActionId.HelloNearWorld, ActionId.HelloNearWorldJump, 0f, 50f), Is.EqualTo(new PartyRole?[] { OffTank, RegenHealer, PhysRangedDps }), "first Near World");
            Assert.That(Chain(ActionId.HelloDistantWorld, ActionId.HelloDistantWorldJump, 50f, 64f), Is.EqualTo(new PartyRole?[] { MeleeDpsB, MainTank, CasterDps }), "second Distant World");
            Assert.That(Chain(ActionId.HelloNearWorld, ActionId.HelloNearWorldJump, 50f, 64f), Is.EqualTo(new PartyRole?[] { MeleeDpsA, RegenHealer, PhysRangedDps }), "second Near World");
        });
    }

    // Elemental's automarker: Triangle and Cross on the Hello World holders, Attack 1-2 on the monitor
    // and tether takers, Bind 1-2 on Near World's jumps and Ignore 1-2 on Distant World's, each pair
    // numbered in jump order.
    [Test]
    public void JpElementalMarksMonitorsAndTethersAttackAndEachJumpPairInJumpOrder()
    {
        var shown = ShownRun.Execute(typeof(TopP5OmegaScenario), JpElemental, Random.Shared.Next(), new ScenarioRunOptions
        {
            PlayerRole = PhysRangedDps,
            StopAt = 59f,
            Overrides = o => Pin((TopP5OmegaStateOverrides)o),
        });
        Dictionary<Sign, PartyRole?> MarksBetween(float from, float to) => shown.Rows
            .Where(r => r["kind"] == "ac_target" && r["id"] == "0x1F6" && ShownRun.Time(r) > from && ShownRun.Time(r) < to && r["target"] != "")
            .GroupBy(r => (Sign)Convert.ToUInt32(r["p"].Split(',')[0], 16))
            .ToDictionary(g => g.Key, g => shown.SeatOf(g.Last()["target"]));
        var expected = new Dictionary<Sign, PartyRole?>
        {
            [Sign.Triangle] = OffTank, [Sign.Cross] = ShieldHealer,
            [Sign.Attack1] = MeleeDpsA, [Sign.Attack2] = MeleeDpsB,
            [Sign.Ignore1] = MainTank, [Sign.Bind1] = RegenHealer, [Sign.Bind2] = PhysRangedDps, [Sign.Ignore2] = CasterDps,
        };
        var second = new Dictionary<Sign, PartyRole?>
        {
            [Sign.Triangle] = MeleeDpsA, [Sign.Cross] = MeleeDpsB,
            [Sign.Attack1] = OffTank, [Sign.Attack2] = ShieldHealer,
            [Sign.Ignore1] = MainTank, [Sign.Bind1] = RegenHealer, [Sign.Bind2] = PhysRangedDps, [Sign.Ignore2] = CasterDps,
        };
        Assert.That(shown.Run.Passed, Is.True, shown.Run.ToString);
        Assert.Multiple(() =>
        {
            Assert.That(MarksBetween(0f, 41f), Is.EquivalentTo(expected), "first set");
            Assert.That(MarksBetween(41f, 59f), Is.EquivalentTo(second), "second set");
        });
    }

    [Test]
    public void BystanderInFirstNearWorldWipes()
        => Omega(MainTank)
            .TeleportAt(40.5f, to: new(10, -3))
            .ShouldKill(ActionId.HelloNearWorld, OffTank, MainTank)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(OffTank, MainTank));

    [Test]
    public void BystanderInFirstDistantWorldWipes()
        => Omega(MainTank)
            .TeleportAt(40.5f, to: new(0, -7))
            .ShouldKill(ActionId.HelloDistantWorld, ShieldHealer, MainTank)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(ShieldHealer, MainTank));

    // With RH gone the near jumps go OT -> R -> OT again, still vulnerable from the first hit. A kill
    // on the last jump leaves nothing to fail.
    [Test]
    public void NearWorldJumpingBackToHolderKillsThem()
        => Omega(RegenHealer)
            .TeleportAt(41.5f, to: new(12, -12))
            .ShouldKill(ActionId.HelloNearWorldJump, OffTank)
            .ShouldKillNoOneElse();

    // Fresh off its monitor, nearer to OT than RH and R.
    [Test]
    public void NearWorldJumpOntoMonitorTargetWipes()
        => Omega(MeleeDpsA)
            .TeleportAt(41.9f, to: new(5, -4))
            .ShouldKill(ActionId.HelloNearWorldJump, MeleeDpsA)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(MeleeDpsA));

    // Fresh off its monitor and farther from SH than C, who steps in.
    [Test]
    public void DistantWorldJumpOntoMonitorTargetWipes()
        => Omega(MeleeDpsB)
            .TeleportAt(41.9f, to: new(-8, 17))
            .MoveBotAt(41.9f, CasterDps, to: new(-3, -3))
            .ShouldKill(ActionId.HelloDistantWorldJump, MeleeDpsB)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(MeleeDpsB));

    // M2 steps out of the west half, leaving OT there, still vulnerable from its Near World.
    [Test]
    public void HelloWorldHolderDiesToMonitor()
        => Omega(OffTank)
            .TeleportAt(41.4f, to: new(-10, 0))
            .MoveBotAt(41.4f, MeleeDpsB, to: new(5, 10))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, OffTank);

    // OT, still vulnerable from its Near World, joins both monitor targets in the west half, 10y from each.
    [Test]
    public void MonitorHitsEveryoneOnItsSide()
        => Omega(OffTank)
            .TeleportAt(41.4f, to: new(-10, 0))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, OffTank);

    // M2 leaves M1 alone in the west half, and everyone east of the boss is vulnerable as it fires.
    [Test]
    public void MonitorNeverHitsTheSafeSide()
        => Omega(MeleeDpsB)
            .TeleportAt(41.4f, to: new(5, 10))
            .At(41.6f, p =>
            {
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { Position.X: > 0f } member && !member.HasStatus(StatusId.MagicVulnerabilityUp))
                        member.AddStatus(StatusId.MagicVulnerabilityUp, 0.4f);
            })
            .TeleportAt(45f, to: OutsideArena)
            .ShouldKill(TheEnvironment, MeleeDpsB);

    [Test]
    public void OverlappingMonitorTargetsKillEachOther()
        => Omega(MeleeDpsB)
            .TeleportAt(41.5f, to: new(-10, -4))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, MeleeDpsA, MeleeDpsB)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(MeleeDpsA, MeleeDpsB));

    [Test]
    public void OverlappingBlasterTargetsKillEachOther()
        => Omega(OffTank)
            .TeleportAt(57f, to: new(2, -16.5f))
            .ShouldKill(ActionId.OmegaBlasterAoe, OffTank, ShieldHealer);

    // Still vulnerable from Blaster, nearer to M1 than RH and R.
    [Test]
    public void BlasterTargetSoakingHelloWorldWipes()
        => Omega(OffTank)
            .TeleportAt(59.5f, to: new(0, 14.5f))
            .ShouldKill(ActionId.HelloNearWorldJump, OffTank)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(OffTank));

    // A roll of its own, where nobody else is on either beam until the 48s gather: OT, holding one
    // Blaster tether, steps onto the middle of SH's as they appear and is never given a second, as a
    // holder never takes the other.
    [Test]
    public void ABlasterTetherHolderNeverTakesTheOther()
    {
        var shown = ShownRun.Execute(typeof(TopP5OmegaScenario), 0, 4242, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            StopAt = 47.0f,
            Overrides = o => ((TopP5OmegaStateOverrides)o).BlasterTethers = [OffTank, ShieldHealer],
            Takeovers = [new Takeover(45.45f, null)],
            Probe = p =>
            {
                if (!p.Crossed(45.5f)) return;
                var beam = p.World.Children.OfType<SimTether>().Single(t => t.IsActive && t.TetherId == TetherId.PassableTether && t.A == p.Member(ShieldHealer));
                p.Member(OffTank)!.SetPosition(Vector3.Lerp(beam.A!.Position, beam.B!.Position, 0.5f));
            },
        });
        var offTanksTethers = shown.Rows.Where(r => r["kind"] is "ac" or "ac_self" && r["id"] is "0x23" or "0x2F" && ShownRun.Time(r) >= 45f
                                                    && r["actor"] == shown.IdOf(OffTank))
            .Select(r => (r["id"], ShownRun.Time(r) < 45.45f));
        Assert.That(offTanksTethers, Is.EqualTo(new[] { ("0x23", true) }), "OT shows only the tether it was given");
    }

    // MT and OT swap places in the second Hello World: MT takes the tether, and OT, at 3 stacks, the far jump.
    [Test]
    public void HelloWorldOnThreeDynamisStacksWipes()
        => Omega(OffTank, o =>
            {
                o.BlasterTethers = [MainTank, ShieldHealer];
                o.HelloWorld2 = [MeleeDpsA, MeleeDpsB, MainTank, ShieldHealer, OffTank, RegenHealer, PhysRangedDps, CasterDps];
            })
            .ShouldKill(ActionId.HelloWorldFail, PerRole.All);

    [Test]
    public void SolarRayKillsANonTankBesideTheMainTank()
        => Omega(RegenHealer)
            .TeleportAt(70f, to: new(-2.1f, -3.5f))
            .ShouldKill(ActionId.SolarRay_81AD, RegenHealer);

    // Still vulnerable from Solar Ray, MT follows OT out.
    [Test]
    public void MainTankBesideTheOffTankDiesToTheFollowUp()
        => Omega(MainTank)
            .TeleportAt(74f, to: new(5.9f, -1.2f))
            .ShouldKill(ActionId.SolarRay_7B02, MainTank);

    // Solo is the player's seat alone with no strat: stepping to the AI's own spots for both sets
    // of Omega attacks, the player lives to the end.
    [Test]
    public void SoloRunEndsWithNoDeaths()
    {
        var run = ScenarioRun.Execute(typeof(TopP5OmegaScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerAlone = true,
            PlayerRole = MainTank,
            Overrides = o => Pin((TopP5OmegaStateOverrides)o),
            Takeovers = [new(20f, new Vector2(-17, 0)), new(25f, new Vector2(0, -2.5f))],
        });

        Assert.That(run.Passed, run.ToString);
    }

    // Past the death wall, which is down by then, and holding the knockout pose.
    [Test]
    public void BlindFaithThrowsEveryoneOntoTheSouthWall()
    {
        var landed = new Dictionary<PartyRole, (Vector3 Position, ushort? Pose)>();
        var run = ScenarioRun.Execute(typeof(TopP5OmegaScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            Overrides = o => Pin((TopP5OmegaStateOverrides)o),
            Probe = p =>
            {
                if (!p.Crossed(97f)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member)
                        landed[role] = (member.Position, member.FindStatus(StatusId.DownForTheCount)?.StatusParam);
            },
        });

        Assert.That(run.Passed, run.ToString);
        Assert.That(landed.Keys, Is.EquivalentTo(PerRole.All));
        foreach (var (role, (position, pose)) in landed)
        {
            Assert.That(new Vector2(position.X, position.Z).Length(), Is.EqualTo(Geometry.ArenaWallRadius).Within(0.05f), $"{role} at the wall");
            Assert.That(position.Z, Is.GreaterThan(Geometry.ArenaRadius), $"{role} thrown south");
            Assert.That(pose, Is.EqualTo(TimelineId.KnockoutLoop), $"{role} down for the count");
        }
    }
}

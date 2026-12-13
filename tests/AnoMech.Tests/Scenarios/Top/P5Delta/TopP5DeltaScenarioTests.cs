using System.Numerics;
using System.Text.Json;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P5Delta;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Every roll is pinned: eye north, Swivel Cannon and both monitors Left, so the AI's coordinates
// below are its own. Tether slots in order are MT OT (close inner, blue), RH SH (close outer, blue),
// M1 M2 (far inner, green), R C (far outer, green); the fist colours need no swaps. Near World is
// OT's and Distant World RH's, one on each blue pair.
//
//   28.1  RH-SH's blue tether is already stretched and breaks; MT-OT's breaks on the way out at 31.2.
//   30.1  fists land on MT+RH (-10,-3), OT+SH (-10,3), M1+R (8.5/9.5,-10), M2+C (8.5/9.5,10).
//   31.2  MT (0,-6), OT (0,6); RH SH M1 M2 R C bait the arms NW SW N S NE SE.
//   35.7  Beyond Defense on MT, who leaves for (13,-1); Omega-M closes to 5.5 y of where MT stood.
//         OT RH stack at (0,-1), SH (the monitor) at (1.2,-3).
//   40.5  Omega's monitor takes M2 (-10,12) and C (10,12); SH, facing east, takes M1 (-10,-12) and R (10,-12).
//   41.0  Pile Pitch on OT RH SH.
//   50    M1 rescued from the cone to (-9.5,3.5), breaking M1-M2's green tether.
//   54.1  Hello World: near OT (0,6) -> M1 and M2 in either order, far RH (0,19) -> R (-19,1) -> C (16,10).
//   61    R and C meet to break the last green tether, once the jump targets' vulns are gone.
public class TopP5DeltaScenarioTests
{
    private static readonly PartyRole[] Order =
        [MainTank, OffTank, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    private const uint Yellow = BNpcBaseId.RocketPunchYellow;
    private const uint Blue = BNpcBaseId.RocketPunchBlue;

    private const float FacingNorth = MathF.PI;
    private const float FacingWest = -MathF.PI / 2;

    private static readonly Vector2 OutsideArena = new(0, 20.5f);

    private static void Pin(TopP5DeltaStateOverrides o)
    {
        o.EyeSpawn = Direction.N;
        o.SwivelCannonSide = Side.Left;
        o.OmegaMonitorSide = Side.Left;
        o.PlayerMonitorSide = Side.Left;
        o.TetherOrder = Order;
        o.FistColors = [Yellow, Blue, Blue, Yellow, Yellow, Blue, Blue, Yellow];
        o.ArmRotations = [ArmRotation.CounterClockwise, ArmRotation.CounterClockwise, ArmRotation.CounterClockwise, ArmRotation.Clockwise, ArmRotation.Clockwise, ArmRotation.Clockwise];
        o.HelloWorld[RegenHealer] = HelloWorldOption.Far;
        o.HelloWorld[OffTank] = HelloWorldOption.Near;
        o.Monitor[ShieldHealer] = true;
        o.BeyondDefence[MainTank] = true;
    }

    private static NegativeRun<TopP5DeltaScenario> Delta(PartyRole player, Action<TopP5DeltaStateOverrides>? tweak = null)
        => Negative<TopP5DeltaScenario>(player)
            .Overrides<TopP5DeltaStateOverrides>(o =>
            {
                Pin(o);
                tweak?.Invoke(o);
            });

    private static void PinWithEye(TopP5DeltaStateOverrides o, Direction eye)
    {
        Pin(o);
        o.EyeSpawn = eye;
    }

    private static Direction Eye(string name) => Direction.Cardinal.Single(d => d.Name() == name);

    [Test]
    public void DiesWalkingIntoWall()
        => Delta(RegenHealer)
            .TeleportAt(5f, to: OutsideArena)
            .ShouldKill(TheEnvironment, RegenHealer);

    [Test]
    public void DyingWithNearWorldWipes()
        => Delta(OffTank)
            .TeleportAt(12f, to: OutsideArena)
            .ShouldKill(TheEnvironment, OffTank)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(OffTank));

    [Test]
    public void DyingWithDistantWorldWipes()
        => Delta(RegenHealer)
            .TeleportAt(12f, to: OutsideArena)
            .ShouldKill(TheEnvironment, RegenHealer)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(RegenHealer));

    // The second break's first hit lands on the Trice Come Ruin and vuln stacks the first one left.
    [Test]
    public void BreakingBothBlueTethersAtOnceWipes()
        => Delta(MainTank)
            .TeleportAt(28.3f, to: new(0, -6))
            .ShouldKill(ActionId.HwTetherBreak, PerRole.All);

    [Test]
    public void DiesToOpticalLaser()
        => Delta(RegenHealer)
            .TeleportAt(29.2f, to: new(0, -3))
            .ShouldKill(ActionId.OpticalLaser, RegenHealer);

    // Leaves MT's fist and its own with nothing to pair with, then steps off its own fist.
    [Test]
    public void UnpairedFistsWipe()
        => Delta(RegenHealer)
            .TeleportAt(29.8f, to: new(-10, -10))
            .TeleportAt(31f, to: new(-14, -10))
            .ShouldKill(ActionId.DeltaUnmitigatedExplosion, PerRole.All);

    // MT and RH share a colour, so MT should have swapped with OT; neither does.
    [Test]
    public void SameColourFistPairsWipe()
        => Delta(MainTank, o => o.FistColors = [Yellow, Blue, Yellow, Blue, Yellow, Blue, Blue, Yellow])
            .TeleportAt(29.8f, to: new(-10, -3))
            .MoveBotAt(29.8f, OffTank, to: new(-10, 3))
            .TeleportAt(31f, to: new(0, -6))
            .ShouldKill(ActionId.DeltaUnmitigatedExplosion, PerRole.All);

    // RH joins OT and SH, leaving MT's fist with nothing to pair with.
    [Test]
    public void ThreeStackedFistsWipe()
        => Delta(RegenHealer)
            .TeleportAt(29.8f, to: new(-10, 3))
            .TeleportAt(31f, to: new(-14, 0))
            .ShouldKill(ActionId.DeltaUnmitigatedExplosion, PerRole.All);

    [Test]
    public void DiesStandingInOwnFist()
        => Delta(RegenHealer)
            .FreezeAt(31f)
            .ShouldKill(ActionId.DeltaExplosion, RegenHealer);

    [Test]
    public void DiesNextToBeyondDefenseTarget()
        => Delta(RegenHealer)
            .TeleportAt(35.2f, to: new(0, -3))
            .ShouldKill(ActionId.BeyondDefenseAOE, RegenHealer);

    // MT, the seat set to take Beyond Defense, is dead by then, so it goes to one of the two nearest
    // Omega-M: SH, off its arm, or OT beside it, and the other one dies in the blast.
    [Test]
    public void DeadBeyondDefenseSeatLeavesItToTheNearest()
        => Delta(ShieldHealer)
            .MoveBotAt(33f, MainTank, to: new(20.5f, 0))
            .TeleportAt(35.2f, to: new(0, 3))
            .ShouldKill(TheEnvironment, MainTank)
            .ShouldKillSomeone(ActionId.BeyondDefenseAOE);

    // Beyond Defense moved to RH so MT can stay with OT: beside it from the fists on, then in the
    // stack. The regression runs out at 40.1, before the monitors fire.
    [Test]
    public void UnbrokenBlueTetherWipesWhenItExpires()
        => Delta(MainTank, o =>
            {
                o.BeyondDefence[MainTank] = null;
                o.BeyondDefence[RegenHealer] = true;
            })
            .TeleportAt(31.6f, to: new(0, 1))
            .TeleportAt(36.2f, to: new(0, -1))
            .ShouldKill(ActionId.HwTetherFail, PerRole.All);

    [Test]
    public void DiesStayingInFrontOfBaitedArm()
        => Delta(RegenHealer)
            .FreezeAt(36f)
            .ShouldKill(ActionId.HyperPulseDeltaCharging, RegenHealer);

    // The NW arm turns counter-clockwise; baited from its clockwise side it sweeps into the arena
    // and catches M2 on the way to its monitor spot.
    [Test]
    public void ArmBaitedTheWrongWaySweepsTheParty()
        => Delta(RegenHealer)
            .TeleportAt(33.6f, to: new(-18.15f, -7.1f))
            .TeleportAt(36.2f, to: new(14, -1))
            .ShouldKill(ActionId.HyperPulseDeltaShoot, MeleeDpsB);

    // OT carries Near World, so the party goes with them.
    [Test]
    public void PilePitchWithTwoKillsBoth()
        => Delta(RegenHealer)
            .TeleportAt(40.6f, to: new(14, -1))
            .ShouldKill(ActionId.PilePitch, OffTank, ShieldHealer)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(OffTank, ShieldHealer));

    // Still carrying Twice Come Ruin from Beyond Defense, so Pile Pitch's turns to Doom.
    [Test]
    public void BeyondDefenseTargetDiesInPilePitch()
        => Delta(MainTank)
            .TeleportAt(36.5f, to: new(0, -1))
            .ShouldKill(ActionId.PilePitch, MainTank);

    // MT draws Omega-M west with Beyond Defense and M2 joins MT there after its monitor, so they are
    // the two nearest where Omega-M stopped: Pile Pitch takes one of them, and the pair dies one
    // short of its stack.
    [Test]
    public void PilePitchTakesOneOfTheTwoNearestWhereOmegaMStopped()
        => Delta(MainTank)
            .TeleportAt(35f, to: new(-12, -1))
            .MoveBotAt(40.6f, MeleeDpsB, to: new(-12, 0))
            .ShouldKill(ActionId.PilePitch, MainTank, MeleeDpsB);

    [Test]
    public void OmegaMonitorTargetsOverlappingKillEachOther()
        => Delta(CasterDps)
            .TeleportAt(40.45f, to: new(-5, 12))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, MeleeDpsB, CasterDps)
            .ShouldKill(ActionId.HwTetherFail, AllBut(MeleeDpsB, CasterDps));

    // C steps out of Omega's half so MT, still carrying Twice Come Ruin, is one of its only two
    // picks; the monitor's ruin turns to Doom.
    [Test]
    public void BeyondDefenseTargetDiesToOmegaMonitor()
        => Delta(MainTank)
            .TeleportAt(40.45f, to: new(10, 12))
            .MoveBotAt(40.45f, CasterDps, to: new(5, -1))
            .ShouldKill(ActionId.OversampledWaveCannonAoe, MainTank);

    // Faces north at x = -7, so only M1 and M2 are on its monitor's side; M2 is also Omega's. M2's
    // tether wipes just before Pile Pitch lands on the stack SH left.
    [Test]
    public void PlayerMonitorOnOmegaMonitorTargetKillsThem()
        => Delta(ShieldHealer)
            .TeleportAt(40.45f, to: new(-7, -1), facing: FacingNorth)
            .ShouldKill(ActionId.OversampledWaveCannonAoe, MeleeDpsB)
            .ShouldKill(ActionId.HwTetherFail, AllBut(MeleeDpsB));

    // Turned around, the monitor picks two of OT, RH and Omega's targets at random, and whichever
    // two it is, someone is hit twice: Omega's targets already are, and OT and RH share a spot, so
    // each is inside the other's circle. MT steps out of that half: picked, its Twice Come Ruin
    // would only turn to Doom, and Pile Pitch would kill the stack first.
    [Test]
    public void PlayerMonitorFacingAwayKillsSomeone()
        => Delta(ShieldHealer)
            .TeleportAt(40.45f, to: new(1.2f, -3), facing: FacingWest)
            .MoveBotAt(40.45f, MainTank, to: new(13, -5))
            .ShouldKillSomeone(ActionId.OversampledWaveCannonAoe);

    // Monitor targets still have Magic Vulnerability Up and die to the Patch. The Pile Pitch
    // stack's Twice Come Ruin only turns to Doom, and R and C's deaths fail the last green tether
    // before it runs out.
    [Test]
    public void BreakingFirstGreenTetherEarlyKillsTheVulnerable()
        => Delta(MeleeDpsA)
            .TeleportAt(44f, to: new(-10, 4))
            .ShouldKill(ActionId.HwTetherBreak, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps)
            .ShouldKill(ActionId.HwTetherFail, MainTank, OffTank, RegenHealer, ShieldHealer);

    // The cannon's side of the north layout, turned with the eye like everything else.
    [TestCase("N", true)]
    [TestCase("N", false)]
    [TestCase("E", true)]
    [TestCase("E", false)]
    [TestCase("S", true)]
    [TestCase("S", false)]
    [TestCase("W", true)]
    [TestCase("W", false)]
    public void DiesToSwivelCannon(string eyeName, bool cannonLeft)
    {
        var eye = Eye(eyeName);
        var side = cannonLeft ? Side.Left : Side.Right;
        var spot = eye.Apply(new Vector3(9.5f, 0f, -5f * side.Mul));
        Delta(RegenHealer, o =>
            {
                o.EyeSpawn = eye;
                o.SwivelCannonSide = side;
            })
            .TeleportAt(52f, to: new(spot.X, spot.Z))
            .ShouldKill(side.SwivelCannonActionId, RegenHealer);
    }

    [Test]
    public void BystanderInFirstNearWorldWipes()
        => Delta(RegenHealer)
            .TeleportAt(52.5f, to: new(1, 9))
            .ShouldKill(ActionId.HelloNearWorld, OffTank, RegenHealer)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(OffTank, RegenHealer));

    // M2 steps aside so M1 takes the first jump; their green tether is long broken, so only the chain fails.
    [Test]
    public void BystanderInNearWorldJumpWipes()
        => Delta(RegenHealer)
            .TeleportAt(54.8f, to: new(-9.5f, 2))
            .MoveBotAt(54.8f, MeleeDpsB, to: new(12, 12))
            .ShouldKill(ActionId.HelloNearWorldJump, MeleeDpsA, RegenHealer)
            .ShouldKill(ActionId.HelloWorldFail, AllBut(MeleeDpsA, RegenHealer));

    // With M2 gone the near jumps go OT -> M1 -> OT again, still vulnerable from the first hit. R
    // steps back from the tie it otherwise has with OT for M1's nearest; it stays the far's farthest.
    // A kill on the last jump leaves nothing to fail.
    [Test]
    public void NearWorldJumpingBackToFirstTargetKillsThem()
        => Delta(MeleeDpsB)
            .TeleportAt(53.6f, to: new(8, -5))
            .MoveBotAt(53.6f, PhysRangedDps, to: new(-19, -3))
            .ShouldKill(ActionId.HelloNearWorldJump, OffTank)
            .ShouldKillNoOneElse();

    // Every jump target (M1 M2 R C) still has Magic Vulnerability Up; OT's and RH's from the first
    // hits has run out. Which of M1 and M2 the near jumps take first is down to the AI's jitter.
    [Test]
    public void BreakingLastGreenTetherEarlyKillsHelloWorldJumpTargets()
        => Delta(PhysRangedDps)
            .TeleportAt(59.4f, to: new(2, 3))
            .ShouldKill(ActionId.HwTetherBreak, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps);

    // R stays put when it should walk in to C.
    [Test]
    public void UnbrokenLastGreenTetherWipesWhenItExpires()
        => Delta(PhysRangedDps)
            .FreezeAt(59f)
            .ShouldKill(ActionId.HwTetherFail, PerRole.All);

    // Every add stands where the north layout puts it, turned to the eye, and the arms face the
    // centre; the eye opens in that cardinal's arena slot.
    [TestCase("N")]
    [TestCase("E")]
    [TestCase("S")]
    [TestCase("W")]
    public void TheWholeLayoutTurnsWithTheEye(string eyeName)
    {
        var eye = Eye(eyeName);
        var adds = new List<(uint BNpcBaseId, Placement At)>();
        var eyeSlots = new List<string>();
        var run = ScenarioRun.Execute(typeof(TopP5DeltaScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 24.5f,
            Overrides = o => PinWithEye((TopP5DeltaStateOverrides)o, eye),
            Probe = p =>
            {
                if (p.Crossed(24f))
                    adds.AddRange(p.World.Children.OfType<SimEnemy>().Where(e => e.IsActive).Select(e => (e.BNpcBaseId, e.Placement())));
            },
            Finished = fake => eyeSlots.AddRange(fake.Timeline.Rows.Where(r => r["kind"] == "map_effect").Select(r => r["id"])),
        });
        Assert.That(run.Failure, Is.Null);

        Placement At(uint bnpc) => adds.Single(a => a.BNpcBaseId == bnpc).At;
        Assert.That(At(BNpcBaseId.BeetleHelper).Position, Is.EqualTo(eye.Apply(new Vector3(-20, 0, 0))).Using(Near));
        Assert.That(At(BNpcBaseId.FinalHelper).Position, Is.EqualTo(eye.Apply(new Vector3(20, 0, 0))).Using(Near));
        Assert.That(At(BNpcBaseId.OpticalUnit).Position, Is.EqualTo(eye.Apply(new Vector3(0, 0, -45))).Using(Near));

        var arms = adds.Where(a => a.BNpcBaseId is BNpcBaseId.LeftArmUnit or BNpcBaseId.RightArmUnit).Select(a => a.At).ToList();
        Assert.That(arms.Select(a => a.Position), Is.EquivalentTo(Geometry.ArmUnitPlacements.Select(p => eye.Apply(p).Position)).Using(Near));
        foreach (var facingIn in arms.Append(At(BNpcBaseId.OpticalUnit)))
            Assert.That(facingIn.MoveForward(1f).Position.Length(), Is.EqualTo(facingIn.Position.Length() - 1f).Within(0.01f),
                $"{facingIn} faces the centre");

        Assert.That(eyeSlots, Is.EqualTo(new[] { (eye.Index() + 1).ToString() }));
    }

    // A peer's Ai turns its layout to the same eye.
    [TestCase("N")]
    [TestCase("E")]
    [TestCase("S")]
    [TestCase("W")]
    public void ReplayStateCarriesTheEye(string eyeName)
    {
        var eye = Eye(eyeName);
        TopP5DeltaState? replayed = null;
        ScenarioRun.Execute(typeof(TopP5DeltaScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = 1f,
            Overrides = o => PinWithEye((TopP5DeltaStateOverrides)o, eye),
            Probe = p =>
            {
                if (!p.Crossed(0.5f) || p.Game.ActiveScenario is not TopP5DeltaScenario delta) return;
                var sent = JsonSerializer.SerializeToUtf8Bytes<MpMessage>(delta.BuildReplayStateMessage()!);
                var msg = (TopP5DeltaAiReplayStateMessage)JsonSerializer.Deserialize<MpMessage>(sent)!;
                replayed = TopP5DeltaState.FromNetworkReplay(
                    msg.TetherOrder, msg.FistColors, msg.PlayerMonitorIndex, msg.PlayerMonitorSideIsLeft,
                    msg.OmegaMonitorSideIsLeft, msg.EyeSpawnRadians, msg.SwivelCannonSideIsLeft,
                    msg.ArmRotatesClockwise, msg.FarWorldRole, msg.NearWorldRole, msg.FarWorldTetherIndex);
            },
        });
        Assert.That(replayed?.EyeSpawn, Is.EqualTo(eye));
    }

    // MT has walked off to 12 y from Omega-M before Beyond Defense, which draws Omega-M in to
    // 5.5 y of them.
    [Test]
    public void BeyondDefenseDrawsOmegaToAFarTarget()
    {
        Vector3? before = null, after = null;
        ScenarioRun.Execute(typeof(TopP5DeltaScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            StopAt = 37f,
            WriteArtifactsOnFailure = false,
            Overrides = o => Pin((TopP5DeltaStateOverrides)o),
            Takeovers = [new Takeover(35f, new Vector2(0, -12))],
            Probe = p =>
            {
                Vector3 Omega() => p.World.Children.OfType<SimEnemy>().Single(e => e.BNpcBaseId == BNpcBaseId.OmegaMDynamis).Position;
                if (p.Crossed(36f)) before = Omega();
                if (p.Crossed(36.5f)) after = Omega();
            },
        });
        Assert.That(before, Is.EqualTo(Vector3.Zero).Using(Near));
        Assert.That(after, Is.EqualTo(new Vector3(0, 0, -6.5f)).Using(Near));
    }

    private static readonly IEqualityComparer<Vector3> Near = new NearComparer();

    private sealed class NearComparer : IEqualityComparer<Vector3>
    {
        public bool Equals(Vector3 a, Vector3 b) => Vector3.Distance(a, b) < 0.01f;
        public int GetHashCode(Vector3 v) => 0;
    }
}

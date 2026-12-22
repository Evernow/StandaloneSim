using System.Globalization;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P3Intermission;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Hands North: the first set at N, SE and SW, the second at NE, S and NW, 14y out. Spreads
// RegenHealer, CasterDps, MeleeDpsA and MainTank take the W, NNW, NNE and E homes; stacks OffTank
// and MeleeDpsB pair with the unmarked PhysRangedDps (SSW) and ShieldHealer (SSE). Conga at z 10.8,
// x -9.1 .. 9.1 in order RegenHealer, CasterDps, MeleeDpsA, MainTank, OffTank, MeleeDpsB,
// PhysRangedDps, ShieldHealer. Tucked at the cannons: RegenHealer (-15.57, 4.47), CasterDps
// (-3.92, -15.72), MeleeDpsA (3.92, -15.72), MainTank (15.57, 4.47), OffTank (-11.65, 11.25) and
// MeleeDpsB (11.65, 11.25), each partner 0.5y further in.
public class TopP3IntermissionScenarioTests
{
    // LPDU lines up R1 M1 MT H1 H2 OT M2 R2 from the west; the spreads (M1 H1 M2 R2 here) take W, SSW,
    // SSE and E in that order, and the stacks (MT H2) with the unmarked (R1 OT) take NNW and NNE.
    [TestCase(FirstHands.North)]
    [TestCase(FirstHands.South)]
    public void LpduStacksGoNorthAndSpreadsFanOutBehind(FirstHands hands)
    {
        const int lpdu = 2;
        var atTheCannons = new Dictionary<PartyRole, System.Numerics.Vector3>();
        var run = ScenarioRun.Execute(typeof(TopP3IntermissionScenario), lpdu, seed: 1, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            StopAt = 30f,
            Overrides = o =>
            {
                var overrides = (TopP3IntermissionStateOverrides)o;
                overrides.Hands = hands;
                foreach (var spread in new[] { MeleeDpsA, RegenHealer, MeleeDpsB, CasterDps }) overrides.Debuff[spread] = SniperDebuff.Spread;
                overrides.Debuff[MainTank] = SniperDebuff.Stack;
                overrides.Debuff[ShieldHealer] = SniperDebuff.Stack;
                overrides.Debuff[PhysRangedDps] = SniperDebuff.None;
                overrides.Debuff[OffTank] = SniperDebuff.None;
            },
            Probe = p =>
            {
                if (!p.Crossed(29f)) return;
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) atTheCannons[role] = member.Position;
            },
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var role in new[] { MainTank, PhysRangedDps })
                Assert.That(atTheCannons[role] is { X: < 0, Z: < -8 }, Is.True, $"{role} at {atTheCannons[role]} should be north-west");
            foreach (var role in new[] { ShieldHealer, OffTank })
                Assert.That(atTheCannons[role] is { X: > 0, Z: < -8 }, Is.True, $"{role} at {atTheCannons[role]} should be north-east");
            Assert.That(atTheCannons[MeleeDpsA].X, Is.LessThan(-8f), "M1 west");
            Assert.That(atTheCannons[CasterDps].X, Is.GreaterThan(8f), "R2 east");
            Assert.That(atTheCannons[RegenHealer] is { X: < 0, Z: > 5 }, Is.True, $"H1 at {atTheCannons[RegenHealer]} should be south-west");
            Assert.That(atTheCannons[MeleeDpsB] is { X: > 0, Z: > 5 }, Is.True, $"M2 at {atTheCannons[MeleeDpsB]} should be south-east");
        });
    }

    private static NegativeRun<TopP3IntermissionScenario> Intermission(PartyRole player)
        => Negative<TopP3IntermissionScenario>(player)
            .Overrides<TopP3IntermissionStateOverrides>(o =>
            {
                o.Hands = FirstHands.North;
                foreach (var spread in new[] { RegenHealer, CasterDps, MeleeDpsA, MainTank }) o.Debuff[spread] = SniperDebuff.Spread;
                o.Debuff[OffTank] = SniperDebuff.Stack;
                o.Debuff[MeleeDpsB] = SniperDebuff.Stack;
                o.Debuff[PhysRangedDps] = SniperDebuff.None;
                o.Debuff[ShieldHealer] = SniperDebuff.None;
            });

    [Test]
    public void DiesInTheWaveRepeaterCircle()
        => Intermission(PhysRangedDps)
            .TeleportAt(14f, to: new(0, 3))
            .ShouldKill(ActionId.WaveRepeater1, PhysRangedDps);

    [Test]
    public void DiesToTheInnerRing()
        => Intermission(PhysRangedDps)
            .TeleportAt(16.5f, to: new(0, 9))
            .ShouldKill(ActionId.WaveRepeater2, PhysRangedDps);

    // In from the wall once the 6-12 ring has gone, but too early for the 12-18 one.
    [Test]
    public void DiesToTheMiddleRing()
        => Intermission(PhysRangedDps)
            .TeleportAt(18.5f, to: new(0, 15))
            .ShouldKill(ActionId.WaveRepeater3, PhysRangedDps);

    // Still at the wall, under the 12-18 ring, when the 18-24 one comes.
    [Test]
    public void StayingAtTheWallThroughTheOuterRingDies()
        => Intermission(PhysRangedDps)
            .FreezeAt(19.6f)
            .ShouldKill(ActionId.WaveRepeater4, PhysRangedDps);

    [Test]
    public void StayingInTheCongaDies()
        => Intermission(MainTank)
            .FreezeAt(10.5f)
            .ShouldKill(ActionId.WaveRepeater2, MainTank);

    // 6y from the north hand, clear of the 6-12 ring before and the 12-18 one after it.
    [Test]
    public void DiesToAFirstSetHand()
        => Intermission(PhysRangedDps)
            .TeleportAt(26f, to: new(0, -8))
            .ShouldKill(ActionId.ColossalBlow, PhysRangedDps);

    // Alone in front of the south hand, so the spread hits no one else.
    [Test]
    public void DiesToASecondSetHand()
        => Intermission(RegenHealer)
            .TeleportAt(28f, to: new(0, 9))
            .ShouldKill(ActionId.ColossalBlow, RegenHealer);

    [Test]
    public void SpreadsTooCloseKillEachOther()
        => Intermission(RegenHealer)
            .TeleportAt(28.5f, to: new(-3.92f, -15.72f))
            .ShouldKill(ActionId.SniperCannon, RegenHealer, CasterDps);

    // On MainTank's spread, away from MeleeDpsB's stack, which goes off on MeleeDpsB alone.
    [Test]
    public void SpreadKillsABystanderAndLeavesItsStackAlone()
        => Intermission(ShieldHealer)
            .TeleportAt(28.5f, to: new(15.57f, 4.47f))
            .ShouldKill(ActionId.SniperCannon, ShieldHealer)
            .ShouldKill(ActionId.HighPoweredSniperCannon, MeleeDpsB);

    // Clear of the hands, the spreads and the void zone.
    [Test]
    public void StackTakenAloneKillsItsHolder()
        => Intermission(PhysRangedDps)
            .TeleportAt(28.5f, to: new(0, -7))
            .ShouldKill(ActionId.HighPoweredSniperCannon, OffTank);

    // The spread kills the stack pair, still standing when the stack goes off on all three, and
    // its Magic Vulnerability Up kills the spread with it.
    [Test]
    public void SpreadInAStackKillsAllThree()
        => Intermission(RegenHealer)
            .TeleportAt(28.5f, to: new(-11.65f, 11.25f))
            .ShouldKill(ActionId.SniperCannon, OffTank, PhysRangedDps)
            .ShouldKill(ActionId.HighPoweredSniperCannon, RegenHealer);

    [Test]
    public void StandingInTheVoidZoneKills()
        => Intermission(PhysRangedDps)
            .TeleportAt(17f, to: new(0, 3))
            .ShouldKill(TheEnvironment, PhysRangedDps);

    [Test]
    public void ADeadHoldersDebuffGoesOffOnSomeoneElse()
        => Intermission(OffTank)
            .TeleportAt(16.5f, to: new(0, 9))
            .ShouldKill(ActionId.WaveRepeater2, OffTank)
            .ShouldKillSomeone(ActionId.HighPoweredSniperCannon);

    [Test]
    public void ADeadSpreadHoldersDebuffGoesOffOnSomeoneElse()
        => Intermission(RegenHealer)
            .TeleportAt(16.5f, to: new(0, 9))
            .ShouldKill(ActionId.WaveRepeater2, RegenHealer)
            .ShouldKillSomeone(ActionId.SniperCannon);

    [Test]
    public void DiesWalkingOffArena()
        => Intermission(MainTank)
            .DropBelowArenaAt(3f, to: new(0, 20.5f))
            .ShouldKill(TheEnvironment, MainTank);

    // The engine creates P2's Omegas 12 frames after their spawn, too late for what goes out at
    // 0.10: both still take their downed model, and the enrage's bar still goes up.
    [Test]
    public void LateArrivingOmegasStillTakeTheirDownedForms()
    {
        var models = new Dictionary<uint, byte>();
        var laserShowers = 0;
        var run = ScenarioRun.Execute(typeof(TopP3IntermissionScenario), 0, Random.Shared.Next(), new ScenarioRunOptions
        {
            PacketSpawnFrames = (12, 12),
            StopAt = 0.65f,
            WriteArtifactsOnFailure = false,
            Probe = p =>
            {
                if (!p.Crossed(0.6f)) return;
                foreach (var omega in p.World.Children.OfType<SimEnemy>().Where(e => e.BNpcBaseId is BNpcBaseId.OmegaF or BNpcBaseId.OmegaM))
                    models[omega.BNpcBaseId] = omega.Proxy?.ModelState ?? 0;
            },
            Finished = fake => laserShowers = fake.Timeline.RunRows.Count(r =>
                r["kind"] == "cast" && r["id"] == ActionId.LaserShower.ToString(CultureInfo.InvariantCulture)),
        });

        Assert.That(run.Passed, run.ToString);
        Assert.That(models, Is.EquivalentTo(new Dictionary<uint, byte> { [BNpcBaseId.OmegaF] = 0x0B, [BNpcBaseId.OmegaM] = 0x0B }));
        Assert.That(laserShowers, Is.EqualTo(1));
    }
}

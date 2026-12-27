using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// The machinist's server side at each ultimate sync level: Heat and Battery, the gauge's Overheat and
// robot timers, the Blazing Shot recast cut, and the level-gated Ready statuses.
public class MachinistRotationTests
{
    private const uint HeatedSplitShot = 7411, HeatedSlugShot = 7412, HeatedCleanShot = 7413, HotShot = 2872, AirAnchor = 16500;
    private const uint Hypercharge = 17209, BlazingShot = 36978, AutoCrossbow = 16497, BarrelStabilizer = 7414, ChainSaw = 25788, Excavator = 36981;
    private const uint GaussRound = 2874, Ricochet = 2890, DoubleCheck = 36979, Checkmate = 36980;
    private const uint RookAutoturret = 2864, AutomatonQueen = 16501, RookOverdrive = 7415, QueenOverdrive = 16502;
    private const uint Wildfire = 2878, Detonator = 16766, Tactician = 16889, Dismantle = 2887, Bioblaster = 16499, Flamethrower = 7418;
    private const uint Reassemble = 2876, Drill = 16498, FullMetalField = 36982, Scattergun = 25786, PileBunker = 16503, CrownedCollider = 25787;
    private const ushort Overheated = 2688, Hypercharged = 3864, FullMetalMachinist = 3866, ExcavatorReady = 3865;
    private const ushort WildfireSelf = 1946, WildfireEnemy = 861, TacticianStatus = 1951, Dismantled = 860, BioblasterDot = 1866;
    private const uint VolleyFire = 2891, RookOverload = 7416;
    private const ushort FlamethrowerStatus = 1205, Reassembled = 851;

    private static void BuildHeat(RotationRig rig, int heat)
    {
        for (var i = 0; i < heat / 5; i++) rig.Press(HeatedSplitShot);
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void TheHeatedComboFillsHeatAndBattery(byte level)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        rig.Press(HeatedSplitShot);
        rig.Press(HeatedSlugShot);
        rig.Press(HeatedCleanShot);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Heat, Is.EqualTo(15));
            Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(10));
        });
    }

    [TestCase((byte)70, HotShot)]
    [TestCase((byte)80, AirAnchor)]
    public void HotShotAndAirAnchorFillBattery(byte level, uint actionId)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        rig.Press(actionId);
        Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(20));
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void HyperchargeOverheatsTheGaugeForTenSeconds(byte level)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        BuildHeat(rig, 50);
        rig.Press(Hypercharge, after: 1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Heat, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.TimerActive & 1, Is.EqualTo(1));
            Assert.That(rig.Gauge.Machinist.OverheatTimeRemaining, Is.EqualTo(9000).Within(50));
            Assert.That(rig.Stacks(Overheated), Is.EqualTo(5));
        });
        rig.Wait(9.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.TimerActive & 1, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.OverheatTimeRemaining, Is.EqualTo(0));
        });
    }

    [Test]
    public void SpendingTheLastOverheatedStackEndsTheGaugesOverheat()
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        BuildHeat(rig, 50);
        rig.Press(Hypercharge, after: 0.1f);
        for (var i = 0; i < 4; i++) rig.Press(BlazingShot, after: 1.5f);
        Assert.That(rig.Gauge.Machinist.TimerActive & 1, Is.EqualTo(1));
        rig.Press(AutoCrossbow, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Overheated), Is.False);
            Assert.That(rig.Gauge.Machinist.TimerActive & 1, Is.EqualTo(0));
            // Its timer runs on.
            Assert.That(rig.Gauge.Machinist.OverheatTimeRemaining, Is.GreaterThan(3000));
        });
    }

    [Test]
    public void HyperchargeIsFreeUnderHypercharged()
    {
        using var rig = new RotationRig(JobId.Machinist, 90);
        BuildHeat(rig, 20);
        rig.Press(BarrelStabilizer, after: 0.1f);
        rig.Press(Hypercharge, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Heat, Is.EqualTo(20));
            Assert.That(rig.Has(Hypercharged), Is.False);
            Assert.That(rig.Stacks(Overheated), Is.EqualTo(5));
            Assert.That(rig.Gauge.Machinist.TimerActive & 1, Is.EqualTo(1));
        });
    }

    [TestCase((byte)70, GaussRound, Ricochet)]
    [TestCase((byte)100, DoubleCheck, Checkmate)]
    public void BlazingShotCutsBothChargeGroupsByFifteenSeconds(byte level, uint gauss, uint ricochet)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        for (var i = 0; i < 3; i++)
        {
            rig.Press(gauss, after: 0.1f);
            rig.Press(ricochet, after: 0.1f);
        }
        BuildHeat(rig, 50);
        rig.Press(Hypercharge, after: 0.1f);
        var gaussBefore = rig.Recast(gauss).Elapsed;
        var ricochetBefore = rig.Recast(ricochet).Elapsed;
        rig.Press(BlazingShot, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Recast(gauss).Elapsed - gaussBefore, Is.EqualTo(15f).Within(0.01f));
            Assert.That(rig.Recast(ricochet).Elapsed - ricochetBefore, Is.EqualTo(15f).Within(0.01f));
        });
    }

    [Test]
    public void AutoCrossbowCutsNoRecast()
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        rig.Press(DoubleCheck, after: 0.1f);
        BuildHeat(rig, 50);
        rig.Press(Hypercharge, after: 0.1f);
        var before = rig.Recast(DoubleCheck).Elapsed;
        rig.Press(AutoCrossbow, after: 0f);
        Assert.That(rig.Recast(DoubleCheck).Elapsed, Is.EqualTo(before));
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void ChainSawGrantsExcavatorReadyFromLevel96(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        rig.Press(ChainSaw);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(20));
            Assert.That(rig.Has(ExcavatorReady), Is.EqualTo(ready));
        });
        if (!ready) return;
        rig.Press(Excavator);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(40));
            Assert.That(rig.Has(ExcavatorReady), Is.False);
        });
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void BarrelStabilizerGrantsFullMetalMachinistAtLevel100(byte level, bool fullMetal)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        rig.Press(BarrelStabilizer, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(Hypercharged), Is.EqualTo(30f).Within(0.2f));
            Assert.That(rig.Has(FullMetalMachinist), Is.EqualTo(fullMetal));
        });
    }

    // The timer runs out before the robot leaves, once its last attack is done.
    [TestCase((byte)70, RookAutoturret, HotShot, 9f, 0.65f, 10.7f)]
    [TestCase((byte)80, AutomatonQueen, AirAnchor, 12f, 0.45f, 15.5f)]
    [TestCase((byte)90, AutomatonQueen, AirAnchor, 12f, 0.45f, 20.5f)]
    public void TheRobotSpendsTheWholeBatteryGaugeAndRunsOnTheGaugeTimer(byte level, uint summon, uint battery, float seconds, float comesOut, float leaves)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        for (var i = 0; i < 4; i++) rig.Press(battery, after: 0.1f);
        rig.Press(summon, after: 0.1f);
        // The robot takes the gauge as it comes out.
        Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(80));
        rig.Wait(0.9f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.LastSummonBatteryPower, Is.EqualTo(80));
            Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(2));
            Assert.That(rig.Gauge.Machinist.SummonTimeRemaining, Is.EqualTo((seconds + comesOut - 1f) * 1000f).Within(50));
        });
        rig.Wait(leaves - 1.2f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(2));
            Assert.That(rig.Gauge.Machinist.SummonTimeRemaining, Is.EqualTo(0));
        });
        rig.Wait(0.4f);
        Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(0));
    }

    [Test]
    public void OverdriveBringsTheQueensFinishForward()
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        for (var i = 0; i < 3; i++) rig.Press(AirAnchor, after: 0.1f);
        var finish = new List<(uint Action, float At)>();
        rig.Press(AutomatonQueen, after: 1f);
        var seen = 0;
        rig.Watch(() =>
        {
            foreach (var (_, data) in rig.Fake.Timeline.Given.Skip(seen))
                if (data is ActionEffectData { ActionId: PileBunker or CrownedCollider } e) finish.Add((e.ActionId, rig.Time));
            seen = rig.Fake.Timeline.Given.Count;
        });
        var summoned = rig.Time - 1f;
        rig.Press(QueenOverdrive, after: 0.1f);
        Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(2));
        rig.Wait(12f);
        Assert.Multiple(() =>
        {
            Assert.That(finish.Select(f => f.Action), Is.EqualTo(new[] { PileBunker, CrownedCollider }));
            Assert.That(finish[0].At - summoned, Is.EqualTo(5.5f).Within(0.1f));
            Assert.That(finish[1].At - finish[0].At, Is.EqualTo(2.05f).Within(0.05f));
            Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.LastSummonBatteryPower, Is.EqualTo(60));
        });
    }


    [TestCase((byte)70, RookAutoturret, RookOverdrive, HotShot)]
    [TestCase((byte)100, AutomatonQueen, QueenOverdrive, AirAnchor)]
    public void OverdriveIsUsableOnlyWhileTheRobotIsOut(byte level, uint summon, uint overdrive, uint battery)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        var beforeSummon = rig.Verdict(overdrive);
        for (var i = 0; i < 3; i++) rig.Press(battery, after: 0.1f);
        rig.Press(summon, after: 1f);
        var robotOut = rig.Verdict(overdrive);
        rig.Press(overdrive, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(beforeSummon, Is.EqualTo(FakePlayerActionState.PetRefusal));
            Assert.That(robotOut, Is.EqualTo(0u));
            Assert.That(rig.Verdict(overdrive), Is.Not.EqualTo(0u));
        });
    }

    // The robot's time on the gauge runs on through an Overdrive.
    [TestCase((byte)70, RookAutoturret, RookOverdrive, HotShot, 9f - 4f + 0.65f)]
    [TestCase((byte)80, AutomatonQueen, QueenOverdrive, AirAnchor, 12f - 4f + 0.45f)]
    [TestCase((byte)100, AutomatonQueen, QueenOverdrive, AirAnchor, 12f - 4f + 0.45f)]
    public void OverdriveLeavesTheRobotsTimeRunning(byte level, uint summon, uint overdrive, uint battery, float left)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        for (var i = 0; i < 3; i++) rig.Press(battery, after: 0.1f);
        rig.Press(summon, after: 3f);
        rig.Press(overdrive, after: 1f);
        var after = rig.Gauge.Machinist.SummonTimeRemaining;
        rig.Wait(9f);
        Assert.Multiple(() =>
        {
            Assert.That(after / 1000f, Is.EqualTo(left).Within(0.1f));
            Assert.That(rig.Gauge.Machinist.SummonTimeRemaining, Is.EqualTo(0));
        });
    }

    // The Rook's Overload comes at once while it is shooting, and after its first volley when it isn't yet.
    [TestCase(1.2f, 3.55f, 1)]
    [TestCase(5f, 5.1f, 2)]
    public void OverdriveBringsTheRooksOverloadForward(float pressedAt, float overloadAt, int volleys)
    {
        using var rig = new RotationRig(JobId.Machinist, 70);
        for (var i = 0; i < 3; i++) rig.Press(HotShot, after: 0.1f);
        var acts = new List<(uint Action, float At)>();
        var seen = 0;
        rig.Watch(() =>
        {
            foreach (var (_, data) in rig.Fake.Timeline.Given.Skip(seen))
                if (data is ActionEffectData { ActionId: VolleyFire or RookOverload } e) acts.Add((e.ActionId, rig.Time));
            seen = rig.Fake.Timeline.Given.Count;
        });
        var summoned = rig.Time;
        rig.Press(RookAutoturret, after: pressedAt);
        rig.Press(RookOverdrive, after: 10f);
        Assert.Multiple(() =>
        {
            Assert.That(acts.Count(a => a.Action == VolleyFire), Is.EqualTo(volleys));
            Assert.That(acts.Where(a => a.Action == RookOverload).Select(a => a.At - summoned), Is.EqualTo(new[] { overloadAt }).Within(0.1f));
        });
    }

    [Test]
    public void OverdriveOnItsRecastStaysRefusedWithARobotOut()
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        for (var i = 0; i < 3; i++) rig.Press(AirAnchor, after: 0.1f);
        rig.Press(AutomatonQueen, after: 1f);
        rig.Press(QueenOverdrive, after: 6f);
        for (var i = 0; i < 3; i++) rig.Press(AirAnchor, after: 0.1f);
        rig.Press(AutomatonQueen, after: 1f);
        Assert.That(rig.Verdict(QueenOverdrive), Is.EqualTo(582u));
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void WildfireMarksTheTargetAndDetonatorEndsIt(byte level)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        rig.Press(Wildfire, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(WildfireSelf), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.DummyStatus(WildfireEnemy)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.DummyStatus(WildfireEnemy)?.RemainingTime, Is.EqualTo(10f).Within(0.2f));
        });
        // Both go six tenths after the press.
        rig.Press(Detonator, after: 0.4f);
        Assert.That(rig.Has(WildfireSelf), Is.True);
        rig.Wait(0.3f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(WildfireSelf), Is.False);
            Assert.That(rig.DummyStatus(WildfireEnemy), Is.Null);
        });
    }

    // One number when it ends, 240 potency a hit (100 below 78), never a crit: the count on the enemy is what
    // has landed, up to six, and a hit still on its way when it ends is lost.
    [TestCase((byte)70, 3, false, 3)]
    [TestCase((byte)100, 3, false, 3)]
    [TestCase((byte)100, 3, true, 3)]
    [TestCase((byte)100, 8, false, 6)]
    public void WildfirePaysOutTheWeaponskillsThatLandedOnIt(byte level, int shots, bool detonate, int counted)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        rig.Press(Wildfire, after: 0.7f);
        for (var i = 0; i < shots; i++) rig.Press(HeatedSplitShot, after: 1.1f);
        var shown = rig.DummyStatus(WildfireEnemy)?.Param;
        if (detonate) rig.Press(Detonator, after: 1f);
        else rig.Wait(11f);
        var paid = WildfireDamage(rig);
        Assert.Multiple(() =>
        {
            Assert.That(shown, Is.EqualTo(counted));
            Assert.That(paid, Has.Count.EqualTo(1));
            Assert.That(rig.DummyStatus(WildfireEnemy), Is.Null);
            Assert.That(rig.Has(WildfireSelf), Is.False);
        });
    }

    [Test]
    public void AWeaponskillStillOnItsWayAsWildfireEndsIsLost()
    {
        List<uint> Paid(float before)
        {
            using var rig = new RotationRig(JobId.Machinist, 100);
            rig.Press(Wildfire, after: 0.7f);
            rig.Press(HeatedSplitShot, after: 9.9f - before);
            rig.Press(HeatedSplitShot, after: 2f);
            return WildfireDamage(rig);
        }
        Assert.That(Paid(before: 1f).Single(), Is.GreaterThan(Paid(before: 0.3f).Single() * 1.6));
    }

    // Tick 0x605 naming Wildfire's own status.
    private static List<uint> WildfireDamage(RotationRig rig) => rig.Fake.Timeline.Rows
        .Where(r => r["kind"] == "ac" && r["id"] == "0x605" && r["p"].Split(',')[0] == $"0x{WildfireEnemy:X}")
        .Select(r => Convert.ToUInt32(r["p"].Split(',')[1][2..], 16)).ToList();

    // Every single-target weaponskill spends a stack, and Auto Crossbow; the other area ones don't.
    [TestCase(HeatedSplitShot, 4)]
    [TestCase(Drill, 4)]
    [TestCase(AirAnchor, 4)]
    [TestCase(BlazingShot, 4)]
    [TestCase(AutoCrossbow, 4)]
    [TestCase(ChainSaw, 5)]
    [TestCase(Excavator, 5)]
    [TestCase(FullMetalField, 5)]
    [TestCase(Scattergun, 5)]
    [TestCase(GaussRound, 5)]
    public void EverySingleTargetWeaponskillSpendsAnOverheatedStack(uint action, int left)
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        BuildHeat(rig, 50);
        rig.Press(Hypercharge, after: 0.7f);
        rig.Press(action, after: 0.7f);
        Assert.That(rig.Stacks(Overheated), Is.EqualTo(left));
    }

    [Test]
    public void TacticianReachesThePartyFromThePlayer()
    {
        using var rig = new RotationRig(JobId.Machinist, 90, party: true);
        rig.Press(Tactician, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(TacticianStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(TacticianStatus)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
        });
    }

    [TestCase(Dismantle, Dismantled, 10f)]
    [TestCase(Bioblaster, BioblasterDot, 15f)]
    public void EnemyDebuffsLandOnTheTargetFromThePlayer(uint actionId, ushort statusId, float seconds)
    {
        using var rig = new RotationRig(JobId.Machinist, 90);
        rig.Press(actionId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.DummyStatus(statusId)?.RemainingTime, Is.EqualTo(seconds).Within(0.2f));
            Assert.That(rig.DummyStatus(statusId)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void FlamethrowerEndsOnTheNextAction()
    {
        using var rig = new RotationRig(JobId.Machinist, 70);
        rig.Press(Flamethrower, after: 0.1f);
        Assert.That(rig.Remaining(FlamethrowerStatus), Is.EqualTo(10f).Within(0.2f));
        rig.Press(Reassemble, after: 0.1f);
        Assert.That(rig.Has(FlamethrowerStatus), Is.False);
    }

    [Test]
    public void ReassembleIsSpentByTheNextWeaponskill()
    {
        using var rig = new RotationRig(JobId.Machinist, 90);
        rig.Press(Reassemble, after: 0.1f);
        Assert.That(rig.Remaining(Reassembled), Is.EqualTo(5f).Within(0.2f));
        rig.Press(Drill);
        Assert.That(rig.Has(Reassembled), Is.False);
    }

    // It crits by itself and leaves Reassembled for the next.
    [Test]
    public void FullMetalFieldKeepsReassembled()
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        rig.Press(Reassemble, after: 0.7f);
        rig.Press(FullMetalField, after: 1f);
        Assert.That(rig.Has(Reassembled), Is.True);
    }

    // Once the robot has begun its last attack by itself, an Overdrive brings no second one.
    [TestCase((byte)70, RookAutoturret, RookOverdrive, HotShot, RookOverload, 9.8f)]
    [TestCase((byte)100, AutomatonQueen, QueenOverdrive, AirAnchor, PileBunker, 13.7f)]
    public void OverdriveAfterTheRobotsOwnFinisherDoesNothing(byte level, uint summon, uint overdrive, uint battery, uint finisher, float pressedAt)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        for (var i = 0; i < 3; i++) rig.Press(battery, after: 0.1f);
        rig.Press(summon, after: pressedAt);
        rig.Press(overdrive, after: 6f);
        Assert.That(rig.Fake.Timeline.Given.Count(g => g.Item2 is ActionEffectData e && e.ActionId == finisher), Is.EqualTo(1));
    }

    // With nothing left to hit the robot goes when its time is up, without its last attacks.
    [TestCase((byte)70, RookAutoturret, HotShot, 9.5f, 14.3f)]
    [TestCase((byte)100, AutomatonQueen, AirAnchor, 12.4f, 20.5f)]
    public void ARobotWithNothingToHitLeavesWhenItsTimeIsUp(byte level, uint summon, uint battery, float idle, float busy)
    {
        float Leaves(bool gone)
        {
            using var rig = new RotationRig(JobId.Machinist, level);
            for (var i = 0; i < 3; i++) rig.Press(battery, after: 0.1f);
            var start = rig.Time;
            rig.Press(summon, after: 2f);
            if (gone) rig.Dummy.SetTargetable(false);
            while (rig.PetRow != 0 && rig.Time - start < 25f) rig.Frame();
            return rig.Time - start;
        }
        Assert.Multiple(() =>
        {
            Assert.That(Leaves(gone: true), Is.EqualTo(idle).Within(0.2f));
            Assert.That(Leaves(gone: false), Is.EqualTo(busy).Within(0.2f));
        });
    }
}

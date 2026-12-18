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
    private const uint Reassemble = 2876, Drill = 16498;
    private const ushort Overheated = 2688, Hypercharged = 3864, FullMetalMachinist = 3866, ExcavatorReady = 3865;
    private const ushort WildfireSelf = 1946, WildfireEnemy = 861, TacticianStatus = 1951, Dismantled = 860, BioblasterDot = 1866;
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

    [TestCase((byte)70, RookAutoturret, HotShot, 9f)]
    [TestCase((byte)90, AutomatonQueen, AirAnchor, 12f)]
    public void TheRobotSpendsTheWholeBatteryGaugeAndRunsOnTheGaugeTimer(byte level, uint summon, uint battery, float seconds)
    {
        using var rig = new RotationRig(JobId.Machinist, level);
        for (var i = 0; i < 4; i++) rig.Press(battery, after: 0.1f);
        rig.Press(summon, after: 1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.Battery, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.LastSummonBatteryPower, Is.EqualTo(80));
            Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(2));
            Assert.That(rig.Gauge.Machinist.SummonTimeRemaining, Is.EqualTo((seconds - 1f) * 1000f).Within(50));
        });
        rig.Wait(seconds - 0.9f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.SummonTimeRemaining, Is.EqualTo(0));
        });
    }

    [Test]
    public void OverdriveSendsTheRobotOff()
    {
        using var rig = new RotationRig(JobId.Machinist, 100);
        for (var i = 0; i < 3; i++) rig.Press(AirAnchor, after: 0.1f);
        rig.Press(AutomatonQueen, after: 1f);
        rig.Press(QueenOverdrive, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Machinist.TimerActive & 2, Is.EqualTo(0));
            Assert.That(rig.Gauge.Machinist.SummonTimeRemaining, Is.EqualTo(0));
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
        rig.Press(Detonator, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(WildfireSelf), Is.False);
            Assert.That(rig.DummyStatus(WildfireEnemy), Is.Null);
        });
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
}

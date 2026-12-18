using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Warrior at the ultimates' sync levels: Surging Tempest's extensions, Inner Release's free Fell
// Cleaves and Burgeoning Fury, Enhanced Infuriate, the trait gates, Defiance and the low-level
// mitigation forms.
public class WarriorRotationTests
{
    private const uint HeavySwing = 31, Maim = 37, StormsEye = 45, StormsPath = 42, Overpower = 41, MythrilTempest = 16462;
    private const uint FellCleave = 3549, Decimate = 3550, InnerChaos = 16465, Infuriate = 52, InnerRelease = 7389, PrimalRend = 25753;
    private const uint RawIntuition = 3551, NascentFlash = 16464, Vengeance = 44, Damnation = 36923, ShakeItOff = 7388, Equilibrium = 3552;
    private const uint Defiance = 48, ReleaseDefiance = 32066;
    private const ushort SurgingTempest = 2677, InnerReleaseStatus = 1177, NascentChaos = 1897, PrimalRendReady = 2624, PrimalRuinationReady = 3834;
    private const ushort BurgeoningFury = 3833, Wrathful = 3901, RawIntuitionStatus = 735, Bloodwhetting = 2678, StemTheFlow = 2679, StemTheTide = 2680;
    private const ushort NascentFlashStatus = 1857, NascentGlint = 1858, VengeanceStatus = 89, DamnationStatus = 3832, PrimevalImpulse = 3900;
    private const ushort EquilibriumHot = 2681, DefianceStatus = 91;

    // The server's timer: the client counts down from what it was last sent.
    private static float Left(RotationRig rig, ushort statusId) => rig.Player.FindStatus(statusId)?.RemainingTime ?? 0f;

    private static void StormsEyeCombo(RotationRig rig)
    {
        rig.Press(HeavySwing);
        rig.Press(Maim);
        rig.Press(StormsEye);
    }

    // 60 Beast: Infuriate's 50 and Maim's 10.
    private static void SixtyBeast(RotationRig rig)
    {
        rig.Press(Infuriate, after: 0f);
        rig.Press(HeavySwing);
        rig.Press(Maim);
    }

    [Test]
    public void StormsEyeExtendsSurgingTempestToAtMostSixtySeconds()
    {
        using var rig = new RotationRig(JobId.Warrior, 70);
        StormsEyeCombo(rig);
        var first = Left(rig, SurgingTempest);
        StormsEyeCombo(rig);
        var second = Left(rig, SurgingTempest);
        StormsEyeCombo(rig);
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(27.5f).Within(0.2f));
            Assert.That(second, Is.EqualTo(first - 7.5f + 30f).Within(0.2f));
            Assert.That(Left(rig, SurgingTempest), Is.EqualTo(57.5f).Within(0.2f));
        });
    }

    [Test]
    public void InnerReleaseExtendsSurgingTempestButNeverGrantsIt()
    {
        using var rig = new RotationRig(JobId.Warrior, 90);
        rig.Press(InnerRelease, after: 0.1f);
        var without = rig.Has(SurgingTempest);
        rig.Wait(60f);
        StormsEyeCombo(rig);
        var before = Left(rig, SurgingTempest);
        rig.Press(InnerRelease, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(without, Is.False);
            Assert.That(Left(rig, SurgingTempest), Is.EqualTo(before + 10f - 0.1f).Within(0.2f));
        });
    }

    [Test]
    public void MythrilTempestExtendsSurgingTempest()
    {
        using var rig = new RotationRig(JobId.Warrior, 80);
        rig.Press(Overpower);
        rig.Press(MythrilTempest);
        rig.Press(Overpower);
        rig.Press(MythrilTempest);
        Assert.That(Left(rig, SurgingTempest), Is.EqualTo(25f + 30f - RotationRig.Gcd).Within(0.2f));
    }

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 20)]
    public void MythrilTempestFillsBeastFromLevel74(byte level, int beast)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(Overpower);
        rig.Press(MythrilTempest);
        Assert.That(rig.Gauge.Warrior.BeastGauge, Is.EqualTo(beast));
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void FellCleaveUnderInnerReleaseCostsNoBeast(byte level)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        SixtyBeast(rig);
        rig.Press(InnerRelease, after: 0.1f);
        rig.Press(FellCleave);
        rig.Press(Decimate);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Warrior.BeastGauge, Is.EqualTo(60));
            Assert.That(rig.Stacks(InnerReleaseStatus), Is.EqualTo(1));
        });
    }

    [Test]
    public void FellCleaveWithoutInnerReleaseSpendsFiftyBeast()
    {
        using var rig = new RotationRig(JobId.Warrior, 90);
        SixtyBeast(rig);
        rig.Press(FellCleave);
        Assert.That(rig.Gauge.Warrior.BeastGauge, Is.EqualTo(10));
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void ThreeFreeFellCleavesMakeTheWarriorWrathfulFromLevel96(byte level, bool wrathful)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(InnerRelease, after: 0.1f);
        rig.Press(FellCleave);
        var stacks = rig.Stacks(BurgeoningFury);
        rig.Press(FellCleave);
        rig.Press(FellCleave);
        Assert.Multiple(() =>
        {
            Assert.That(stacks, Is.EqualTo(wrathful ? 1 : 0));
            Assert.That(rig.Has(InnerReleaseStatus), Is.False);
            Assert.That(rig.Has(BurgeoningFury), Is.False);
            Assert.That(rig.Has(Wrathful), Is.EqualTo(wrathful));
        });
    }

    [Test]
    public void FellCleaveWithoutInnerReleaseBuildsNoFury()
    {
        using var rig = new RotationRig(JobId.Warrior, 100);
        SixtyBeast(rig);
        rig.Press(FellCleave);
        Assert.That(rig.Has(BurgeoningFury), Is.False);
    }

    [TestCase(FellCleave)]
    [TestCase(Decimate)]
    [TestCase(InnerChaos)]
    public void ABeastSpenderCutsInfuriatesRecast(uint spender)
    {
        using var rig = new RotationRig(JobId.Warrior, 80);
        rig.Press(Infuriate, after: 0f);
        var before = rig.Recast(Infuriate).Elapsed;
        rig.Press(spender, after: 0f);
        Assert.That(rig.Recast(Infuriate).Elapsed, Is.EqualTo(before + 5f).Within(0.01f));
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void InfuriateGrantsNascentChaosFromLevel72(byte level, bool chaos)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(Infuriate, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Warrior.BeastGauge, Is.EqualTo(50));
            Assert.That(rig.Has(NascentChaos), Is.EqualTo(chaos));
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void InnerReleaseGrantsPrimalRendReadyFromLevel90(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(InnerRelease, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(InnerReleaseStatus), Is.EqualTo(3));
            Assert.That(rig.Has(PrimalRendReady), Is.EqualTo(ready));
        });
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void PrimalRendGrantsPrimalRuinationReadyAtLevel100(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(InnerRelease, after: 0.1f);
        rig.Press(PrimalRend);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(PrimalRendReady), Is.False);
            Assert.That(rig.Has(PrimalRuinationReady), Is.EqualTo(ready));
        });
    }

    [Test]
    public void RawIntuitionIsItsOwnStatusBelowLevel82()
    {
        using var rig = new RotationRig(JobId.Warrior, 80);
        rig.Press(RawIntuition, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(RawIntuitionStatus), Is.EqualTo(6f).Within(0.2f));
            Assert.That(new[] { rig.Has(Bloodwhetting), rig.Has(StemTheFlow), rig.Has(StemTheTide) }, Is.All.False);
        });
    }

    [TestCase((byte)80, 6f, false)]
    [TestCase((byte)90, 8f, true)]
    public void NascentFlashGivesTheWarriorFlashAndTheTargetGlint(byte level, float seconds, bool stem)
    {
        using var rig = new RotationRig(JobId.Warrior, level, party: true);
        var ally = rig.Others.First();
        rig.Press(NascentFlash, target: (ulong)ally.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(NascentFlashStatus), Is.EqualTo(seconds).Within(0.2f));
            Assert.That(ally.FindStatus(NascentGlint)?.RemainingTime, Is.EqualTo(seconds).Within(0.2f));
            Assert.That(ally.HasStatus(StemTheFlow), Is.EqualTo(stem));
            Assert.That(ally.HasStatus(StemTheTide), Is.EqualTo(stem));
            Assert.That(rig.Has(StemTheFlow) || rig.Has(StemTheTide), Is.False);
        });
    }

    [Test]
    public void VengeanceIsVengeanceBelowLevel92()
    {
        using var rig = new RotationRig(JobId.Warrior, 90);
        rig.Press(Vengeance, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(VengeanceStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Has(DamnationStatus), Is.False);
            Assert.That(Mitigation.Effective([VengeanceStatus], default), Is.EqualTo(0.30f).Within(0.001f));
        });
    }

    [Test]
    public void ShakeItOffDispelsVengeanceAndRawIntuition()
    {
        using var rig = new RotationRig(JobId.Warrior, 80);
        rig.Press(Vengeance, after: 0.1f);
        rig.Press(RawIntuition, after: 0.1f);
        rig.Press(ShakeItOff, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(VengeanceStatus), Is.False);
            Assert.That(rig.Has(RawIntuitionStatus), Is.False);
        });
    }

    [Test]
    public void DamnationLeavesPrimevalImpulseWhenItRunsOut()
    {
        using var rig = new RotationRig(JobId.Warrior, 100);
        rig.Press(Damnation, after: 14f);
        var during = rig.Has(PrimevalImpulse);
        rig.Wait(1.5f);
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.False);
            Assert.That(rig.Has(DamnationStatus), Is.False);
            Assert.That(rig.Remaining(PrimevalImpulse), Is.EqualTo(15f).Within(1f));
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void EquilibriumLeavesAHotFromLevel84(byte level, bool hot)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(Equilibrium, after: 0.1f);
        Assert.That(rig.Has(EquilibriumHot), Is.EqualTo(hot));
    }

    [Test]
    public void DefianceHoldsUntilReleased()
    {
        using var rig = new RotationRig(JobId.Warrior, 70);
        rig.Press(Defiance, after: 30f);
        var held = rig.Status(DefianceStatus);
        rig.Press(ReleaseDefiance, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(held?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(DefianceStatus), Is.False);
        });
    }
}

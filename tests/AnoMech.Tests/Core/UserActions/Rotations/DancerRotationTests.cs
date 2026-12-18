using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// The dancer's server side at each ultimate sync level: the dance steps, the finishes and who they
// reach, Esprit, the dance partner and the level-gated Ready statuses.
public class DancerRotationTests
{
    private const uint Cascade = 15989, Fountain = 15990, ReverseCascade = 15991, Fountainfall = 15992;
    private const uint StandardStep = 15997, TechnicalStep = 15998, StandardFinish = 16003, DoubleStandardFinish = 16192;
    private const uint TechnicalFinish = 16004, QuadrupleTechnicalFinish = 16196, Tillana = 25790, SaberDance = 16005;
    private const uint Devilment = 16011, Flourish = 16013, ClosedPosition = 16006, Ending = 18073, ShieldSamba = 16012;
    private const uint Improvisation = 16014, ImprovisedFinish = 25789;
    private const int StepOffset = 15998;
    private const ushort StandardStepStatus = 1818, StandardFinishStatus = 1821, PartnerStandardFinish = 2105, TechnicalFinishStatus = 1822;
    private const ushort StandardEsprit = 1847, TechnicalEsprit = 1848, ClosedPositionStatus = 1823, DancePartner = 1824;
    private const ushort DevilmentStatus = 1825, ShieldSambaStatus = 1826, SilkenSymmetry = 2693, FlourishingSymmetry = 3017;
    private const ushort ThreefoldFanDance = 1820, FourfoldFanDance = 2699, FlourishingStarfall = 2700, FinishingMoveReady = 3868;
    private const ushort FlourishingFinish = 2698, LastDanceReady = 3867, DanceOfTheDawnReady = 3869;
    private const ushort ImprovisationStatus = 1827, RisingRhythm = 2696, ImprovisationRegen = 2695, ImprovisedBarrier = 2697;

    private static byte Step(RotationRig rig, int slot)
    {
        var gauge = rig.Gauge;
        return gauge.Dancer.DanceSteps[slot];
    }

    // The steps the gauge asks for, then the finish they earn.
    private static void Dance(RotationRig rig, uint dance, int steps, uint finish)
    {
        rig.Press(dance, after: 1.5f);
        for (var i = 0; i < steps; i++) rig.Press((uint)(StepOffset + Step(rig, i)), after: 1f);
        rig.Press(finish, after: 0.1f);
    }

    private static SimCharacter Partner(RotationRig rig, int seat = 0) => rig.Others.ElementAt(seat);

    private static void TakePartner(RotationRig rig) => rig.Press(ClosedPosition, target: (ulong)Partner(rig).GameObjectId, after: 0.1f);

    [Test]
    public void StandardStepDrawsTwoDifferentStepsAndTechnicalStepAllFour()
    {
        using var rig = new RotationRig(JobId.Dancer, 90);
        rig.Press(StandardStep, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(Step(rig, 0), Is.InRange(1, 4));
            Assert.That(Step(rig, 1), Is.InRange(1, 4).And.Not.EqualTo(Step(rig, 0)));
            Assert.That(Step(rig, 2), Is.EqualTo(0));
            Assert.That(Step(rig, 3), Is.EqualTo(0));
        });
        rig.Press(StandardFinish, after: 0.1f);
        rig.Press(TechnicalStep, after: 0.1f);
        Assert.That(Enumerable.Range(0, 4).Select(i => (int)Step(rig, i)), Is.EquivalentTo(new[] { 1, 2, 3, 4 }));
    }

    [Test]
    public void OnlyTheStepAskedForAdvancesTheDance()
    {
        using var rig = new RotationRig(JobId.Dancer, 90);
        rig.Press(StandardStep, after: 0.1f);
        var wrong = Enumerable.Range(1, 4).First(s => s != Step(rig, 0));
        rig.Press((uint)(StepOffset + wrong), after: 1f);
        Assert.That(rig.Gauge.Dancer.StepIndex, Is.EqualTo(0));
        rig.Press((uint)(StepOffset + Step(rig, 0)), after: 1f);
        Assert.That(rig.Gauge.Dancer.StepIndex, Is.EqualTo(1));
    }

    [Test]
    public void ADanceLeftUnfinishedEndsWithItsStatus()
    {
        using var rig = new RotationRig(JobId.Dancer, 90);
        rig.Press(StandardStep, after: 15.2f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(StandardStepStatus), Is.False);
            Assert.That(Step(rig, 0), Is.EqualTo(0));
            Assert.That(rig.Gauge.Dancer.StepIndex, Is.EqualTo(0));
        });
    }

    [Test]
    public void AFinishWithNoStepDancedGrantsNoBuff()
    {
        using var rig = new RotationRig(JobId.Dancer, 90);
        rig.Press(StandardStep, after: 0.1f);
        rig.Press(StandardFinish, after: 0.1f);
        rig.Press(TechnicalStep, after: 0.1f);
        rig.Press(TechnicalFinish, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(StandardFinishStatus), Is.False);
            Assert.That(rig.Has(TechnicalFinishStatus), Is.False);
            Assert.That(rig.Has(StandardEsprit) || rig.Has(TechnicalEsprit), Is.False);
            Assert.That(Step(rig, 0), Is.EqualTo(0));
        });
    }

    [Test]
    public void ClosedPositionNamesAPartnerAndEndingLetsThemGo()
    {
        using var rig = new RotationRig(JobId.Dancer, 70, party: true);
        TakePartner(rig);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Status(ClosedPositionStatus)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(Partner(rig).Proxy?.FindStatus(DancePartner)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Others.Count(m => m.HasStatus(DancePartner)), Is.EqualTo(1));
        });
        rig.Press(Ending, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ClosedPositionStatus), Is.False);
            Assert.That(rig.Others.Any(m => m.HasStatus(DancePartner)), Is.False);
        });
    }

    [Test]
    public void ClosedPositionOnAnotherMemberMovesThePartner()
    {
        using var rig = new RotationRig(JobId.Dancer, 90, party: true);
        TakePartner(rig);
        rig.Press(ClosedPosition, target: (ulong)Partner(rig, 1).GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(Partner(rig).HasStatus(DancePartner), Is.False);
            Assert.That(Partner(rig, 1).HasStatus(DancePartner), Is.True);
        });
    }

    [TestCase((byte)70, false, false)]
    [TestCase((byte)90, true, false)]
    [TestCase((byte)100, true, true)]
    public void StandardFinishBuffsTheDancerAndPartner(byte level, bool esprit, bool lastDance)
    {
        using var rig = new RotationRig(JobId.Dancer, level, party: true);
        TakePartner(rig);
        Dance(rig, StandardStep, 2, DoubleStandardFinish);
        var partner = Partner(rig);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(StandardFinishStatus), Is.EqualTo(60f).Within(0.2f));
            Assert.That(rig.Has(StandardStepStatus), Is.False);
            Assert.That(partner.Proxy?.FindStatus(PartnerStandardFinish)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Others.Count(m => m.HasStatus(PartnerStandardFinish)), Is.EqualTo(1));
            Assert.That(rig.Has(StandardEsprit), Is.EqualTo(esprit));
            Assert.That(partner.HasStatus(StandardEsprit), Is.EqualTo(esprit));
            Assert.That(rig.Has(LastDanceReady), Is.EqualTo(lastDance));
            Assert.That(Step(rig, 0), Is.EqualTo(0));
        });
    }

    [TestCase((byte)70, false, false, false)]
    [TestCase((byte)90, true, true, false)]
    [TestCase((byte)100, true, true, true)]
    public void TechnicalFinishBuffsTheParty(byte level, bool esprit, bool flourishingFinish, bool dawn)
    {
        using var rig = new RotationRig(JobId.Dancer, level, party: true);
        Dance(rig, TechnicalStep, 4, QuadrupleTechnicalFinish);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(TechnicalFinishStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(TechnicalFinishStatus)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Game.World.Party.ActiveMembers().All(m => m.HasStatus(TechnicalEsprit)), Is.EqualTo(esprit));
            Assert.That(rig.Has(FlourishingFinish), Is.EqualTo(flourishingFinish));
            Assert.That(rig.Has(DanceOfTheDawnReady), Is.EqualTo(dawn));
        });
    }

    [TestCase((byte)70)]
    [TestCase((byte)80)]
    public void NoEspritWithoutAnEspritStatus(byte level)
    {
        using var rig = new RotationRig(JobId.Dancer, level);
        rig.Press(Cascade);
        rig.Press(Fountain);
        Assert.That(rig.Gauge.Dancer.Esprit, Is.EqualTo(0));
    }

    [Test]
    public void NoEspritBeforeLevel76EvenAfterAFinish()
    {
        using var rig = new RotationRig(JobId.Dancer, 70);
        Dance(rig, StandardStep, 2, DoubleStandardFinish);
        rig.Press(Cascade);
        Assert.That(rig.Gauge.Dancer.Esprit, Is.EqualTo(0));
    }

    [TestCase((byte)80, 10)]
    [TestCase((byte)90, 15)]
    public void UnderEspritTheComboGivesFiveAndProcsGiveTenFromLevel84(byte level, int esprit)
    {
        using var rig = new RotationRig(JobId.Dancer, level);
        Dance(rig, StandardStep, 2, DoubleStandardFinish);
        rig.Press(Cascade);
        rig.Player.AddStatus(SilkenSymmetry, 30f);
        rig.Press(ReverseCascade);
        Assert.That(rig.Gauge.Dancer.Esprit, Is.EqualTo(esprit));
    }

    [Test]
    public void TillanaAddsFiftyEspritAndSaberDanceSpendsFifty()
    {
        using var rig = new RotationRig(JobId.Dancer, 90);
        Dance(rig, TechnicalStep, 4, QuadrupleTechnicalFinish);
        rig.Press(Tillana);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Dancer.Esprit, Is.EqualTo(50));
            Assert.That(rig.Has(FlourishingFinish), Is.False);
        });
        rig.Press(SaberDance);
        Assert.That(rig.Gauge.Dancer.Esprit, Is.EqualTo(0));
    }

    [Test]
    public void AProcShotSpendsOneProcFlourishingFirst()
    {
        using var rig = new RotationRig(JobId.Dancer, 90);
        rig.Player.AddStatus(SilkenSymmetry, 30f);
        rig.Press(Flourish, after: 0.1f);
        rig.Press(ReverseCascade);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(FlourishingSymmetry), Is.False);
            Assert.That(rig.Has(SilkenSymmetry), Is.True);
        });
        rig.Press(ReverseCascade);
        Assert.That(rig.Has(SilkenSymmetry), Is.False);
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void DevilmentReachesThePartnerAndGrantsFlourishingStarfallFromLevel90(byte level, bool starfall)
    {
        using var rig = new RotationRig(JobId.Dancer, level, party: true);
        TakePartner(rig);
        rig.Press(Devilment, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(DevilmentStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(Partner(rig).Proxy?.FindStatus(DevilmentStatus)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Others.Count(m => m.HasStatus(DevilmentStatus)), Is.EqualTo(1));
            Assert.That(rig.Has(FlourishingStarfall), Is.EqualTo(starfall));
        });
    }

    [TestCase((byte)80, false, false)]
    [TestCase((byte)90, true, false)]
    [TestCase((byte)100, true, true)]
    public void FlourishGrantsItsProcsByLevel(byte level, bool fourfold, bool finishingMove)
    {
        using var rig = new RotationRig(JobId.Dancer, level);
        rig.Press(Flourish, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(FlourishingSymmetry) && rig.Has(3018) && rig.Has(ThreefoldFanDance), Is.True);
            Assert.That(rig.Has(FourfoldFanDance), Is.EqualTo(fourfold));
            Assert.That(rig.Has(FinishingMoveReady), Is.EqualTo(finishingMove));
        });
    }

    [Test]
    public void ShieldSambaReachesThePartyFromThePlayer()
    {
        using var rig = new RotationRig(JobId.Dancer, 90, party: true);
        rig.Press(ShieldSamba, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(ShieldSambaStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(ShieldSambaStatus)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void ImprovisationBuildsRisingRhythmUntilAnotherAction()
    {
        using var rig = new RotationRig(JobId.Dancer, 80, party: true);
        rig.Press(Improvisation, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ImprovisationStatus), Is.True);
            Assert.That(rig.Stacks(RisingRhythm), Is.EqualTo(1));
            Assert.That(rig.Others.All(m => m.HasStatus(ImprovisationRegen)), Is.True);
        });
        rig.Wait(9.1f);
        Assert.That(rig.Stacks(RisingRhythm), Is.EqualTo(4));
        rig.Press(ImprovisedFinish, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ImprovisationStatus), Is.False);
            Assert.That(rig.Has(RisingRhythm), Is.False);
            Assert.That(rig.Remaining(ImprovisedBarrier), Is.EqualTo(30f).Within(0.2f));
            Assert.That(rig.Others.All(m => m.HasStatus(ImprovisedBarrier)), Is.True);
        });
    }
}

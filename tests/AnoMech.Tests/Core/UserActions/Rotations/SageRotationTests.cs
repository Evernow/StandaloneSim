using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class SageRotationTests
{
    private const uint Eukrasia = 24290, EukrasianDosis = 24293, EukrasianDosisII = 24308, EukrasianDosisIII = 24314, EukrasianDyskrasia = 37032;
    private const uint EukrasianDiagnosis = 24291, EukrasianPrognosis = 24292, EukrasianPrognosisII = 37034, Kardia = 24285, Soteria = 24294;
    private const uint Dosis = 24283, DosisIII = 24312, Diagnosis = 24284, Zoe = 24300, Druochole = 24296, Egeiro = 24287, Kerachole = 24298;
    private const uint Taurochole = 24303, PhysisII = 24302, Philosophia = 37035, Pepsis = 24301, Haima = 24305, Panhaima = 24311;
    private const uint Holos = 24310, Krasis = 24317;
    private const ushort KardiaStatus = 2604, Kardion = 2605, SoteriaStatus = 2610, ZoeStatus = 2611, Kerakeia = 2938, Autophysis = 2621;
    private const ushort EukrasianDiagnosisStatus = 2607, EukrasianPrognosisStatus = 2609, Eudaimonia = 3899;

    [TestCase((byte)70, EukrasianDosis, (ushort)2614)]
    [TestCase((byte)80, EukrasianDosisII, (ushort)2615)]
    [TestCase((byte)90, EukrasianDosisIII, (ushort)2616)]
    [TestCase((byte)100, EukrasianDosisIII, (ushort)2616)]
    public void TheEukrasianDotLandsFromThePlayerAndSpendsItsMp(byte level, uint dot, ushort status)
    {
        using var rig = new RotationRig(JobId.Sage, level);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(dot, after: 0.1f);
        var shown = rig.DummyStatus(status);
        Assert.Multiple(() =>
        {
            Assert.That(shown?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(shown?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Mana, Is.EqualTo(10000 - 400));
            Assert.That(rig.Gauge.Sage.Eukrasia, Is.EqualTo(0));
        });
    }

    [Test]
    public void EukrasianDyskrasiaReplacesEukrasianDosisIII()
    {
        using var rig = new RotationRig(JobId.Sage, 100);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDosisIII);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDyskrasia, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.DummyStatus(3897)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.DummyStatus(2616), Is.Null);
        });
    }

    [Test]
    public void EukrasianDiagnosisShieldsItsTargetForItsMp()
    {
        using var rig = new RotationRig(JobId.Sage, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianDiagnosis, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, EukrasianDiagnosisStatus)?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(HealerView.ShowsFrom(rig, other, EukrasianDiagnosisStatus), Is.True);
            Assert.That(rig.Mana, Is.EqualTo(10000 - 800));
        });
    }

    [TestCase((byte)90, EukrasianPrognosis)]
    [TestCase((byte)100, EukrasianPrognosisII)]
    public void EukrasianPrognosisShieldsTheParty(byte level, uint prognosis)
    {
        using var rig = new RotationRig(JobId.Sage, level, party: true);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(prognosis, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EukrasianPrognosisStatus), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, EukrasianPrognosisStatus)), Is.True);
        });
    }

    [Test]
    public void PepsisEndsTheBarriersTheSageGranted()
    {
        using var rig = new RotationRig(JobId.Sage, 70, party: true);
        rig.Press(Eukrasia, after: 0.1f);
        rig.Press(EukrasianPrognosis);
        rig.Press(Pepsis, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EukrasianPrognosisStatus), Is.False);
            Assert.That(rig.Others.Any(m => HealerView.Shown(m, EukrasianPrognosisStatus) != null), Is.False);
        });
    }

    [Test]
    public void KardionStaysOnOneMemberAtATime()
    {
        using var rig = new RotationRig(JobId.Sage, 70, party: true);
        var first = rig.Others.First();
        var second = rig.Others.Skip(1).First();
        rig.Press(Kardia, target: (ulong)first.GameObjectId, after: 0.5f);
        var onFirst = HealerView.ShowsFrom(rig, first, Kardion);
        rig.Press(Kardia, target: (ulong)second.GameObjectId, after: 5.5f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(KardiaStatus), Is.True);
            Assert.That(onFirst, Is.True);
            Assert.That(HealerView.Shown(first, Kardion), Is.Null);
            Assert.That(HealerView.ShowsFrom(rig, second, Kardion), Is.True);
        });
    }

    [Test]
    public void EachKardiaHealSpendsASoteriaStack()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Soteria, after: 0.7f);
        rig.Press(DosisIII);
        var withoutKardia = rig.Stacks(SoteriaStatus);
        rig.Press(Kardia, target: (ulong)rig.Player.GameObjectId, after: 0.7f);
        rig.Press(DosisIII);
        Assert.Multiple(() =>
        {
            Assert.That(withoutKardia, Is.EqualTo(4));
            Assert.That(rig.Stacks(SoteriaStatus), Is.EqualTo(3));
        });
    }

    [Test]
    public void ZoeWaitsForTheNextHealingSpell()
    {
        using var rig = new RotationRig(JobId.Sage, 70);
        rig.Press(Zoe, after: 0.7f);
        rig.Press(Dosis);
        var afterDosis = rig.Has(ZoeStatus);
        rig.Press(Diagnosis, target: (ulong)rig.Player.GameObjectId);
        Assert.Multiple(() =>
        {
            Assert.That(afterDosis, Is.True);
            Assert.That(rig.Has(ZoeStatus), Is.False);
        });
    }

    [Test]
    public void AnAddersgallSpenderRestoresSevenPercentMp()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Egeiro, target: (ulong)rig.Player.GameObjectId, after: 0f);
        var spent = rig.Mana;
        rig.Press(Druochole, target: (ulong)rig.Player.GameObjectId, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(spent + 700));
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void KeracholeAddsKerakeiaFromLevel78(byte level, bool regen)
    {
        using var rig = new RotationRig(JobId.Sage, level, party: true);
        rig.Press(Kerachole, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2618)), Is.True);
            Assert.That(rig.Has(Kerakeia), Is.EqualTo(regen));
        });
    }

    [Test]
    public void TaurocholeTakesKeracholesPlace()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Kerachole, after: 0.7f);
        rig.Press(Taurochole, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(2619), Is.True);
            Assert.That(rig.Has(2618), Is.False);
        });
    }

    [TestCase((byte)90, 10f)]
    [TestCase((byte)100, 15f)]
    public void AutophysisLastsLongerFromLevel98(byte level, float seconds)
    {
        using var rig = new RotationRig(JobId.Sage, level, party: true);
        rig.Press(PhysisII, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(Autophysis), Is.EqualTo(seconds).Within(0.2f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2620)), Is.True);
        });
    }

    [Test]
    public void PhilosophiaGrantsEudaimoniaToTheParty()
    {
        using var rig = new RotationRig(JobId.Sage, 100, party: true);
        rig.Press(Philosophia, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(3898), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, Eudaimonia)), Is.True);
        });
    }

    [Test]
    public void TheBarrierStacksLandWithTheirCounts()
    {
        using var rig = new RotationRig(JobId.Sage, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Haima, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(Panhaima, after: 0.7f);
        rig.Press(Holos, after: 0.7f);
        rig.Press(Krasis, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, 2642)?.Param, Is.EqualTo(5));
            Assert.That(HealerView.ShowsFrom(rig, other, 2612), Is.True);
            Assert.That(rig.Stacks(2643), Is.EqualTo(5));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 2613)), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 3003) && HealerView.ShowsFrom(rig, m, 3365)), Is.True);
            Assert.That(HealerView.ShowsFrom(rig, other, 2622), Is.True);
        });
    }

    // Addersgall fills out of combat (trait 370), so the pull starts full: RSR's and Wrath's
    // overcap dumps read 3 on retail.
    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void AddersgallIsFullAtThePull(byte level)
    {
        using var rig = new RotationRig(JobId.Sage, level);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Sage.Addersgall, Is.EqualTo(3));
            Assert.That(rig.Gauge.Sage.AddersgallTimer, Is.EqualTo(0));
        });
    }

    [Test]
    public void ASpentAddersgallComesBackTwentySecondsLater()
    {
        using var rig = new RotationRig(JobId.Sage, 90);
        rig.Press(Druochole, target: (ulong)rig.Player.GameObjectId, after: 10f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Sage.Addersgall, Is.EqualTo(2));
            Assert.That(rig.Gauge.Sage.AddersgallTimer, Is.EqualTo(10000).Within(100));
        });
        rig.Wait(10.1f);
        Assert.That(rig.Gauge.Sage.Addersgall, Is.EqualTo(3));
    }
}

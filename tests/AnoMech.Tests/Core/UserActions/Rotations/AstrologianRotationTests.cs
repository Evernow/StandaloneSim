using System.Numerics;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

public class AstrologianRotationTests
{
    private const uint CombustII = 3608, CombustIII = 16554, Divination = 16552, NeutralSect = 16559, AspectedBenefic = 3595;
    private const uint AspectedHelios = 3601, HeliosConjunction = 37030, Helios = 3600, Ascend = 3603, AstralDraw = 37017, UmbralDraw = 37018;
    private const uint TheBalance = 37023, TheSpear = 37026, TheSpire = 37025, EarthlyStar = 7439, StellarDetonation = 8324;
    private const uint Horoscope = 16557, HoroscopeReading = 16558, Macrocosmos = 25874, Microcosmos = 25875, CollectiveUnconscious = 3613;
    private const uint SunSign = 37031, Synastry = 3612, Lightspeed = 3606, Exaltation = 25873, CelestialIntersection = 16556, CelestialOpposition = 16553;
    private const ushort DivinationStatus = 1878, Divining = 3893, NeutralSectStatus = 1892, Suntouched = 3895, NeutralSectBarrier = 1921;
    private const ushort EarthlyDominance = 1224, GiantDominance = 1248, HoroscopeStatus = 1890, HoroscopeHelios = 1891, MacrocosmosStatus = 2718;
    private const ushort CollectiveStatus = 848, CollectiveParty = 849, WheelOfFortune = 956;

    [TestCase((byte)70, CombustII, (ushort)843)]
    [TestCase((byte)80, CombustIII, (ushort)1881)]
    [TestCase((byte)90, CombustIII, (ushort)1881)]
    [TestCase((byte)100, CombustIII, (ushort)1881)]
    public void TheDotLandsOnTheEnemyFromThePlayer(byte level, uint dot, ushort status)
    {
        using var rig = new RotationRig(JobId.Astrologian, level);
        rig.Press(dot, after: 0.1f);
        var shown = rig.DummyStatus(status);
        Assert.Multiple(() =>
        {
            Assert.That(shown?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(shown?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void DivinationReachesThePartyAndGrantsDiviningFromLevel92(byte level, bool divining)
    {
        using var rig = new RotationRig(JobId.Astrologian, level, party: true);
        rig.Press(Divination, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(DivinationStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, DivinationStatus)), Is.True);
            Assert.That(rig.Has(Divining), Is.EqualTo(divining));
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void NeutralSectGrantsSuntouchedOnlyAtLevel100(byte level, bool suntouched)
    {
        using var rig = new RotationRig(JobId.Astrologian, level);
        rig.Press(NeutralSect, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(NeutralSectStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Has(Suntouched), Is.EqualTo(suntouched));
        });
    }

    [Test]
    public void AspectedBeneficAddsTheSectBarrierOnlyUnderNeutralSect()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90, party: true);
        var other = rig.Others.First();
        rig.Press(AspectedBenefic, target: (ulong)other.GameObjectId);
        var without = HealerView.Shown(other, NeutralSectBarrier);
        rig.Press(NeutralSect, after: 0.7f);
        rig.Press(AspectedBenefic, target: (ulong)other.GameObjectId);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.ShowsFrom(rig, other, 835), Is.True);
            Assert.That(without, Is.Null);
            Assert.That(HealerView.ShowsFrom(rig, other, NeutralSectBarrier), Is.True);
        });
    }

    [TestCase((byte)90, AspectedHelios, (ushort)836)]
    [TestCase((byte)100, HeliosConjunction, (ushort)3894)]
    public void HoroscopeUpgradesOnAHeliosAndBecomesItsReading(byte level, uint helios, ushort regen)
    {
        using var rig = new RotationRig(JobId.Astrologian, level, party: true);
        rig.Press(Horoscope, after: 0.5f);
        var horoscope = rig.Others.All(m => HealerView.ShowsFrom(rig, m, HoroscopeStatus));
        var lifted = HealerView.Refusal(rig, HoroscopeReading);
        rig.Press(helios);
        var upgraded = rig.Others.All(m => HealerView.ShowsFrom(rig, m, HoroscopeHelios) && HealerView.Shown(m, HoroscopeStatus) == null);
        var regens = rig.Others.All(m => HealerView.ShowsFrom(rig, m, regen));
        rig.Press(Horoscope, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(horoscope, Is.True);
            Assert.That(lifted, Is.EqualTo(0u));
            Assert.That(upgraded, Is.True);
            Assert.That(regens, Is.True);
            Assert.That(rig.Has(HoroscopeHelios), Is.False);
            Assert.That(rig.Others.Any(m => HealerView.Shown(m, HoroscopeHelios) != null), Is.False);
        });
    }

    [Test]
    public void PlainHeliosAlsoUpgradesHoroscope()
    {
        using var rig = new RotationRig(JobId.Astrologian, 80);
        rig.Press(Horoscope, after: 0.5f);
        rig.Press(Helios);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(HoroscopeHelios), Is.True);
            Assert.That(rig.Has(HoroscopeStatus), Is.False);
        });
    }

    [Test]
    public void TheCardsLandOnTheirTargetFromThePlayer()
    {
        using var rig = new RotationRig(JobId.Astrologian, 70, party: true);
        var other = rig.Others.First();
        rig.Press(AstralDraw, after: 0.7f);
        rig.Press(TheBalance, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(TheSpire, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, 3887)?.RemainingTime, Is.EqualTo(15f).Within(1f));
            Assert.That(HealerView.ShowsFrom(rig, other, 3887), Is.True);
            Assert.That(HealerView.Shown(other, 3892)?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(rig.Gauge.Astrologian.Cards & 0xF0F, Is.EqualTo(0));
        });
    }

    [Test]
    public void TheSpearLandsOnItsTarget()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90, party: true);
        var other = rig.Others.First();
        rig.Press(UmbralDraw, after: 0.7f);
        rig.Press(TheSpear, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.That(HealerView.ShowsFrom(rig, other, 3889), Is.True);
    }

    [TestCase(AstralDraw)]
    [TestCase(UmbralDraw)]
    public void EachDrawRestoresTwentyPercentMp(uint draw)
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        rig.Press(Ascend, target: (ulong)rig.Player.GameObjectId, after: 0f);
        var spent = rig.Mana;
        rig.Press(draw, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(spent + 2000));
    }

    [Test]
    public void EarthlyStarTurnsGiantAfterTenSecondsThenDetonates()
    {
        using var rig = new RotationRig(JobId.Astrologian, 70);
        rig.Press(EarthlyStar, after: 0.5f);
        var earthly = rig.Has(EarthlyDominance);
        var lifted = HealerView.Refusal(rig, StellarDetonation);
        rig.Wait(9.7f);
        var giant = rig.Has(GiantDominance) && !rig.Has(EarthlyDominance);
        rig.Wait(10f);
        Assert.Multiple(() =>
        {
            Assert.That(earthly, Is.True);
            Assert.That(lifted, Is.EqualTo(0u));
            Assert.That(giant, Is.True);
            Assert.That(rig.Has(GiantDominance), Is.False);
            Assert.That(HealerView.Refusal(rig, StellarDetonation), Is.Null);
        });
    }

    [Test]
    public void TheStarButtonDetonatesItInTheGiantHalf()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        rig.Press(EarthlyStar, after: 10.5f);
        var giant = rig.Has(GiantDominance);
        rig.Press(EarthlyStar, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(giant, Is.True);
            Assert.That(rig.Has(GiantDominance), Is.False);
            Assert.That(rig.Has(EarthlyDominance), Is.False);
        });
    }

    [Test]
    public void MacrocosmosReachesThePartyAndMicrocosmosEndsEveryOne()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90, party: true);
        rig.Press(Macrocosmos, after: 0.5f);
        var all = rig.Has(MacrocosmosStatus) && rig.Others.All(m => HealerView.ShowsFrom(rig, m, MacrocosmosStatus));
        rig.Press(Microcosmos, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(all, Is.True);
            Assert.That(rig.Has(MacrocosmosStatus), Is.False);
            Assert.That(rig.Others.Any(m => HealerView.Shown(m, MacrocosmosStatus) != null), Is.False);
        });
    }

    [Test]
    public void CollectiveUnconsciousEndsOnTheNextAction()
    {
        using var rig = new RotationRig(JobId.Astrologian, 80, party: true);
        rig.Press(CollectiveUnconscious, after: 0.5f);
        var ring = rig.Has(CollectiveStatus) && rig.Others.All(m => HealerView.ShowsFrom(rig, m, CollectiveParty));
        var wheel = rig.Has(WheelOfFortune);
        rig.Press(Lightspeed, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(ring, Is.True);
            Assert.That(wheel, Is.True);
            Assert.That(rig.Has(CollectiveStatus), Is.False);
        });
    }

    [Test]
    public void CollectiveUnconsciousEndsWhenTheAstrologianMoves()
    {
        using var rig = new RotationRig(JobId.Astrologian, 80);
        rig.Press(CollectiveUnconscious, after: 0.5f);
        var ring = rig.Has(CollectiveStatus);
        rig.Player.SetPosition(rig.Player.Position + new Vector3(1f, 0f, 0f));
        rig.Wait(0.2f);
        Assert.Multiple(() =>
        {
            Assert.That(ring, Is.True);
            Assert.That(rig.Has(CollectiveStatus), Is.False);
        });
    }

    [Test]
    public void SunSignReachesTheParty()
    {
        using var rig = new RotationRig(JobId.Astrologian, 100, party: true);
        rig.Press(NeutralSect, after: 0.7f);
        rig.Press(SunSign, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Suntouched), Is.False);
            Assert.That(rig.Remaining(3896), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 3896)), Is.True);
        });
    }

    [Test]
    public void TheOtherBuffsLandTheirStatuses()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90, party: true);
        var other = rig.Others.First();
        rig.Press(Synastry, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(Exaltation, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(CelestialIntersection, target: (ulong)other.GameObjectId, after: 0.7f);
        rig.Press(CelestialOpposition, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(845), Is.True);
            Assert.That(HealerView.ShowsFrom(rig, other, 846), Is.True);
            Assert.That(HealerView.ShowsFrom(rig, other, 2717), Is.True);
            Assert.That(HealerView.ShowsFrom(rig, other, 1889), Is.True);
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 1879)), Is.True);
        });
    }
}

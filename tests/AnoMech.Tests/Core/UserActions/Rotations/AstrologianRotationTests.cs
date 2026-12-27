using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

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
    private const uint StellarBurst = 7440, StellarExplosion = 7441, MaleficIII = 7442, Swiftcast = 7561;
    private const ushort SwiftcastStatus = 167;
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
        rig.Press(Horoscope, after: 1.1f);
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
        var soon = HealerView.Refusal(rig, StellarDetonation);
        rig.Wait(0.6f);
        var lifted = HealerView.Refusal(rig, StellarDetonation);
        rig.Wait(9.1f);
        var giant = rig.Has(GiantDominance) && !rig.Has(EarthlyDominance);
        rig.Wait(10f);
        Assert.Multiple(() =>
        {
            Assert.That(earthly, Is.True);
            Assert.That(soon, Is.Null, "shut for the first second");
            Assert.That(lifted, Is.EqualTo(0u));
            Assert.That(giant, Is.True);
            Assert.That(rig.Has(GiantDominance), Is.False);
            Assert.That(HealerView.Refusal(rig, StellarDetonation), Is.Null);
        });
    }

    // Left behind in the arena, it doesn't go off at the inn.
    [Test]
    public void TheStarStaysBehindWhenThePlayerLeaves()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        var small = HealerView.Healed(rig, StellarBurst);
        var big = HealerView.Healed(rig, StellarExplosion);
        rig.Press(EarthlyStar, after: 5f);
        rig.Module.OnSessionEnd();
        rig.Wait(25f);
        Assert.That(small.Count + big.Count, Is.Zero);
    }

    // It goes off once: small when pressed before its ten seconds are up, big after or by itself.
    [TestCase(5f, true, StellarBurst)]
    [TestCase(12f, true, StellarExplosion)]
    [TestCase(21f, false, StellarExplosion)]
    public void TheStarGoesOffWithTheSizeItHasGrownTo(float after, bool pressed, uint blast)
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        var small = HealerView.Healed(rig, StellarBurst);
        var big = HealerView.Healed(rig, StellarExplosion);
        rig.Press(EarthlyStar, after: after);
        if (pressed) rig.Press(EarthlyStar, after: 1f);
        rig.Wait(25f);
        Assert.Multiple(() =>
        {
            Assert.That(small, Has.Count.EqualTo(blast == StellarBurst ? 1 : 0));
            Assert.That(big, Has.Count.EqualTo(blast == StellarExplosion ? 1 : 0));
        });
    }

    // Where it was put, not where the Astrologian is by then.
    [Test]
    public void TheStarGoesOffWhereItWasPut()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        var struck = new List<ulong>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e =>
        {
            if (e.ActionId == StellarExplosion) struck.AddRange((e.Targets ?? []).Select(t => (ulong)t.Id));
        };
        rig.Press(EarthlyStar, after: 11f);
        rig.Player.SetPosition(rig.Player.Position + new Vector3(30f, 0f, 0f));
        rig.Press(EarthlyStar, after: 1f);
        Assert.That(struck, Does.Contain((ulong)rig.Dummy.GameObjectId).And.Not.Contain((ulong)rig.Player.GameObjectId));
    }

    // Every pull starts with the Astral hand dealt and the Umbral Draw next.
    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void APullStartsWithTheAstralHand(byte level)
    {
        using var rig = new RotationRig(JobId.Astrologian, level);
        Assert.Multiple(() =>
        {
            // The Balance, the Arrow, the Spire and Lord of Crowns.
            Assert.That((int)rig.Gauge.Astrologian.Cards, Is.EqualTo(0x7631));
            Assert.That(rig.Gauge.Astrologian.CurrentDraw, Is.EqualTo(AstrologianDraw.Umbral));
        });
    }

    // Lightspeed leaves Swiftcast nothing to do for a spell of 2.5 s, but a raise is longer.
    [TestCase(MaleficIII, true)]
    [TestCase(Ascend, false)]
    public void SwiftcastWaitsUnderLightspeed(uint spell, bool kept)
    {
        using var rig = new RotationRig(JobId.Astrologian, 80, party: true);
        var other = rig.Others.First();
        if (spell == Ascend) other.Die(SimCharacterDeathExtensions.Environment, "test");
        rig.Press(Lightspeed, after: 0.7f);
        rig.Press(Swiftcast, after: 0.7f);
        rig.Press(spell, target: spell == Ascend ? (ulong)other.GameObjectId : null, after: 0.5f);
        Assert.That(rig.Has(SwiftcastStatus), Is.EqualTo(kept));
    }

    // Whoever stands in the ring holds a fresh Wheel of Fortune, for some seconds after it ends too.
    [Test]
    public void TheRingRenewsWheelOfFortune()
    {
        using var rig = new RotationRig(JobId.Astrologian, 80, party: true);
        rig.Press(CollectiveUnconscious, after: 8f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(WheelOfFortune), Is.EqualTo(15f).Within(0.5f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, WheelOfFortune)), Is.True);
        });
    }

    [Test]
    public void TheStarButtonDetonatesItInTheGiantHalf()
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        rig.Press(EarthlyStar, after: 10.5f);
        var giant = rig.Has(GiantDominance);
        rig.Press(EarthlyStar, after: 1f);
        var lingers = rig.Has(GiantDominance);
        rig.Wait(1f);
        Assert.Multiple(() =>
        {
            Assert.That(giant, Is.True);
            Assert.That(lingers, Is.True, "until the star is gone");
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

    // The button that follows stays shut for a second, so a double tap doesn't use it up.
    [TestCase(EarthlyStar, StellarDetonation)]
    [TestCase(Horoscope, HoroscopeReading)]
    public void TheButtonThatFollowsWaitsASecond(uint first, uint followUp)
    {
        using var rig = new RotationRig(JobId.Astrologian, 90);
        rig.Press(first, after: 0f);
        rig.Frame();
        Assert.That(rig.Recast(followUp), Is.EqualTo((0f, 1f)).Using<(float Elapsed, float Total)>((a, b) => System.MathF.Abs(a.Elapsed - b.Elapsed) < 0.05f && a.Total == b.Total));
    }
}

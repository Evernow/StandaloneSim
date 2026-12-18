using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Summoner at the ultimate sync levels: the demi cycle and the Arcanum on the gauge, Aetherflow as a
// count, the level-gated favors and Ruby's Glimmer, the party Searing Light, the aspected spells' MP,
// and the Carbuncle orders the client refuses with no pet object of its own.
public class SummonerRotationTests
{
    private const uint SummonBahamut = 7427, SummonPhoenix = 25831, SummonSolarBahamut = 36992;
    private const uint SummonIfritII = 25838, SummonTitanII = 25839, SummonGarudaII = 25840, SummonTitan = 25806;
    private const uint SummonIfrit = 25805, SummonGaruda = 25807;
    private const uint TopazRite = 25824, RubyRite = 25823, EnergyDrain = 16508, Fester = 181;
    private const uint SearingLight = 25801, RadiantAegis = 25799, Rekindle = 25830;
    private const ushort TitansFavor = 2853, RubysGlimmer = 3873, SearingLightStatus = 2703, FurtherRuin = 2701;
    private const ushort RadiantAegisStatus = 2702, RekindleStatus = 2704, DreadwyrmTrance = 3228, FirebirdTrance = 3229;
    private const byte Arcanum = 0xE0, Ruby = 0x20, Topaz = 0x40, Emerald = 0x80;
    private const int Bahamut = 0, Phoenix = 4, SolarFirst = 8, SolarSecond = 12;

    private static int Flags(RotationRig rig) => (byte)rig.Gauge.Summoner.AetherFlags;
    private static int Demi(RotationRig rig) => Flags(rig) & 0x0C;

    [TestCase((byte)70, SummonBahamut)]
    [TestCase((byte)90, SummonBahamut)]
    [TestCase((byte)100, SummonSolarBahamut)]
    public void ADemiSummonGrantsTheThreeArcanumAndEachEgiSpendsItsOwn(byte level, uint demi)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        rig.Press(demi);
        var granted = Flags(rig) & Arcanum;
        rig.Wait(15f);
        rig.Press(level >= 90 ? SummonTitanII : SummonTitan);
        Assert.Multiple(() =>
        {
            Assert.That(granted, Is.EqualTo(Arcanum));
            Assert.That(Flags(rig) & Arcanum, Is.EqualTo(Ruby | Emerald));
            Assert.That(rig.Gauge.Summoner.AttunementCount, Is.EqualTo(4));
        });
    }

    [Test]
    public void EnergyDrainGivesTwoAetherflowAndFesterSpendsOne()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(EnergyDrain, after: 0.6f);
        var drained = Flags(rig) & 3;
        rig.Press(Fester, after: 0.6f);
        var once = Flags(rig) & 3;
        rig.Press(Fester, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(drained, Is.EqualTo(2));
            Assert.That(once, Is.EqualTo(1));
            Assert.That(Flags(rig) & 3, Is.EqualTo(0));
            Assert.That(rig.Remaining(FurtherRuin), Is.EqualTo(60f).Within(0.1f));
        });
    }

    [Test]
    public void BelowLevel80BahamutComesBackEveryTime()
    {
        using var rig = new RotationRig(JobId.Summoner, 70);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        Assert.That(Demi(rig), Is.EqualTo(Bahamut));
    }

    [TestCase((byte)80)]
    [TestCase((byte)90)]
    public void BahamutAndPhoenixAlternateFromLevel80(byte level)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        var first = Demi(rig);
        rig.Press(SummonBahamut);
        var during = Demi(rig);
        rig.Wait(15f);
        var afterBahamut = Demi(rig);
        rig.Press(SummonPhoenix);
        rig.Wait(15f);
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(Bahamut));
            Assert.That(during, Is.EqualTo(Bahamut));
            Assert.That(afterBahamut, Is.EqualTo(Phoenix));
            Assert.That(Demi(rig), Is.EqualTo(Bahamut));
        });
    }

    [Test]
    public void AtLevel100SolarBahamutComesBetweenBahamutAndPhoenix()
    {
        using var rig = new RotationRig(JobId.Summoner, 100);
        var seen = new List<int> { Demi(rig) };
        foreach (var demi in new[] { SummonSolarBahamut, SummonBahamut, SummonSolarBahamut, SummonPhoenix })
        {
            rig.Press(demi);
            rig.Wait(15f);
            seen.Add(Demi(rig));
        }
        Assert.That(seen, Is.EqualTo(new[] { SolarFirst, Bahamut, SolarSecond, Phoenix, SolarFirst }));
    }

    [Test]
    public void TheTranceEndsAfterFifteenSeconds()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(SummonBahamut, after: 14.5f);
        var during = rig.Gauge.Summoner.SummonTimer;
        rig.Wait(1f);
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(500).Within(50));
            Assert.That(rig.Gauge.Summoner.SummonTimer, Is.EqualTo(0));
        });
    }

    [Test]
    public void DemiSummonsShowNoTranceStatus()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(SummonPhoenix);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(DreadwyrmTrance), Is.False);
            Assert.That(rig.Has(FirebirdTrance), Is.False);
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void TopazRiteGrantsTitansFavorFromLevel86(byte level, bool favor)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(level >= 90 ? SummonTitanII : SummonTitan);
        rig.Press(TopazRite);
        Assert.That(rig.Has(TitansFavor), Is.EqualTo(favor));
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void SearingLightGrantsRubysGlimmerFromLevel96(byte level, bool glimmer)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        rig.Press(SearingLight, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(RubysGlimmer), Is.EqualTo(glimmer));
            Assert.That(rig.Remaining(SearingLightStatus), Is.EqualTo(20f).Within(0.1f));
        });
    }

    [Test]
    public void SearingLightReachesThePartyFromThePlayer()
    {
        using var rig = new RotationRig(JobId.Summoner, 100, party: true);
        rig.Press(SearingLight, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Others.Count(), Is.EqualTo(7));
            Assert.That(rig.Others.Select(m => m.FindStatus(SearingLightStatus)?.ShownSource), Is.All.EqualTo(rig.Player.GameObjectId));
        });
    }

    [Test]
    public void RadiantAegisAndRekindleShowTheirStatuses()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(RadiantAegis, after: 0.6f);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(SummonPhoenix, after: 0.6f);
        rig.Press(Rekindle, target: (ulong)rig.Player.GameObjectId, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(RadiantAegisStatus), Is.True);
            Assert.That(rig.Remaining(RekindleStatus), Is.EqualTo(30f).Within(0.1f));
        });
    }

    // Their MP is sheet cost type 72-74, not plain MP.
    [Test]
    public void TheAspectedSpellsSpendTheirMp()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Client.Cost = id => Natives.Data.Action(id) is { PrimaryCostType: 72 or 73 or 74 or 3 } row ? row.PrimaryCostValue * 100u : 0u;
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(SummonIfritII);
        var before = rig.Mana;
        rig.Press(RubyRite, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(before - 300));
    }

    [Test]
    public void FourTopazRitesSpendTheAttunementAndGiveAFavorEach()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(SummonTitanII);
        var attuned = ((int)rig.Gauge.Summoner.AttunementType, (int)rig.Gauge.Summoner.AttunementCount);
        for (var i = 0; i < 4; i++) rig.Press(TopazRite);
        Assert.Multiple(() =>
        {
            Assert.That(attuned, Is.EqualTo((2, 4)));
            Assert.That(rig.Gauge.Summoner.AttunementCount, Is.EqualTo(0));
            Assert.That(rig.Gauge.Summoner.AttunementTimer, Is.EqualTo(0));
            Assert.That(rig.Has(TitansFavor), Is.True);
        });
    }

    [Test]
    public void GarudaIIGrantsGarudasFavor()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(SummonGarudaII);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(2725), Is.True);
            Assert.That(Flags(rig) & Arcanum, Is.EqualTo(Ruby | Topaz));
        });
    }

    // Carbuncle is out from the start, so the client's own gates for it are open.
    [TestCase((byte)70, SummonBahamut)]
    [TestCase((byte)80, SummonBahamut)]
    [TestCase((byte)90, SummonBahamut)]
    [TestCase((byte)100, SummonSolarBahamut)]
    public void ASummonerWalksInWithCarbuncle(byte level, uint demi)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        Assert.Multiple(() =>
        {
            Assert.That(rig.PetRow, Is.EqualTo(23));
            Assert.That(rig.Verdict(demi), Is.EqualTo(0u));
            Assert.That(rig.Verdict(RadiantAegis), Is.EqualTo(0u));
        });
    }

    // The demi that leaves names the next in the cycle, and Carbuncle comes back in its place.
    [TestCase((byte)80, SummonBahamut, 10, JobActions.SmnPhoenix)]
    [TestCase((byte)100, SummonSolarBahamut, 46, JobActions.SmnBahamut)]
    public void TheTranceEndsWithTheNextDemiNamedAndCarbuncleBack(byte level, uint first, int demiRow, int next)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        rig.Press(first);
        var during = rig.PetRow;
        rig.Wait(15f);
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(demiRow));
            Assert.That(Demi(rig) >> 2, Is.EqualTo(next));
            Assert.That(rig.PetRow, Is.EqualTo(23));
            Assert.That(rig.Verdict(RadiantAegis), Is.EqualTo(0u));
        });
    }

    [TestCase((byte)70, SummonBahamut, SummonGaruda)]
    [TestCase((byte)90, SummonBahamut, SummonGarudaII)]
    public void TheDemiTakesCarbunclesPlaceForItsTrance(byte level, uint demi, uint garuda)
    {
        using var rig = new RotationRig(JobId.Summoner, level);
        rig.Press(demi);
        var aegisInTrance = rig.Verdict(RadiantAegis);
        var garudaInTrance = rig.Verdict(garuda);
        rig.Wait(15f);
        Assert.Multiple(() =>
        {
            Assert.That(aegisInTrance, Is.EqualTo(FakePlayerActionState.PetRefusal));
            Assert.That(garudaInTrance, Is.EqualTo(FakePlayerActionState.PetRefusal));
            Assert.That(rig.Verdict(RadiantAegis), Is.EqualTo(0u));
            Assert.That(rig.Verdict(garuda), Is.EqualTo(0u));
        });
    }

    // The egi takes Carbuncle's place for 6 s, then Carbuncle comes back.
    [Test]
    public void AnEgiReplacesCarbuncleForSixSeconds()
    {
        using var rig = new RotationRig(JobId.Summoner, 90);
        rig.Press(SummonBahamut);
        rig.Wait(15f);
        rig.Press(SummonTitanII, after: 3f);
        var egi = rig.PetRow;
        rig.Wait(3.5f);
        Assert.Multiple(() =>
        {
            Assert.That(egi, Is.EqualTo(31));
            Assert.That(Flags(rig) & Arcanum, Is.EqualTo(Ruby | Emerald));
            Assert.That(rig.PetRow, Is.EqualTo(23));
        });
    }
}

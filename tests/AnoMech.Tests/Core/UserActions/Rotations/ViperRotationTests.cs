using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Tests;

// What the server does for a Viper's presses at each ultimate's sync level.
public class ViperRotationTests
{
    private const uint SteelFangs = 34606, HuntersSting = 34608, SwiftskinsSting = 34609, FlankstingStrike = 34610, HindstingStrike = 34612;
    private const uint SteelMaw = 34614, SwiftskinsBite = 34617, BloodiedMaw = 34619;
    private const uint Vicewinder = 34620, HuntersCoil = 34621, SwiftskinsCoil = 34622, Vicepit = 34623, HuntersDen = 34624;
    private const uint WrithingSnap = 34632, UncoiledFury = 34633, SerpentsIre = 34647, Reawaken = 34626, Ouroboros = 34631;
    private const uint FirstGeneration = 34627, SecondGeneration = 34628, ThirdGeneration = 34629, FourthGeneration = 34630;
    private const ushort HuntersInstinct = 3668, HuntersVenom = 3657, FellhuntersVenom = 3659, PoisedForTwinfang = 3665;
    private const ushort Reawakened = 3670, ReadyToReawaken = 3671, HindstungVenom = 3647, FlanksbaneVenom = 3646, GrimhuntersVenom = 3649;
    private const int CoilTwins = 7, DenTwins = 8, UncoiledTwins = 9, TwoPresses = 2;

    private static int Kind(RotationRig rig) => rig.Gauge.Viper.SerpentComboState >> 2;

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 0)]
    [TestCase((byte)90, 10)]
    [TestCase((byte)100, 10)]
    public void AFinisherFillsSerpentOfferingsFromLevel90(byte level, int offering)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(SteelFangs);
        rig.Press(HuntersSting);
        rig.Press(FlankstingStrike);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Viper.SerpentOffering, Is.EqualTo(offering));
            Assert.That(rig.Status(HindstungVenom)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(Kind(rig), Is.EqualTo((int)SerpentCombo.DeathRattle));
        });
    }

    // Before Viper's Bite (75) a coil gives only its buff; the venom and the Twin follow-ups come at 75,
    // the Rattling Coil at 82 and the Serpent Offerings at 90.
    [TestCase((byte)70, false, 0, 0)]
    [TestCase((byte)80, true, 0, 0)]
    [TestCase((byte)90, true, 1, 5)]
    [TestCase((byte)100, true, 1, 5)]
    public void VicewinderAndItsCoilGiveWhatTheirLevelUnlocks(byte level, bool twins, int coil, int offering)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(Vicewinder);
        rig.Press(HuntersCoil);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(HuntersInstinct), Is.True);
            Assert.That(rig.Has(HuntersVenom), Is.EqualTo(twins));
            Assert.That(rig.Gauge.Viper.SerpentComboState, Is.EqualTo(twins ? CoilTwins << 2 | TwoPresses : 0));
            Assert.That(rig.Gauge.Viper.RattlingCoilStacks, Is.EqualTo(coil));
            Assert.That(rig.Gauge.Viper.SerpentOffering, Is.EqualTo(offering));
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void ADenGivesItsVenomAndThreshesFromLevel80(byte level, bool threshes)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(Vicepit);
        rig.Press(HuntersDen);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(FellhuntersVenom), Is.EqualTo(threshes));
            Assert.That(rig.Gauge.Viper.SerpentComboState, Is.EqualTo(threshes ? DenTwins << 2 | TwoPresses : 0));
        });
    }

    // The third step follows either second step (the sheet names one), so the client's combo shows the
    // finisher, which Wrath's `ComboAction is HindstingStrike or ... BloodiedMaw` reads.
    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void AThirdStepAfterTheOtherSecondStepIsAComboFinisher(byte level)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(SteelFangs);
        rig.Press(SwiftskinsSting);
        rig.Press(HindstingStrike);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Client.ComboAction, Is.EqualTo(HindstingStrike));
            Assert.That(rig.Has(FlanksbaneVenom), Is.True);
        });
        rig.Press(SteelMaw);
        rig.Press(SwiftskinsBite);
        rig.Press(BloodiedMaw);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Client.ComboAction, Is.EqualTo(BloodiedMaw));
            Assert.That(rig.Has(GrimhuntersVenom), Is.True);
            Assert.That(Kind(rig), Is.EqualTo((int)SerpentCombo.LastLash));
        });
    }

    // One follow-up slot: the next weaponskill takes away an unused Death Rattle (RSR's VPR_Reborn holds
    // its GCDs for one, and its Writhing Snap "overwrites" them).
    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void TheNextWeaponskillEndsAnUnusedDeathRattle(byte level)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(SteelFangs);
        rig.Press(HuntersSting);
        rig.Press(FlankstingStrike);
        Assert.That(Kind(rig), Is.EqualTo((int)SerpentCombo.DeathRattle));
        rig.Press(SteelFangs);
        Assert.That(rig.Gauge.Viper.SerpentComboState, Is.EqualTo(0));
    }

    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void WrithingSnapEndsACoilsUnusedTwins(byte level)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(Vicewinder);
        rig.Press(HuntersCoil);
        Assert.That(Kind(rig), Is.EqualTo(CoilTwins));
        rig.Press(WrithingSnap);
        Assert.That(rig.Gauge.Viper.SerpentComboState, Is.EqualTo(0));
    }

    [TestCase((byte)85, 2)]
    [TestCase((byte)90, 3)]
    public void RattlingCoilHoldsTwoUntilLevel88(byte level, int max)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        for (var k = 0; k < 4; k++)
        {
            rig.Press(Vicewinder);
            rig.Press(HuntersCoil);
            rig.Press(SwiftskinsCoil);
        }
        Assert.That(rig.Gauge.Viper.RattlingCoilStacks, Is.EqualTo(max));
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void UncoiledFuryArmsItsTwinsFromLevel92(byte level, bool twins)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(SerpentsIre, after: 0.7f);
        rig.Press(UncoiledFury);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Viper.RattlingCoilStacks, Is.EqualTo(0));
            Assert.That(rig.Has(PoisedForTwinfang), Is.EqualTo(twins));
            Assert.That(rig.Gauge.Viper.SerpentComboState, Is.EqualTo(twins ? UncoiledTwins << 2 | TwoPresses : 0));
        });
    }

    [TestCase((byte)90, 4)]
    [TestCase((byte)100, 5)]
    public void ReawakenGrantsTheTributeItsLevelHolds(byte level, int tribute)
    {
        using var rig = new RotationRig(JobId.Viper, level);
        rig.Press(SerpentsIre, after: 0.7f);
        Assert.That(rig.Has(ReadyToReawaken), Is.True);
        rig.Press(Reawaken);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Viper.AnguineTribute, Is.EqualTo(tribute));
            Assert.That(rig.Has(Reawakened), Is.True);
            Assert.That(rig.Has(ReadyToReawaken), Is.False);
            Assert.That(rig.Gauge.Viper.ReawakenedTimer, Is.EqualTo(30000));
        });
    }

    // Without Ouroboros (96) the Fourth Generation ends Reawakened; without Serpent's Legacy (100) no
    // Generation arms a Legacy.
    [Test]
    public void AtLevel90TheFourthGenerationEndsReawakened()
    {
        using var rig = new RotationRig(JobId.Viper, 90);
        rig.Press(SerpentsIre, after: 0.7f);
        rig.Press(Reawaken);
        rig.Press(FirstGeneration);
        Assert.That(rig.Gauge.Viper.SerpentComboState, Is.EqualTo(0));
        rig.Press(SecondGeneration);
        rig.Press(ThirdGeneration);
        rig.Press(FourthGeneration);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Viper.AnguineTribute, Is.EqualTo(0));
            Assert.That(rig.Has(Reawakened), Is.False);
            Assert.That(rig.Gauge.Viper.ReawakenedTimer, Is.EqualTo(0));
            Assert.That(rig.Gauge.Viper.DreadCombo, Is.EqualTo((DreadCombo)0));
        });
    }

    [Test]
    public void AtLevel100EachGenerationArmsItsLegacyAndOuroborosEndsReawakened()
    {
        using var rig = new RotationRig(JobId.Viper, 100);
        rig.Press(SerpentsIre, after: 0.7f);
        rig.Press(Reawaken);
        rig.Press(FirstGeneration);
        Assert.That(Kind(rig), Is.EqualTo((int)SerpentCombo.FirstLegacy));
        rig.Press(SecondGeneration);
        rig.Press(ThirdGeneration);
        rig.Press(FourthGeneration);
        Assert.Multiple(() =>
        {
            Assert.That(Kind(rig), Is.EqualTo((int)SerpentCombo.FourthLegacy));
            Assert.That(rig.Gauge.Viper.AnguineTribute, Is.EqualTo(1));
            Assert.That(rig.Has(Reawakened), Is.True);
        });
        rig.Press(Ouroboros);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Viper.AnguineTribute, Is.EqualTo(0));
            Assert.That(rig.Has(Reawakened), Is.False);
            Assert.That(rig.Gauge.Viper.ReawakenedTimer, Is.EqualTo(0));
        });
    }

    [Test]
    public void ReawakenedRunningOutEmptiesTheTribute()
    {
        using var rig = new RotationRig(JobId.Viper, 100);
        rig.Press(SerpentsIre, after: 0.7f);
        rig.Press(Reawaken);
        rig.Press(FirstGeneration);
        rig.Wait(30f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Reawakened), Is.False);
            Assert.That(rig.Gauge.Viper.AnguineTribute, Is.EqualTo(0));
            Assert.That(rig.Gauge.Viper.ReawakenedTimer, Is.EqualTo(0));
            Assert.That(rig.Gauge.Viper.DreadCombo, Is.EqualTo((DreadCombo)0));
        });
    }
}

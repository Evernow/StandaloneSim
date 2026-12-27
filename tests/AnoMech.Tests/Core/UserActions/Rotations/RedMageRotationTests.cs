using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Red Mage at the ultimate sync levels: the PvE Dualcast, the mana imbalance, Acceleration's certain proc
// and what it makes instant at every level, Grand Impact sparing Dualcast, the finishers' procs and MP, and
// the party halves of Embolden and Magick Barrier.
public class RedMageRotationTests
{
    private const uint JoltII = 7524, JoltIII = 37004, Verthunder = 7505, Veraero = 7507, VerthunderIII = 25855, VeraeroIII = 25856;
    private const uint Verfire = 7510, Verflare = 7525, GrandImpact = 37006, Acceleration = 7518, Manafication = 7521;
    private const uint EnchantedRiposte = 7527, EnchantedZwerchhau = 7528, EnchantedRedoublement = 7529;
    private const uint Embolden = 7520, MagickBarrier = 25857;
    private const ushort Dualcast = 1249, PvpDualcast = 1393, VerfireReady = 1234, AccelerationStatus = 1238;
    private const ushort EmboldenSelf = 1239, EmboldenParty = 1297, MagickBarrierStatus = 2707;

    [TestCase((byte)70, JoltII)]
    [TestCase((byte)100, JoltIII)]
    public void AHardCastGrantsThePveDualcast(byte level, uint jolt)
    {
        using var rig = new RotationRig(JobId.RedMage, level);
        rig.Press(jolt);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Dualcast), Is.True);
            Assert.That(rig.Remaining(Dualcast), Is.EqualTo(15f).Within(0.1f));
            Assert.That(rig.Has(PvpDualcast), Is.False);
            Assert.That(rig.Status(Dualcast)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void DualcastMakesTheNextSpellInstantAndIsSpent()
    {
        using var rig = new RotationRig(JobId.RedMage, 90);
        rig.Press(JoltIII);
        var start = rig.Time;
        rig.Press(VerthunderIII, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Time - start, Is.LessThan(0.1f));
            Assert.That(rig.Gauge.RedMage.BlackMana, Is.EqualTo(2 + 6));
            Assert.That(rig.Has(Dualcast), Is.False);
        });
    }

    [Test]
    public void TheLowerManaGainsHalfWhenTheyAreMoreThanThirtyApart()
    {
        using var rig = new RotationRig(JobId.RedMage, 100);
        for (var i = 0; i < 6; i++) rig.Press(VeraeroIII);
        var white = rig.Gauge.RedMage.WhiteMana;
        rig.Press(JoltIII);
        Assert.Multiple(() =>
        {
            Assert.That(white, Is.EqualTo(36));
            Assert.That(rig.Gauge.RedMage.WhiteMana, Is.EqualTo(38));
            Assert.That(rig.Gauge.RedMage.BlackMana, Is.EqualTo(1));
        });
    }

    // Below 82 Acceleration works on Verthunder itself, and spares Dualcast as on the III forms.
    [Test]
    public void AtLevel70AcceleratedVerthunderProcsAndKeepsDualcast()
    {
        using var rig = new RotationRig(JobId.RedMage, 70);
        rig.Press(JoltII);
        rig.Press(Acceleration, after: 0.6f);
        rig.Press(Verthunder);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(VerfireReady), Is.True);
            Assert.That(rig.Has(AccelerationStatus), Is.False);
            Assert.That(rig.Has(Dualcast), Is.True);
        });
    }

    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void AcceleratedVerthunderIIIAlwaysProcs(byte level)
    {
        using var rig = new RotationRig(JobId.RedMage, level);
        var procs = 0;
        for (var i = 0; i < 8; i++)
        {
            rig.Press(Acceleration, after: 0.6f);
            rig.Press(VerthunderIII);
            if (rig.Has(VerfireReady)) procs++;
            rig.Press(Verfire);
        }
        Assert.That(procs, Is.EqualTo(8));
    }

    [Test]
    public void GrandImpactSparesDualcast()
    {
        using var rig = new RotationRig(JobId.RedMage, 100);
        rig.Press(JoltIII);
        rig.Press(Acceleration, after: 0.6f);
        rig.Press(GrandImpact);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Dualcast), Is.True);
            Assert.That(rig.Gauge.RedMage.WhiteMana, Is.EqualTo(2 + 3));
        });
    }

    // Any spell but the finisher throws the Mana Stacks away; weaponskills and abilities keep them.
    [TestCase(Verthunder, 0)]
    [TestCase(Acceleration, 1)]
    [TestCase(EnchantedZwerchhau, 2)]
    public void ASpellInTheMeleeComboLosesItsManaStacks(uint pressed, int left)
    {
        using var rig = new RotationRig(JobId.RedMage, 80);
        rig.Press(Manafication, after: 0.6f);
        rig.Press(EnchantedRiposte, after: 1.5f);
        Assert.That(rig.Gauge.RedMage.ManaStacks, Is.EqualTo(1));
        rig.Press(pressed, after: 5.5f);
        Assert.That(rig.Gauge.RedMage.ManaStacks, Is.EqualTo(left));
    }

    // Verflare procs Verfire Ready for certain when White Mana leads before its gain.
    [TestCase((byte)80)]
    [TestCase((byte)100)]
    public void VerflareProcsForCertainWhenWhiteLeads(byte level)
    {
        for (var run = 0; run < 6; run++)
        {
            using var rig = new RotationRig(JobId.RedMage, level);
            rig.Client.Cost = id => id == Verflare ? 400u : Natives.Data.Action(id) is { PrimaryCostType: 3 } row ? row.PrimaryCostValue * 100u : 0u;
            rig.Press(level < 82 ? Veraero : VeraeroIII);
            rig.Press(Manafication, after: 0.6f);
            rig.Press(EnchantedRiposte, after: 1.5f);
            rig.Press(EnchantedZwerchhau, after: 1.5f);
            rig.Press(EnchantedRedoublement, after: 2.2f);
            var stacks = rig.Gauge.RedMage.ManaStacks;
            var before = rig.Mana;
            rig.Press(Verflare, after: 0.05f);
            Assert.Multiple(() =>
            {
                Assert.That(stacks, Is.EqualTo(3));
                Assert.That(rig.Has(VerfireReady), Is.True);
                Assert.That(rig.Gauge.RedMage.ManaStacks, Is.EqualTo(0));
                Assert.That(rig.Gauge.RedMage.BlackMana, Is.EqualTo(11));
                Assert.That(rig.Mana, Is.EqualTo(before - 400));
            });
        }
    }

    [Test]
    public void EmboldenGivesThePartyItsOwnEmbolden()
    {
        using var rig = new RotationRig(JobId.RedMage, 90, party: true);
        rig.Press(Embolden, after: 0.6f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EmboldenSelf), Is.True);
            Assert.That(rig.Has(EmboldenParty), Is.False);
            Assert.That(rig.Others.Count(), Is.EqualTo(7));
            Assert.That(rig.Others.Select(m => m.FindStatus(EmboldenParty)?.ShownSource), Is.All.EqualTo(rig.Player.GameObjectId));
        });
    }

    [Test]
    public void MagickBarrierCoversThePlayerAndTheParty()
    {
        using var rig = new RotationRig(JobId.RedMage, 90, party: true);
        rig.Press(MagickBarrier, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(MagickBarrierStatus), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.Others.All(m => m.HasStatus(MagickBarrierStatus)), Is.True);
        });
    }
}

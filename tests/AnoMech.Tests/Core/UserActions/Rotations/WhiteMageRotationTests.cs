using System.Reflection;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What the healers' tests share: what the client is told about a party member, and the client's own
// questions (is this button usable now?) as the module answers them.
internal static class HealerView
{
    public static StatusSlot? Shown(SimCharacter member, ushort statusId) => member.Proxy?.FindStatus(statusId);

    public static bool ShowsFrom(RotationRig rig, SimCharacter member, ushort statusId)
        => Shown(member, statusId)?.SourceEntityId == rig.PlayerEntityId;

    private const uint RequirementNotMet = 572;

    // The module's answer to the client refusing the button: 0 lifts it, null leaves the client's.
    public static uint? Refusal(RotationRig rig, uint actionId)
    {
        var input = (ILocalPlayerInput)typeof(RotationRig).GetField("input", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(rig)!;
        return input.AdjustActionStatus?.Invoke(ActionType.Action, actionId, true, RequirementNotMet);
    }

    public static void SetMana(RotationRig rig, uint mana)
    {
        rig.Fake.BattleCharas.Player.Mana = mana;
        rig.Frame();
    }
}

public class WhiteMageRotationTests
{
    private const uint Cure = 120, CureII = 135, Raise = 125, AeroII = 132, Dia = 16532, MedicaII = 133, MedicaIII = 37010, Regen = 137;
    private const uint PresenceOfMind = 136, GlareIII = 25859, GlareIV = 37009, Assize = 3571, ThinAir = 7430, DivineBenison = 7432;
    private const uint PlenaryIndulgence = 7433, AfflatusSolace = 16531, Temperance = 16536, Aquaveil = 25861, Liturgy = 25862, LiturgyAgain = 28509;
    private const uint DivineCaress = 37011;
    private const ushort FreecureStatus = 155, PoMStatus = 157, SacredSight = 3879, ThinAirStatus = 1217, TemperanceStatus = 1872;
    private const ushort TemperanceAura = 1873, DivineGrace = 3881, LiturgyStatus = 2709, DivineCaressStatus = 3903, DivineAura = 3904;

    [TestCase((byte)70, AeroII, (ushort)144)]
    [TestCase((byte)80, Dia, (ushort)1871)]
    [TestCase((byte)90, Dia, (ushort)1871)]
    [TestCase((byte)100, Dia, (ushort)1871)]
    public void TheDotLandsOnTheEnemyFromThePlayer(byte level, uint dot, ushort status)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level);
        rig.Press(dot, after: 0.1f);
        var shown = rig.DummyStatus(status);
        Assert.Multiple(() =>
        {
            Assert.That(shown?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
            Assert.That(shown?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 0)]
    [TestCase((byte)90, 0)]
    [TestCase((byte)100, 3)]
    public void PresenceOfMindGrantsSacredSightFromLevel92(byte level, int stacks)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level);
        rig.Press(PresenceOfMind, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(PoMStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Stacks(SacredSight), Is.EqualTo(stacks));
        });
    }

    [Test]
    public void GlareIVSpendsOneSacredSight()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 100);
        rig.Press(PresenceOfMind, after: 0.1f);
        rig.Press(GlareIV);
        Assert.That(rig.Stacks(SacredSight), Is.EqualTo(2));
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void TemperanceGrantsDivineGraceOnlyAtLevel100(byte level, bool grace)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level);
        rig.Press(Temperance, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(TemperanceStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Has(DivineGrace), Is.EqualTo(grace));
        });
    }

    [Test]
    public void TemperanceShowsItsAuraOnThePartyWhileItLasts()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 80, party: true);
        rig.Press(Temperance, after: 0.5f);
        var during = rig.Others.All(m => HealerView.ShowsFrom(rig, m, TemperanceAura));
        rig.Wait(20f);
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.True);
            Assert.That(rig.Others.Any(m => HealerView.Shown(m, TemperanceAura) != null), Is.False);
        });
    }

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 1)]
    public void AfflatusSolaceNourishesTheBloodLilyFromLevel74(byte level, int bloodLily)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level);
        rig.Press(AfflatusSolace, target: (ulong)rig.Player.GameObjectId);
        Assert.That(rig.Gauge.WhiteMage.BloodLily, Is.EqualTo(bloodLily));
    }

    [Test]
    public void TheLilyFillsOnlyInCombat()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 70);
        rig.Wait(21f);
        var outOfCombat = rig.Gauge.WhiteMage.Lily;
        rig.Game.World.Party.SetInCombat(true);
        rig.Wait(20.5f);
        Assert.Multiple(() =>
        {
            Assert.That(outOfCombat, Is.EqualTo(0));
            Assert.That(rig.Gauge.WhiteMage.Lily, Is.EqualTo(1));
            Assert.That(rig.Gauge.WhiteMage.LilyTimer, Is.InRange(300, 700));
        });
    }

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void ThinAirMakesTheNextSpellFree(byte level)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level);
        rig.Press(ThinAir, after: 0.1f);
        var thinAir = rig.Remaining(ThinAirStatus);
        rig.Press(Raise, target: (ulong)rig.Player.GameObjectId, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(thinAir, Is.EqualTo(12f).Within(0.2f));
            Assert.That(rig.Mana, Is.EqualTo(10000));
            Assert.That(rig.Has(ThinAirStatus), Is.False);
        });
    }

    [Test]
    public void ThinAirIsKeptByAnActionWithNoMpCost()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 90);
        rig.Press(ThinAir, after: 0.1f);
        rig.Press(AfflatusSolace, target: (ulong)rig.Player.GameObjectId);
        rig.Press(PresenceOfMind, after: 0.1f);
        Assert.That(rig.Has(ThinAirStatus), Is.True);
    }

    // At 300 MP a free Regen (400) leaves the 300: nothing comes back that wasn't there.
    [Test]
    public void ThinAirAtLowMpKeepsWhatThePlayerHad()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 90);
        HealerView.SetMana(rig, 300);
        rig.Press(ThinAir, after: 0.1f);
        rig.Press(Regen, target: (ulong)rig.Player.GameObjectId, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(300));
    }

    // When the client's own cost already reads 0 under Thin Air, nothing is given back.
    [Test]
    public void ThinAirGivesNothingBackWhenTheClientChargedNothing()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 90);
        rig.Press(Regen, target: (ulong)rig.Player.GameObjectId, after: 0f);
        rig.Press(ThinAir, after: 0.1f);
        rig.Client.Cost = _ => 0;
        rig.Press(Regen, target: (ulong)rig.Player.GameObjectId, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(10000 - 400));
    }

    [Test]
    public void FreecureMakesCureIIFreeAndSparesThinAir()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 70);
        rig.Press(ThinAir, after: 0.1f);
        rig.Player.AddStatus(FreecureStatus, 15f);
        rig.Press(CureII, target: (ulong)rig.Player.GameObjectId, after: 0f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Mana, Is.EqualTo(10000));
            Assert.That(rig.Has(FreecureStatus), Is.False);
            Assert.That(rig.Has(ThinAirStatus), Is.True);
        });
    }

    [Test]
    public void CureCanGrantFreecure()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 70);
        for (var i = 0; i < 60 && !rig.Has(FreecureStatus); i++)
            rig.Press(Cure, target: (ulong)rig.Player.GameObjectId);
        Assert.That(rig.Remaining(FreecureStatus), Is.GreaterThan(10f));
    }

    [Test]
    public void AssizeRestoresFivePercentOfMaxMp()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 70);
        rig.Press(Raise, target: (ulong)rig.Player.GameObjectId, after: 0f);
        var spent = rig.Mana;
        rig.Press(Assize, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(spent + 500));
    }

    [TestCase((byte)90, MedicaII, (ushort)150)]
    [TestCase((byte)100, MedicaIII, (ushort)3880)]
    public void MedicaRegenReachesTheParty(byte level, uint medica, ushort regen)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level, party: true);
        rig.Press(medica);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, regen)), Is.True);
            Assert.That(rig.Status(regen)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [TestCase(Regen, (ushort)158, 18f)]
    [TestCase(DivineBenison, (ushort)1218, 15f)]
    [TestCase(Aquaveil, (ushort)2708, 8f)]
    public void ASingleTargetBuffLandsOnThePartyMemberChosen(uint action, ushort status, float seconds)
    {
        using var rig = new RotationRig(JobId.WhiteMage, 90, party: true);
        var other = rig.Others.First();
        rig.Press(action, target: (ulong)other.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(HealerView.Shown(other, status)?.RemainingTime, Is.EqualTo(seconds).Within(0.2f));
            Assert.That(HealerView.ShowsFrom(rig, other, status), Is.True);
            Assert.That(rig.Has(status), Is.False);
        });
    }

    [Test]
    public void PlenaryIndulgenceGrantsConfessionToTheParty()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 70, party: true);
        rig.Press(PlenaryIndulgence, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(1219), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, 1219)), Is.True);
        });
    }

    [Test]
    public void LiturgyOfTheBellBecomesItsSecondPressWhileTheBellStands()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 90);
        rig.Press(Liturgy, after: 0.1f);
        var stacks = rig.Stacks(LiturgyStatus);
        var lifted = HealerView.Refusal(rig, LiturgyAgain);
        rig.Press(Liturgy, after: 1.1f);
        Assert.Multiple(() =>
        {
            Assert.That(stacks, Is.EqualTo(5));
            Assert.That(lifted, Is.EqualTo(0u));
            Assert.That(rig.Has(LiturgyStatus), Is.False);
            Assert.That(HealerView.Refusal(rig, LiturgyAgain), Is.Null);
        });
    }

    [Test]
    public void DivineCaressLeavesDivineAuraWhenItsBarrierEnds()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 100, party: true);
        rig.Press(Temperance, after: 0.1f);
        rig.Press(DivineCaress, after: 0.1f);
        var barrier = rig.Remaining(DivineCaressStatus);
        var partyBarrier = rig.Others.All(m => HealerView.ShowsFrom(rig, m, DivineCaressStatus));
        rig.Wait(10.1f);
        Assert.Multiple(() =>
        {
            Assert.That(barrier, Is.EqualTo(10f).Within(0.2f));
            Assert.That(partyBarrier, Is.True);
            Assert.That(rig.Has(DivineGrace), Is.False);
            Assert.That(rig.Has(DivineCaressStatus), Is.False);
            Assert.That(rig.Remaining(DivineAura), Is.EqualTo(15f).Within(0.5f));
            Assert.That(rig.Others.All(m => HealerView.ShowsFrom(rig, m, DivineAura)), Is.True);
        });
    }
}

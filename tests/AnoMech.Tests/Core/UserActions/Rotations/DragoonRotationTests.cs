using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Dragoon at the ultimate sync levels: Life of the Dragon on the gauge, the trait-gated Draconian Fire,
// Firstminds' Focus, Dragon's Flight and Starcross Ready, the Chaos Thrust DoT and Battle Litany's reach.
public class DragoonRotationTests
{
    private const uint TrueThrust = 75, VorpalThrust = 78, FullThrust = 84, Disembowel = 87, ChaosThrust = 88;
    private const uint FangAndClaw = 3554, WheelingThrust = 3556, Drakesbane = 36952, RaidenThrust = 16479;
    private const uint LanceBarrage = 36954, SpiralBlow = 36955, HeavensThrust = 25771, ChaoticSpring = 25772;
    private const uint DoomSpike = 86, SonicThrust = 7397, CoerthanTorment = 16477, DraconianFury = 25770;
    private const uint PiercingTalon = 90, Geirskogul = 3555, Nastrond = 7400, Stardiver = 16480, Starcross = 36956;
    private const uint DragonfireDive = 96, BattleLitany = 3557, WyrmwindThrust = 25773;
    private const ushort DraconianFire = 1863, PowerSurge = 2720, ChaosThrustDot = 118, ChaoticSpringDot = 2719;
    private const ushort NastrondReady = 3844, DragonsFlight = 3845, StarcrossReady = 3846, BattleLitanyStatus = 786;
    private const ushort PvpLifeOfTheDragon = 3177;

    [TestCase((byte)70)]
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void GeirskogulStartsLifeOfTheDragonOnTheGauge(byte level)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(Geirskogul, after: 1f);
        var during = rig.Gauge.Dragoon;
        var nastrondReady = rig.Remaining(NastrondReady);
        var pvpStatus = rig.Has(PvpLifeOfTheDragon);
        rig.Wait(19.2f);
        var ended = rig.Gauge.Dragoon;
        Assert.Multiple(() =>
        {
            Assert.That(during.LotdState, Is.EqualTo(2));
            Assert.That(during.LotdTimer, Is.EqualTo(19000).Within(100));
            Assert.That(nastrondReady, Is.EqualTo(20f).Within(0.2f));
            Assert.That(pvpStatus, Is.False);
            Assert.That(ended.LotdState, Is.EqualTo(0));
            Assert.That(ended.LotdTimer, Is.EqualTo(0));
        });
    }

    [Test]
    public void NastrondSpendsItsReady()
    {
        using var rig = new RotationRig(JobId.Dragoon, 90);
        rig.Press(Geirskogul, after: 0.6f);
        rig.Press(Nastrond, after: 0.1f);
        Assert.That(rig.Has(NastrondReady), Is.False);
    }

    // "Effect ends when Life of the Dragon expires."
    [Test]
    public void StarcrossReadyEndsWithLifeOfTheDragon()
    {
        using var rig = new RotationRig(JobId.Dragoon, 100);
        rig.Press(Geirskogul, after: 10f);
        rig.Press(Stardiver, after: 0.1f);
        var ready = rig.Remaining(StarcrossReady);
        rig.Wait(10f);
        Assert.Multiple(() =>
        {
            Assert.That(ready, Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Gauge.Dragoon.LotdState, Is.EqualTo(0));
            Assert.That(rig.Has(StarcrossReady), Is.False);
        });
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void StardiverGrantsStarcrossReadyOnlyAtLevel100(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(Geirskogul, after: 0.6f);
        rig.Press(Stardiver, after: 0.1f);
        Assert.That(rig.Has(StarcrossReady), Is.EqualTo(ready));
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void DragonfireDiveGrantsDragonsFlightFromLevel92(byte level, bool flight)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(DragonfireDive, after: 0.1f);
        Assert.That(rig.Has(DragonsFlight), Is.EqualTo(flight));
    }

    // Lance Mastery (76): Drakesbane after Fang and Claw or Wheeling Thrust grants Draconian Fire.
    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    [TestCase((byte)90, true)]
    public void DrakesbaneGrantsDraconianFireFromLevel76(byte level, bool fire)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(TrueThrust);
        rig.Press(VorpalThrust);
        rig.Press(level >= 86 ? HeavensThrust : FullThrust);
        rig.Press(FangAndClaw);
        rig.Press(Drakesbane);
        var afterFang = rig.Has(DraconianFire);
        rig.Press(level >= 76 ? RaidenThrust : TrueThrust);
        rig.Press(Disembowel);
        rig.Press(level >= 86 ? ChaoticSpring : ChaosThrust);
        rig.Press(WheelingThrust);
        rig.Press(Drakesbane);
        Assert.Multiple(() =>
        {
            Assert.That(afterFang, Is.EqualTo(fire));
            Assert.That(rig.Has(DraconianFire), Is.EqualTo(fire));
            Assert.That(rig.Client.ComboAction, Is.EqualTo(Drakesbane));
        });
    }

    // Enhanced Coerthan Torment (82).
    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void CoerthanTormentGrantsDraconianFireFromLevel82(byte level, bool fire)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(DoomSpike);
        rig.Press(SonicThrust);
        rig.Press(CoerthanTorment);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(DraconianFire), Is.EqualTo(fire));
            Assert.That(rig.Has(PowerSurge), Is.True);
        });
    }

    // Lance Mastery III (90): Raiden Thrust and Draconian Fury each sharpen a Focus.
    [TestCase((byte)80, 0)]
    [TestCase((byte)90, 2)]
    [TestCase((byte)100, 2)]
    public void RaidenThrustAndDraconianFurySharpenFocusFromLevel90(byte level, int focus)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(RaidenThrust);
        rig.Press(DraconianFury);
        Assert.That(rig.Gauge.Dragoon.FirstmindsFocusCount, Is.EqualTo(focus));
    }

    // "Effect of Draconian Fire ends upon execution of any melee weaponskill": not Piercing Talon.
    [Test]
    public void DraconianFireEndsOnAMeleeWeaponskillOnly()
    {
        using var rig = new RotationRig(JobId.Dragoon, 80);
        rig.Press(TrueThrust);
        rig.Press(VorpalThrust);
        rig.Press(FullThrust);
        rig.Press(FangAndClaw);
        rig.Press(Drakesbane);
        rig.Press(PiercingTalon);
        var afterTalon = rig.Has(DraconianFire);
        rig.Press(VorpalThrust);
        Assert.Multiple(() =>
        {
            Assert.That(afterTalon, Is.True);
            Assert.That(rig.Has(DraconianFire), Is.False);
        });
    }

    [TestCase((byte)80, ChaosThrust, ChaosThrustDot)]
    [TestCase((byte)90, ChaoticSpring, ChaoticSpringDot)]
    public void TheChaosComboPutsItsDotOnTheTarget(byte level, uint chaos, ushort dot)
    {
        using var rig = new RotationRig(JobId.Dragoon, level);
        rig.Press(TrueThrust);
        rig.Press(Disembowel);
        rig.Press(chaos, after: 0.1f);
        var status = rig.DummyStatus(dot);
        Assert.Multiple(() =>
        {
            Assert.That(status?.RemainingTime, Is.EqualTo(24f).Within(0.2f));
            Assert.That(status?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void ChaosThrustOutOfComboLeavesNoDot()
    {
        using var rig = new RotationRig(JobId.Dragoon, 80);
        rig.Press(ChaosThrust, after: 0.1f);
        Assert.That(rig.DummyStatus(ChaosThrustDot), Is.Null);
    }

    [Test]
    public void BattleLitanyReachesTheParty()
    {
        using var rig = new RotationRig(JobId.Dragoon, 90, party: true);
        rig.Press(BattleLitany, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(BattleLitanyStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Others.Select(m => m.Proxy?.FindStatus(BattleLitanyStatus)?.SourceEntityId), Has.All.EqualTo(rig.PlayerEntityId));
        });
    }

    // The level-100 single-target loop: both halves of the combo, Draconian Fire into Raiden Thrust, and the
    // two Focus spent on Wyrmwind Thrust.
    [Test]
    public void Level100ComboLoopFillsAndSpendsFocus()
    {
        using var rig = new RotationRig(JobId.Dragoon, 100);
        rig.Press(TrueThrust);
        rig.Press(SpiralBlow);
        rig.Press(ChaoticSpring);
        rig.Press(WheelingThrust);
        rig.Press(Drakesbane);
        rig.Press(RaidenThrust);
        var fireSpent = !rig.Has(DraconianFire);
        rig.Press(LanceBarrage);
        rig.Press(HeavensThrust);
        rig.Press(FangAndClaw);
        rig.Press(Drakesbane);
        rig.Press(RaidenThrust);
        var focus = rig.Gauge.Dragoon.FirstmindsFocusCount;
        rig.Press(WyrmwindThrust, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(PowerSurge), Is.GreaterThan(0f));
            Assert.That(rig.DummyStatus(ChaoticSpringDot)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(fireSpent, Is.True);
            Assert.That(focus, Is.EqualTo(2));
            Assert.That(rig.Gauge.Dragoon.FirstmindsFocusCount, Is.EqualTo(0));
            Assert.That(rig.Client.ComboAction, Is.EqualTo(RaidenThrust));
        });
    }
}

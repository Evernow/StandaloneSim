using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// What every job's presses share: MP, who the client is told applied a status, role actions, the
// animation lock and the linear combo.
public class SharedRotationTests
{
    private const uint Fire = 141, Sleep = 25880, LucidDreaming = 7562, Rampart = 7531, Reprisal = 7535, TrueNorth = 7546;
    private const uint StormsEye = 45, HeavySwing = 31, Maim = 37;
    private const uint KeenEdge = 16137, GnashingFang = 16146;
    private const uint Hakaze = 7477, Jinpu = 7478, Gyofu = 36963;
    private const uint WheelingThrust = 3556, Drakesbane = 36952;
    private const uint SteelFangs = 34606, HuntersSting = 34608, HindstingStrike = 34612;
    private const ushort SurgingTempest = 2677, ReprisalStatus = 1193, TrueNorthStatus = 1250, LucidStatus = 1204;

    [Test]
    public void ASpellSpendsItsMpWhenItsCastEnds()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Press(Fire, after: 0f);
        Assert.That(rig.Mana, Is.EqualTo(10000 - 800));
    }

    [Test]
    public void MpComesBackEachRegenTick()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Press(Sleep, after: 0f);
        rig.Wait(3f);
        Assert.That(rig.Mana, Is.EqualTo(10000 - 800 + ManaRegen.OutOfCombat));
    }

    [Test]
    public void LucidDreamingAddsToEveryTickWhileItLasts()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Sleep, after: 0f);
        var spent = rig.Mana;
        rig.Press(LucidDreaming, after: 0f);
        rig.Wait(3f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(LucidStatus), Is.True);
            Assert.That(rig.Mana, Is.EqualTo(spent + ManaRegen.InCombat + 550));
        });
    }

    [Test]
    public void TheClientIsToldThePlayerAppliedTheirOwnBuff()
    {
        using var rig = new RotationRig(JobId.Warrior, 100);
        rig.Press(HeavySwing);
        rig.Press(Maim);
        rig.Press(StormsEye);
        Assert.That(rig.Status(SurgingTempest)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
    }

    [TestCase((byte)70, 10f)]
    [TestCase((byte)90, 10f)]
    [TestCase((byte)100, 15f)]
    public void ReprisalLastsLongerFromLevel98(byte level, float seconds)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        rig.Press(Reprisal, after: 0f);
        rig.Wait(0.1f);
        var reprisal = rig.DummyStatus(ReprisalStatus);
        Assert.Multiple(() =>
        {
            Assert.That(reprisal?.RemainingTime, Is.EqualTo(seconds).Within(0.2f));
            Assert.That(reprisal?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void TrueNorthShowsItsStatus()
    {
        using var rig = new RotationRig(JobId.Dragoon, 100);
        rig.Press(TrueNorth, after: 0.1f);
        Assert.That(rig.Remaining(TrueNorthStatus), Is.EqualTo(10f).Within(0.2f));
    }

    [Test]
    public void AnInstantLocksForLongerThanTheEndOfAHardCast()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        var locks = new List<float>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => locks.Add(e.AnimationLock);
        rig.Press(Fire);
        rig.Press(LucidDreaming);
        Assert.That(locks, Is.EqualTo(new[] { ActionEffectHandler.CastLock, ActionEffectHandler.InstantLock }));
    }

    [Test]
    public void ARouteKeepsTheLinearComboGoing()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        rig.Press(KeenEdge);
        rig.Press(GnashingFang);
        Assert.That(rig.Client.ComboAction, Is.EqualTo(KeenEdge));
    }

    // A combo plugin replacing the Hakaze button must not stop Gyofu leading into Jinpu.
    [Test]
    public void ALevelFormCombosAsItsBaseWhateverAPluginMadeOfTheButton()
    {
        using var rig = new RotationRig(JobId.Samurai, 100);
        rig.Client.Adjust = id => id == Hakaze ? Jinpu : id;
        rig.Press(Gyofu);
        rig.Press(Jinpu);
        Assert.That(rig.Client.ComboAction, Is.EqualTo(Jinpu));
    }

    [Test]
    public void DrakesbaneFollowsWheelingThrust()
    {
        using var rig = new RotationRig(JobId.Dragoon, 100);
        rig.Client.ComboAction = WheelingThrust;
        rig.Client.ComboTimer = 30f;
        rig.Press(Drakesbane);
        Assert.That(rig.Client.ComboAction, Is.EqualTo(Drakesbane));
    }

    // The sheet chains Hindsting Strike from Swiftskin's Sting only; its venom can make it the step after
    // Hunter's Sting too.
    [Test]
    public void ViperFinishesTheComboFromEitherSecondStep()
    {
        using var rig = new RotationRig(JobId.Viper, 100);
        rig.Client.ComboAction = HuntersSting;
        rig.Client.ComboTimer = 30f;
        rig.Press(HindstingStrike);
        Assert.That(rig.Client.ComboAction, Is.EqualTo(HindstingStrike));
    }

    // Its follow-ups are swapped-in forms the sheet doesn't list as player actions.
    [Test]
    public void SteelFangsStartsTheCombo()
    {
        using var rig = new RotationRig(JobId.Viper, 100);
        rig.Press(SteelFangs);
        Assert.That(rig.Client.ComboAction, Is.EqualTo(SteelFangs));
    }
}

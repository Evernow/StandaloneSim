using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// What rotation plugins read off the client that the server's answers set: the animation lock a
// weave waits out, and the MP a regen tick gives back.
public class PluginParityTests
{
    private const uint HighJump = 16478, Stardiver = 16480, Ten = 2259, Chi = 2261, LandWaker = 4240, Meteor = 205, ShieldWall = 197;
    private const uint WorldSwallower = 34866, Sleep = 25880, Fire = 141;
    private const uint MeikyoShisui = 7499, Jinpu = 7478, Gekko = 7481, Kasha = 7482, KeenEdge = 16137, BrutalShell = 16139;
    private const uint SpinningEdge = 2240, Ninjutsu = 2260, FumaShuriken = 2265, Hide = 2245;
    private const ushort Meikyo = 1233, Hidden = 614;

    private static List<(uint ActionId, float Lock)> Locks(RotationRig rig)
    {
        var locks = new List<(uint, float)>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => locks.Add((e.ActionId, e.AnimationLock));
        return locks;
    }

    [TestCase(HighJump, 0.8f)]
    [TestCase(Stardiver, 1.5f)]
    public void AJumpHoldsThePlayerLongerThanAnInstant(uint jump, float seconds)
    {
        using var rig = new RotationRig(JobId.Dragoon, 100);
        var locks = Locks(rig);
        rig.Press(jump, after: 2f);
        Assert.That(locks, Is.EqualTo(new[] { (jump, seconds) }));
    }

    [Test]
    public void AMudraHoldsThePlayerLessThanAnInstant()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        var locks = Locks(rig);
        rig.Press(Ten, after: 0.5f);
        rig.Press(Chi, after: 0.5f);
        Assert.That(locks.Select(l => l.Lock), Is.EqualTo(new[] { 0.35f, 0.35f }));
    }

    [TestCase(JobId.Warrior, LandWaker, 3.86f)]
    [TestCase(JobId.Warrior, ShieldWall, 1.93f)]
    [TestCase(JobId.BlackMage, Meteor, 8.1f)]
    [TestCase(JobId.Viper, WorldSwallower, 3.7f)]
    public void ALimitBreakHoldsThePlayerThroughItsAnimation(JobId job, uint limitBreak, float seconds)
    {
        using var rig = new RotationRig(job, 100);
        var locks = Locks(rig);
        rig.Press(limitBreak, after: 0f);
        rig.Wait(0.1f);
        Assert.That(locks.Where(l => l.ActionId == limitBreak).Select(l => l.Lock), Is.EqualTo(new[] { seconds }));
    }

    [Test]
    public void AnOrdinarySpellStillLocksAsAnyCast()
    {
        using var rig = new RotationRig(JobId.BlackMage, 100);
        var locks = Locks(rig);
        rig.Press(Fire);
        Assert.That(locks, Is.EqualTo(new[] { (Fire, ActionEffectHandler.CastLock) }));
    }

    // Piety above the level's base, as a healer's gear gives it, adds to every in-combat tick.
    [TestCase((byte)70, 500, 34)]
    [TestCase((byte)80, 600, 30)]
    [TestCase((byte)90, 800, 32)]
    [TestCase((byte)100, 1000, 30)]
    [TestCase((byte)100, 440, 0)]
    public void PietyAddsToTheRegenTickInCombat(byte level, int piety, int bonus)
    {
        using var rig = new RotationRig(JobId.WhiteMage, level);
        rig.Client.Piety = piety;
        rig.Game.World.Party.SetInCombat(true);
        rig.Press(Sleep, after: 0f);
        var spent = rig.Mana;
        rig.Wait(3f);
        Assert.That(rig.Mana, Is.EqualTo(spent + ManaRegen.InCombat + bonus));
    }

    // Meikyo Shisui: a step without its prerequisite still counts as a combo hit, so the client's
    // combo moves on to it; the last stack too, which the press spends.
    [Test]
    public void UnderMeikyoAStepOutOfOrderMovesTheCombo()
    {
        using var rig = new RotationRig(JobId.Samurai, 100);
        rig.Press(MeikyoShisui, after: 0.6f);
        rig.Press(Jinpu);
        var afterFirst = rig.Client.ComboAction;
        rig.Press(Gekko);
        rig.Press(Jinpu);
        Assert.Multiple(() =>
        {
            Assert.That(afterFirst, Is.EqualTo(Jinpu));
            Assert.That(rig.Has(Meikyo), Is.False);
            Assert.That(rig.Client.ComboAction, Is.EqualTo(Jinpu));
            Assert.That(rig.Client.ComboTimer, Is.GreaterThan(0f));
        });
    }

    [Test]
    public void WithoutMeikyoAStepOutOfOrderBreaksTheCombo()
    {
        using var rig = new RotationRig(JobId.Samurai, 100);
        rig.Press(Jinpu);
        Assert.That(rig.Client.ComboTimer, Is.EqualTo(0f));
    }

    // The client reads only the marker's value and source flag; retail leaves the rest zero.
    [Test]
    public void AComboMarkerCarriesOnlyItsActionAndTheSourceFlag()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        var markers = new List<ActionEffectEntry>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e =>
            markers.AddRange((e.Targets ?? []).SelectMany(t => t.Effects ?? []).Where(x => x.Type == 0x1B));
        rig.Press(KeenEdge);
        rig.Press(BrutalShell);
        Assert.That(markers, Is.EqualTo(new[]
        {
            new ActionEffectEntry(0x1B, 0, 0, 0, 0, 0x80, (ushort)KeenEdge),
            new ActionEffectEntry(0x1B, 0, 0, 0, 0, 0x80, (ushort)BrutalShell),
        }));
    }

    // A plugin putting Ninjutsu on another button asks the client for its form (OriginalHook), which
    // the client decodes from the Mudra param the module sent.
    [Test]
    public void APluginsNinjutsuOnAnotherButtonIsTheClientsJutsu()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        var executed = new List<uint>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => executed.Add(e.ActionId);
        rig.Client.Adjust = id => rig.Client.Native(id == SpinningEdge ? Ninjutsu : id);
        rig.Press(Ten, after: 0.5f);
        rig.Press(SpinningEdge, after: 1.5f);
        Assert.That(executed.Last(), Is.EqualTo(FumaShuriken));
    }

    // /statusoff, or a plugin's ExecuteStatusOff, ends the status as the server would.
    [Test]
    public void StatusOffEndsThePlayersStatus()
    {
        using var rig = new RotationRig(JobId.Ninja, 100);
        rig.Press(Hide, after: 1f);
        var hidden = rig.Has(Hidden);
        var sent = rig.StatusOff(Hidden);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(hidden && sent, Is.True);
            Assert.That(rig.Has(Hidden), Is.False);
            Assert.That(rig.Player.HasStatus(Hidden), Is.False);
        });
    }
}

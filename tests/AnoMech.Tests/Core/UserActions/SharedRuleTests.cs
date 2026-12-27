using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Rules every job shares, read off the hit list and the status bar the client shows: the combo marker, several
// strikes of one press, the bonus percent, what an immune enemy still gives, and the strength a status carries.
public class SharedRuleTests
{
    private const byte DamageType = 0x03, Marker = 0x1B;
    private const ushort Invincibility = 775;

    private static ActionEffectData Played(RotationRig rig, uint action, bool onSelf = false)
    {
        ActionEffectData? seen = null;
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => seen = e.ActionId == action ? e : seen;
        rig.Press(action, target: onSelf ? (ulong)rig.Player.GameObjectId : null, after: 0.3f);
        return seen ?? throw new InvalidOperationException($"{action} never played.");
    }

    private static List<ActionEffectEntry> Entries(ActionEffectData effect, byte type)
        => (effect.Targets ?? []).SelectMany(t => t.Effects ?? []).Where(e => e.Type == type).ToList();

    private static void Continue(RotationRig rig, uint from)
    {
        rig.Client.ComboAction = from;
        rig.Client.ComboTimer = 30f;
    }

    // The client goes on from the action the marker names: the heated shots' and enchanted swings' own base
    // action, and an ability's too, which ends the combo.
    [TestCase(JobId.Machinist, 7411u, 0u, 2866u)]      // Heated Split Shot
    [TestCase(JobId.Machinist, 7412u, 2866u, 2868u)]   // Heated Slug Shot
    [TestCase(JobId.Machinist, 7413u, 2868u, 2873u)]   // Heated Clean Shot
    [TestCase(JobId.RedMage, 7527u, 0u, 7504u)]        // Enchanted Riposte
    [TestCase(JobId.RedMage, 7528u, 7504u, 7512u)]     // Enchanted Zwerchhau
    [TestCase(JobId.RedMage, 7521u, 7504u, 7521u)]     // Manafication
    [TestCase(JobId.Bard, 3558u, 0u, 3558u)]           // Empyreal Arrow
    [TestCase(JobId.Warrior, 31u, 0u, 31u)]            // Heavy Swing
    public void TheMarkerNamesWhatTheComboGoesOnFrom(JobId job, uint action, uint after, uint named)
    {
        using var rig = new RotationRig(job, 100);
        if (after != 0) Continue(rig, after);
        Assert.That(Entries(Played(rig, action, onSelf: action == 7521), Marker).Select(e => (uint)e.Value), Is.EqualTo(new[] { named }));
    }

    [TestCase(JobId.Ninja, 3566u, (ushort)0, 3)]       // Dream Within a Dream
    [TestCase(JobId.Bard, 7409u, (ushort)128, 3)]      // Refulgent Arrow under Barrage
    [TestCase(JobId.Bard, 7409u, (ushort)3861, 1)]     // and without
    public void EveryStrikeShowsItsOwnNumber(JobId job, uint action, ushort under, int strikes)
    {
        using var rig = new RotationRig(job, 80);
        if (under != 0) rig.Player.AddStatus(under, 30f);
        Assert.That(Entries(Played(rig, action), DamageType), Has.Count.EqualTo(strikes));
    }

    // "+N%" is the combo's and the position's, on every enemy hit, and never a status's.
    [Test]
    public void TheBonusPercentIsTheCombosOnEveryEnemy()
    {
        const uint overpower = 41, mythrilTempest = 16462, holySpirit = 7384;
        const ushort divineMight = 2673;
        using var warrior = new RotationRig(JobId.Warrior, 100);
        warrior.Game.World.SpawnEnemy(new EnemySpawnConfig(8722, Targetable: true, Placement: new Placement(new Vector3(1.5f, 0f, 2f), 0f)));
        warrior.Frame();
        Continue(warrior, overpower);
        var tempest = Entries(Played(warrior, mythrilTempest), DamageType);
        Assert.That(tempest, Has.Count.EqualTo(2));
        Assert.That(tempest.Select(e => e.Param2), Is.All.GreaterThan(0));

        using var paladin = new RotationRig(JobId.Paladin, 100);
        paladin.Player.AddStatus(divineMight, 30f);
        Assert.That(Entries(Played(paladin, holySpirit), DamageType).Select(e => e.Param2), Is.EqualTo(new byte[] { 0 }));
    }

    // What a press makes ready even when its enemy can't be damaged.
    [TestCase(JobId.Paladin, (byte)80, 16460u, (ushort)3827)]        // Atonement: Supplication Ready
    [TestCase(JobId.Paladin, (byte)80, 36918u, (ushort)3828)]        // Supplication: Sepulchre Ready
    [TestCase(JobId.Paladin, (byte)80, 7383u, (ushort)1368)]         // Requiescat
    [TestCase(JobId.Paladin, (byte)100, 25750u, (ushort)3831)]       // Blade of Valor: Blade of Honor Ready
    [TestCase(JobId.Warrior, (byte)100, 25753u, (ushort)3834)]       // Primal Rend: Primal Ruination Ready
    [TestCase(JobId.Machinist, (byte)100, 25788u, (ushort)3865)]     // Chain Saw: Excavator Ready
    [TestCase(JobId.Dragoon, (byte)100, 96u, (ushort)3845)]          // Dragonfire Dive: Dragon's Flight
    [TestCase(JobId.Dragoon, (byte)100, 16480u, (ushort)3846)]       // Stardiver: Starcross Ready
    [TestCase(JobId.Reaper, (byte)90, 24385u, (ushort)3905)]         // Plentiful Harvest: Ideal Host
    [TestCase(JobId.Ninja, (byte)100, 36957u, (ushort)3850)]         // Dokumori: Higi
    [TestCase(JobId.Summoner, (byte)90, 25824u, (ushort)2853)]       // Topaz Rite: Titan's Favor
    [TestCase(JobId.Summoner, (byte)100, 25835u, (ushort)4403)]      // Crimson Cyclone: Crimson Strike Ready
    [TestCase(JobId.Summoner, (byte)100, 25838u, (ushort)2724)]      // Summon Ifrit II: Ifrit's Favor
    [TestCase(JobId.Summoner, (byte)100, 25840u, (ushort)2725)]      // Summon Garuda II: Garuda's Favor
    [TestCase(JobId.Summoner, (byte)100, 36992u, (ushort)3874)]      // Summon Solar Bahamut: Refulgent Lux
    [TestCase(JobId.Scholar, (byte)100, 7436u, (ushort)3882)]        // Chain Stratagem: Impact Imminent
    public void AnImmuneEnemyStillGivesWhatThePressMakesReady(JobId job, byte level, uint action, ushort ready)
    {
        using var rig = new RotationRig(job, level);
        rig.Dummy.AddStatus(Invincibility);
        rig.Frame();
        var effect = Played(rig, action);
        Assert.Multiple(() =>
        {
            Assert.That(Entries(effect, DamageType), Is.Empty);
            Assert.That(rig.Has(ready), Is.True);
        });
    }

    // The client reads the strength of these off the status itself: a speed, a percent, a cost.
    [TestCase(JobId.WhiteMage, (byte)100, 7430u, (ushort)1217, -100)]    // Thin Air
    [TestCase(JobId.WhiteMage, (byte)100, 7433u, (ushort)1219, -10)]     // Plenary Indulgence
    [TestCase(JobId.Astrologian, (byte)100, 3606u, (ushort)841, -25)]    // Lightspeed
    [TestCase(JobId.Scholar, (byte)100, 25868u, (ushort)2712, 30)]       // Expedience
    [TestCase(JobId.Pictomancer, (byte)100, 34684u, (ushort)3684, 30)]   // Smudge
    [TestCase(JobId.Bard, (byte)100, 7557u, (ushort)1199, 20)]           // Peloton
    [TestCase(JobId.Samurai, (byte)80, 7498u, (ushort)1232, 10)]         // Third Eye
    [TestCase(JobId.Warrior, (byte)100, 25751u, (ushort)2678, 400)]      // Bloodwhetting
    [TestCase(JobId.Paladin, (byte)100, 7385u, (ushort)1175, 0x1444)]    // Passage of Arms
    [TestCase(JobId.Monk, (byte)100, 7548u, (ushort)1209, 100)]          // Arm's Length
    public void AStatusCarriesTheStrengthTheClientReads(JobId job, byte level, uint action, ushort status, int strength)
    {
        using var rig = new RotationRig(job, level);
        rig.Press(action, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(status), Is.True);
            Assert.That(rig.Status(status)?.Param, Is.EqualTo(unchecked((ushort)strength)));
        });
    }

    // Some statuses only turn up in the status bar: the client gets no line for gaining them.
    [TestCase(JobId.Viper, 34626u, 1, (ushort)3670)]     // Reawaken: Reawakened
    [TestCase(JobId.Warrior, 3549u, 3, (ushort)3901)]    // the third Fell Cleave under Inner Release: Wrathful
    public void AStatusTheGameGivesWithoutALineIsOnlyInTheBar(JobId job, uint action, int presses, ushort status)
    {
        using var rig = new RotationRig(job, 100);
        if (job == JobId.Warrior) rig.Press(7389);
        var named = new List<ushort>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e =>
            named.AddRange((e.Targets ?? []).SelectMany(t => t.Effects ?? []).Where(x => x.Type is 0x0E or 0x0F).Select(x => x.Value));
        for (var i = 0; i < presses; i++) rig.Press(action);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(status), Is.True);
            Assert.That(named, Does.Not.Contain(status));
        });
    }

    // MP a press restores is shown whole, also when the bar is full.
    [TestCase(JobId.WhiteMage, (byte)90, 3571u, 500)]        // Assize
    [TestCase(JobId.Scholar, (byte)90, 166u, 2000)]          // Aetherflow
    [TestCase(JobId.Astrologian, (byte)90, 37018u, 2000)]    // Umbral Draw
    public void TheMpAPressRestoresIsShownWholeAtFullMp(JobId job, byte level, uint action, int mp)
    {
        const byte mpGain = 0x0B;
        using var rig = new RotationRig(job, level);
        Assert.That(Entries(Played(rig, action, onSelf: job != JobId.WhiteMage), mpGain).Select(e => (int)e.Value), Is.EqualTo(new[] { mp }));
    }

    // A regen that waits for something else to happen shows no heal before it does.
    [TestCase(JobId.Monk, (byte)100, 7394u)]        // Riddle of Earth: once the monk is hit
    [TestCase(JobId.Reaper, (byte)100, 24404u)]     // Arcane Crest: once the barrier is used up
    [TestCase(JobId.Warrior, (byte)100, 36923u)]    // Damnation: once it is over
    public void ARegenThatWaitsShowsNothingYet(JobId job, byte level, uint action)
    {
        using var rig = new RotationRig(job, level);
        rig.Press(action, after: 10f);
        Assert.That(HealerView.Regens(rig), Is.EqualTo(0));
    }
}

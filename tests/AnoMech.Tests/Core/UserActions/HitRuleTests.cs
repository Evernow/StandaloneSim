using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What every job's attacks give when they hit nobody, or only an enemy that can't be damaged: next to
// nothing, though they cost what they cost. Read off the gauge, the status bar and the hit list the client
// shows, for every attack of every job at the four sync levels.
public class HitRuleTests
{
    private const byte DamageType = 0x03, InvulnerableType = 0x07, Marker = 0x1B;
    private const ushort Invincibility = 775;

    private static readonly JobId[] Jobs =
    [
        JobId.Paladin, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker, JobId.WhiteMage, JobId.Scholar, JobId.Astrologian, JobId.Sage,
        JobId.Monk, JobId.Dragoon, JobId.Ninja, JobId.Samurai, JobId.Reaper, JobId.Viper, JobId.Bard, JobId.Machinist, JobId.Dancer,
        JobId.BlackMage, JobId.Summoner, JobId.RedMage, JobId.Pictomancer,
    ];

    private static readonly byte[] Levels = [70, 80, 90, 100];

    private static IEnumerable<TestCaseData> EveryJobAndLevel() => from job in Jobs from level in Levels select new TestCaseData(job, level);

    private static IEnumerable<ActionRow> Own(JobId job, byte level)
        => DataminingGameData.JobActionIds((uint)job, level).Select(id => Natives.Data.Action(id)!);

    private static IEnumerable<ActionRow> Attacks(JobId job, byte level)
        => Own(job, level).Where(r => r.CastType is not CastType.GroundCircle && Potencies.For((byte)job, r.Id, level) is { Damages: true });

    private static bool AroundThePlayer(ActionRow row) => row.CastType is CastType.Circle or CastType.Circle2 && !row.CanTargetHostile;

    private sealed record Outcome(byte[] Gauge, HashSet<ushort> Player, HashSet<ushort> Enemy, uint Mana, ActionEffectData? Effect, uint Combo);

    // One press of `row` as the step its combo expects, or only the wait without it.
    private static Outcome Play(JobId job, byte level, ActionRow row, bool press, bool inReach, bool immune)
    {
        using var rig = new RotationRig(job, level);
        if (!inReach) rig.Dummy.SetPosition(new Vector3(0f, 0f, 60f));
        if (immune) rig.Dummy.AddStatus(Invincibility);
        rig.Game.World.Party.SetInCombat(true);
        rig.Frame();
        if (row.ActionCombo != 0)
        {
            rig.Client.ComboAction = row.ActionCombo;
            rig.Client.ComboTimer = 30f;
        }
        ActionEffectData? effect = null;
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => effect = e.ActionId == row.Id ? e : effect;
        var seconds = MathF.Max(row.CastSeconds + 0.3f, 0.7f);
        if (press) rig.Press(row.Id, after: seconds);
        else rig.Wait(seconds);
        return new Outcome(GaugeBytes(rig.Gauge),
            [.. rig.Fake.BattleCharas.Player.StatusSlots.Select(s => s.StatusId).Where(id => id != 0)],
            [.. rig.Dummy.ActiveStatuses.Select(s => s.StatusId)], rig.Mana, effect, rig.Client.ComboAction);
    }

    private static byte[] GaugeBytes(JobGaugeManager jgm)
        => MemoryMarshal.AsBytes(MemoryMarshal.CreateReadOnlySpan(ref jgm, 1)).ToArray();

    // What the game gives though nobody was hit, or nobody who could be: the press itself opens these.
    private static readonly HashSet<uint> NeedNoHit =
    [
        34626,                                  // Reawaken
        16003, 16004, 16191, 16192, 16193, 16194, 16195, 16196, 36984,   // the dance finishes
        25874,                                  // Macrocosmos
        34623, 34624, 34625,                    // Vicepit and its dens
        3571,                                   // Assize
        3543, 3545, 25765, 25768, 36948, 25882, 25769, 25764,            // the Blitzes: Formless Fist, Nadi
    ];

    // What an immune enemy still gives.
    private static readonly HashSet<uint> NeedNoDamage =
    [
        96, 3555, 16480,                        // Dragonfire Dive, Geirskogul, Stardiver: what they make ready
        16146, 36937, 36938, 36939, 16147, 16150,                        // the cartridge combos' steps
        25788,                                  // Chain Saw
        36950,                                  // Fire's Reply
        36957, 2267, 18877,                     // Dokumori, Raiton
        16459, 25748, 25749, 7383, 36921,       // Confiteor's combo, Requiescat, Imperator
        25781, 7487, 7488, 36965, 36966,        // Ogi Namikiri and the Iaijutsu: their Kaeshi
        36928, 36929,                           // Scarlet Delirium's combo
        34620, 34621, 34622, 34623, 34624, 34625, 34627, 34628, 34629,   // Viper's coils and dens, and the next Generation
        34670, 34671, 34672,                    // the creature Muses: what they depict
        25753,                                  // Primal Rend
        16460, 36918,                           // Atonement, Supplication
        24385,                                  // Plentiful Harvest
        25750,                                  // Blade of Valor
        25824, 25833, 25835,                    // Topaz Rite, Topaz Catastrophe, Crimson Cyclone
        7503, 7505, 7507, 7509, 7510, 7511, 7524, 16524, 16525, 16526, 25855, 25856, 37004,   // Dualcast, from the cast
    ];

    [TestCaseSource(nameof(EveryJobAndLevel))]
    public void AnAttackThatHitsNobodyGivesNothing(JobId job, byte level)
    {
        using var data = new RotationRig(job, level);
        Assert.Multiple(() =>
        {
            foreach (var row in Attacks(job, level).Where(AroundThePlayer).ToList())
            {
                var idle = Play(job, level, row, press: false, inReach: false, immune: false);
                var missed = Play(job, level, row, press: true, inReach: false, immune: false);
                var name = $"{row.Name} ({row.Id})";
                Assert.That(missed.Enemy.Except(idle.Enemy), Is.Empty, $"{name}: debuffs");
                if (NeedNoHit.Contains(row.Id)) continue;
                Assert.That(Gained(idle, missed), Is.Empty, $"{name}: gauge");
                Assert.That(missed.Player.Except(idle.Player), Is.Empty, $"{name}: buffs");
                Assert.That(missed.Mana, Is.LessThanOrEqualTo(idle.Mana), $"{name}: MP");
                Assert.That((missed.Effect?.Targets ?? []).Where(t => (t.Effects ?? []).Any(e => e.Type is DamageType or Marker)), Is.Empty, $"{name}: hits");
                if (row.ActionCategory != 4 && !row.PreservesCombo) Assert.That(missed.Combo, Is.EqualTo(0), $"{name}: combo");
            }
        });
    }

    [TestCaseSource(nameof(EveryJobAndLevel))]
    public void AnAttackOnAnImmuneEnemyGivesNothing(JobId job, byte level)
    {
        using var data = new RotationRig(job, level);
        Assert.Multiple(() =>
        {
            foreach (var row in Attacks(job, level).ToList())
            {
                var idle = Play(job, level, row, press: false, inReach: true, immune: true);
                var pressed = Play(job, level, row, press: true, inReach: true, immune: true);
                var name = $"{row.Name} ({row.Id})";
                var entries = (pressed.Effect?.Targets ?? []).SelectMany(t => t.Effects ?? []).ToList();
                Assert.That(entries.Any(e => e.Type == InvulnerableType) && entries.All(e => e.Type != DamageType), Is.True, $"{name}: no effect shown");
                Assert.That(pressed.Enemy.Except(idle.Enemy), Is.Empty, $"{name}: debuffs");
                if (NeedNoHit.Contains(row.Id) || NeedNoDamage.Contains(row.Id)) continue;
                Assert.That(Gained(idle, pressed), Is.Empty, $"{name}: gauge");
                Assert.That(pressed.Player.Except(idle.Player), Is.Empty, $"{name}: buffs");
                Assert.That(pressed.Mana, Is.LessThanOrEqualTo(idle.Mana), $"{name}: MP");
            }
        });
    }

    // A multiplayer guest's sim holds none of the fight's statuses; its client shows them.
    [TestCase(JobId.Warrior, (byte)80, 45u)]
    [TestCase(JobId.BlackMage, (byte)80, 152u)]
    public void AGuestsAttackOnAnEnemyShownImmuneHasNoEffect(JobId job, byte level, uint action)
    {
        using var rig = new RotationRig(job, level);
        rig.Fake.BattleCharas.Find(rig.Dummy.EntityId)!.StatusSlots[0] = new StatusSlot(Invincibility, 0, 0f, 0);
        var entries = new List<ActionEffectEntry>();
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e => entries.AddRange((e.Targets ?? []).SelectMany(t => t.Effects ?? []));
        rig.Press(action, after: 1f);
        Assert.Multiple(() =>
        {
            Assert.That(entries.Any(e => e.Type == InvulnerableType), Is.True);
            Assert.That(entries.Any(e => e.Type == DamageType), Is.False);
        });
    }

    [TestCaseSource(nameof(EveryJobAndLevel))]
    public void EveryAttackShowsItsDamageOnTheEnemy(JobId job, byte level)
    {
        using var data = new RotationRig(job, level);
        Assert.Multiple(() =>
        {
            foreach (var row in Offensive(job, level).ToList())
            {
                var pressed = Play(job, level, row, press: true, inReach: true, immune: false);
                var damage = (pressed.Effect?.Targets ?? []).SelectMany(t => t.Effects ?? []).Any(e => e.Type == DamageType);
                Assert.That(damage || pressed.Enemy.Count > 0, Is.True, $"{row.Name} ({row.Id})");
            }
        });
    }

    // A circle on the enemy it is aimed at, one around the player, a cone and a line: who is hit follows the
    // shape, and every enemy hit gets the number and the debuff.
    [TestCase(JobId.BlackMage, (byte)100, 36987u, 20f, true, false, (ushort)3872)]    // High Thunder II, from range: around the target
    [TestCase(JobId.Paladin, (byte)100, 23u, 3f, true, true, (ushort)248)]            // Circle of Scorn: around the paladin
    [TestCase(JobId.Machinist, (byte)100, 16499u, 8f, true, false, (ushort)1866)]     // Bioblaster: a cone toward the target
    [TestCase(JobId.Ninja, (byte)100, 36958u, 3f, true, false, (ushort)3906)]         // Kunai's Bane: around the target
    [TestCase(JobId.Scholar, (byte)100, 37012u, 20f, true, false, (ushort)3883)]      // Baneful Impaction: around the target
    public void AnAreaAttackReachesTheEnemiesInItsShape(JobId job, byte level, uint action, float distance, bool besideTarget, bool behindPlayer, ushort debuff)
    {
        using var rig = new RotationRig(job, level);
        rig.Dummy.SetPosition(new Vector3(0f, 0f, distance));
        var beside = Spawn(rig, new Vector3(1.5f, 0f, distance));
        var behind = Spawn(rig, new Vector3(0f, 0f, -4f));
        rig.Press(action);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Dummy.HasStatus(debuff), Is.True, "the target");
            Assert.That(beside.HasStatus(debuff), Is.EqualTo(besideTarget), "next to the target");
            Assert.That(behind.HasStatus(debuff), Is.EqualTo(behindPlayer), "behind the player");
        });
    }

    private static SimEnemy Spawn(RotationRig rig, Vector3 at)
    {
        var enemy = rig.Game.World.SpawnEnemy(new EnemySpawnConfig(8722, Targetable: true, Placement: new Placement(at, 0f)))!;
        rig.Frame();
        return enemy;
    }

    // Offensive actions that do no damage of their own: debuffs, a jump, and orders to a summon.
    private static readonly HashSet<uint> NoDamage =
    [
        2878, 2887, 7436, 16164,                // Wildfire, Dismantle, Chain Stratagem, Bloodfest
        36934, 36926, 36951, 112,               // Trajectory, Shadowstride, Winged Glide, Repelling Shot
        25774, 34682,                           // Phantom Kamaitachi is the shadow's; Star Prism's other half heals
        7427, 7429, 16516, 25831, 25883, 25884, 36992, 36998, 25805, 25806, 25807, 25838, 25839, 25840,
        25843, 25844, 25845, 25846, 25847, 25848, 25849, 25851,          // the summons' own
    ];

    private static IEnumerable<ActionRow> Offensive(JobId job, byte level)
        => Own(job, level).Where(r => r is { CanTargetHostile: true, CanTargetSelf: false, CanTargetParty: false, IsRoleAction: false } && !NoDamage.Contains(r.Id));

    // Bytes that grew; a flag or a step counts as growth, a cost doesn't.
    private static IEnumerable<string> Gained(Outcome idle, Outcome pressed)
        => idle.Gauge.Select((b, i) => (Was: b, Is: pressed.Gauge[i], At: i)).Where(x => x.Is > x.Was).Select(x => $"+{x.At:X2} {x.Was}->{x.Is}");
}

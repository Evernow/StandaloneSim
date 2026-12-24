using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Tests;

// What a player's press shows, as the client and the rotation plugins read it: the ActionEffect's
// entries, the EffectResults after it, DoT ticks, and the HP bar staying the sim's.
public class ActionResultTests
{
    private const uint HeavySwing = 31, Maim = 37;
    private const uint Bootshine = 53, DragonKick = 74, Demolish = 66, RiddleOfFire = 7395, ShadowOfTheDestroyer = 25767;
    private const uint Biolysis = 16540, BioII = 17865, Medica = 124, Gluttony = 24393;
    private const ushort RiddleOfFireStatus = 1181, BiolysisStatus = 1895, BioIIStatus = 189;
    private const byte DamageType = 0x03, HealType = 0x04, StatusGain = 0x0E, StatusGainSource = 0x0F, Marker = 0x1B;
    private const uint DotTick = 0x605, GainEffect = 0x14;
    private const uint EnemyBase = 8722;

    private sealed class Watch : IDisposable
    {
        private readonly RotationRig rig;
        public readonly List<ActionEffectData> Effects = [];
        public readonly List<(float At, SentResult Result)> Results = [];

        public Watch(RotationRig rig)
        {
            this.rig = rig;
            ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += Effects.Add;
            rig.Fake.BattleCharas.ResultSent += r => Results.Add((rig.Time, r));
        }

        public ActionEffectData Last(uint actionId) => Effects.Last(e => e.ActionId == actionId);

        public void Dispose() => rig.Fake.BattleCharas.ResultSent = null;
    }

    private static IReadOnlyList<ActionEffectEntry> EntriesOf(ActionEffectData effect, GameObjectId target)
        => effect.Targets!.Single(t => t.Id == target).Effects ?? [];

    private static uint Amount(ActionEffectEntry e) => (e.Param4 & 0x40) != 0 ? (uint)e.Param3 << 16 | e.Value : e.Value;

    // A combo step: Damage first with its combo bonus percent, the marker last. Maim: 100 / 250 combo at
    // 70 and 80, 150 / 300 at 90, 190 / 340 at 100.
    [TestCase((byte)70, 60)]
    [TestCase((byte)80, 60)]
    [TestCase((byte)90, 50)]
    [TestCase((byte)100, 44)]
    public void AComboStepListsItsDamageAndBonusThenTheMarker(byte level, int bonus)
    {
        using var rig = new RotationRig(JobId.Warrior, level);
        using var watch = new Watch(rig);
        rig.Press(HeavySwing);
        rig.Press(Maim);
        var entries = EntriesOf(watch.Last(Maim), rig.Dummy.GameObjectId);
        Assert.Multiple(() =>
        {
            Assert.That(entries[0].Type, Is.EqualTo(DamageType));
            Assert.That(Amount(entries[0]), Is.GreaterThan(1000u));
            Assert.That(entries[0].Param2, Is.EqualTo((byte)bonus));
            Assert.That(entries[^1].Type, Is.EqualTo(Marker));
        });
    }

    // Every level's representative stats give more damage than the band below's, for the same potency.
    [Test]
    public void DamageGrowsWithTheSyncLevel()
    {
        var means = new[] { 70, 80, 90, 100 }.Select(level =>
        {
            using var rig = new RotationRig(JobId.Monk, (byte)level);
            var stats = DamageModel.StatsOf(rig.Player, (byte)JobId.Monk, level);
            return DamageModel.Base(stats, (byte)JobId.Monk, level, 300, DamageModel.Kind.Direct);
        }).ToList();
        Assert.That(means, Is.Ordered.Ascending.And.Unique);
    }

    // The spec's retail Lv100 MNK figures: Dragon Kick 33.3-39.7k without a crit or direct hit, autos 8.4-9.9k.
    [Test]
    public void Lv100MonkLandsInRetailsBand()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        var stats = DamageModel.StatsOf(rig.Player, (byte)JobId.Monk, 100);
        var rng = new Random(5);
        var kick = DamageModel.Base(stats, (byte)JobId.Monk, 100, 320, DamageModel.Kind.Direct);
        var kicks = Enumerable.Range(0, 200).Select(_ => DamageModel.Roll(kick, stats, 100, 0f, 0f, false, false, 1.0, rng).Amount).ToList();
        var auto = DamageModel.Base(stats, (byte)JobId.Monk, 100, DamageModel.AutoPotency((byte)JobId.Monk), DamageModel.Kind.Auto);
        var autos = Enumerable.Range(0, 200).Select(_ => DamageModel.Roll(auto, stats, 100, 0f, 0f, false, false, 1.0, rng).Amount).Order().ToList();
        Assert.Multiple(() =>
        {
            Assert.That(kicks, Has.All.InRange(33_300u, 39_700u));
            Assert.That(autos[autos.Count / 2], Is.InRange(8_400u, 9_900u));
        });
    }

    // The press's damage moves nothing: the bar stays where the sim holds it, and every EffectResult says so.
    [Test]
    public void TheHpBarFollowsTheScriptNotTheDamage()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        var before = rig.Dummy.Proxy!.Health;
        rig.Press(DragonKick);
        rig.Wait(1f);
        var toDummy = watch.Results.Where(r => r.Result.EntityId == rig.Dummy.EntityId).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(toDummy, Is.Not.Empty);
            Assert.That(toDummy.Select(r => r.Result.Health), Has.All.EqualTo(before));
            Assert.That(rig.Dummy.Proxy!.Health, Is.EqualTo(before));
        });
    }

    [Test]
    public void TheFirstTargetsEffectResultComesAtRetailsDelay()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        var pressed = rig.Time;
        rig.Press(DragonKick, after: 1f);
        var first = watch.Results.First(r => r.Result.EntityId == rig.Dummy.EntityId);
        Assert.That(first.At - pressed, Is.EqualTo(0.55f).Within(2.5f / 60f));
    }

    // A self buff rides on the press as a gain, with no second flytext; a gain no action lists keeps it.
    [Test]
    public void AGainTheActionEffectListsIsNotAnnouncedAgain()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        rig.Press(RiddleOfFire);
        var entries = EntriesOf(watch.Last(RiddleOfFire), rig.Player.GameObjectId);
        var gains = GainControls(rig, RiddleOfFireStatus);
        rig.Player.AddStatus(BiolysisStatus, 10f);
        rig.Frame();
        Assert.Multiple(() =>
        {
            Assert.That(entries.Any(e => e.Type == StatusGain && e.Value == RiddleOfFireStatus), Is.True);
            Assert.That(rig.Has(RiddleOfFireStatus), Is.True);
            Assert.That(gains, Is.Zero);
            Assert.That(GainControls(rig, BiolysisStatus), Is.EqualTo(1));
        });
    }

    private static int GainControls(RotationRig rig, ushort statusId)
        => rig.Fake.Timeline.Rows.Count(r => r["kind"] is "ac_self" && r["id"] == $"0x{GainEffect:X}" && r["p"].Split(',')[0] == $"0x{statusId:X}");

    // The caster's own gain from an attack rides on the enemy's list at source (0x0F): Wrath's
    // ApplyStatus bridge and BuffsGainedAt read it there.
    [Test]
    public void AnAttacksSelfGainRidesAtSourceOnTheEnemysList()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        rig.Press(DragonKick);
        var entries = EntriesOf(watch.Last(DragonKick), rig.Dummy.GameObjectId);
        var gained = rig.Player.ActiveStatuses.Select(s => s.StatusId).ToHashSet();
        Assert.That(entries.Where(e => e.Type == StatusGainSource).Select(e => e.Value), Is.Not.Empty.And.All.Matches<ushort>(gained.Contains));
    }

    // A DoT: its gain on the enemy's list, then one 0x605 every 3 s naming the caster, each followed by the status list.
    [TestCase((byte)70, BioII, BioIIStatus)]
    [TestCase((byte)100, Biolysis, BiolysisStatus)]
    public void ADotTicksEveryThreeSeconds(byte level, uint action, ushort status)
    {
        using var rig = new RotationRig(JobId.Scholar, level);
        using var watch = new Watch(rig);
        rig.Press(action, after: 0.5f);
        var entries = EntriesOf(watch.Last(action), rig.Dummy.GameObjectId);
        var times = new List<float>();
        List<Dictionary<string, string>> Ticks() => rig.Fake.Timeline.Rows.Where(r => r["kind"] == "ac" && r["id"] == $"0x{DotTick:X}").ToList();
        for (float seen = 0, end = rig.Time + 10f; rig.Time < end; )
        {
            rig.Frame();
            if (Ticks().Count > seen) times.Add(rig.Time);
            seen = Ticks().Count;
        }
        var ticks = Ticks();
        Assert.Multiple(() =>
        {
            Assert.That(entries.Any(e => e.Type == StatusGain && e.Value == status), Is.True);
            Assert.That(ticks, Has.Count.EqualTo(3));
            Assert.That(times.Zip(times.Skip(1), (a, b) => b - a), Has.All.EqualTo(PeriodicTicks.TickSeconds).Within(1.5f / 60f));
            Assert.That(ticks.Select(r => r["p"].Split(',')[2]), Has.All.EqualTo($"0x{rig.PlayerEntityId:X}"));
            Assert.That(ticks.Select(r => r["p"].Split(',')[1]), Has.None.EqualTo("0x0"));
        });
    }

    // An area action lists every enemy it hits, the main target first, the rest with the tooltip's falloff.
    [Test]
    public void AnAreaActionListsEveryEnemyHit()
    {
        for (var press = 0; press < 500; press++)
        {
            using var rig = new RotationRig(JobId.Reaper, 100);
            using var watch = new Watch(rig);
            var second = Spawn(rig, new Vector3(1f, 0f, 3.5f));
            var far = Spawn(rig, new Vector3(30f, 0f, 30f));
            rig.Press(Gluttony);
            var effect = watch.Last(Gluttony);
            var ids = effect.Targets!.Select(t => t.Id).ToList();
            Assert.That(ids[0], Is.EqualTo(rig.Dummy.GameObjectId));
            Assert.That(ids, Does.Contain(second.GameObjectId));
            Assert.That(ids, Does.Not.Contain(far.GameObjectId));
            var main = EntriesOf(effect, rig.Dummy.GameObjectId).First(e => e.Type == DamageType);
            var off = EntriesOf(effect, second.GameObjectId).First(e => e.Type == DamageType);
            // Compared on a press where neither hit crit or direct hit: 25% falloff, and each varies by 5% either way.
            if (main.Param0 != 0 || off.Param0 != 0) continue;
            Assert.That((double)Amount(off) / Amount(main), Is.InRange(0.75 * 95 / 105 - 0.001, 0.75 * 105 / 95 + 0.001));
            return;
        }
        Assert.Fail("every press crit or direct hit");
    }

    [Test]
    public void ACircleOnTheCasterHitsEnemiesAroundIt()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        var second = Spawn(rig, new Vector3(-2f, 0f, 1f));
        rig.Press(ShadowOfTheDestroyer);
        var ids = watch.Last(ShadowOfTheDestroyer).Targets!.Select(t => t.Id).ToList();
        Assert.That(ids, Is.SupersetOf(new[] { rig.Dummy.GameObjectId, second.GameObjectId }));
    }

    private static SimEnemy Spawn(RotationRig rig, Vector3 at)
    {
        var enemy = rig.Game.World.SpawnEnemy(new EnemySpawnConfig(EnemyBase, Targetable: true, Placement: new Placement(at, 0f)))!;
        rig.Frame();
        return enemy;
    }

    // Rear of the target: Demolish's rear potency and its bonus percent; in front, the base and none.
    [Test]
    public void APositionalShowsItsBonus()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        rig.Fake.BattleCharas.Player.Position = new Vector3(0f, 0f, 1f);
        rig.Frame();
        rig.Press(Demolish);
        var rear = EntriesOf(watch.Last(Demolish), rig.Dummy.GameObjectId).First(e => e.Type == DamageType);
        rig.Fake.BattleCharas.Player.Position = new Vector3(0f, 0f, 5f);
        rig.Frame();
        rig.Press(Demolish);
        var front = EntriesOf(watch.Last(Demolish), rig.Dummy.GameObjectId).First(e => e.Type == DamageType);
        Assert.Multiple(() =>
        {
            Assert.That(rear.Param2, Is.EqualTo((byte)((420 - 360) * 100 / 420)));
            Assert.That(front.Param2, Is.Zero);
        });
    }

    // Bootshine always crits under Opo-opo Form; its flag shows it.
    [Test]
    public void AGuaranteedCritCarriesTheCritFlag()
    {
        using var rig = new RotationRig(JobId.Monk, 100);
        using var watch = new Watch(rig);
        rig.Player.AddStatus(107, 30f);
        rig.Frame();
        rig.Press(Bootshine);
        var hit = EntriesOf(watch.Last(Bootshine), rig.Dummy.GameObjectId).First(e => e.Type == DamageType);
        Assert.That(hit.Param0 & 0x20, Is.EqualTo(0x20));
    }

    // A party heal lists a Heal on every member it reaches.
    [Test]
    public void APartyHealListsEveryMember()
    {
        using var rig = new RotationRig(JobId.WhiteMage, 100, party: true);
        using var watch = new Watch(rig);
        rig.Press(Medica, target: (ulong)rig.Player.GameObjectId);
        var effect = watch.Last(Medica);
        var healed = effect.Targets!.Where(t => (t.Effects ?? []).Any(e => e.Type == HealType)).Select(t => t.Id).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(healed, Does.Contain(rig.Player.GameObjectId));
            Assert.That(healed, Has.Count.GreaterThan(1));
        });
    }

    // A bot's press shows the same entries a player's does.
    [Test]
    public void ABotsAttackListsItsDamage()
    {
        using var rig = new RotationRig(JobId.Monk, 100, party: true);
        var bot = rig.Others.OfType<ISimPartyMember>().First();
        Assert.That(bot.UseAction(DragonKick, rig.Dummy), Is.True);
        rig.Frame();
        var effect = rig.Fake.Timeline.Given.Select(g => g.Data).OfType<ActionEffectData>().Last(e => e.ActionId == DragonKick);
        Assert.That(EntriesOf(effect, rig.Dummy.GameObjectId).Any(e => e.Type == DamageType && Amount(e) > 0), Is.True);
    }

    // Tooltips write four-digit potencies with a comma ("1,300"); each must keep its full number.
    [TestCase(JobId.Gunbreaker, 25760u, 100, 1000)]   // Double Down
    [TestCase(JobId.Reaper, 24398u, 100, 1100)]       // Communio
    [TestCase(JobId.WhiteMage, 16535u, 90, 1240)]     // Afflatus Misery
    [TestCase(JobId.Pictomancer, 34681u, 100, 1100)]  // Star Prism
    public void AFourDigitPotencyKeepsItsFullNumber(JobId job, uint actionId, int level, int potency)
    {
        Assert.That(Potencies.For((byte)job, actionId, level)?.Potency, Is.EqualTo(potency));
    }
}

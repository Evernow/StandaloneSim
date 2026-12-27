using System.Linq;
using System.Numerics;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Dark Knight at the ultimates' sync levels: Darkside on the gauge, Dark Arts from a used-up Blackest
// Night, Delirium's two forms, Blood Weapon's Blood and MP, MP restores, Grit and the low-level forms.
public class DarkKnightRotationTests
{
    private const uint HardSlash = 3617, SyphonStrike = 3623, Souleater = 3632, Unleash = 3621, StalwartSoul = 16468;
    private const uint Bloodspiller = 7392, Quietus = 7391, Delirium = 7390, EdgeOfShadow = 16470, FloodOfShadow = 16469, EdgeOfDarkness = 16467;
    private const uint BlackestNight = 7393, ShadowWall = 3636, SaltedEarth = 3639, SaltAndDarkness = 25755, SaltAndDarknessHit = 25756, LivingShadow = 16472, Unmend = 3624, Shadowstride = 36926;
    private const uint CarveAndSpit = 3643, AbyssalDrain = 3641, ScarletDelirium = 36928, Comeuppance = 36929, Torcleaver = 36930, Impalement = 36931;
    private const uint Grit = 3629, ReleaseGrit = 32067;
    private const ushort DeliriumStatus = 1972, EnhancedDelirium = 3836, BloodWeapon = 742, DarksideStatus = 751, DarkArtsStatus = 752;
    private const ushort BlackestNightStatus = 1178, ShadowWallStatus = 747, ShadowedVigil = 3835, Vigilant = 3902, SaltedEarthStatus = 749;
    private const ushort Scorn = 3837, GritStatus = 743;

    private static void Mana(RotationRig rig, uint mana) => rig.Fake.BattleCharas.Player.Mana = mana;

    private static int Restored(RotationRig rig, uint actionId)
    {
        var before = (int)rig.Mana;
        rig.Press(actionId, after: 0f);
        return (int)rig.Mana - before;
    }

    // 60 Blood from three Souleater combos.
    private static void SixtyBlood(RotationRig rig)
    {
        for (var i = 0; i < 3; i++)
        {
            rig.Press(HardSlash);
            rig.Press(SyphonStrike);
            rig.Press(Souleater);
        }
    }

    [Test]
    public void EdgeAndFloodPutDarksideOnTheGaugeUpToSixtySeconds()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 80);
        rig.Press(EdgeOfShadow, after: 0.1f);
        var first = rig.Gauge.DarkKnight.DarksideTimer;
        rig.Press(FloodOfShadow, after: 0.1f);
        var second = rig.Gauge.DarkKnight.DarksideTimer;
        rig.Press(EdgeOfShadow, after: 0.1f);
        var capped = rig.Gauge.DarkKnight.DarksideTimer;
        rig.Wait(60f);
        Assert.Multiple(() =>
        {
            Assert.That(first, Is.EqualTo(29900).Within(50));
            Assert.That(second, Is.EqualTo(59800).Within(50));
            Assert.That(capped, Is.EqualTo(59900).Within(50));
            Assert.That(rig.Gauge.DarkKnight.DarksideTimer, Is.EqualTo(0));
            Assert.That(rig.Has(DarksideStatus), Is.False);
        });
    }

    [Test]
    public void EdgeOfDarknessGrantsDarksideAtLevel70()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 70);
        var spent = Restored(rig, EdgeOfDarkness);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(spent, Is.EqualTo(-3000));
            Assert.That(rig.Gauge.DarkKnight.DarksideTimer, Is.GreaterThan(29000));
        });
    }

    [Test]
    public void AUsedUpBlackestNightGrantsDarkArtsForTheNextEdge()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        rig.Press(BlackestNight, target: (ulong)rig.Player.GameObjectId, after: 1f);
        var shielded = rig.Has(BlackestNightStatus);
        Mitigation.SpendShields(rig.Player);
        rig.Wait(0.1f);
        var darkArts = rig.Gauge.DarkKnight.DarkArtsState;
        var spent = Restored(rig, EdgeOfShadow);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(shielded, Is.True);
            Assert.That(darkArts, Is.EqualTo(1));
            Assert.That(spent, Is.Zero);
            Assert.That(rig.Gauge.DarkKnight.DarkArtsState, Is.Zero);
            Assert.That(rig.Gauge.DarkKnight.DarksideTimer, Is.GreaterThan(29000));
            Assert.That(rig.Has(DarkArtsStatus), Is.False);
        });
    }

    [Test]
    public void ABlackestNightThatRunsOutGrantsNoDarkArts()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        var spent = Restored(rig, BlackestNight);
        rig.Wait(8f);
        Assert.Multiple(() =>
        {
            Assert.That(spent, Is.EqualTo(-3000));
            Assert.That(rig.Has(BlackestNightStatus), Is.False);
            Assert.That(rig.Gauge.DarkKnight.DarkArtsState, Is.Zero);
        });
    }

    [Test]
    public void DeliriumBelowLevel96MakesBloodspillerFreeAndRestoresMp()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        rig.Press(Delirium, after: 0.1f);
        var delirium = rig.Stacks(DeliriumStatus);
        var enhanced = rig.Has(EnhancedDelirium);
        Mana(rig, 5000);
        var restored = Restored(rig, Bloodspiller);
        rig.Wait(RotationRig.Gcd);
        Assert.Multiple(() =>
        {
            Assert.That(delirium, Is.EqualTo(3));
            Assert.That(enhanced, Is.False);
            Assert.That(rig.Stacks(DeliriumStatus), Is.EqualTo(2));
            // Delirium's 200 and the Blood Weapon stack's 600.
            Assert.That(restored, Is.EqualTo(800));
            Assert.That(rig.Gauge.DarkKnight.Blood, Is.EqualTo(10));
        });
    }

    [Test]
    public void QuietusSpendsADeliriumStackToo()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 80);
        rig.Press(Delirium, after: 0.1f);
        Mana(rig, 5000);
        var restored = Restored(rig, Quietus);
        rig.Wait(RotationRig.Gcd);
        rig.Press(Quietus);
        Assert.Multiple(() =>
        {
            // Its own 500 and the Blood Weapon stack's 600.
            Assert.That(restored, Is.EqualTo(1100));
            Assert.That(rig.Stacks(DeliriumStatus), Is.EqualTo(1));
            Assert.That(rig.Gauge.DarkKnight.Blood, Is.EqualTo(20));
        });
    }

    [Test]
    public void BloodspillerWithoutDeliriumSpendsFiftyBlood()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        SixtyBlood(rig);
        rig.Press(Bloodspiller);
        Assert.That(rig.Gauge.DarkKnight.Blood, Is.EqualTo(10));
    }

    [Test]
    public void DeliriumAtLevel100OpensTheScarletRoute()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 100);
        rig.Press(Delirium, after: 0.1f);
        var enhanced = rig.Stacks(EnhancedDelirium);
        var low = rig.Has(DeliriumStatus);
        Mana(rig, 5000);
        var restores = new List<int>();
        var steps = new List<int>();
        foreach (var step in new[] { ScarletDelirium, Comeuppance, Torcleaver })
        {
            restores.Add(Restored(rig, step));
            steps.Add(rig.Gauge.DarkKnight.DeliriumStep);
            rig.Wait(RotationRig.Gcd);
        }
        Assert.Multiple(() =>
        {
            Assert.That(enhanced, Is.EqualTo(3));
            Assert.That(low, Is.False);
            Assert.That(steps, Is.EqualTo(new[] { 1, 2, 0 }));
            Assert.That(restores, Is.EqualTo(new[] { 800, 800, 800 }));
            Assert.That(rig.Has(EnhancedDelirium), Is.False);
            Assert.That(rig.Gauge.DarkKnight.Blood, Is.EqualTo(30));
        });
    }

    // The next step is lost to a basic combo hit, and only to one.
    [TestCase(HardSlash, 0)]
    [TestCase(Unleash, 0)]
    [TestCase(Bloodspiller, 1)]
    [TestCase(Unmend, 1)]
    public void ABasicComboHitLeavesTheScarletRoute(uint action, int step)
    {
        using var rig = new RotationRig(JobId.DarkKnight, 100);
        SixtyBlood(rig);
        rig.Press(Delirium, after: 0.7f);
        rig.Press(ScarletDelirium);
        rig.Press(action);
        Assert.That(rig.Gauge.DarkKnight.DeliriumStep, Is.EqualTo(step));
    }

    [Test]
    public void BloodWeaponStacksGoOnlyToWeaponskillsAndSpells()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 70);
        rig.Press(Delirium, after: 0.1f);
        rig.Press(CarveAndSpit, after: 0.1f);
        var afterAbility = rig.Stacks(BloodWeapon);
        rig.Press(Unleash);
        Assert.Multiple(() =>
        {
            Assert.That(afterAbility, Is.EqualTo(3));
            Assert.That(rig.Stacks(BloodWeapon), Is.EqualTo(2));
            Assert.That(rig.Gauge.DarkKnight.Blood, Is.EqualTo(10));
        });
    }

    [Test]
    public void TheComboAndTheDrainsRestoreMp()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        Mana(rig, 2000);
        rig.Press(HardSlash);
        var syphon = Restored(rig, SyphonStrike);
        rig.Wait(RotationRig.Gcd);
        rig.Press(Unleash);
        var stalwart = Restored(rig, StalwartSoul);
        rig.Wait(RotationRig.Gcd);
        var carve = Restored(rig, CarveAndSpit);
        rig.Wait(60f);
        Mana(rig, 2000);
        var drain = Restored(rig, AbyssalDrain);
        Assert.Multiple(() =>
        {
            Assert.That(new[] { syphon, stalwart, carve, drain }, Is.EqualTo(new[] { 600, 600, 600, 600 }));
            Assert.That(rig.Gauge.DarkKnight.Blood, Is.EqualTo(20));
        });
    }

    [Test]
    public void ShadowWallIsShadowWallBelowLevel92()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        rig.Press(ShadowWall, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(ShadowWallStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Has(ShadowedVigil) || rig.Has(Vigilant), Is.False);
            Assert.That(Mitigation.Effective([ShadowWallStatus], default), Is.EqualTo(0.30f).Within(0.001f));
        });
    }

    [Test]
    public void SaltedEarthMarksThePlayerForSaltAndDarkness()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        rig.Press(SaltedEarth, after: 0.1f);
        Assert.That(rig.Remaining(SaltedEarthStatus), Is.EqualTo(15f).Within(0.2f));
    }

    // Salt and Darkness goes off where the patch was laid, wherever the player stands.
    [TestCase(false, true)]
    [TestCase(true, false)]
    public void SaltAndDarknessHitsWhoStandsInThePatch(bool dummyLeaves, bool hit)
    {
        using var rig = new RotationRig(JobId.DarkKnight, 90);
        var hits = 0;
        ((FakeBattleChara)rig.Fake.BattleCharas.LocalPlayer).EffectReceived += e =>
            hits += (e.Targets ?? []).Count(t => t.Id == rig.Dummy.GameObjectId && (t.Effects ?? []).Any(x => x.Type == 3) && e.ActionId is SaltAndDarkness or SaltAndDarknessHit);
        rig.Press(SaltedEarth);
        rig.Fake.BattleCharas.Player.Position = new Vector3(0f, 0f, dummyLeaves ? 30f : -30f);
        if (dummyLeaves) rig.Dummy.SetPosition(new Vector3(0f, 0f, 31f));
        rig.Frame();
        rig.Press(SaltAndDarkness, after: 1f);
        Assert.That(hits, Is.EqualTo(hit ? 1 : 0));
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void LivingShadowRunsItsTimerAndGrantsScornAtLevel100(byte level, bool scorn)
    {
        using var rig = new RotationRig(JobId.DarkKnight, level);
        rig.Press(LivingShadow, after: 1f);
        var timer = rig.Gauge.DarkKnight.ShadowTimer;
        var scorned = rig.Has(Scorn);
        rig.Wait(22.1f);
        Assert.Multiple(() =>
        {
            // The shadow is out 0.71 s after the press.
            Assert.That(timer, Is.EqualTo(21710).Within(40));
            Assert.That(rig.Gauge.DarkKnight.ShadowTimer, Is.Zero);
            Assert.That(scorned, Is.EqualTo(scorn));
        });
    }

    [TestCase((byte)80, 0f)]
    [TestCase((byte)90, 5f)]
    public void UnmendCutsShadowstridesRecastFromLevel84(byte level, float cut)
    {
        using var rig = new RotationRig(JobId.DarkKnight, level);
        rig.Press(Shadowstride, after: 0f);
        var before = rig.Recast(Shadowstride).Elapsed;
        rig.Press(Unmend, after: 0f);
        Assert.That(rig.Recast(Shadowstride).Elapsed, Is.EqualTo(before + cut).Within(0.01f));
    }

    [Test]
    public void GritHoldsUntilReleased()
    {
        using var rig = new RotationRig(JobId.DarkKnight, 70);
        rig.Press(Grit, after: 30f);
        var held = rig.Status(GritStatus);
        rig.Press(ReleaseGrit, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(held?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(GritStatus), Is.False);
        });
    }
}

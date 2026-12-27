using AnoMech.Core.EnemyActions;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// What the server does for a Reaper's presses at each ultimate's sync level.
public class ReaperRotationTests
{
    private const uint Slice = 24373, WaxingSlice = 24374, InfernalSlice = 24375, ShadowOfDeath = 24378, WhorlOfDeath = 24379;
    private const uint SoulSlice = 24380, Harpe = 24386, HellsIngress = 24401, BloodStalk = 24389, Gluttony = 24393;
    private const uint Gibbet = 24382, Gallows = 24383, ExecutionersGibbet = 36970, Enshroud = 24394;
    private const uint VoidReaping = 24395, CrossReaping = 24396, Communio = 24398, Perfectio = 36973, PlentifulHarvest = 24385;
    private const uint ArcaneCircle = 24405, ArcaneCrest = 24404, TrueNorth = 7546, Soulsow = 24387, Feint = 7549;
    private const ushort DeathsDesign = 2586, SoulReaver = 2587, EnhancedGibbet = 2588, EnhancedGallows = 2589, Executioner = 3858;
    private const ushort Enshrouded = 2593, Oblatio = 3857, EnhancedHarpe = 2845, Threshold = 2595;
    private const ushort ArcaneCircleStatus = 2599, CircleOfSacrifice = 2600, BloodsownCircle = 2972, ImmortalSacrifice = 2592;
    private const ushort IdealHost = 3905, PerfectioOcculta = 3859, PerfectioParata = 3860, CrestOfTimeBorrowed = 2596, CrestOfTimeReturned = 2597;
    private const ushort EnhancedVoid = 2590, EnhancedCross = 2591;

    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void TheComboFillsTheSoulGauge(byte level)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(Slice);
        rig.Press(WaxingSlice);
        rig.Press(InfernalSlice);
        Assert.That(rig.Gauge.Reaper.Soul, Is.EqualTo(30));
    }

    // 30 s, 30 s more per reapplication up to 60 s; the Soul it gives needs the target KO'd.
    [TestCase((byte)70)]
    [TestCase((byte)100)]
    public void ShadowOfDeathStacksDeathsDesignToSixtySeconds(byte level)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(ShadowOfDeath, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.DummyStatus(DeathsDesign)?.RemainingTime, Is.EqualTo(30f).Within(0.3f));
            Assert.That(rig.DummyStatus(DeathsDesign)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Gauge.Reaper.Soul, Is.EqualTo(0));
        });
        rig.Wait(2.4f);
        rig.Press(ShadowOfDeath, after: 0.1f);
        // What was left of the first, and thirty more.
        Assert.That(rig.DummyStatus(DeathsDesign)?.RemainingTime, Is.EqualTo(57.5f).Within(0.3f));
        rig.Wait(2.4f);
        rig.Press(WhorlOfDeath, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.DummyStatus(DeathsDesign)?.RemainingTime, Is.EqualTo(60f).Within(0.3f));
            Assert.That(rig.Gauge.Reaper.Soul, Is.EqualTo(0));
        });
    }

    [TestCase((byte)70, 0)]
    [TestCase((byte)80, 10)]
    public void GibbetFillsShroudFromLevel80AndGrantsEnhancedGallows(byte level, int shroud)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(SoulSlice);
        rig.Press(BloodStalk, after: 0.7f);
        Assert.That(rig.Stacks(SoulReaver), Is.EqualTo(1));
        rig.Press(Gibbet);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(SoulReaver), Is.False);
            Assert.That(rig.Remaining(EnhancedGallows), Is.EqualTo(60f).Within(3f));
            Assert.That(rig.Gauge.Reaper.Shroud, Is.EqualTo(shroud));
        });
        rig.Press(SoulSlice);
        rig.Press(BloodStalk, after: 0.7f);
        rig.Press(Gallows);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EnhancedGallows), Is.False);
            Assert.That(rig.Has(EnhancedGibbet), Is.True);
        });
    }

    [TestCase((byte)80, SoulReaver)]
    [TestCase((byte)90, SoulReaver)]
    [TestCase((byte)100, Executioner)]
    public void GluttonyGrantsTwoStacksOfWhatItsLevelGives(byte level, ushort granted)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(SoulSlice);
        rig.Press(Gluttony, after: 0.7f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(granted), Is.EqualTo(2));
            Assert.That(rig.Has(granted == SoulReaver ? Executioner : SoulReaver), Is.False);
        });
    }

    [Test]
    public void BloodStalkSetsSoulReaverToOneStack()
    {
        using var rig = new RotationRig(JobId.Reaper, 90);
        rig.Press(SoulSlice);
        rig.Press(Gluttony, after: 0.7f);
        rig.Press(BloodStalk, after: 0.7f);
        Assert.That(rig.Stacks(SoulReaver), Is.EqualTo(1));
    }

    [TestCase((byte)90, SoulReaver)]
    [TestCase((byte)100, Executioner)]
    public void AnyOtherWeaponskillEndsEveryStack(byte level, ushort granted)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(SoulSlice);
        rig.Press(Gluttony, after: 0.7f);
        rig.Press(Slice);
        Assert.That(rig.Has(granted), Is.False);
    }

    [Test]
    public void ExecutionersGibbetSpendsOneExecutioner()
    {
        using var rig = new RotationRig(JobId.Reaper, 100);
        rig.Press(SoulSlice);
        rig.Press(Gluttony, after: 0.7f);
        rig.Press(ExecutionersGibbet);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(Executioner), Is.EqualTo(1));
            Assert.That(rig.Gauge.Reaper.Shroud, Is.EqualTo(10));
            Assert.That(rig.Has(EnhancedGallows), Is.True);
        });
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void HellsIngressGrantsThresholdFromLevel74(byte level, bool threshold)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(HellsIngress, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(EnhancedHarpe), Is.EqualTo(10f).Within(0.2f));
            Assert.That(rig.Has(Threshold), Is.EqualTo(threshold));
        });
    }

    [Test]
    public void EnhancedHarpeCutsHellsIngressRecast()
    {
        using var rig = new RotationRig(JobId.Reaper, 90);
        rig.Press(HellsIngress, after: 0.1f);
        rig.Press(Harpe);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EnhancedHarpe), Is.False);
            Assert.That(rig.Recast(HellsIngress).Elapsed, Is.EqualTo(0.1f + RotationRig.Gcd + 5f).Within(0.1f));
            Assert.That(rig.Gauge.Reaper.Soul, Is.EqualTo(10));
        });
    }

    // Five Soul Reaver hits: 50 Shroud.
    private static void FiftyShroud(RotationRig rig)
    {
        for (var k = 0; k < 5; k++)
        {
            rig.Press(SoulSlice);
            rig.Press(BloodStalk, after: 0.7f);
            rig.Press(Gibbet);
        }
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)100, true)]
    public void EnshroudFillsLemureAndSetsItsTimer(byte level, bool oblatio)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        FiftyShroud(rig);
        rig.Press(Enshroud, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Reaper.Shroud, Is.EqualTo(0));
            Assert.That(rig.Gauge.Reaper.LemureShroud, Is.EqualTo(5));
            Assert.That(rig.Gauge.Reaper.EnshroudedTimeRemaining, Is.EqualTo(30000).Within(150));
            Assert.That(rig.Has(Enshrouded), Is.True);
            Assert.That(rig.Has(Oblatio), Is.EqualTo(oblatio));
        });
    }

    // No Void Shroud before Void Soul (86); the fifth reaping spends the last Lemure Shroud and ends Enshroud.
    [Test]
    public void TheLastLemureShroudEndsEnshroudAtLevel80()
    {
        using var rig = new RotationRig(JobId.Reaper, 80);
        FiftyShroud(rig);
        rig.Press(Enshroud, after: 0.7f);
        rig.Press(VoidReaping);
        rig.Press(CrossReaping);
        rig.Press(VoidReaping);
        rig.Press(CrossReaping);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Reaper.LemureShroud, Is.EqualTo(1));
            Assert.That(rig.Gauge.Reaper.VoidShroud, Is.EqualTo(0));
            Assert.That(rig.Has(Enshrouded), Is.True);
        });
        rig.Press(VoidReaping);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Reaper.LemureShroud, Is.EqualTo(0));
            Assert.That(rig.Gauge.Reaper.EnshroudedTimeRemaining, Is.EqualTo(0));
            Assert.That(rig.Has(Enshrouded), Is.False);
            Assert.That(rig.Has(EnhancedVoid) || rig.Has(EnhancedCross), Is.False, "nothing left to enhance");
        });
    }

    [Test]
    public void CommunioEndsEnshroudAndEmptiesItsGauge()
    {
        using var rig = new RotationRig(JobId.Reaper, 90);
        FiftyShroud(rig);
        rig.Press(Enshroud, after: 0.7f);
        rig.Press(VoidReaping);
        rig.Press(CrossReaping);
        rig.Press(VoidReaping);
        rig.Press(CrossReaping);
        Assert.That(rig.Gauge.Reaper.VoidShroud, Is.EqualTo(4));
        rig.Press(Communio);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Enshrouded), Is.False);
            Assert.That(rig.Gauge.Reaper.LemureShroud, Is.EqualTo(0));
            Assert.That(rig.Gauge.Reaper.VoidShroud, Is.EqualTo(0));
            Assert.That(rig.Gauge.Reaper.EnshroudedTimeRemaining, Is.EqualTo(0));
            Assert.That(rig.Has(PerfectioParata), Is.False);
            Assert.That(rig.Has(EnhancedVoid) || rig.Has(EnhancedCross), Is.False);
        });
    }

    [Test]
    public void EnshroudRunningOutEmptiesItsGauge()
    {
        using var rig = new RotationRig(JobId.Reaper, 90);
        FiftyShroud(rig);
        rig.Press(Enshroud, after: 0.7f);
        rig.Press(VoidReaping);
        Assert.That(rig.Has(EnhancedCross), Is.True);
        rig.Wait(30f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(EnhancedCross) || rig.Has(Oblatio), Is.False);
            Assert.That(rig.Has(Enshrouded), Is.False);
            Assert.That(rig.Gauge.Reaper.LemureShroud, Is.EqualTo(0));
            Assert.That(rig.Gauge.Reaper.VoidShroud, Is.EqualTo(0));
            Assert.That(rig.Gauge.Reaper.EnshroudedTimeRemaining, Is.EqualTo(0));
        });
    }

    // The last shroud's reaping ends Enshroud: it readies no other, and the one held goes too.
    [TestCase((byte)80)]
    [TestCase((byte)90)]
    [TestCase((byte)100)]
    public void TheLastReapingLeavesNothingEnhanced(byte level)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        FiftyShroud(rig);
        rig.Press(Enshroud, after: 0.7f);
        for (var i = 0; i < 4; i++) rig.Press(i % 2 == 0 ? VoidReaping : CrossReaping, after: 1.5f);
        var held = rig.Has(EnhancedVoid);
        rig.Press(VoidReaping, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(held, Is.True);
            Assert.That(rig.Has(Enshrouded) || rig.Has(EnhancedVoid) || rig.Has(EnhancedCross), Is.False);
        });
    }

    [Test]
    public void ArcaneCircleBuffsThePartyAtLevel80WithoutTheSacrificeEffects()
    {
        using var rig = new RotationRig(JobId.Reaper, 80, party: true);
        rig.Press(ArcaneCircle, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(ArcaneCircleStatus), Is.EqualTo(20f).Within(0.2f));
            Assert.That(rig.Others.All(m => m.HasStatus(ArcaneCircleStatus)), Is.True);
            Assert.That(rig.Has(CircleOfSacrifice) || rig.Has(BloodsownCircle) || rig.Has(ImmortalSacrifice), Is.False);
        });
    }

    // Soulsow is a spell like any other: a stack held through a phase change is lost to it.
    [TestCase((byte)90, SoulReaver)]
    [TestCase((byte)100, Executioner)]
    public void SoulsowEndsSoulReaverAndExecutioner(byte level, ushort held)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        for (var i = 0; i < 2; i++) rig.Press(SoulSlice, after: 0.7f);
        rig.Press(Gluttony, after: 1f);
        var before = rig.Has(held);
        rig.Press(Soulsow, target: (ulong)rig.Player.GameObjectId, after: 0.5f);
        Assert.Multiple(() =>
        {
            Assert.That(before, Is.True);
            Assert.That(rig.Has(held), Is.False);
        });
    }

    // Their own stack wants a press that lands on an enemy; Feint is one, Hell's Ingress or Arcane Crest isn't.
    [TestCase(ArcaneCrest, false)]
    [TestCase(HellsIngress, false)]
    [TestCase(Feint, true)]
    [TestCase(Slice, true)]
    public void TheReapersOwnSacrificeNeedsAnEnemy(uint action, bool gives)
    {
        using var rig = new RotationRig(JobId.Reaper, 100);
        rig.Press(ArcaneCircle, after: 1f);
        rig.Press(action, after: 1f);
        Assert.That(rig.Has(ImmortalSacrifice), Is.EqualTo(gives));
    }

    // Each party member under Circle of Sacrifice gives a stack, the reaper with their next action; then
    // Plentiful Harvest, once Bloodsown Circle is gone, spends them all.
    [Test]
    public void ThePartysSacrificeFeedsPlentifulHarvestAndPerfectio()
    {
        using var rig = new RotationRig(JobId.Reaper, 100, party: true);
        rig.Press(ArcaneCircle, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Others.All(m => m.HasStatus(CircleOfSacrifice)), Is.True);
            Assert.That(rig.Remaining(BloodsownCircle), Is.EqualTo(6f).Within(0.2f));
            Assert.That(rig.Has(ImmortalSacrifice), Is.False);
        });
        rig.Wait(2f);
        // One member at a time, each losing the Circle as they give it.
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(ImmortalSacrifice), Is.InRange(1, 5));
            Assert.That(rig.Others.Count(m => m.HasStatus(CircleOfSacrifice)), Is.EqualTo(7 - rig.Stacks(ImmortalSacrifice)));
        });
        rig.Wait(2f);
        Assert.That(rig.Stacks(ImmortalSacrifice), Is.EqualTo(7));
        rig.Press(Slice, after: 1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(ImmortalSacrifice), Is.EqualTo(8));
            Assert.That(rig.Has(CircleOfSacrifice), Is.False);
            Assert.That(rig.Status(ImmortalSacrifice)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
        rig.Wait(3f);
        rig.Press(PlentifulHarvest);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(ImmortalSacrifice), Is.False);
            Assert.That(rig.Has(IdealHost), Is.True);
            Assert.That(rig.Has(PerfectioOcculta), Is.True);
        });
        // Free under Ideal Host, which it spends.
        rig.Press(Enshroud, after: 0.7f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(Enshrouded), Is.True);
            Assert.That(rig.Has(IdealHost), Is.False);
            Assert.That(rig.Gauge.Reaper.LemureShroud, Is.EqualTo(5));
        });
        rig.Press(Communio);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(PerfectioParata), Is.True);
            Assert.That(rig.Has(PerfectioOcculta), Is.False);
        });
        rig.Press(Perfectio);
        Assert.That(rig.Has(PerfectioParata), Is.False);
    }

    [Test]
    public void PlentifulHarvestGrantsNoPerfectioOccultaBelowLevel100()
    {
        using var rig = new RotationRig(JobId.Reaper, 90, party: true);
        rig.Press(ArcaneCircle, after: 0.1f);
        rig.Wait(6.5f);
        rig.Press(PlentifulHarvest);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(IdealHost), Is.True);
            Assert.That(rig.Has(PerfectioOcculta), Is.False);
        });
    }

    // Enhanced Plentiful Harvest: Perfectio Parata ends on gaining Lemure Shroud.
    [Test]
    public void EnshroudEndsPerfectioParata()
    {
        using var rig = new RotationRig(JobId.Reaper, 100, party: true);
        rig.Press(ArcaneCircle, after: 0.1f);
        rig.Wait(6.5f);
        rig.Press(PlentifulHarvest);
        rig.Press(Enshroud, after: 0.7f);
        rig.Press(Communio);
        FiftyShroud(rig);
        rig.Press(Enshroud, after: 0.7f);
        Assert.That(rig.Has(PerfectioParata), Is.False);
    }

    // An enemy that dies under the player's Death's Design gives 10 Soul, whoever killed it.
    [TestCase(true, 10)]
    [TestCase(false, 0)]
    public void AnEnemyThatDiesUnderDeathsDesignGivesSoul(bool marked, int soul)
    {
        using var rig = new RotationRig(JobId.Reaper, 90);
        if (marked) rig.Press(ShadowOfDeath, after: 1f);
        rig.Dummy.Defeat();
        rig.Wait(0.2f);
        Assert.That(rig.Gauge.Reaper.Soul, Is.EqualTo(soul));
    }

    [TestCase((byte)80, CrestOfTimeBorrowed)]
    [TestCase((byte)90, CrestOfTimeReturned)]
    public void ArcaneCrestGrantsItsBarrier(byte level, ushort crest)
    {
        using var rig = new RotationRig(JobId.Reaper, level);
        rig.Press(ArcaneCrest, after: 0.2f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(crest), Is.EqualTo(5f).Within(0.2f));
            Assert.That(Mitigation.Effective([crest], new DamageType(1, 7)), Is.GreaterThan(0f));
        });
    }
}

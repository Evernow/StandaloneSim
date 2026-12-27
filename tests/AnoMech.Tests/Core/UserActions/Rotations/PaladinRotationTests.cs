using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Paladin at the ultimates' sync levels: the trait-gated combo bonuses, the Requiescat / Divine Might
// spending, the Confiteor route, MP, Iron Will and the low-level mitigation forms.
public class PaladinRotationTests
{
    private const uint FastBlade = 9, RiotBlade = 15, RoyalAuthority = 3539, TotalEclipse = 7381, Prominence = 16457;
    private const uint HolySpirit = 7384, Clemency = 3541, Requiescat = 7383, Confiteor = 16459;
    private const uint BladeOfFaith = 25748, BladeOfTruth = 25749, BladeOfValor = 25750;
    private const uint Atonement = 16460, Supplication = 36918, Sepulchre = 36919, SpiritsWithin = 29, Expiacion = 25747;
    private const uint Sheltron = 3542, HolySheltron = 25746, Sentinel = 17, Intervention = 7382, Cover = 27;
    private const uint CircleOfScorn = 23, IronWill = 28, ReleaseIronWill = 32065, PassageOfArms = 7385;
    private const ushort DivineMight = 2673, AtonementReady = 1902, RequiescatStatus = 1368, ConfiteorReady = 3019, BladeOfHonorReady = 3831;
    private const ushort SheltronStatus = 1856, HolySheltronStatus = 2674, KnightsResolve = 2675, KnightsBenediction = 2676;
    private const ushort SentinelStatus = 74, GuardianStatus = 3829, InterventionStatus = 1174, CoverStatus = 80, Covered = 81;
    private const ushort CircleOfScornDot = 248, IronWillStatus = 79, PassageOfArmsStatus = 1175;

    private static void Mana(RotationRig rig, uint mana) => rig.Fake.BattleCharas.Player.Mana = mana;

    // What one instant press restores, read before any regen tick can land.
    private static int Restored(RotationRig rig, uint actionId)
    {
        var before = (int)rig.Mana;
        rig.Press(actionId, after: 0f);
        return (int)rig.Mana - before;
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void RoyalAuthorityGrantsAtonementReadyFromLevel76(byte level, bool atonement)
    {
        using var rig = new RotationRig(JobId.Paladin, level);
        rig.Press(FastBlade);
        rig.Press(RiotBlade);
        rig.Press(RoyalAuthority);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(DivineMight), Is.True);
            Assert.That(rig.Status(DivineMight)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(AtonementReady), Is.EqualTo(atonement));
        });
    }

    // Divine Magic Mastery II is Royal Authority's at 64: below it there is no Divine Might.
    [TestCase((byte)60, false)]
    [TestCase((byte)70, true)]
    public void RoyalAuthorityGrantsDivineMightFromLevel64(byte level, bool divineMight)
    {
        using var rig = new RotationRig(JobId.Paladin, level);
        rig.Press(FastBlade);
        rig.Press(RiotBlade);
        rig.Press(RoyalAuthority);
        Assert.That(rig.Has(DivineMight), Is.EqualTo(divineMight));
    }

    [TestCase((byte)70, false, 0)]
    [TestCase((byte)80, true, 1000)]
    public void ProminenceGrantsDivineMightAndMpFromLevel72(byte level, bool divineMight, int mp)
    {
        using var rig = new RotationRig(JobId.Paladin, level);
        Mana(rig, 5000);
        rig.Press(TotalEclipse);
        var restored = Restored(rig, Prominence);
        rig.Wait(0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(DivineMight), Is.EqualTo(divineMight));
            Assert.That(restored, Is.EqualTo(mp));
        });
    }

    [Test]
    public void TheComboAndTheAtonementChainRestoreMp()
    {
        using var rig = new RotationRig(JobId.Paladin, 90);
        Mana(rig, 2000);
        rig.Press(FastBlade);
        var riotBlade = Restored(rig, RiotBlade);
        rig.Wait(RotationRig.Gcd);
        rig.Press(RoyalAuthority);
        var atonement = Restored(rig, Atonement);
        rig.Wait(RotationRig.Gcd);
        var supplication = Restored(rig, Supplication);
        rig.Wait(RotationRig.Gcd);
        var sepulchre = Restored(rig, Sepulchre);
        rig.Wait(RotationRig.Gcd);
        var expiacion = Restored(rig, Expiacion);
        Assert.That(new[] { riotBlade, atonement, supplication, sepulchre, expiacion }, Is.EqualTo(new[] { 1000, 400, 400, 400, 500 }));
    }

    [Test]
    public void SpiritsWithinRestoresMpAtLevel70()
    {
        using var rig = new RotationRig(JobId.Paladin, 70);
        Mana(rig, 5000);
        Assert.That(Restored(rig, SpiritsWithin), Is.EqualTo(500));
    }

    [TestCase((byte)70, false)]
    [TestCase((byte)80, true)]
    public void RequiescatGrantsConfiteorReadyFromLevel80(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Paladin, level);
        rig.Press(Requiescat, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Stacks(RequiescatStatus), Is.EqualTo(4));
            Assert.That(rig.Has(ConfiteorReady), Is.EqualTo(ready));
        });
    }

    [Test]
    public void HolySpiritSpendsDivineMightBeforeARequiescatStack()
    {
        using var rig = new RotationRig(JobId.Paladin, 90);
        rig.Press(FastBlade);
        rig.Press(RiotBlade);
        rig.Press(RoyalAuthority);
        rig.Press(Requiescat, after: 0.1f);
        rig.Press(HolySpirit);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(DivineMight), Is.False);
            Assert.That(rig.Stacks(RequiescatStatus), Is.EqualTo(4));
        });
        rig.Press(HolySpirit);
        Assert.That(rig.Stacks(RequiescatStatus), Is.EqualTo(3));
    }

    [Test]
    public void ClemencySpendsARequiescatStack()
    {
        using var rig = new RotationRig(JobId.Paladin, 70);
        rig.Press(Requiescat, after: 0.1f);
        rig.Press(Clemency, target: (ulong)rig.Player.GameObjectId);
        Assert.That(rig.Stacks(RequiescatStatus), Is.EqualTo(3));
    }

    [Test]
    public void ConfiteorOpensNoRouteAtLevel80()
    {
        using var rig = new RotationRig(JobId.Paladin, 80);
        rig.Press(Requiescat, after: 0.1f);
        rig.Press(Confiteor);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Paladin.ConfiteorComboStep, Is.EqualTo(0));
            Assert.That(rig.Has(ConfiteorReady), Is.False);
            Assert.That(rig.Stacks(RequiescatStatus), Is.EqualTo(3));
        });
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void TheBladesStepTheRouteAndValorGrantsBladeOfHonorReadyAtLevel100(byte level, bool honor)
    {
        using var rig = new RotationRig(JobId.Paladin, level);
        rig.Press(FastBlade);
        rig.Press(Requiescat, after: 0.1f);
        rig.Press(Confiteor);
        var steps = new List<int> { rig.Gauge.Paladin.ConfiteorComboStep };
        foreach (var blade in new[] { BladeOfFaith, BladeOfTruth, BladeOfValor })
        {
            rig.Press(blade);
            steps.Add(rig.Gauge.Paladin.ConfiteorComboStep);
        }
        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.EqualTo(new[] { 1, 2, 3, 0 }));
            Assert.That(rig.Has(RequiescatStatus), Is.False);
            Assert.That(rig.Has(BladeOfHonorReady), Is.EqualTo(honor));
            Assert.That(rig.Client.ComboAction, Is.EqualTo(FastBlade));
        });
    }

    // The gauge counts the route's thirty seconds, and a basic combo hit ends it.
    [TestCase(false)]
    [TestCase(true)]
    public void ABasicComboHitOrThirtySecondsEndTheConfiteorRoute(bool combo)
    {
        using var rig = new RotationRig(JobId.Paladin, 90);
        rig.Press(Requiescat, after: 0.7f);
        rig.Press(Confiteor, after: 1f);
        var (step, timer) = (rig.Gauge.Paladin.ConfiteorComboStep, rig.Gauge.Paladin.ConfiteorComboTimer);
        if (combo) rig.Press(FastBlade, after: 0.1f);
        else rig.Wait(30f);
        Assert.Multiple(() =>
        {
            Assert.That(step, Is.EqualTo(1));
            Assert.That(timer, Is.EqualTo(29000).Within(100));
            Assert.That(rig.Gauge.Paladin.ConfiteorComboStep, Is.Zero);
            Assert.That(rig.Gauge.Paladin.ConfiteorComboTimer, Is.Zero);
        });
    }

    [TestCase((byte)70, 4f)]
    [TestCase((byte)80, 6f)]
    public void SheltronIsItsOwnStatusBelowLevel82(byte level, float seconds)
    {
        using var rig = new RotationRig(JobId.Paladin, level);
        rig.Press(Sheltron, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(SheltronStatus), Is.EqualTo(seconds).Within(0.2f));
            Assert.That(rig.Has(HolySheltronStatus), Is.False);
            Assert.That(rig.Has(KnightsResolve), Is.False);
            Assert.That(rig.Gauge.Paladin.OathGauge, Is.EqualTo(50));
            Assert.That(Mitigation.ByStatusId.ContainsKey(SheltronStatus), Is.True);
        });
    }

    [Test]
    public void HolySheltronGrantsItsThreeStatuses()
    {
        using var rig = new RotationRig(JobId.Paladin, 90);
        rig.Press(HolySheltron, after: 0.1f);
        Assert.That(new[] { rig.Has(HolySheltronStatus), rig.Has(KnightsResolve), rig.Has(KnightsBenediction) }, Is.All.True);
    }

    [Test]
    public void SentinelIsSentinelBelowLevel92()
    {
        using var rig = new RotationRig(JobId.Paladin, 90);
        rig.Press(Sentinel, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(SentinelStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Has(GuardianStatus), Is.False);
            Assert.That(Mitigation.Effective([SentinelStatus], default), Is.EqualTo(0.30f).Within(0.001f));
        });
    }

    [TestCase((byte)70, 6f, false)]
    [TestCase((byte)90, 8f, true)]
    public void InterventionGrantsTheKnightsStatusesToItsTargetFromLevel82(byte level, float seconds, bool knights)
    {
        using var rig = new RotationRig(JobId.Paladin, level, party: true);
        var ally = rig.Others.First();
        rig.Press(Intervention, target: (ulong)ally.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(ally.FindStatus(InterventionStatus)?.RemainingTime, Is.EqualTo(seconds).Within(0.2f));
            Assert.That(ally.HasStatus(KnightsResolve), Is.EqualTo(knights));
            Assert.That(ally.HasStatus(KnightsBenediction), Is.EqualTo(knights));
            Assert.That(rig.Has(KnightsResolve), Is.False);
        });
    }

    [Test]
    public void CoverMarksTheCovererAndTheCovered()
    {
        using var rig = new RotationRig(JobId.Paladin, 70, party: true);
        var ally = rig.Others.First();
        rig.Press(Cover, target: (ulong)ally.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(CoverStatus), Is.EqualTo(12f).Within(0.2f));
            Assert.That(ally.FindStatus(Covered)?.RemainingTime, Is.EqualTo(12f).Within(0.2f));
            Assert.That(rig.Gauge.Paladin.OathGauge, Is.EqualTo(50));
        });
    }

    [Test]
    public void CircleOfScornLeavesItsDotOnTheDummy()
    {
        using var rig = new RotationRig(JobId.Paladin, 70);
        rig.Press(CircleOfScorn, after: 0.1f);
        var dot = rig.DummyStatus(CircleOfScornDot);
        Assert.Multiple(() =>
        {
            Assert.That(dot?.RemainingTime, Is.EqualTo(15f).Within(0.2f));
            Assert.That(dot?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
        });
    }

    [Test]
    public void IronWillHoldsUntilReleased()
    {
        using var rig = new RotationRig(JobId.Paladin, 70);
        rig.Press(IronWill, after: 30f);
        var held = rig.Status(IronWillStatus);
        rig.Press(ReleaseIronWill, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(held?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(IronWillStatus), Is.False);
        });
    }

    [Test]
    public void PassageOfArmsEndsOnTheNextAction()
    {
        using var rig = new RotationRig(JobId.Paladin, 70);
        rig.Press(PassageOfArms, after: 1f);
        var channelled = rig.Has(PassageOfArmsStatus);
        rig.Press(FastBlade, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(channelled, Is.True);
            Assert.That(rig.Has(PassageOfArmsStatus), Is.False);
        });
    }

    [Test]
    public void PassageOfArmsEndsWhenThePaladinTurns()
    {
        using var rig = new RotationRig(JobId.Paladin, 70);
        rig.Press(PassageOfArms, after: 1f);
        rig.Fake.BattleCharas.Player.Rotation += 0.5f;
        rig.Wait(0.1f);
        Assert.That(rig.Has(PassageOfArmsStatus), Is.False);
    }
}

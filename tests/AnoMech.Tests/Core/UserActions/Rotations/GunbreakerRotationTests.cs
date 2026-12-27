using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Gunbreaker at the ultimates' sync levels: the cartridge cap and Bloodfest, both routes on
// AmmoComboStep, the trait-gated Ready statuses, Brutal Shell, DoTs, Royal Guard and the low-level forms.
public class GunbreakerRotationTests
{
    private const uint KeenEdge = 16137, BrutalShell = 16139, SolidBarrel = 16145, BurstStrike = 16162, FatedCircle = 16163;
    private const uint GnashingFang = 16146, SavageClaw = 16147, WickedTalon = 16150, Bloodfest = 16164;
    private const uint ReignOfBeasts = 36937, NobleBlood = 36938, LionHeart = 36939, NoMercy = 16138, SonicBreak = 16153, BowShock = 16159;
    private const uint HeartOfStone = 16161, HeartOfCorundum = 25758, Nebula = 16148, Aurora = 16151, RoyalGuard = 16142, ReleaseRoyalGuard = 32068;
    private const ushort BloodfestStatus = 5051, ReadyToReign = 3840, ReadyToBlast = 2686, ReadyToRaze = 3839, BrutalShellStatus = 1898;
    private const ushort HeartOfStoneStatus = 1840, HeartOfCorundumStatus = 2683, NebulaStatus = 1834, GreatNebula = 3838, AuroraStatus = 1835;
    private const ushort SonicBreakDot = 1837, BowShockDot = 1838, RoyalGuardStatus = 1833;

    // The server's timer: the client counts down from what it was last sent.
    private static float Left(RotationRig rig, ushort statusId) => rig.Player.FindStatus(statusId)?.RemainingTime ?? 0f;

    private static void SolidBarrelCombo(RotationRig rig)
    {
        rig.Press(KeenEdge);
        rig.Press(BrutalShell);
        rig.Press(SolidBarrel);
    }

    [TestCase((byte)80, 2)]
    [TestCase((byte)90, 3)]
    public void TheComboFillsCartridgesToTheLevelsCap(byte level, int cap)
    {
        using var rig = new RotationRig(JobId.Gunbreaker, level);
        for (var i = 0; i < 4; i++) SolidBarrelCombo(rig);
        Assert.That(rig.Gauge.Gunbreaker.Ammo, Is.EqualTo(cap));
    }

    [TestCase((byte)80, 2, 4)]
    [TestCase((byte)90, 3, 6)]
    public void BloodfestAddsCartridgesOverTheCapUntilItEnds(byte level, int cap, int raised)
    {
        using var rig = new RotationRig(JobId.Gunbreaker, level);
        for (var i = 0; i < 3; i++) SolidBarrelCombo(rig);
        rig.Press(Bloodfest, after: 0.1f);
        var during = rig.Gauge.Gunbreaker.Ammo;
        var status = rig.Remaining(BloodfestStatus);
        rig.Wait(31f);
        Assert.Multiple(() =>
        {
            Assert.That(during, Is.EqualTo(raised));
            Assert.That(status, Is.EqualTo(30f).Within(0.2f));
            Assert.That(rig.Has(ReadyToReign), Is.False);
            Assert.That(rig.Gauge.Gunbreaker.Ammo, Is.EqualTo(cap));
        });
    }

    [Test]
    public void BloodfestGrantsReadyToReignAtLevel100()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        rig.Press(Bloodfest, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Gunbreaker.Ammo, Is.EqualTo(3));
            Assert.That(rig.Has(ReadyToReign), Is.True);
        });
    }

    [Test]
    public void TheReignRouteStepsThreeAndFour()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        rig.Press(KeenEdge);
        rig.Press(Bloodfest, after: 0.1f);
        var steps = new List<int>();
        foreach (var step in new[] { ReignOfBeasts, NobleBlood, LionHeart })
        {
            rig.Press(step);
            steps.Add(rig.Gauge.Gunbreaker.AmmoComboStep);
        }
        Assert.Multiple(() =>
        {
            Assert.That(steps, Is.EqualTo(new[] { 3, 4, 0 }));
            Assert.That(rig.Has(ReadyToReign), Is.False);
            Assert.That(rig.Client.ComboAction, Is.EqualTo(KeenEdge));
        });
    }

    [Test]
    public void GnashingFangAndReignOfBeastsBreakEachOther()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        rig.Press(Bloodfest, after: 0.1f);
        rig.Press(ReignOfBeasts);
        rig.Press(GnashingFang);
        var fang = rig.Gauge.Gunbreaker.AmmoComboStep;
        rig.Press(ReignOfBeasts);
        Assert.Multiple(() =>
        {
            Assert.That(fang, Is.EqualTo(1));
            Assert.That(rig.Gauge.Gunbreaker.AmmoComboStep, Is.EqualTo(3));
        });
    }

    [Test]
    public void SolidBarrelAfterTheGnashingFangRouteStillAddsACartridge()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 90);
        rig.Press(Bloodfest, after: 0.1f);
        rig.Press(KeenEdge);
        rig.Press(BrutalShell);
        rig.Press(GnashingFang);
        rig.Press(SavageClaw);
        rig.Press(WickedTalon);
        var ammo = rig.Gauge.Gunbreaker.Ammo;
        rig.Press(SolidBarrel);
        Assert.That(rig.Gauge.Gunbreaker.Ammo, Is.EqualTo(ammo + 1));
    }

    [TestCase((byte)80, false)]
    [TestCase((byte)90, true)]
    public void BurstStrikeGrantsReadyToBlastFromLevel86(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Gunbreaker, level);
        SolidBarrelCombo(rig);
        rig.Press(BurstStrike, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Gauge.Gunbreaker.Ammo, Is.Zero);
            Assert.That(rig.Has(ReadyToBlast), Is.EqualTo(ready));
        });
    }

    [TestCase((byte)90, false)]
    [TestCase((byte)100, true)]
    public void FatedCircleGrantsReadyToRazeFromLevel96(byte level, bool ready)
    {
        using var rig = new RotationRig(JobId.Gunbreaker, level);
        SolidBarrelCombo(rig);
        rig.Press(FatedCircle, after: 0.1f);
        Assert.That(rig.Has(ReadyToRaze), Is.EqualTo(ready));
    }

    [Test]
    public void BrutalShellsComboGrantsItsBarrier()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 70);
        rig.Press(KeenEdge);
        rig.Press(BrutalShell);
        Assert.Multiple(() =>
        {
            Assert.That(Left(rig, BrutalShellStatus), Is.EqualTo(27.5f).Within(0.2f));
            Assert.That(Mitigation.ShieldFraction([BrutalShellStatus]), Is.GreaterThan(0f));
        });
    }

    [Test]
    public void BrutalShellOutOfComboGrantsNoBarrier()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 70);
        rig.Press(BrutalShell);
        Assert.That(rig.Has(BrutalShellStatus), Is.False);
    }

    [Test]
    public void HeartOfStoneIsHeartOfStoneBelowLevel82AndSharesBrutalShell()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 80, party: true);
        var ally = rig.Others.First();
        rig.Press(KeenEdge);
        rig.Press(BrutalShell);
        rig.Press(HeartOfStone, target: (ulong)ally.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(ally.FindStatus(HeartOfStoneStatus)?.RemainingTime, Is.EqualTo(7f).Within(0.2f));
            Assert.That(ally.HasStatus(HeartOfCorundumStatus), Is.False);
            Assert.That(ally.FindStatus(BrutalShellStatus)?.RemainingTime, Is.EqualTo(30f).Within(0.2f));
        });
    }

    [Test]
    public void HeartOfCorundumOnSelfLeavesBrutalShellAsItWas()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 90);
        rig.Press(KeenEdge);
        rig.Press(BrutalShell, after: 10f);
        var before = Left(rig, BrutalShellStatus);
        rig.Press(HeartOfCorundum, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Has(HeartOfCorundumStatus), Is.True);
            Assert.That(Left(rig, BrutalShellStatus), Is.EqualTo(before - 0.1f).Within(0.05f));
        });
    }

    [Test]
    public void NebulaIsNebulaBelowLevel92()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 90);
        rig.Press(Nebula, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(rig.Remaining(NebulaStatus), Is.EqualTo(15f).Within(0.2f));
            Assert.That(rig.Has(GreatNebula), Is.False);
            Assert.That(Mitigation.Effective([NebulaStatus], default), Is.EqualTo(0.30f).Within(0.001f));
        });
    }

    [Test]
    public void SonicBreakAndBowShockLeaveTheirDotsOnTheDummy()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 70);
        rig.Press(NoMercy, after: 0f);
        rig.Press(BowShock, after: 0f);
        rig.Press(SonicBreak, after: 0.1f);
        Assert.Multiple(() =>
        {
            foreach (var dot in new[] { SonicBreakDot, BowShockDot })
            {
                Assert.That(rig.DummyStatus(dot)?.RemainingTime, Is.EqualTo(15f).Within(0.2f));
                Assert.That(rig.DummyStatus(dot)?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            }
        });
    }

    [Test]
    public void AuroraRegeneratesItsTarget()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 70);
        rig.Press(Aurora, target: (ulong)rig.Player.GameObjectId, after: 0.1f);
        Assert.That(rig.Remaining(AuroraStatus), Is.EqualTo(18f).Within(0.2f));
    }

    [Test]
    public void RoyalGuardHoldsUntilReleased()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 70);
        rig.Press(RoyalGuard, after: 30f);
        var held = rig.Status(RoyalGuardStatus);
        rig.Press(ReleaseRoyalGuard, after: 0.1f);
        Assert.Multiple(() =>
        {
            Assert.That(held?.SourceEntityId, Is.EqualTo(rig.PlayerEntityId));
            Assert.That(rig.Has(RoyalGuardStatus), Is.False);
        });
    }

    // The route's time left is on the gauge, for the plugins that read it there.
    [Test]
    public void TheGaugeTellsTheTimeLeftOnTheRoute()
    {
        using var rig = new RotationRig(JobId.Gunbreaker, 100);
        var idle = rig.Gauge.Gunbreaker.MaxTimerDuration;
        rig.Press(Bloodfest, after: 1f);
        rig.Press(GnashingFang, after: 5f);
        var during = rig.Gauge.Gunbreaker.MaxTimerDuration;
        rig.Wait(27f);
        Assert.Multiple(() =>
        {
            Assert.That((int)idle, Is.EqualTo(0));
            Assert.That((int)during, Is.InRange(24000, 26000));
            Assert.That((int)rig.Gauge.Gunbreaker.MaxTimerDuration, Is.EqualTo(0));
        });
    }
}

using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P3HelloWorld;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Every roll is pinned: the defamations carry red, and every patch's towers are cardinal with red
// at N (0,-14) and E (14,0), blue at S (0,14) and W (-14,0). First patch: MT OT defamation, RH SH
// blue tether, M1 M2 stack, R C Christmas tether; each patch every pair steps one role along.
//
//   31.86  towers: MT N (0,-15.6), OT E (15.4,0), M1 W (-11.7,4.3), M2 S (-4.3,11.7).
//   32.12  stacks M1+RH (-9.9,6.1), M2+SH (-6.1,9.9); defamations MT+R (-7.7,-12.3), OT+C (12.3,7.7).
//   33.4   RH SH step onto M1 M2 for blue, R C onto MT OT for red; the blue tether breaks as they part.
//   ~37    R and C meet at (7.8,-13.4) and (13.4,-7.7), breaking the Christmas tether.
//   38.00  MT OT M1 M2's rots run out; the bursts land 0.09s later and spend their tower debuffs.
//   95.34  last patch: R and C hold the stacks at (-11.7,4.4) and (-4.4,11.8), M1 and M2 beside them
//          (-10,6.2) (-6.2,10.1), MT and OT between (-6.8,6.9); M1 and M2 part to (3.4,7.3) and away.
//
// A run pauses 5s after its first death; a death from 11.00 to 108.45 wipes everyone else at once.
public class TopP3HelloWorldScenarioTests
{
    private static readonly Vector2 OutsideArena = new(0, 20.5f);

    internal static void Pin(TopP3HelloWorldStateOverrides o)
    {
        o.DefamationColor = DefamationRot.Red;
        o.Towers = Enumerable.Range(0, 4).Select(_ => new HelloWorldTowers(false, 0)).ToList();
        o.Role[MainTank] = HelloWorldRole.Defamation;
        o.Role[OffTank] = HelloWorldRole.Defamation;
        o.Role[RegenHealer] = HelloWorldRole.Remote;
        o.Role[ShieldHealer] = HelloWorldRole.Remote;
        o.Role[MeleeDpsA] = HelloWorldRole.Stack;
        o.Role[MeleeDpsB] = HelloWorldRole.Stack;
        o.Role[PhysRangedDps] = HelloWorldRole.Local;
        o.Role[CasterDps] = HelloWorldRole.Local;
    }

    private static NegativeRun<TopP3HelloWorldScenario> HelloWorld(PartyRole player)
        => Negative<TopP3HelloWorldScenario>(player)
            .Overrides<TopP3HelloWorldStateOverrides>(Pin);

    [Test]
    public void DyingDuringTheLoopWipes()
        => HelloWorld(RegenHealer)
            .TeleportAt(15f, to: OutsideArena)
            .ShouldKill(TheEnvironment, RegenHealer)
            .ShouldKill(ActionId.HelloWorld, AllBut(RegenHealer));

    // M1 leaves W for the middle before the towers snapshot; RH keeps beside it, far from every tower.
    [Test]
    public void UnsoakedTowerWipes()
        => HelloWorld(MeleeDpsA)
            .TeleportAt(31f, to: new(-3, 3))
            .ShouldKill(ActionId.LatentPerformanceDefectUnsoaked, PerRole.All);

    // Each in the tower beside its holder, out of reach of the holder's rot.
    [TestCase(RegenHealer, -14f, -3f, ActionId.LatentPerformanceDefect)]
    [TestCase(PhysRangedDps, -4f, -12f, ActionId.CascadingLatentDefect)]
    public void SoakingWithoutTheTowersRotWipes(PartyRole player, float x, float z, uint tower)
        => HelloWorld(player)
            .TeleportAt(31f, to: new(x, z))
            .ShouldKill(tower, PerRole.All);

    // After the towers snapshot and RH's last look, so RH is left at M1's old spot.
    [Test]
    public void StackNobodySharesWipes()
        => HelloWorld(MeleeDpsA)
            .TeleportAt(31.95f, to: new(-16, 8))
            .ShouldKill(ActionId.CriticalSynchronizationBug, PerRole.All);

    [Test]
    public void StackOnAChristmasTetherWipes()
        => HelloWorld(PhysRangedDps)
            .TeleportAt(31.95f, to: new(-2, 9))
            .ShouldKill(ActionId.CriticalSynchronizationBug, PerRole.All);

    // Still in M2's stack, but OT's defamation reaches it.
    [Test]
    public void DefamationOnABlueTetherWipes()
        => HelloWorld(ShieldHealer)
            .TeleportAt(31.95f, to: new(-0.9f, 9.7f))
            .ShouldKill(ActionId.CriticalOverflowBug, PerRole.All);

    [Test]
    public void ChristmasTetherMissingItsDefamationWipes()
        => HelloWorld(PhysRangedDps)
            .TeleportAt(31.95f, to: new(-12, 10))
            .ShouldKill(ActionId.CriticalOverflowBug, PerRole.All);

    [Test]
    public void CatchingARotNotMeantForYouWipes()
        => HelloWorld(CasterDps)
            .TeleportAt(33f, to: new(-4.3f, 11.7f))
            .ShouldKill(ActionId.CriticalPerformanceBug, PerRole.All);

    // RH never steps onto M1, whose rot runs out at 38.
    [Test]
    public void NotTakingYourRotWipes()
        => HelloWorld(RegenHealer)
            .FreezeAt(32.5f)
            .ShouldKill(ActionId.CriticalPerformanceBug, PerRole.All);

    // RH, carrying blue, steps 3y from MT just before MT's red rot bursts.
    [Test]
    public void StandingInSomeoneElsesRotBurstKills()
        => HelloWorld(RegenHealer)
            .TeleportAt(37.9f, to: new(0, -12.6f))
            .ShouldKill(ActionId.CriticalUnderflowBug, RegenHealer)
            .ShouldKill(ActionId.HelloWorld, AllBut(RegenHealer));

    [Test]
    public void RotBurstWithoutItsTowerDebuffKillsItsHolder()
        => HelloWorld(OffTank)
            .At(35f, p => p.Member(MainTank)!.RemoveStatus(StatusId.HWRedTower))
            .ShouldKill(ActionId.CriticalUnderflowBug, MainTank)
            .ShouldKill(ActionId.HelloWorld, AllBut(MainTank));

    // With MT's rot gone, nothing spends MT's tower debuff before it runs out at 42.78. Once R has
    // stepped off MT with its own red, which MT would catch otherwise.
    [Test]
    public void TowerDebuffOutlivingItsRotWipes()
        => HelloWorld(OffTank)
            .At(36.5f, p => p.Member(MainTank)!.RemoveStatus(StatusId.HWRedRot))
            .ShouldKill(ActionId.CascadingLatentDefectExpired, PerRole.All);

    // Right after the stacks and defamations, whose Magic Vulnerability Up everyone still carries.
    [Test]
    public void BreakingTheBlueTetherInsideTheVulnerabilityKills()
        => HelloWorld(RegenHealer)
            .TeleportAt(32.15f, to: new(-15, -3))
            .ShouldKill(ActionId.HwTetherBreak, PerRole.All);

    // The second break's first hit lands on the vulnerability stacks the first one left.
    [Test]
    public void BreakingBothTethersAtOnceKills()
        => HelloWorld(RegenHealer)
            .TeleportAt(33.1f, to: new(-15, -3))
            .MoveBotAt(33.1f, PhysRangedDps, to: new(10, 0))
            .ShouldKill(ActionId.HwTetherBreak, PerRole.All);

    // Last patch: M1 stays within 9y of where M2 parts to.
    [Test]
    public void UnbrokenBlueTetherWipesWhenItExpires()
        => HelloWorld(MeleeDpsA)
            .TeleportAt(96f, to: new(0, 4))
            .ShouldKill(ActionId.HwTetherFail, PerRole.All);

    [Test]
    public void LatentDefectRunningOutKills()
        => HelloWorld(MainTank)
            .At(30f, p => p.Member(PhysRangedDps)!.FindStatus(StatusId.HWNeedDefamation)!.Reapply(1f, 0))
            .ShouldKill(ActionId.LatentDefectExpired, PhysRangedDps)
            .ShouldKill(ActionId.HelloWorld, AllBut(PhysRangedDps));

    // Run out before R shares its first stack.
    [Test]
    public void LatentSynchronizationBugRunningOutKills()
        => HelloWorld(MainTank)
            .At(30f, p => p.Member(PhysRangedDps)!.FindStatus(StatusId.HWNeedStack)!.Reapply(1f, 0))
            .ShouldKill(ActionId.LatentSynchronizationDefect, PhysRangedDps)
            .ShouldKill(ActionId.HelloWorld, AllBut(PhysRangedDps));

    [Test]
    public void CriticalErrorWithoutAnOverflowDebuggerKills()
        => HelloWorld(MainTank)
            .At(110f, p => p.Member(RegenHealer)!.RemoveStatus(StatusId.HWImmuneDefamation))
            .ShouldKill(ActionId.CriticalError, RegenHealer);
}

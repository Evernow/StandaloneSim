using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P6AlphaOmega;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Top.TopConstants;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Cosmo Arrow 2 + Wave Cannon 2, as its practice starts it (92s), every roll pinned: In first, the
// second Wave Cannon's first proteans on MT OT RH SH, its wild charge on MT. Cosmo Arrow lines run
// the full arena both ways, at x = c and z = c.
//
//   106.27 first set: In first the cross |c| < 5, Out first the bands 10 < |c| < 20; 108.28 the other set.
//   108.63 on, every 2s, rolling lines |c - line| < 2.5:
//          In first  ±7.5 / ±7.5 ±12.5 / ±2.5 ±17.5 / ±2.5 / ±7.5 / ±12.5 / ±17.5
//          Out first ±7.5 / ±2.5 ±7.5 / ±2.5 ±12.5 / ±7.5 ±17.5 / ±12.5 / ±17.5
//   115.71 proteans from the centre on MT OT RH SH; 117.715 on M1 M2 R C. Anyone else in one dies.
//   124.04 Wild Charge on MT: the second invuln (MT) lined up at (0,5.4), OT at (0,7), the rest from (0,9.3) to (0,11.2).
public class TopP6AlphaOmegaScenarioTests
{
    private const int Lpdu = 1;

    // LPDU: Wave Cannon 1 proteans on the clock MT N, C NE, OT E, M2 SE, SH S, M1 SW, RH W, R NW;
    // meteors in the same spots with MT and R, and SH and OT, swapped.
    private static readonly Dictionary<PartyRole, float> LpduWaveCannonClock = new()
    {
        [MainTank] = 0f, [CasterDps] = 45f, [OffTank] = 90f, [MeleeDpsB] = 135f,
        [ShieldHealer] = 180f, [MeleeDpsA] = 225f, [RegenHealer] = 270f, [PhysRangedDps] = 315f,
    };
    private static readonly Dictionary<PartyRole, float> LpduMeteorClock = new()
    {
        [PhysRangedDps] = 0f, [CasterDps] = 45f, [ShieldHealer] = 90f, [MeleeDpsB] = 135f,
        [OffTank] = 180f, [MeleeDpsA] = 225f, [RegenHealer] = 270f, [MainTank] = 315f,
    };

    [TestCase(P6Practice.WaveCannonOne, 81.8f)]
    [TestCase(P6Practice.CosmoMeteor, 182.7f)]
    public void LpduSpreadsTakeTheirOwnClockSpots(P6Practice practice, float spread)
    {
        var (run, at) = LpduSpots(practice, 1, o => { }, spread + 2f, spread);
        var clock = practice == P6Practice.CosmoMeteor ? LpduMeteorClock : LpduWaveCannonClock;
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var (role, expected) in clock)
                Assert.That(BearingOff(at[spread][role], expected), Is.LessThan(25f), $"{role} at {at[spread][role]}, expected {expected}");
        });
    }

    // Cosmo Memory and the autos after it: the party stands in front of C (S), OT away from it near B (E).
    [Test]
    public void LpduOpensInFrontOfMarkerCWithTheOffTankNearB([Values(1, 2, 3)] int seed)
    {
        float[] opening = [8f, 14f, 19f];
        var (run, at) = LpduSpots(P6Practice.WholePhase, seed, o => { }, 20f, opening);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var time in opening)
            {
                foreach (var role in AllBut(MainTank, OffTank))
                    Assert.That(BearingOff(at[time][role], 180f), Is.LessThan(12f), $"{role} at {at[time][role]} at {time}");
                Assert.That(BearingOff(at[time][OffTank], 90f), Is.LessThan(12f), $"OT at {at[time][OffTank]} at {time}");
            }
        });
    }

    // The whole party dodges Cosmo Arrow 1 in front of marker 2 (SE) and stays there for Cosmo Dive 1,
    // MT leaving through the boss toward marker 4 (NW) and OT toward marker 1 (NE).
    [Test]
    public void LpduTakesCosmoArrowOneAndDiveOneInFrontOfMarkerTwo([Values] bool inFirst, [Values(1, 2, 3)] int seed)
    {
        float[] dodging = [28f, 31f, 34f, 37f, 39f];
        const float dive = 44.6f;
        var (run, at) = LpduSpots(P6Practice.CosmoArrowOne, seed, o => o.FirstArrowInFirst = inFirst, 47f, [.. dodging, dive]);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var time in dodging)
            foreach (var role in PerRole.All)
                Assert.That(at[time][role] is { X: > 1, Y: > 1 }, Is.True, $"{role} at {at[time][role]} at {time}, expected south-east");
            foreach (var role in AllBut(MainTank, OffTank))
                Assert.That(BearingOff(at[dive][role], 135f), Is.LessThan(12f), $"{role} at {at[dive][role]} for the stack");
            Assert.That(BearingOff(at[dive][MainTank], 315f), Is.LessThan(12f), $"MT at {at[dive][MainTank]}");
            Assert.That(BearingOff(at[dive][OffTank], 45f), Is.LessThan(12f), $"OT at {at[dive][OffTank]}");
        });
    }

    // Both proteans of Wave Cannon 2 find each corner's pair past its last dodge: tanks and healers
    // stepped sideways into the north and south lanes, damage dealers up or down into the west and east.
    [Test]
    public void LpduEndsCosmoArrowTwoInTheCardinalLanes([Values] bool inFirst, [Values(1, 2, 3)] int seed)
    {
        float[] proteans = [115.65f, 117.65f];
        var (run, at) = LpduSpots(P6Practice.CosmoArrowTwo, seed, o => o.SecondArrowInFirst = inFirst, 127f, proteans);
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var time in proteans)
            {
                void Lane(PartyRole role, bool there, string lane) => Assert.That(there, Is.True, $"{role} at {at[time][role]} at {time}, expected {lane}");
                Lane(MainTank, at[time][MainTank] is { X: > -5 and < -1, Y: < -5 }, "the north lane's west half");
                Lane(OffTank, at[time][OffTank] is { X: > 1 and < 5, Y: < -5 }, "the north lane's east half");
                Lane(RegenHealer, at[time][RegenHealer] is { X: > -5 and < -1, Y: > 5 }, "the south lane's west half");
                Lane(ShieldHealer, at[time][ShieldHealer] is { X: > 1 and < 5, Y: > 5 }, "the south lane's east half");
                Lane(PhysRangedDps, at[time][PhysRangedDps] is { X: < -5, Y: > -5 and < -1 }, "the west lane's north half");
                Lane(MeleeDpsA, at[time][MeleeDpsA] is { X: < -5, Y: > 1 and < 5 }, "the west lane's south half");
                Lane(CasterDps, at[time][CasterDps] is { X: > 5, Y: > -5 and < -1 }, "the east lane's north half");
                Lane(MeleeDpsB, at[time][MeleeDpsB] is { X: > 5, Y: > 1 and < 5 }, "the east lane's south half");
            }
        });
    }

    private static float BearingOff(Vector2 spot, float expected) => MathF.Abs(Compass.Turn((Compass.Bearing(spot) + 360f) % 360f, expected));

    private static (ScenarioRun Run, Dictionary<float, Dictionary<PartyRole, Vector2>> At) LpduSpots(
        P6Practice practice, int seed, Action<TopP6AlphaOmegaStateOverrides> tweak, float stopAt, params float[] times)
    {
        var at = times.ToDictionary(time => time, _ => new Dictionary<PartyRole, Vector2>());
        var run = ScenarioRun.Execute(typeof(TopP6AlphaOmegaScenario), Lpdu, seed, new ScenarioRunOptions
        {
            PlayerRole = MainTank,
            StopAt = stopAt,
            Overrides = o =>
            {
                var overrides = (TopP6AlphaOmegaStateOverrides)o;
                overrides.Practice = practice;
                tweak(overrides);
            },
            Probe = p =>
            {
                foreach (var time in times.Where(p.Crossed))
                foreach (var role in PerRole.All)
                    if (p.Member(role) is { } member) at[time][role] = new Vector2(member.Position.X, member.Position.Z);
            },
        });
        return (run, at);
    }

    private const float WildChargeLinedUp = 123.74f;

    private static NegativeRun<TopP6AlphaOmegaScenario> WaveCannon2(PartyRole player, Action<TopP6AlphaOmegaStateOverrides>? tweak = null)
        => Practice(P6Practice.CosmoArrowTwo, player, o =>
        {
            o.SecondArrowInFirst = true;
            o.ProteanFirstWave[1] = [MainTank, OffTank, RegenHealer, ShieldHealer];
            o.WildChargeTargets[1] = MainTank;
            tweak?.Invoke(o);
        });

    private static NegativeRun<TopP6AlphaOmegaScenario> WaveCannon2(PartyRole player, bool inFirst)
        => WaveCannon2(player, o => o.SecondArrowInFirst = inFirst);

    private static NegativeRun<TopP6AlphaOmegaScenario> Practice(P6Practice practice, PartyRole player, Action<TopP6AlphaOmegaStateOverrides>? tweak = null)
        => Negative<TopP6AlphaOmegaScenario>(player)
            .Overrides<TopP6AlphaOmegaStateOverrides>(o =>
            {
                o.Practice = practice;
                tweak?.Invoke(o);
            });

    [Test]
    public void DiesWalkingIntoWall()
        => WaveCannon2(RegenHealer)
            .TeleportAt(101.67f, to: new(0, 20.5f))
            .ShouldKill(TheEnvironment, RegenHealer);

    [TestCase(true)]
    [TestCase(false)]
    public void DiesToFirstCosmoArrow(bool inFirst)
        => WaveCannon2(RegenHealer, inFirst)
            .TeleportAt(101.67f, to: inFirst ? new(3, 8) : new(8, 15))
            .ShouldKill(ActionId.CosmoArrowOmen, RegenHealer);

    // In the second set either way, clear of the rolling lines that land with it.
    [TestCase(true)]
    [TestCase(false)]
    public void DiesToSecondCosmoArrow(bool inFirst)
        => WaveCannon2(RegenHealer, inFirst)
            .TeleportAt(106.87f, to: new(3, 13))
            .ShouldKill(ActionId.CosmoArrowOmen, RegenHealer);

    [TestCase(true)]
    [TestCase(false)]
    public void DiesToFirstRollingLine(bool inFirst)
        => WaveCannon2(RegenHealer, inFirst)
            .TeleportAt(107.17f, to: new(7.5f, 7.5f))
            .ShouldKill(ActionId.CosmoArrowDamage, RegenHealer);

    [TestCase(true)]
    [TestCase(false)]
    public void DiesToRollingLineComingBackIn(bool inFirst)
        => WaveCannon2(RegenHealer, inFirst)
            .TeleportAt(110.73f, to: new(2, 8))
            .ShouldKill(ActionId.CosmoArrowDamage, RegenHealer);

    [TestCase(true)]
    [TestCase(false)]
    public void DiesToLastRollingLineAtTheEdge(bool inFirst)
        => WaveCannon2(RegenHealer, inFirst)
            .TeleportAt(116.74f, to: new(17.5f, 0))
            .ShouldKill(ActionId.CosmoArrowDamage, RegenHealer);

    // In MT's line for the first protean, then back on its own spot for its own.
    [Test]
    public void SecondProteanTargetHitByFirstProteanDies()
        => WaveCannon2(MeleeDpsA)
            .TeleportAt(115.34f, to: new(2, -6))
            .TeleportAt(115.84f, to: new(-11, 11))
            .TeleportAt(117.24f, to: new(-9, 9))
            .ShouldKill(ActionId.WaveCannonProtean, MeleeDpsA);

    [Test]
    public void FirstProteanTargetInSecondProteanDies()
        => WaveCannon2(MainTank)
            .TeleportAt(117.24f, to: new(-6, 6))
            .ShouldKill(ActionId.WaveCannonProtean, MainTank);

    // In MT's line, and MT, held on its way north, in RH's.
    [Test]
    public void OverlappingFirstProteansKillBoth()
        => WaveCannon2(RegenHealer)
            .MoveBotAt(115.34f, MainTank, to: new(0, -12))
            .TeleportAt(115.34f, to: new(1, -6))
            .ShouldKill(ActionId.WaveCannonProtean, MainTank, RegenHealer);

    [TestCase(OffTank)]
    [TestCase(CasterDps)]
    public void LeavingWildChargeKillsTheStack(PartyRole leaver)
        => WaveCannon2(leaver)
            .TeleportAt(122.64f, to: new(-10, 0))
            .ShouldKill(ActionId.WaveCannonWildCharge, AllBut(leaver));

    [Test]
    public void WildChargeFollowsItsTarget()
        => WaveCannon2(CasterDps, o => o.WildChargeTargets[1] = CasterDps)
            .TeleportAt(122.64f, to: new(-10, 0))
            .ShouldKill(ActionId.WaveCannonWildCharge, CasterDps);

    [TestCase(RegenHealer)]
    [TestCase(MeleeDpsA)]
    public void NonTankFirstInWildChargeDies(PartyRole player)
        => WaveCannon2(player)
            .TeleportAt(WildChargeLinedUp, to: new(0, 5))
            .ShouldKill(ActionId.WaveCannonWildCharge, player);

    [TestCase(RegenHealer)]
    [TestCase(MeleeDpsA)]
    public void NonTankSecondInWildChargeDies(PartyRole player)
        => WaveCannon2(player)
            .MoveBotAt(WildChargeLinedUp, MainTank, to: new(0, 6))
            .TeleportAt(WildChargeLinedUp, to: new(0, 6.5f))
            .ShouldKill(ActionId.WaveCannonWildCharge, player);

    // Each Wave Cannon's line has its invuln tank at the head (0,5.4): the off tank for the first,
    // the main tank for the second. A human there needs 51%, then 43%, of its own.
    [Test]
    public void FrontTankWithoutMitigationDiesToTheFirstWildCharge()
        => Practice(P6Practice.WaveCannonOne, OffTank, o => o.WildChargeTargets[0] = MainTank)
            .WithMitigationChecks()
            .TeleportAt(89.5f, to: new(0, 5.4f))
            .ShouldKill(ActionId.WaveCannonWildCharge, OffTank);

    [Test]
    public void FrontTankWithoutMitigationDiesToTheSecondWildCharge()
        => WaveCannon2(MainTank)
            .WithMitigationChecks()
            .TeleportAt(WildChargeLinedUp, to: new(0, 5.4f))
            .ShouldKill(ActionId.WaveCannonWildCharge, MainTank);

    [Test]
    public void AnInvulnCarriesTheFrontTankThroughTheWildCharge()
    {
        var run = ScenarioRun.Execute(typeof(TopP6AlphaOmegaScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = OffTank,
            UserActionsEnabled = true,
            StopAt = 92f,
            Takeovers = [new Takeover(89.5f, new(0, 5.4f))],
            Overrides = o =>
            {
                var overrides = (TopP6AlphaOmegaStateOverrides)o;
                overrides.Practice = P6Practice.WaveCannonOne;
                overrides.WildChargeTargets[0] = MainTank;
            },
            Probe = p =>
            {
                if (p.Crossed(89.6f)) p.Member(OffTank)!.AddStatus(StatusId.Holmgang, 10f);
            },
        });
        Assert.That(run.Passed, run.ToString);
    }

    // Cosmo Dive 2's party goes to r12 at a bearing its Unlimited Wave Cannon decides: pinned to 88,
    // the left dive tank (MT) at r7 on bearing 223. A human needs 43% of its own on the buster.
    [Test]
    public void TankWithoutMitigationDiesToTheSecondCosmoDivesTankbuster()
        => Practice(P6Practice.CosmoDiveTwo, MainTank, o => o.Exaflares[1] = new ExaflareSweep(0, 1))
            .WithMitigationChecks()
            .TeleportAt(158f, to: new(-4.77f, 5.12f))
            .ShouldKill(ActionId.CosmoDive_7BA7, MainTank);

    // Frozen, the main tank never presses Cosmo Memory's LB3, so nobody holds its status.
    [Test]
    public void CosmoMemoryWithoutTheTankLimitBreakKillsEveryone()
        => Negative<TopP6AlphaOmegaScenario>(MainTank)
            .FreezeAt(1f)
            .ShouldKill(ActionId.CosmoMemory, PerRole.All);

    // The off tank's LB3 carries everyone through the first Magic Number; frozen, H1 never lifts
    // the Magic Number it leaves, and it runs out on everyone.
    [Test]
    public void MagicNumberRunsOutWithoutTheHealerLimitBreak()
        => Practice(P6Practice.MagicNumberOne, RegenHealer)
            .FreezeAt(205.5f)
            .ShouldKill(ActionId.MagicNumber, PerRole.All);

    // Flash Gale goes on the main tank and on whoever stands farthest; the off tank baits it at r15.4.
    [Test]
    public void FarthestNonTankTakesFlashGaleAndDies()
        => Practice(P6Practice.CosmoArrowOne, RegenHealer)
            .TeleportAt(17.5f, to: new(-3, 18.5f))
            .ShouldKill(ActionId.FlashGale, RegenHealer);

    // Cosmo Dive 1's busters go on the two nearest Alpha Omega, the dive tanks at r7: MT north (0,-7),
    // OT east (6.9,1.2). With MT stepped back, RH and OT take them; a tank in another's buster
    // would carry its vuln into its own.
    [Test]
    public void NonTankNearestCosmoDiveTakesItsTankbusterAndDies()
        => Practice(P6Practice.CosmoArrowOne, RegenHealer)
            .MoveBotAt(44.2f, MainTank, to: new(0, -10))
            .TeleportAt(44.2f, to: new(0, -5.5f))
            .ShouldKill(ActionId.CosmoDive_7BA7, RegenHealer);

    [Test]
    public void NonTankBesideACosmoDiveTankbusterDies()
        => Practice(P6Practice.CosmoArrowOne, RegenHealer)
            .TeleportAt(44.2f, to: new(0, -9.5f))
            .ShouldKill(ActionId.CosmoDive_7BA7, RegenHealer);

    // A human tank needs 36% of its own on Cosmo Dive 1's buster, and pressed nothing.
    [Test]
    public void TankWithoutMitigationDiesToCosmoDivesTankbuster()
        => Practice(P6Practice.CosmoArrowOne, MainTank)
            .WithMitigationChecks()
            .TeleportAt(44.2f, to: new(0, -7))
            .ShouldKill(ActionId.CosmoDive_7BA7, MainTank);

    // The first Unlimited Wave Cannon's puddles drop under everyone from 65.73, 2s apart, and land
    // 2.7s later.
    [Test]
    public void StayingOnYourPuddleKills()
        => Practice(P6Practice.UnlimitedWaveCannonOne, RegenHealer)
            .FreezeAt(65f)
            .ShouldKill(ActionId.WaveCannon_7BAF, RegenHealer);

    // An exaflare from the north (pinned) blasts (0,-24) at 67.40, then 8y further in a step from
    // 68.81. Each stand is left after the first puddle dropped, and before the next lands.
    [Test]
    public void StandingUnderAnExaflaresFirstBlastKills()
        => Practice(P6Practice.UnlimitedWaveCannonOne, RegenHealer, o => o.Exaflares[0] = new ExaflareSweep(0, 1))
            .TeleportAt(65.9f, to: new(0, -17))
            .ShouldKill(ActionId.WaveCannon_7BAD, RegenHealer);

    [Test]
    public void StandingInAnExaflaresPathKills()
        => Practice(P6Practice.UnlimitedWaveCannonOne, RegenHealer, o => o.Exaflares[0] = new ExaflareSweep(0, 1))
            .TeleportAt(65.9f, to: new(0, -15))
            .ShouldKill(ActionId.WaveCannon_7BAE, RegenHealer);

    // Cosmo Meteor's puddles (r10) drop under everyone in the middle at 177.66 and land 3.7s later.
    [Test]
    public void StayingInTheMiddleUnderTheMeteorPuddlesKills()
        => Practice(P6Practice.CosmoMeteor, RegenHealer)
            .FreezeAt(177.9f)
            .ShouldKill(ActionId.CosmoMeteorPuddle, RegenHealer);

    // The first round's leading spreads (pinned) go on MT, OT, RH and SH; OT stands at (0,14).
    [Test]
    public void OverlappingMeteorSpreadsKillBoth()
        => Practice(P6Practice.CosmoMeteor, MainTank, o => o.SpreadFirstWave[0] = [MainTank, OffTank, RegenHealer, ShieldHealer])
            .TeleportAt(182.5f, to: new(0, 12))
            .ShouldKill(ActionId.CosmoMeteorSpread, MainTank, OffTank);

    // Flares on RH, OT and M2 (pinned), so the stack on MT goes north, to (0,-15), and the flares
    // take W, S and E. A flare kills anyone else inside 20y.
    [Test]
    public void FlareInsideTwentyYalmsOfTheStackKillsIt()
        => Practice(P6Practice.CosmoMeteor, RegenHealer, PinFlares)
            .TeleportAt(193f, to: new(-15, -8))
            .ShouldKill(ActionId.CosmoMeteorFlare, MainTank, ShieldHealer, MeleeDpsA, PhysRangedDps, CasterDps);

    [Test]
    public void LeavingTheMeteorStackKillsTheOtherFour()
        => Practice(P6Practice.CosmoMeteor, ShieldHealer, PinFlares)
            .TeleportAt(199f, to: new(6.5f, -17.5f))
            .ShouldKill(ActionId.CosmoMeteorStack, MainTank, MeleeDpsA, PhysRangedDps, CasterDps);

    // Frozen on its spot, the caster never presses its LB3 on the comets.
    [Test]
    public void CometsLeftStandingWipeTheParty()
        => Practice(P6Practice.CosmoMeteor, CasterDps)
            .FreezeAt(180.5f)
            .ShouldKill(ActionId.CosmoMeteorEnrage, PerRole.All);

    // Frozen on its spot, the physical ranged never presses its LB3 on the meteors.
    [Test]
    public void MeteorsLeftStandingWipeTheParty()
        => Practice(P6Practice.CosmoMeteor, PhysRangedDps, PinFlares)
            .FreezeAt(189.5f)
            .ShouldKill(ActionId.CosmoMeteorEnrage, PerRole.All);

    // The third bar (pinned) comes back at 162, so the gauge holds two full bars before it: a
    // human's LB2 there breaks the chain of refunds the later LB3s need, and the party wipes.
    [Test]
    public void LimitBreakShortOfThreeWipesTheParty()
        => Practice(P6Practice.CosmoDiveTwo, MeleeDpsA, o => o.ThirdBarReadyAt = 162f)
            .FreezeAt(150f)
            .At(155f, p => LandLimitBreak(p, MeleeDpsA, level: 2))
            .ShouldKill(LimitBreakOf(MeleeDpsA, 2), PerRole.All);

    // Two LB3s land together: the second, the caster's on the comets, finds the gauge the first
    // spent, does nothing, and the comets wipe the party. The caster's own press never comes.
    [Test]
    public void LimitBreakLandingOnASpentGaugeDoesNothing()
        => Practice(P6Practice.CosmoMeteor, CasterDps)
            .FreezeAt(180.5f)
            .At(181.2f, p => LandLimitBreak(p, PhysRangedDps, level: 3))
            .At(181.3f, p => LandLimitBreak(p, CasterDps, level: 3, at: Vector3.Zero))
            .ShouldKill(ActionId.CosmoMeteorEnrage, PerRole.All);

    private static void PinFlares(TopP6AlphaOmegaStateOverrides o)
    {
        o.FlareTargets = [RegenHealer, OffTank, MeleeDpsB];
        o.StackTarget = MainTank;
    }

    private static uint LimitBreakOf(PartyRole role, int level)
        => LimitBreakHandler.ActionId(PartyPresets.Standard[(int)role].ClassJob, level);

    private static void LandLimitBreak(ScenarioProbe p, PartyRole role, int level, Vector3? at = null)
    {
        var user = p.Member(role)!;
        LimitBreakHandler.Land(p.World, user, LimitBreakOf(role, level), level, LimitBreakHandler.Aim(user, null, at));
    }

    private static IEnumerable<TestCaseData> Practices()
        => Enum.GetValues<P6Practice>().Where(p => p != P6Practice.WholePhase).Select(p => new TestCaseData(p).SetArgDisplayNames(p.ToString()));

    // SunnyDay runs only the whole phase.
    [TestCaseSource(nameof(Practices))]
    public void EachPracticeClearsWithTheStrat(P6Practice practice)
    {
        foreach (var seed in Enumerable.Range(1, 6))
        {
            var run = ScenarioRun.Execute(typeof(TopP6AlphaOmegaScenario), 0, seed,
                new ScenarioRunOptions { Overrides = o => ((TopP6AlphaOmegaStateOverrides)o).Practice = practice });
            Assert.That(run.Passed, run.ToString);
        }
    }

    // As the phase would leave it: Cosmo Memory's LB3 spent it all, so Cosmo Arrow 1 opens on one
    // bar; by Cosmo Dive 2 it has filled to a tick short of three, the third bar held back.
    [TestCase(P6Practice.CosmoArrowOne, 1, false)]
    [TestCase(P6Practice.CosmoDiveTwo, 2, true)]
    public void PracticeStartsOnTheGaugeThePhaseWouldHaveLeft(P6Practice practice, int fullBars, bool aTickShortOfThree)
    {
        var start = TopP6AlphaOmegaPractice.Of(practice).Start;
        LimitBreakBars? gauge = null;
        var run = ScenarioRun.Execute(typeof(TopP6AlphaOmegaScenario), 0, 1, new ScenarioRunOptions
        {
            StopAt = start + 0.5f,
            Overrides = o => ((TopP6AlphaOmegaStateOverrides)o).Practice = practice,
            Probe = p =>
            {
                if (p.Crossed(start + 0.2f)) gauge = Natives.LimitBreak.Read();
            },
        });
        Assert.That(run.Passed, run.ToString);
        Assert.That(gauge, Is.Not.Null);
        Assert.That(gauge!.Value.CurrentUnits / gauge.Value.BarUnits, Is.EqualTo(fullBars));
        if (aTickShortOfThree) Assert.That(gauge.Value.CurrentUnits, Is.GreaterThan(3 * gauge.Value.BarUnits - 250));
    }

    [Test]
    public void PracticeStartsOnItsArenaAndItsPlaceInTheTrack()
    {
        var scenario = new TopP6AlphaOmegaScenario();
        var overrides = (TopP6AlphaOmegaStateOverrides)scenario.SettingsOverrides;
        Assert.That(scenario.Phase, Is.SameAs(TopZone.P6Opening));
        Assert.That(scenario.BgmSecondsAtStart, Is.EqualTo(9.76f).Within(1e-3f));
        overrides.Practice = P6Practice.CosmoArrowTwo;
        Assert.That(scenario.Phase, Is.SameAs(TopZone.P6));
        Assert.That(scenario.BgmSecondsAtStart, Is.EqualTo(101.76f).Within(1e-3f));
        overrides.Practice = P6Practice.MagicNumberOne;
        Assert.That(scenario.Phase.ArenaMapEffectOverrides[0x15], Is.EqualTo(1));
    }

    [Test]
    public void SeatSettingsTheFightCannotProduceAreRefused()
    {
        PerRole.ForceSeats = true;
        try
        {
            var overrides = new TopP6AlphaOmegaStateOverrides();
            Assert.That(overrides.Validate().Any, Is.False);
            overrides.CosmoDiveSide[RegenHealer] = DiveSide.Left;
            overrides.CosmoDiveSide[MainTank] = DiveSide.Right;
            overrides.CosmoDiveSide[OffTank] = DiveSide.Right;
            overrides.MeleeDuty[MeleeDpsA] = MeleeLimitBreaks.First;
            overrides.MeleeDuty[MeleeDpsB] = MeleeLimitBreaks.FirstAndEnrage;
            Assert.That(overrides.Validate().Problems, Has.Count.EqualTo(3));
        }
        finally
        {
            PerRole.ForceSeats = false;
        }
    }

    [Test]
    public void MalformedReplayStateIsRefused()
    {
        var reactions = new float[TopP6AlphaOmegaState.ReactionMoments * 8];
        TopP6AlphaOmegaState? Replay(int[]? exaflareStarts = null, PartyRole[]? flares = null, PartyRole leftDiveTank = MainTank,
            PartyRole firstMelee = MeleeDpsA, PartyRole? enrage = null, float[]? lags = null)
            => TopP6AlphaOmegaState.FromNetworkReplay(P6Practice.WholePhase, false, [true, false], exaflareStarts ?? [0, 7], [1, -1],
                flares ?? [MainTank, OffTank, CasterDps], leftDiveTank, RegenHealer, OffTank, MainTank, ShieldHealer, firstMelee, enrage,
                lags ?? reactions);

        Assert.That(Replay(), Is.Not.Null);
        Assert.That(Replay(enrage: MeleeDpsB), Is.Not.Null);
        Assert.That(Replay(exaflareStarts: [0, 8]), Is.Null);
        Assert.That(Replay(flares: [MainTank, MainTank, CasterDps]), Is.Null);
        Assert.That(Replay(leftDiveTank: RegenHealer), Is.Null);
        Assert.That(Replay(firstMelee: CasterDps), Is.Null);
        Assert.That(Replay(enrage: PhysRangedDps), Is.Null);
        Assert.That(Replay(lags: [0.5f]), Is.Null);
        Assert.That(Replay(lags: Enumerable.Repeat(float.NaN, reactions.Length).ToArray()), Is.Null);
    }
}

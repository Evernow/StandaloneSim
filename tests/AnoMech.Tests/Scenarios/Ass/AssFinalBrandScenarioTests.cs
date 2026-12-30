using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.FinalBrand;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ass.FinalBrand.AssFinalBrandRolls;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.ZelessRuns;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Pinned: beacons fire S (0,8), N, W (-8,0), E; fast fans at 15° (+60°) from south; Brands MT #1,
// RH #2, M1 #3, R #4. First wall: wires across z 3 (#1) 5 (#2) -3 (#3) -5 (#4); second wall: x -3 (#1)
// -5 (#2) 3 (#3) 5 (#4).
//
//   32.28 Flames. #1 breaks z 3 at (-0.6,3) ~32.5, #2 z 5 ~33.1.
//   33.53 the south beacon's cones on #3 (-1.2,8) and #4 (1.2,8).
//   45.27 Pure Fire puddles drop on everyone; #3 and #4 at (-1.2,9.5) and (1.2,9.5) walk in.
//   58.89 the fast fans land.
public class AssFinalBrandScenarioTests
{
    private static void Pin(RollPins o)
    {
        o.Pin(First, BeaconSide.South);
        o.Pin(Third, ThirdBeacon.Clockwise);
        o.Pin(Fans, CastShadowFans.Clockwise);
        o.Pin(Brands, MainTank, BrandNumber.First);
        o.Pin(Brands, RegenHealer, BrandNumber.Second);
        o.Pin(Brands, MeleeDpsA, BrandNumber.Third);
        o.Pin(Brands, PhysRangedDps, BrandNumber.Fourth);
    }

    private static NegativeRun<AssZelessScenario> FinalBrand(PartyRole player)
        => Negative<AssZelessScenario>(player).From(Only(ZelessPractice.FinalBrand)).Overrides<RollPins>(Pin);

    [Test]
    public void BreakingSomeoneElsesWireKills()
    {
        FinalBrand(MainTank)
            .TeleportAt(32.3f, to: new(-0.6f, 5f))
            .ShouldKill(ActionId.WrongLaser, MainTank);
    }

    [Test]
    public void BreakingYourWireOutOfTurnKills()
    {
        FinalBrand(MeleeDpsA)
            .TeleportAt(32.3f, to: new(-1.2f, -3f))
            .ShouldKill(ActionId.WrongLaser, MeleeDpsA);
    }

    [Test]
    public void ABeaconConeWhileVulnerableFromABreakKills()
    {
        FinalBrand(MainTank)
            .TeleportAt(33f, to: new(0f, 9f))
            .ShouldKill(ActionId.InfernWaveCone, MainTank);
    }

    [Test]
    public void StayingOnYourPureFirePuddleKills()
    {
        FinalBrand(MeleeDpsA)
            .FreezeAt(45.2f)
            .ShouldKill(ActionId.PureFirePuddle, MeleeDpsA);
    }

    [Test]
    public void AFastCastShadowFanKills()
    {
        FinalBrand(MainTank)
            .TeleportAt(57f, to: new(1.29f, 4.83f))
            .ShouldKill(ActionId.CastShadowFast, MainTank);
    }
}

using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.Banishment;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ass.Banishment.AssBanishmentRolls;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.ZelessRuns;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Pinned: both strips' portals face east, the west one clockwise, so the links run (-13,-15)-(-13,-5)
// and (3,15)-(3,5); outer beacons first; own portals MT north cw, RH south cw, M1 north ccw, R south ccw.
//
//   36.69 MT (-13,-15) RH (-13,-5) M1 (3,5) R (3,15) ride their links.
//   34.90-49.81 the walls at z -10 -1 1 10 are warded; M1 is at (0,14.9) at 40.5.
public class AssBanishmentScenarioTests
{
    private static void Pin(RollPins o)
    {
        o.Pin(NorthPortals, BanishmentPortals.EastWesternCw);
        o.Pin(SouthPortals, BanishmentPortals.EastWesternCw);
        o.Pin(FirstBeacons, BeaconPair.Outer);
        o.Pin(OwnPortals, MainTank, OwnPortal.NorthCw);
        o.Pin(OwnPortals, RegenHealer, OwnPortal.SouthCw);
        o.Pin(OwnPortals, MeleeDpsA, OwnPortal.NorthCcw);
        o.Pin(OwnPortals, PhysRangedDps, OwnPortal.SouthCcw);
    }

    private static NegativeRun<AssZelessScenario> Banishment(PartyRole player)
        => Negative<AssZelessScenario>(player).From(Only(ZelessPractice.Banishment)).Overrides<RollPins>(Pin);

    [Test]
    public void StandingOffEveryLinkEndWhenTheyCarryKills()
    {
        Banishment(MainTank)
            .TeleportAt(At(ZelessPractice.Banishment, 33f), to: new(-6f, -15f))
            .ShouldKill(ActionId.Brandfire, MainTank);
    }

    [Test]
    public void CrossingAWardedWallKills()
    {
        Banishment(MeleeDpsA)
            .TeleportAt(At(ZelessPractice.Banishment, 40.5f), to: new(-4f, 5f))
            .ShouldKill(ActionId.TrespassersPyre, MeleeDpsA);
    }
}

using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.CrypticPortal;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ass.CrypticPortal.AssCrypticPortalRolls;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.ZelessRuns;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Pinned: every arrow counter-clockwise on the first pair, so the balls come out at (-5,0) (10,-15)
// (-10,15) (5,0); MT takes the first leap, RH the second.
//
//   27.54 the first leap on MT (-14,-10.4); M1 waits at (-5,-19.2), 12.6y off.
//   28.57 Burn (12y) around the four exits.
//   28.83 the second leap on RH (13.9,9.5).
//   39.50 the second Blessed Beacon from (13.9,9.5) at RH, R in front of them.
public class AssCrypticPortalScenarioTests
{
    private static void Pin(RollPins o)
    {
        o.Pin(Portals, FireballPortals.A1);
        o.Pin(Jumps, MainTank, JumpTarget.First);
        o.Pin(Jumps, RegenHealer, JumpTarget.Second);
    }

    private static NegativeRun<AssZelessScenario> CrypticPortal(PartyRole player)
        => Negative<AssZelessScenario>(player).From(Only(ZelessPractice.CrypticPortal)).Overrides<RollPins>(Pin);

    [Test]
    public void StandingNearTheLeapTargetKills()
    {
        CrypticPortal(MeleeDpsA)
            .TeleportAt(At(ZelessPractice.CrypticPortal, 27.3f), to: new(-9f, -15f))
            .ShouldKill(ActionId.FiresteelStrikeFirst, MeleeDpsA);
    }

    [Test]
    public void StandingNearABallsExitKills()
    {
        CrypticPortal(MeleeDpsA)
            .TeleportAt(At(ZelessPractice.CrypticPortal, 28f), to: new(-2f, -10f))
            .ShouldKill(ActionId.Burn, MeleeDpsA);
    }

    [Test]
    public void LeavingTheLeapTargetUncoveredKillsThem()
    {
        CrypticPortal(PhysRangedDps)
            .TeleportAt(At(ZelessPractice.CrypticPortal, 39f), to: new(14f, -12f))
            .ShouldKill(ActionId.BlessedBeaconSecond, RegenHealer);
    }
}

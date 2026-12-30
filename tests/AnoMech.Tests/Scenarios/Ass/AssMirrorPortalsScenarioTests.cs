using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ass;
using AnoMech.Scenarios.Ass.MirrorPortals;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Ass.MirrorPortals.AssMirrorPortalsRolls;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.ZelessRuns;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Pinned: west portal north, the centre one facing north, every arrow clockwise: the fonts come out at
// (-15,5) (10,0) (15,-5), so the lines cover z -10 to 10 and x 5 to 15; MT takes the first leap, RH the
// second.
//
//   27.30 MT (-14.1,-19.1) RH (-14.1,19.1) M1 (4.1,-19.1) R (4.1,19.1).
//   28.54 Blazing Benifice.
public class AssMirrorPortalsScenarioTests
{
    private static void Pin(RollPins o)
    {
        o.Pin(Sides, SidePortals.WestNorth);
        o.Pin(Centre, CentreFacing.North);
        o.Pin(WestArrow, PortalArrow.Cw);
        o.Pin(CentreArrow, PortalArrow.Cw);
        o.Pin(EastArrow, PortalArrow.Cw);
        o.Pin(Jumps, MainTank, JumpTarget.First);
        o.Pin(Jumps, RegenHealer, JumpTarget.Second);
    }

    private static NegativeRun<AssZelessScenario> MirrorPortals(PartyRole player)
        => Negative<AssZelessScenario>(player).From(Only(ZelessPractice.MirrorPortals)).Overrides<RollPins>(Pin);

    [Test]
    public void TheCentreFontsLineKills()
    {
        MirrorPortals(MeleeDpsA)
            .TeleportAt(28f, to: new(10f, -15f))
            .ShouldKill(ActionId.BlazingBenifice, MeleeDpsA);
    }
}

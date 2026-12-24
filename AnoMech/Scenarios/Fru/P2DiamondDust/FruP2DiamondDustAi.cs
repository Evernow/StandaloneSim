using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed class FruP2DiamondDustAi(bool lpdu = false) : FruP2DiamondDustMovementAi
{
    public override string Name => lpdu ? "LPDU" : "NA · Partner Swap";
    public override string Group => lpdu ? "EU" : "NA";

    private static readonly int[] Clocks = [0, 2, 6, 4, 5, 3, 7, 1];

    public override string WhyClock(PartyRole role)
    {
        var (circles, markers) = (Rolls.FirstIcicle.Index() & 1) == 0 ? ("cardinal", "intercardinal") : ("intercardinal", "cardinal");
        var starts = (Clocks[(int)role] & 1) == 0 ? "a cardinal" : "an intercardinal";
        var goes = ClockOctant(role) == Clocks[(int)role] ? "stay there"
            : $"go one direction {((int)role < 4 ? "counterclockwise" : "clockwise")}, to {Voice.Octants[ClockOctant(role)]}";
        return $"The first two ice circles were on {circles}s, so everyone with a Frigid Stone marker goes {markers} and everyone else goes {circles}. "
               + $"{Voice.You(role)} start from {Voice.Octants[Clocks[(int)role]]}, which is {starts}, so {Voice.They(role)} {goes}. When it has to change, DPS go clockwise and tanks and healers counterclockwise.";
    }

    public override string WhichIcicle => "The two sides are where the first two ice circles landed. MT, H1, M1 and R1 take the one that was north, or the one to the west if neither was. OT, H2, M2 and R2 take the one across from it.";
    public override string WhyThatWay => lpdu ? "Everyone goes clockwise, unless the mirror copy is the next waymark clockwise from where their group landed. Then that group goes counterclockwise."
        : "It isn't in line with where the first ice circles landed, so each group walks away from it, and both end up across from it.";

    private static bool GroupOne(PartyRole role) => ((int)role & 1) == 0;

    protected override int OwnClock(PartyRole role) => Clocks[(int)role];

    protected override int ClockOctant(PartyRole role)
    {
        var original = Clocks[(int)role];
        var requiredParity = (Rolls.FirstIcicle.Index() + (Marked(role) ? 1 : 0)) & 1;
        return (original + ((original & 1) == requiredParity ? 0 : (int)role < 4 ? 7 : 1)) % 8;
    }

    protected override int LandingOctant(PartyRole role)
    {
        var groupOne = Rolls.FirstIcicle.Index() == 0 ? 0 : Rolls.FirstIcicle.Index() + 4;
        return (groupOne + (GroupOne(role) ? 0 : 4)) % 8;
    }

    protected override HolyWalk HolyWalkOf(PartyRole healer)
    {
        if (Cursed) return lpdu
            ? new HolyWalk(3.35f, WithoutStopping: true, LeavesEarliest: 0.05f, LeavesLatest: 0.85f)
            : new HolyWalk(3.35f, WithoutStopping: true, LeavesEarliest: 0.3f, LeavesLatest: 1f);
        return StepAfterEachHit(lpdu ? ClockwiseUnlessTheMirrorIsOneMarkerThatWay(healer) : AwayFromTheMirror(healer));
    }

    private float AwayFromTheMirror(PartyRole role) => MarkersClockwiseToTheMirror(role) < 4 ? -2f : 2f;
}

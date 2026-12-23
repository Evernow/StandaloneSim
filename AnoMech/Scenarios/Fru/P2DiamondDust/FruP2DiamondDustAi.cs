using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed class FruP2DiamondDustAi(bool lpdu = false) : FruP2DiamondDustMovementAi
{
    public override string Name => lpdu ? "LPDU" : "NA · Partner Swap";
    public override string Group => lpdu ? "EU" : "NA";

    private static readonly int[] Clocks = [0, 2, 6, 4, 5, 3, 7, 1];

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

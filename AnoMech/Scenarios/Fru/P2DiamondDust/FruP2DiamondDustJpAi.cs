using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed class FruP2DiamondDustJpAi : FruP2DiamondDustMovementAi
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";

    private static readonly int[] SpreadClocks = [0, 4, 6, 2, 5, 3, 7, 1];

    protected override int OwnClock(PartyRole role) => SpreadClocks[(int)role];

    public override string WhyClock(PartyRole role)
    {
        var markers = SpreadClocks[Rolls.FrigidStones == RoleGroup.Supports ? 0 : 4] % 2 == 0 ? "cardinals" : "intercardinals";
        var starts = $"{Voice.You(role)} start from {Voice.Octants[SpreadClocks[(int)role]]}. ";
        return starts + (StonesWouldLandOnTheFirstCircles
            ? $"From there the Frigid Stone markers would be on {markers}, the same as the first two ice circles, so everyone goes one direction clockwise. For {Voice.Them(role)} that's {Voice.Octants[ClockOctant(role)]}."
            : $"From there the Frigid Stone markers are on {markers} and the first two ice circles aren't, so nobody has to change. If both are cardinal or both intercardinal, everyone goes one direction clockwise.");
    }

    public override string WhichIcicle => "The two sides are where the first two ice circles landed. MT, H1, M1 and R1 take the one between west and northeast, going clockwise. OT, H2, M2 and R2 take the one across from it.";
    public override string WhyThatWay => "Everyone goes clockwise, unless the mirror copy is the next waymark clockwise from where their group landed. Then that group goes counterclockwise.";

    private bool StonesWouldLandOnTheFirstCircles => (Rolls.FirstIcicle.Index() + (Rolls.FrigidStones == RoleGroup.Supports ? 1 : 0)) % 2 == 1;

    protected override int ClockOctant(PartyRole role) => (SpreadClocks[(int)role] + (StonesWouldLandOnTheFirstCircles ? 1 : 0)) % 8;

    private static bool KnocksBackIntoTheWestToNortheastHalf(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;

    private int FirstCircleBetweenWestAndNortheast => Rolls.FirstIcicle.Index() <= 1 ? Rolls.FirstIcicle.Index() : Rolls.FirstIcicle.Index() + 4;

    protected override int LandingOctant(PartyRole role)
        => (FirstCircleBetweenWestAndNortheast + (KnocksBackIntoTheWestToNortheastHalf(role) ? 0 : 4)) % 8;

    protected override HolyWalk HolyWalkOf(PartyRole healer)
        => Cursed
            ? new HolyWalk(3.65f, WithoutStopping: true, LeavesEarliest: 0.05f, LeavesLatest: 0.6f, HeadStart: 0.35f)
            : StepAfterEachHit(ClockwiseUnlessTheMirrorIsOneMarkerThatWay(healer));
}

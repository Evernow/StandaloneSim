using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed class FruP2DiamondDustJpAi : FruP2DiamondDustMovementAi
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";

    private static readonly int[] SpreadClocks = [0, 4, 6, 2, 5, 3, 7, 1];

    protected override int OwnClock(PartyRole role) => SpreadClocks[(int)role];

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

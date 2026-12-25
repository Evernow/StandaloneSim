using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public sealed class FruP4CrystallizeTimeAi(bool lpdu = false) : FruP4CrystallizeTimeMovementAi
{
    public override string Name => lpdu ? "LPDU 4-4 Akh Morn" : "NA priority / 7-1 Akh Morn (MT solo)";
    public override string Group => lpdu ? "EU" : "NA";

    protected override IReadOnlyList<PartyRole> WestFirst { get; } =
        [PartyRole.ShieldHealer, PartyRole.RegenHealer, PartyRole.OffTank, PartyRole.MainTank,
         PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps];

    public override string WhoGoesWest => $"The first in the order {string.Join(", ", WestFirst.Select(Voice.ShortName))} goes west";
    public override bool HasSpiritTakerSpots => false;
    public override bool BlocksFirstWing => false;
    public override string ReturnPlace(PartyRole role) => (lpdu, role.IsTank()) switch
    {
        (true, true) => "past that corner, in the center of the round pattern on the outer part of the floor",
        (true, false) => "past that corner, on the edge of the round pattern on the outer part of the floor, with your tank in front of you in its center",
        (false, true) => "a couple of steps past that corner, toward the wall",
        _ => "right at that corner, with your tank a couple of steps farther out",
    };
    public override string SpiritTakerOrder => "There are no set spots for this in this strat, so everyone takes whatever space is free";

    public override Vector3 RewindSpot(PartyRole role)
    {
        var (front, back) = (lpdu, role.IsTank()) switch
        {
            (true, true) => (13.6f, 8.9f),
            (true, false) => (11.7f, 7.3f),
            (false, true) => (9.56f, 7.67f),
            _ => (8.64f, 6.49f),
        };
        return IsInFrontForTheFirstWing(role) ? InTheCornerFrame(front, back) : InTheCornerFrame(back, front);
    }

    protected override float ReturnScatter(PartyRole role) => lpdu ? 0.7f : 0.4f;

    protected override Vector3 SpiritTakerSpot(PartyRole role) => (IsInFrontForTheFirstWing(role), role) switch
    {
        (true, PartyRole.MainTank or PartyRole.OffTank) => InTheCornerFrame(16.7f, 5.2f),
        (true, PartyRole.MeleeDpsA or PartyRole.MeleeDpsB) => InTheCornerFrame(9.3f, 1f),
        (true, PartyRole.PhysRangedDps or PartyRole.CasterDps) => InTheCornerFrame(14.3f, -7.5f),
        (true, _) => InTheCornerFrame(2.5f, -6.5f),
        (false, PartyRole.MainTank or PartyRole.OffTank) => InTheCornerFrame(11.2f, 13.5f),
        (false, PartyRole.MeleeDpsA or PartyRole.MeleeDpsB) => InTheCornerFrame(3f, 7.5f),
        (false, PartyRole.PhysRangedDps or PartyRole.CasterDps) => InTheCornerFrame(-9.8f, 8.8f),
        _ => InTheCornerFrame(-6f, -1f),
    };

    public override Vector3 AkhMornSpot(PartyRole role) => lpdu
        ? new Vector3(IsGroupOne(role) ? -4.5f : 4.5f, 0, 0)
        : role == PartyRole.MainTank ? new Vector3(-9.3f, 0, 0) : Vector3.Zero;

    private static bool IsGroupOne(PartyRole role) => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;

    private bool IsInFrontForTheFirstWing(PartyRole role) => IsGroupOne(role) == State.Corner is CrystallizeCorner.NW or CrystallizeCorner.SE;

    private Vector3 InTheCornerFrame(float towardTheFirstWing, float towardTheSecondWing)
        => new(State.East ? towardTheFirstWing : -towardTheFirstWing, 0, State.North ? -towardTheSecondWing : towardTheSecondWing);
}

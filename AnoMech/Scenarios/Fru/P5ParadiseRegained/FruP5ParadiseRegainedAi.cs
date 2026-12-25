using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedAi(bool lpdu = false) : FruP5ParadiseRegainedMovementAi
{
    public override string Name => lpdu ? "LPDU" : "H first / M1-R1 NW / M2-R2 NE; lines T-M-R-H";
    public override string Group => lpdu ? "EU" : "NA";

    public override string WhyTower(PartyRole role)
        => "Healers take the first tower. M1 and R1 take the one ahead on the left and M2 and R2 the one ahead on the right, as you look at her from the first one";
    public override string FirstWingPlace => $"on the spot of the tower ahead on your {(State.DarkFirst ? "left" : "right")}";

    private protected override void WalkToTheFirstWing(SeatWalk walk, PartyRole role)
    {
        walk.Leave(6.8f, 10f, () => State.Rotate(WaitingSpot(role)), role == PartyRole.MainTank ? 1.5f : 0.7f);
        var (from, to) = role switch
        {
            PartyRole.MainTank => (10.3f, 12.7f),
            PartyRole.OffTank when !State.DarkFirst => (10.9f, 13.1f),
            _ => (9.4f, 11.8f),
        };
        walk.Leave(from, to, () => State.Rotate(FirstWingSpot(role)), role.IsTank() ? 0.4f : State.DarkFirst ? 0.8f : 0.5f, inPlaceBy: FirstWingInPlaceBy);
    }

    private static Vector3 WaitingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => new(0f, 0f, 2.3f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(0f, 0f, 6.3f),
        _ => new(GoesLeft(role) ? -3.7f : 3.7f, 0f, 5.6f),
    };

    private static bool GoesLeft(PartyRole role) => role is PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;

    protected override Vector3 FirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(State.DarkFirst ? -6.1f : 6.1f, 0f, -3.6f),
        PartyRole.OffTank => State.DarkFirst ? new(-0.1f, 0f, 1.3f) : new(9.9f, 0f, 7.9f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(0f, 0f, State.DarkFirst ? 7.9f : 6.2f),
        _ when State.DarkFirst => new(GoesLeft(role) ? -4.1f : 4.1f, 0f, 6.9f),
        _ => GoesLeft(role) ? new(-3.5f, 0f, 4.8f) : new(2.5f, 0f, 3.4f),
    };

    protected override Vector3 SecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => State.DarkFirst ? new(-0.5f, 0f, -15.6f) : new(0f, 0f, -1.1f),
        PartyRole.OffTank => State.DarkFirst ? new(-6.5f, 0f, 3.3f) : new(6.8f, 0f, 3.6f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(0f, 0f, State.DarkFirst ? -4.2f : -8f),
        _ => new(GoesLeft(role) ? -4.8f : 4.8f, 0f, -4.8f),
    };
}

using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public sealed class FruP5ParadiseRegainedJpAi : FruP5ParadiseRegainedMovementAi
{
    public override string Name => "JP · Mana";
    public override string Group => "JP";

    public override string WhyTower(PartyRole role)
        => $"Healers take the first tower. With the {(State.DarkFirst ? "dark" : "light")} wing first, both melee take the one ahead on the {(State.DarkFirst ? "right" : "left")} "
           + $"and both ranged the one ahead on the {(State.DarkFirst ? "left" : "right")}, as you look at her from the first one";
    public override string FirstWingPlace => "straight across from it";

    private float FirstSafeSide => State.DarkFirst ? -1f : 1f;

    private protected override void WalkToTheFirstWing(SeatWalk walk, PartyRole role)
    {
        if (role == PartyRole.MainTank)
        {
            walk.Leave(6.9f, 9.8f, () => State.Rotate(FirstWingSpot(role)), 0.4f);
            return;
        }
        walk.Leave(6.8f, 10f, () => State.Rotate(WaitingSpot(role)), role.IsDps() ? 1.8f : 0.7f);
        var (from, to) = role switch
        {
            PartyRole.OffTank when !State.DarkFirst => (11.1f, 12.7f),
            _ when role.IsDps() => (10.4f, 12.8f),
            _ => (9.4f, 11.8f),
        };
        walk.Leave(from, to, () => State.Rotate(FirstWingSpot(role)), role == PartyRole.OffTank && !State.DarkFirst ? 1.2f : role.IsDps() ? 0.7f : 0.4f, inPlaceBy: FirstWingInPlaceBy);
    }

    protected override (float From, float To) LeavesForTheSecondTowers(PartyRole role) => IsMelee(role) ? (16.45f, 17.1f) : (16.8f, 18.3f);

    private static Vector3 WaitingSpot(PartyRole role) => role switch
    {
        PartyRole.OffTank => new(0f, 0f, 2.5f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(0f, 0f, 6.2f),
        _ => new(0f, 0f, 3.2f),
    };

    protected override Vector3 FirstWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new(0f, 0f, -6.9f),
        PartyRole.OffTank => State.DarkFirst ? new(-1.9f, 0f, 1.2f) : new(13.6f, 0f, 8f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(FirstSafeSide * 1.9f, 0f, 7.2f),
        _ => new(FirstSafeSide * 6.9f, 0f, -1.4f),
    };

    protected override Vector3 SecondWingSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => State.DarkFirst ? new(-0.5f, 0f, -16.6f) : new(0f, 0f, -1.3f),
        PartyRole.OffTank => State.DarkFirst ? new(-6.3f, 0f, 3.6f) : new(6.6f, 0f, 3.7f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new(0f, 0f, -7.3f),
        _ when IsMelee(role) => new(FirstSafeSide * -4.9f, 0f, -4.9f),
        _ => new(FirstSafeSide * 5.5f, 0f, -4.9f),
    };
}

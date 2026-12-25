using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public sealed class FruP4DarklitDragonsongAi(bool playerBaitsSomberDance, bool lpdu = false) : FruP4DarklitDragonsongMovementAi
{
    public override string Name => lpdu ? "LPDU" : playerBaitsSomberDance ? "NA · you take Somber Dance" : "NA";
    public override string Group => lpdu ? "EU" : "NA";
    public override string LineOrder => lpdu ? "From west to east it's the healer, the tank and then the two DPS"
        : "Tanks and healers take the outer place on their side, and DPS the inner one";
    public override string FreeCorners => lpdu
        ? $"Without a chain, the healer goes northwest, the tank southwest and the two DPS east. From north to south they go in the order {string.Join(", ", LpduFreeDpsNorthFirst.Select(Voice.ShortName))}"
        : "Without a chain, the healer goes northwest, the tank northeast and the two DPS south. From west to east they go in the order R2, R1, M1, M2";

    public override Vector3 PuddleBait => lpdu ? new Vector3(6.9f, 0f, 6.8f) : Vector3.Zero;

    private PartyRole[] LpduFreeDpsNorthFirst => State.FreeDpsNorth switch
    {
        DarklitFreeDpsNorth.MeleeFirst => [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps],
        DarklitFreeDpsNorth.PhysRangedFirst => [PartyRole.PhysRangedDps, PartyRole.CasterDps, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB],
        _ => [PartyRole.CasterDps, PartyRole.PhysRangedDps, PartyRole.MeleeDpsB, PartyRole.MeleeDpsA],
    };

    protected override PartyRole[] SeatEveryone() => lpdu ? LpduLineupOrder() : State.LineupOrder.ToArray();

    private PartyRole[] LpduLineupOrder()
    {
        var order = State.LineupOrder.ToArray();
        var free = order[4..];
        var dps = LpduFreeDpsNorthFirst.Where(free.Contains).ToArray();
        return [.. SouthTowerTankOnTheWestSide(order[..4]), free.Single(role => !role.IsTank() && !role.IsDps()), dps[0], dps[1], free.Single(role => role.IsTank())];
    }

    private static PartyRole[] SouthTowerTankOnTheWestSide(PartyRole[] chained)
        => chained[2].IsTank() ? [chained[0], chained[1], chained[3], chained[2]] : chained;

    protected override PartyRole ChooseSomberTank()
    {
        var player = World.Party.PlayerRole;
        if (playerBaitsSomberDance && player.IsTank()) return player;
        return World.Party.Get(PartyRole.MainTank) is { } mainTank && World.Party.IsBotDriven(mainTank) ? PartyRole.MainTank : PartyRole.OffTank;
    }

    protected override float OpeningScatter => lpdu ? 1.5f : 2f;

    protected override Vector3 OpeningSpot(PartyRole role) => lpdu ? LineupSpot(role) * 0.3f : role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => new Vector3(6f, 0f, -5.6f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => new Vector3(-6.2f, 0f, -5.9f),
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => new Vector3(5.2f, 0f, 6.3f),
        PartyRole.PhysRangedDps => new Vector3(-7.5f, 0f, 6.8f),
        _ => new Vector3(-4f, 0f, 7.7f),
    };

    protected override Vector3 LineupSpot(PartyRole role) => lpdu ? LpduLineupSpot(role) : role switch
    {
        PartyRole.MainTank => new Vector3(3.9f, 0f, -2.4f),
        PartyRole.OffTank => new Vector3(4.1f, 0f, -2.9f),
        PartyRole.RegenHealer => new Vector3(-4.8f, 0f, -3.4f),
        PartyRole.ShieldHealer => new Vector3(-2.9f, 0f, -3.7f),
        PartyRole.MeleeDpsA => new Vector3(3.4f, 0f, 7f),
        PartyRole.MeleeDpsB => new Vector3(4.5f, 0f, 7.1f),
        PartyRole.PhysRangedDps => new Vector3(-6f, 0f, 6.7f),
        _ => new Vector3(-4.2f, 0f, 7.5f),
    };

    private static Vector3 LpduLineupSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new Vector3(-4.5f, 0f, 1.4f),
        PartyRole.OffTank => new Vector3(-4.7f, 0f, 0.6f),
        PartyRole.RegenHealer => new Vector3(-1.1f, 0f, -5.8f),
        PartyRole.ShieldHealer => new Vector3(-1.4f, 0f, -5.6f),
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => new Vector3(4f, 0f, 7f),
        PartyRole.PhysRangedDps => new Vector3(6.4f, 0f, 2.7f),
        _ => new Vector3(6.2f, 0f, -0.1f),
    };

    protected override Vector3 SpiritTakerLineSpot(PartyRole role)
    {
        if (!role.IsDps() && !role.IsTank()) return lpdu ? new Vector3(-13f, 0f, -1.2f) : new Vector3(-13.3f, 0f, -1.7f);
        if (lpdu) return role.IsTank() ? new Vector3(-5.8f, 0f, 0.7f) : FreeDpsTakesTheBoss(role) ? new Vector3(4.2f, 0f, 1f) : new Vector3(12.4f, 0f, -0.4f);
        return role.IsTank() ? new Vector3(10.5f, 0f, -0.4f) : West(role) ? new Vector3(-6.3f, 0f, 0.7f) : new Vector3(2.7f, 0f, 0.4f);
    }

    private bool FreeDpsTakesTheBoss(PartyRole role)
    {
        var otherFreeDps = SeatsAfterTheWaterSwap.Skip(4).Single(r => r.IsDps() && r != role);
        return IsMelee(role) == IsMelee(otherFreeDps) ? North(role) : IsMelee(role);
    }

    private static bool IsMelee(PartyRole role) => role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB;

    protected override Vector3 AkhMornSpot(PartyRole role)
    {
        if (lpdu) return new Vector3((int)role % 2 == 0 ? -3.9f : 3.9f, 0f, 0.4f);
        return role == PartyRole.OffTank ? new Vector3(9.3f, 0f, 0f) : Vector3.Zero;
    }
}

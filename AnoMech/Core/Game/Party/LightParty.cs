using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core.Game.Party;

// A four-seat duty (one tank, one healer, two DPS) fills only its zone's seats; the others stay
// empty. Its SeatOrder lists just those four.
public static class LightParty
{
    public static bool IsLight(IReadOnlyList<PartyRole> seats) => seats.Count < PerRoleCount;

    // Empties the seats outside `seats`. A player whose job sits outside them takes the seat of the
    // same kind: any tank the tank's, a caster the ranged one.
    public static IReadOnlyList<PartySlot?> Fit(IReadOnlyList<PartySlot?> roster, IReadOnlyList<PartyRole> seats)
    {
        if (!IsLight(seats)) return roster;
        var fitted = new PartySlot?[roster.Count];
        foreach (var seat in seats)
            fitted[(int)seat] = roster[(int)seat];
        for (var i = 0; i < roster.Count; i++)
            if (roster[i] is PlayerSlot && !seats.Contains((PartyRole)i))
                fitted[(int)SeatFor((PartyRole)i, seats)] = roster[i];
        return fitted;
    }

    // A player or another client claimed outside `seats`, where Fit can't move them without unseating
    // someone. Read on the host only, whose free seats are bots.
    public static PartyRole? ClaimOutside(IReadOnlyList<PartySlot?> roster, IReadOnlyList<PartyRole> seats)
    {
        if (!IsLight(seats)) return null;
        for (var i = 0; i < roster.Count; i++)
            if (roster[i] is PlayerSlot or PuppetSlot && !seats.Contains((PartyRole)i))
                return (PartyRole)i;
        return null;
    }

    public static PartyRole SeatFor(PartyRole role, IReadOnlyList<PartyRole> seats)
        => seats.Contains(role) ? role : seats.First(seat => Kind(seat) == Kind(role));

    private const int PerRoleCount = 8;

    private enum SeatKind { Tank, Healer, Melee, Ranged }

    private static SeatKind Kind(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => SeatKind.Tank,
        PartyRole.RegenHealer or PartyRole.ShieldHealer => SeatKind.Healer,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => SeatKind.Melee,
        _ => SeatKind.Ranged,
    };
}

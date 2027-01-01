using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Scenarios.Umad;

internal static partial class UmadHits
{
    // Who each set's two hits are for. A shared set has both tanks ready for both, 3 s apart.
    public static IReadOnlyList<TankHit> ThunderIII(IReadOnlyList<KnownHit> known, params ThunderIIIAssignment[] sets)
        => known.Where(h => h.ActionId == UmadConstants.ActionId.ThunderIII_Resolve).OrderBy(h => h.At)
            .SelectMany((hit, i) => Seats(sets[i / 2]).Select(seat => new TankHit(hit.ActionId, hit.At, seat, IsShared(sets[i / 2]) ? BesideTheOther : null))).ToList();

    // The rest is for the set they are both up for later.
    private static readonly MitButton[] BesideTheOther = [MitButton.BigMitigation, MitButton.ShortMitigation];

    private static bool IsShared(ThunderIIIAssignment set) => ThunderIIIPlanning.Roles(set).Second is not null;

    private static IEnumerable<PartyRole> Seats(ThunderIIIAssignment set)
    {
        var (first, second) = ThunderIIIPlanning.Roles(set);
        yield return first;
        if (second is { } other) yield return other;
    }
}

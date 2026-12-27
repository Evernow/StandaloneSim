using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// An enemy no player action takes HP from: the Status sheet's rows named Invincibility, and
// Invulnerability (4275). The game answers a hit on one with "no effect".
internal static class Immunity
{
    private static readonly HashSet<ushort> Statuses =
        [325, 394, 529, 656, 671, 775, 776, 895, 969, 981, 1570, 1697, 1829, 4275, 4410, 4539, 4875];

    // A multiplayer guest knows it only from what its client shows.
    public static bool Holds(SimCharacter who) => who.ActiveStatuses.Any(s => Statuses.Contains(s.StatusId)) || Statuses.Any(who.ShowsStatus);
}

using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Multiplayer;

// The field markers, noting when this client wrote them itself (its sim's preset, or the host's
// table applied) rather than its player.
internal sealed class WatchedWaymarks(IWaymarks real) : IWaymarks
{
    public IWaymarks Real => real;

    public bool Written { get; set; }

    public bool Place(IReadOnlyList<(WaymarkSlot Slot, Vector3 Position)> markers)
    {
        Written = true;
        return real.Place(markers);
    }

    public void ClearAll()
    {
        Written = true;
        real.ClearAll();
    }
}

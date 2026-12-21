using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Core.Native.Interfaces;

// The client's own MarkingController, as its party list and the field show it. Waymarks are
// written through IWaymarks.
public interface IMarkings
{
    // The entity the sign is on; 0 for none.
    uint SignTarget(Sign sign);

    // Null where none stands.
    Vector3? Waymark(WaymarkSlot slot);

    // As the server's marking ActorControlTarget (0x1F6) puts it there; 0 takes it off.
    void SetSign(Sign sign, uint entityId);
}

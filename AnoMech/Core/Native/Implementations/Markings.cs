using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.Network;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class Markings : IMarkings
{
    // ActorControlTarget on the local player: p1 the sign, p2 whoever placed it.
    private const uint MarkingCategory = 0x1F6;
    private const uint NoTarget = 0xE0000000;

    public uint SignTarget(Sign sign)
    {
        var controller = MarkingController.Instance();
        if (controller == null) return 0;
        var target = controller->Markers[(int)sign].ObjectId;
        return target is NoTarget ? 0 : target;
    }

    public Vector3? Waymark(WaymarkSlot slot)
    {
        var controller = MarkingController.Instance();
        if (controller == null) return null;
        ref var marker = ref controller->FieldMarkers[(int)slot];
        return marker.Active ? marker.Position : null;
    }

    public void SetSign(Sign sign, uint entityId)
    {
        var player = BattleCharaProxy.PtrAt(-1);
        if (player == null) return;
        var self = ((GameObject*)player)->EntityId;
        PacketDispatcher.HandleActorControlPacket(self, MarkingCategory, (uint)sign, self, 0, 0, 0, 0, 0, 0,
            new GameObjectId { ObjectId = entityId is 0 ? NoTarget : entityId, Type = 0 }, false);
    }
}

using System.Collections.Generic;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using UIState = FFXIVClientStructs.FFXIV.Client.Game.UI.UIState;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class HaterList : IHaterList
{
    private const uint NoTarget = 0xE0000000;
    private const int PartySize = 8;

    public void Receive(IReadOnlyList<Hater> haters)
    {
        var packet = new HaterPacket();
        var count = haters.Count < HaterPacket.Capacity ? haters.Count : HaterPacket.Capacity;
        packet.Count = (byte)count;
        var entries = (HaterPacketEntry*)((byte*)&packet + HaterPacket.EntriesOffset);
        for (var i = 0; i < count; i++)
        {
            entries[i].EntityId = haters[i].EntityId;
            entries[i].Enmity = haters[i].Enmity;
        }
        PacketDispatcherPointers.HandleUpdateHaterPacket(0, &packet);
    }

    public uint PartyHateOn => UIState.Instance()->Hate.HateTargetId is var on and not NoTarget ? on : 0;

    // Same layout as Hater's.
    public void ReceiveParty(IReadOnlyList<PartyHate> shares)
    {
        var packet = new HaterPacket();
        var count = shares.Count < PartySize ? shares.Count : PartySize;
        packet.Count = (byte)count;
        var entries = (HaterPacketEntry*)((byte*)&packet + HaterPacket.EntriesOffset);
        for (var i = 0; i < count; i++)
        {
            entries[i].EntityId = shares[i].EntityId;
            entries[i].Enmity = shares[i].Enmity;
        }
        PacketDispatcherPointers.HandleUpdateHatePacket(0, &packet);
    }
}

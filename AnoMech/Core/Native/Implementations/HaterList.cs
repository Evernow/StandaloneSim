using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Network;
using Hater = AnoMech.Core.Native.Interfaces.Hater;
using MarkingController = FFXIVClientStructs.FFXIV.Client.Game.UI.MarkingController;
using UIState = FFXIVClientStructs.FFXIV.Client.Game.UI.UIState;

namespace AnoMech.Core.Native.Implementations;

internal sealed unsafe class HaterList : IHaterList
{
    private const uint NoTarget = 0xE0000000;
    private const int PartySize = 8;

    // An ActorControl on the player's own character: the letter, then whose it is.
    private const uint LetterCategory = 0x1F7;

    private static void ShowLetters(IReadOnlyList<Hater> haters)
    {
        var player = BattleCharaProxy.PtrAt(-1);
        if (player == null) return;
        var self = ((GameObject*)player)->EntityId;
        var shown = MarkingController.Instance()->LetterMarkers;
        for (var letter = 0; letter < Hater.Letters && letter < shown.Length; letter++)
        {
            var had = shown[letter];
            var on = haters.Where(h => h.Letter == letter).Select(h => h.EntityId).LastOrDefault();
            // An id it still has from an earlier enemy would come first.
            if (on == 0 && (haters.Count == 0 || haters.Any(h => h.EntityId == had))) on = NoTarget;
            if (on == 0 || on == had || on == NoTarget && had == 0) continue;
            PacketDispatcher.HandleActorControlPacket(self, LetterCategory, (uint)letter, on, 0, 0, 0, 0, 0, 0, NoTarget, false);
            if (shown[letter] != on && !warned) DiagnosticLog.Warn($"[HaterList] The client didn't take letter {letter} for {on:X}: it has {shown[letter]:X}.");
            warned |= shown[letter] != on;
        }
    }

    private static bool warned;

    public void Receive(IReadOnlyList<Hater> haters)
    {
        ShowLetters(haters);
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

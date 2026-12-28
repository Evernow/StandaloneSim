using System.Collections.Generic;

namespace AnoMech.Core.Native.Interfaces;

// The local player's enmity share on one enemy, 0-100. HeldBy: who has it, for an enemy that shows it; else 0.
public readonly record struct Hater(uint EntityId, byte Enmity, uint HeldBy = 0);

// A party member's enmity share on one enemy, 0-100.
public readonly record struct PartyHate(uint EntityId, byte Enmity);

// The server's Hater packet: the enemies that have the local player on their enmity list.
// The game fills UIState.Hater from it, and the _EnemyList addon (names, HP, cast bars) from that.
public interface IHaterList
{
    // Holds 32 entries; the rest are dropped.
    void Receive(IReadOnlyList<Hater> haters);

    // The enemy the party list's enmity bars are about: the player's target, or 0. The client empties the bars
    // itself when that changes.
    uint PartyHateOn { get; }

    // The server's Hate packet: the bars, most enmity first, which is also how the client numbers them.
    void ReceiveParty(IReadOnlyList<PartyHate> shares);
}

using System.Collections.Generic;

namespace AnoMech.Core.Native.Interfaces;

// An emote the local player's own client played: on whom (0 for no one), and whether without its
// chat line.
public readonly record struct OwnEmote(ushort EmoteId, uint TargetEntityId, bool Silent);

// The local player's emotes, and another player's shown on their copy as the server shows them.
public interface IEmotes
{
    // Each emote the local player played since the last call, in order.
    IReadOnlyList<OwnEmote> TakeOwnEmotes();

    // The emote loop the local player is held in now: CharacterModes EmoteLoop or InPositionLoop
    // with its ModeParam, or Normal and 0.
    (byte Mode, byte Param) OwnLoop { get; }

    // ActorControlTarget 0x122 on the copy, as another player's emote arrives.
    void Play(uint entityId, ushort emoteId, uint targetEntityId, bool silent);

    // ActorControl SetMode on the copy: holds it in the loop, or ends it with Normal.
    void Hold(uint entityId, byte mode, byte param);
}

using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The player's own emotes as their client plays them, and the emote packets the client got for
// the others' copies, as `emote` and `emote_loop` rows.
internal sealed class FakeEmotes(FakeBattleCharas charas, SimTimeline timeline) : IEmotes
{
    private const byte NormalMode = 1;
    private readonly List<OwnEmote> own = [];

    // The player typing one: their own character plays it.
    public void Use(ushort emoteId, uint targetEntityId = 0, bool silent = false)
    {
        own.Add(new OwnEmote(emoteId, targetEntityId, silent));
        timeline.Add("own_emote", charas.Player.EntityId, charas.Player.Name, emoteId.ToString(), "Emote", target: targetEntityId);
    }

    public (byte Mode, byte Param) OwnLoop { get; set; } = (NormalMode, 0);
    public bool InLoop => OwnLoop.Mode != NormalMode;
    public void EndLoop() => OwnLoop = (NormalMode, 0);

    public IReadOnlyList<OwnEmote> TakeOwnEmotes()
    {
        var taken = own.ToArray();
        own.Clear();
        return taken;
    }

    public void Play(uint entityId, ushort emoteId, uint targetEntityId, bool silent)
        => timeline.Add("emote", entityId, charas.Find(entityId)?.Name ?? "", emoteId.ToString(), "Emote", target: targetEntityId,
            detail: silent ? "silent" : "");

    public void Hold(uint entityId, byte mode, byte param)
    {
        timeline.Add("emote_loop", entityId, charas.Find(entityId)?.Name ?? "", mode.ToString(), "Mode", detail: $"param={param}");
        if (charas.Find(entityId) is { } chara) chara.Loop = (mode, param);
    }
}

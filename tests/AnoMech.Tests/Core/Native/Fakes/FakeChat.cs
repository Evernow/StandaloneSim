using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client's chat: the chat box and its channel, the log and its first tab, and what the game
// would have sent to the server. A party line reads as the real client's does (ChatLines).
internal sealed class FakeChat(SimTimeline timeline) : IChat
{
    private const int SayChannel = 1;
    // A battle line's log kind: an action used.
    public const ushort BattleKind = 0x2B;
    private static readonly IReadOnlySet<string> PartyCommands = ChatLines.Commands(["/p", "/party"]);

    private readonly List<string> own = [];
    private readonly List<(ushort Kind, string Sender, string Text)> log = [];
    private HashSet<ushort>? firstTabKinds;

    public bool Claimed { get; private set; }
    public int Channel { get; private set; } = SayChannel;
    public string FirstTabName { get; private set; } = "General";

    // What the game sent the server: every entry the client didn't keep.
    public List<string> Sent { get; } = [];

    // The first tab, as the player reads it.
    public IEnumerable<(ushort Kind, string Sender, string Text)> FirstTab => log.Where(l => firstTabKinds?.Contains(l.Kind) ?? true);

    // The player's chat box entry.
    public void Type(string line)
    {
        if (Claimed && ChatLines.PartyText(line, Channel == ChatLines.PartyChannel, PartyCommands) is { } text) own.Add(text);
        else Sent.Add(line);
    }

    // A line the game itself puts in the log.
    public void Log(ushort kind, string text) => log.Add((kind, "", text));

    public bool Claim(bool claimed)
    {
        Claimed = claimed;
        firstTabKinds = claimed ? [ChatLines.PartyKind, ChatLines.CrossPartyKind] : null;
        FirstTabName = claimed ? ChatLines.TabName : "General";
        Channel = claimed ? ChatLines.PartyChannel : SayChannel;
        return claimed;
    }

    public IReadOnlyList<string> TakeOwnLines()
    {
        var taken = own.ToArray();
        own.Clear();
        return taken;
    }

    public void Print(string sender, string text)
    {
        log.Add((ChatLines.PartyKind, sender, text));
        timeline.Add("chat", name: sender, detail: text);
    }
}

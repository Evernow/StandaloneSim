using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client's chat: the chat box and its channel, the log, the chat window's tabs and the one it
// shows, and what the game would have sent to the server. A party line reads as the real client's
// does (ChatLines), a session borrows a tab as it does there (LentChatTab), and a tab shows every
// line but the kinds its filter hides, as the game's own code does.
internal sealed class FakeChat : IChat, IChatTabs
{
    private const int SayChannel = 1;
    private const int KindMask = 0x7F;
    // A battle line's log kind: an action used.
    public const ushort BattleKind = 0x2B;
    private const ushort FreeCompanyKind = 24;
    private static readonly IReadOnlySet<string> PartyCommands = ChatLines.Commands(["/p", "/party"]);

    private sealed class Tab(string name, Func<int, bool> savedShows)
    {
        public string Name = name;
        public HashSet<ushort>? Hidden;

        public bool Shows(ushort kind) => Hidden is { } hidden ? !hidden.Contains(kind) : savedShows(kind & KindMask);
    }

    private readonly SimTimeline timeline;
    private readonly LentChatTab lent;
    private readonly List<string> own = [];
    private readonly List<(ushort Kind, string Sender, string Text)> log = [];
    private readonly Tab[] tabs = [new("General", _ => true), new("Battle", kind => kind == BattleKind), new("Free Company", kind => kind == FreeCompanyKind)];
    private bool windowOpened;

    public FakeChat(SimTimeline timeline)
    {
        this.timeline = timeline;
        lent = new LentChatTab(this);
    }

    public bool Claimed { get; private set; }
    public int Channel { get; private set; } = SayChannel;

    // What the game sent the server: every entry the client didn't keep.
    public List<string> Sent { get; } = [];

    // The tab the player has open; null while the game has no chat window.
    public int? Open { get; private set; } = 0;
    public string OpenName => tabs[Open!.Value].Name;
    public IReadOnlyList<string> TabNames => tabs.Select(t => t.Name).ToList();

    // The open tab, as the player reads it.
    public IEnumerable<(ushort Kind, string Sender, string Text)> Shown => log.Where(l => tabs[Open!.Value].Shows(l.Kind));

    public void OpenTab(int tab) => Open = tab;

    // The player names a tab in the game's chat settings, or removes it: the window then goes to the
    // one before it.
    public void NameTab(int tab, string name) => tabs[tab].Name = name;

    public void RemoveTab(int tab)
    {
        tabs[tab].Name = "";
        if (Open == tab) Open = tab - 1;
    }

    // The game closes its chat window, and opens a new one on this tab.
    public void CloseWindow() => Open = null;
    public void OpenWindow(int tab) => (Open, windowOpened) = (tab, true);

    // The player's chat box entry.
    public void Type(string line)
    {
        if (Claimed && ChatLines.PartyText(line, Channel == ChatLines.PartyChannel, PartyCommands) is { } text) own.Add(text);
        else Sent.Add(line);
    }

    // A line the game itself puts in the log: whose it is and whom it is about, as the log's filters
    // number them.
    public void Log(ushort kind, string text, int source = 0, int target = 0) => log.Add((ChatLines.LogKind(kind, source, target), "", text));

    public bool Claim(bool claimed)
    {
        Claimed = claimed;
        if (claimed) lent.Lend();
        else lent.GiveBack();
        Channel = claimed ? ChatLines.PartyChannel : SayChannel;
        return claimed;
    }

    public IReadOnlyList<string> TakeOwnLines()
    {
        if (Claimed)
        {
            lent.Keep();
            if (windowOpened) lent.WindowOpened();
        }
        windowOpened = false;
        var taken = own.ToArray();
        own.Clear();
        return taken;
    }

    public void Print(string sender, string text)
    {
        log.Add((ChatLines.PartyKind, sender, text));
        timeline.Add("chat", name: sender, detail: text);
    }

    public string Name(int tab) => tabs[tab].Name;
    public void Rename(int tab, string name) => tabs[tab].Name = name;
    public void ShowSaved(int tab) => tabs[tab].Hidden = null;

    public void ShowPartyOnly(int tab)
    {
        var hidden = new HashSet<ushort>();
        ChatLines.FilterToParty(kind => hidden.Add(kind), kind => hidden.Remove(kind));
        tabs[tab].Hidden = hidden;
    }
}

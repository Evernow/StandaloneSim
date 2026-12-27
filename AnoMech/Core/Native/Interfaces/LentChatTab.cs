namespace AnoMech.Core.Native.Interfaces;

// The chat window's tabs. A tab without a name isn't there.
public interface IChatTabs
{
    // The tab the window shows; null while there is no window.
    int? Open { get; }

    string Name(int tab);
    void Rename(int tab, string name);
    void ShowPartyOnly(int tab);

    // The tab's filters as the character saved them.
    void ShowSaved(int tab);
}

// The tab a multiplayer session borrows: the one the player has open, so the party's lines come up
// where they already look. A tab they open themselves later keeps its own lines.
public sealed class LentChatTab(IChatTabs tabs)
{
    private string savedName = "";

    public int? Tab { get; private set; }

    public void Lend()
    {
        GiveBack();
        var tab = tabs.Open is { } open && tabs.Name(open).Length > 0 ? open : 0;
        Tab = tab;
        savedName = tabs.Name(tab);
        tabs.ShowPartyOnly(tab);
        tabs.Rename(tab, ChatLines.TabName);
    }

    public void GiveBack()
    {
        if (Tab is not { } tab) return;
        Tab = null;
        tabs.ShowSaved(tab);
        if (savedName.Length > 0) tabs.Rename(tab, savedName);
    }

    // The game puts the saved name back whenever its chat settings change, or none once the player
    // removed the tab.
    public void Keep()
    {
        if (Tab is not { } tab || tabs.Name(tab) is var name && name == ChatLines.TabName) return;
        savedName = name;
        if (name.Length == 0) Lend();
        else tabs.Rename(tab, ChatLines.TabName);
    }

    // A new chat window can come up on another tab.
    public void WindowOpened()
    {
        if (Tab is not { } tab) return;
        if (tabs.Open != tab) Lend();
        else tabs.Rename(tab, ChatLines.TabName);
    }
}

using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// What the player's chat window shows while a session borrows one of its tabs, through whatever the
// player or the game does to the tabs meanwhile.
public class LentChatTabTests
{
    private const int General = 0, Battle = 1, FreeCompany = 2;
    private static readonly string[] Names = ["General", "Battle", "Free Company"];
    private static readonly string[] BattleOnly = ["battle"];
    private static readonly string[] PartyOnly = ["party"];

    private static FakeChat Lent(int open)
    {
        var chat = new FakeChat(new SimTimeline());
        chat.OpenTab(open);
        chat.Claim(true);
        LogBoth(chat);
        return chat;
    }

    private static void LogBoth(FakeChat chat)
    {
        chat.Log(FakeChat.BattleKind, "battle");
        chat.Print("Someone", "party");
    }

    private static string[] Shown(FakeChat chat) => chat.Shown.Select(l => l.Text).ToArray();

    [Test]
    public void ATabThePlayerOpensThemselvesKeepsItsOwnLines()
    {
        var chat = Lent(General);
        chat.OpenTab(Battle);
        chat.TakeOwnLines();
        Assert.That(chat.OpenName, Is.EqualTo("Battle"));
        Assert.That(Shown(chat), Is.EqualTo(BattleOnly));
        chat.OpenTab(General);
        Assert.That(Shown(chat), Is.EqualTo(PartyOnly));

        chat.OpenTab(Battle);
        chat.Claim(false);
        Assert.That(chat.Open, Is.EqualTo(Battle), "the player's own pick stays open");
        Assert.That(chat.TabNames, Is.EqualTo(Names));
    }

    [TestCase(General)]
    [TestCase(Battle)]
    public void AChatWindowThatOpensAgainShowsThePartysChat(int opensOn)
    {
        var chat = Lent(Battle);
        chat.CloseWindow();
        chat.TakeOwnLines();
        chat.OpenWindow(opensOn);
        chat.TakeOwnLines();
        Assert.That(chat.OpenName, Is.EqualTo(ChatLines.TabName));
        Assert.That(Shown(chat), Is.EqualTo(PartyOnly));
        Assert.That(chat.TabNames.Count(n => n == ChatLines.TabName), Is.EqualTo(1));

        chat.Claim(false);
        Assert.That(chat.TabNames, Is.EqualTo(Names));
    }

    [Test]
    public void AWindowThatOnlyOpensAfterTheClaimShowsThePartysChat()
    {
        var chat = new FakeChat(new SimTimeline());
        chat.CloseWindow();
        chat.Claim(true);
        chat.OpenWindow(Battle);
        chat.TakeOwnLines();
        LogBoth(chat);
        Assert.That(Shown(chat), Is.EqualTo(PartyOnly));

        chat.Claim(false);
        Assert.That(chat.TabNames, Is.EqualTo(Names));
        Assert.That(Shown(chat), Is.EqualTo(BattleOnly));
    }

    [Test]
    public void ATabRenamedDuringTheSessionHasItsNewNameAfterIt()
    {
        var chat = Lent(FreeCompany);
        chat.NameTab(FreeCompany, "Friends");
        chat.TakeOwnLines();
        Assert.That(chat.OpenName, Is.EqualTo(ChatLines.TabName));

        chat.Claim(false);
        Assert.That(chat.TabNames, Is.EqualTo(new[] { "General", "Battle", "Friends" }));
    }

    [Test]
    public void RemovingTheBorrowedTabMovesThePartysChatToTheOneThatOpens()
    {
        var chat = Lent(FreeCompany);
        chat.RemoveTab(FreeCompany);
        chat.TakeOwnLines();
        Assert.That(chat.OpenName, Is.EqualTo(ChatLines.TabName));
        Assert.That(Shown(chat), Is.EqualTo(PartyOnly));

        chat.Claim(false);
        Assert.That(chat.TabNames, Is.EqualTo(new[] { "General", "Battle", "" }));
    }
}

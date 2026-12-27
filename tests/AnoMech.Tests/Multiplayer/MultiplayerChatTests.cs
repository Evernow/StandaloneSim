using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Multiplayer chat is the native chat's party channel for the whole session: what anyone types
// there shows on every client, in the tab it had open, named "Multiplayer chat", which shows
// nothing else; none of it reaches the game's own server, while other channels' lines still do. A
// player leaving the session gets their chat back as it was. A host and two peers.
public class MultiplayerChatTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.MainTank), new(PartyRole.CasterDps)];

    // Whose a battle line is and whom it is about, as the log numbers them: an enemy's on the player.
    private const int Enemy = 8, You = 1;
    private const ushort SystemKind = 57;

    [Test]
    public void ALineTypedInMultiplayerChatShowsOnlyThereOnEveryClient()
    {
        var tabs = new Dictionary<string, (string Name, int Channel, List<(ushort Kind, string Sender, string Text)> Lines)>();
        void Read(TestClient c) => tabs[c.Name] = (c.Fake.Chat.OpenName, c.Fake.Chat.Channel, c.Fake.Chat.Shown.ToList());
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, immortal: true, inputs:
        [
            (1.0, 1, c => c.Fake.Chat.Type("pull at 3")),
            (1.2, 0, c => c.Fake.Chat.Log(FakeChat.BattleKind, "The boss uses Black Hole.")),
            (1.2, 1, c => c.Fake.Chat.Log(FakeChat.BattleKind, "The boss hits you.", Enemy, You)),
            (1.2, 2, c => c.Fake.Chat.Log(FakeChat.BattleKind, "You use Fire.", You)),
            (1.3, 2, c => c.Fake.Chat.Log(SystemKind, "Countdown canceled.")),
            (1.5, 0, c => c.Fake.Chat.Type("/p ok")),
            (2.0, 2, c => c.Fake.Chat.Type("/party again?")),
            (2.2, 2, c => c.Fake.Chat.Type("/s not for the party")),
            (3.0, 0, Read),
            (3.0, 1, Read),
            (3.0, 2, Read),
            (3.5, 2, c => c.Multiplayer.LeaveSession()),
            (5.0, 0, c => c.Game.Reset()),
        ]);
        Assert.That(run.Failure, Is.Null);

        var expected = new List<(ushort, string, string)>
        {
            (ChatLines.PartyKind, run.Peers[0].Name, "pull at 3"),
            (ChatLines.PartyKind, run.Host.Name, "ok"),
            (ChatLines.PartyKind, run.Peers[1].Name, "again?"),
        };
        var problems = new List<string>();
        foreach (var client in run.Peers.Prepend(run.Host))
        {
            var (name, channel, lines) = tabs.GetValueOrDefault(client.Name, ("", -1, []));
            TestContext.Out.WriteLine($"{client.Name}'s open tab \"{name}\" (channel {channel}): {string.Join(" | ", lines.Select(l => $"{l.Sender}: {l.Text}"))}");
            if (name != ChatLines.TabName) problems.Add($"{client.Name}'s open tab was \"{name}\", not \"{ChatLines.TabName}\"");
            if (channel != ChatLines.PartyChannel) problems.Add($"{client.Name}'s chat box was on channel {channel}, not the party's");
            if (!lines.SequenceEqual(expected)) problems.Add($"{client.Name}'s open tab showed {string.Join(" | ", lines)}, not {string.Join(" | ", expected)}");
            var sent = client == run.Peers[1] ? new[] { "/s not for the party" } : [];
            if (!client.Fake.Chat.Sent.SequenceEqual(sent)) problems.Add($"{client.Name}'s game sent [{string.Join(", ", client.Fake.Chat.Sent)}], not [{string.Join(", ", sent)}]");
        }
        var left = run.Peers[1].Fake.Chat;
        if (left.Shown.Count(l => l.Sender.Length == 0) != 2) problems.Add($"{run.Peers[1].Name}'s open tab still hid the game's own lines after leaving");
        if (left.Claimed || left.OpenName != "General" || left.Channel == ChatLines.PartyChannel)
            problems.Add($"{run.Peers[1].Name}'s chat after leaving: tab \"{left.OpenName}\", channel {left.Channel}, still lent: {left.Claimed}");
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }

    // Whichever tab each player had open, host or guest.
    [Test]
    public void TheTabAPlayerHadOpenShowsThePartysChatForTheSession()
    {
        const int general = 0, battle = 1, freeCompany = 2;
        const string hit = "The boss hits you.";
        int[] opened = [battle, battle, freeCompany];
        var clients = new List<TestClient>();
        var during = new Dictionary<string, (string Tab, List<string> Lines, List<string> General)>();
        void Read(TestClient c)
        {
            var chat = c.Fake.Chat;
            var (open, tab, lines) = (chat.Open!.Value, chat.OpenName, chat.Shown.Select(l => l.Text).ToList());
            chat.OpenTab(general);
            during[c.Name] = (tab, lines, chat.Shown.Select(l => l.Text).ToList());
            chat.OpenTab(open);
        }
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, immortal: true,
            configure: c =>
            {
                c.Fake.Chat.OpenTab(opened[clients.Count]);
                clients.Add(c);
            },
            inputs:
            [
                (1.0, 0, c => c.Fake.Chat.Log(FakeChat.BattleKind, hit, Enemy, You)),
                (1.0, 1, c => c.Fake.Chat.Log(FakeChat.BattleKind, hit, Enemy, You)),
                (1.0, 2, c => c.Fake.Chat.Log(FakeChat.BattleKind, hit, Enemy, You)),
                (1.2, 0, c => c.Fake.Chat.Type("pull at 3")),
                (1.6, 1, c => c.Fake.Chat.Type("ok")),
                (3.0, 0, Read),
                (3.0, 1, Read),
                (3.0, 2, Read),
                (3.5, 1, c => c.Multiplayer.LeaveSession()),
                (3.5, 2, c => c.Multiplayer.LeaveSession()),
                (4.0, 0, c => c.Multiplayer.LeaveSession()),
                (5.0, 0, c => c.Game.Reset()),
            ]);
        Assert.That(run.Failure, Is.Null);

        var problems = new List<string>();
        for (var i = 0; i < clients.Count; i++)
        {
            var (name, chat) = (clients[i].Name, clients[i].Fake.Chat);
            var (tab, lines, others) = during.GetValueOrDefault(name, ("", [], []));
            TestContext.Out.WriteLine($"{name}'s open tab \"{tab}\" in the session: {string.Join(" | ", lines)}");
            if (tab != ChatLines.TabName) problems.Add($"{name}'s open tab was \"{tab}\" in the session, not \"{ChatLines.TabName}\"");
            if (!lines.SequenceEqual(["pull at 3", "ok"])) problems.Add($"{name}'s open tab showed [{string.Join(" | ", lines)}] in the session, not the party's two lines");
            if (!others.Contains(hit)) problems.Add($"{name}'s General tab, which they didn't have open, lost its own lines");
            if (chat.Open != opened[i]) problems.Add($"{name} was moved from tab {opened[i]} to {chat.Open}");
            if (!chat.TabNames.SequenceEqual(["General", "Battle", "Free Company"])) problems.Add($"{name}'s tabs after the session: {string.Join(", ", chat.TabNames)}");
            var after = chat.Shown.Select(l => l.Text).ToList();
            if (!after.SequenceEqual(opened[i] == battle ? [hit] : [])) problems.Add($"{name}'s open tab showed [{string.Join(" | ", after)}] after the session");
            if (chat.Claimed || chat.Channel == ChatLines.PartyChannel) problems.Add($"{name}'s chat was still lent after the session, on channel {chat.Channel}");
        }
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }
}

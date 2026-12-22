using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// Multiplayer chat is the native chat's party channel for the whole session: what anyone types
// there shows on every client, in its first tab, named "Multiplayer chat", which shows nothing
// else; none of it reaches the game's own server, while other channels' lines still do. A player
// leaving the session gets their chat back as it was. A host and two peers.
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
        void Read(TestClient c) => tabs[c.Name] = (c.Fake.Chat.FirstTabName, c.Fake.Chat.Channel, c.Fake.Chat.FirstTab.ToList());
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
            TestContext.Out.WriteLine($"{client.Name}'s first tab \"{name}\" (channel {channel}): {string.Join(" | ", lines.Select(l => $"{l.Sender}: {l.Text}"))}");
            if (name != ChatLines.TabName) problems.Add($"{client.Name}'s first tab was \"{name}\", not \"{ChatLines.TabName}\"");
            if (channel != ChatLines.PartyChannel) problems.Add($"{client.Name}'s chat box was on channel {channel}, not the party's");
            if (!lines.SequenceEqual(expected)) problems.Add($"{client.Name}'s first tab showed {string.Join(" | ", lines)}, not {string.Join(" | ", expected)}");
            var sent = client == run.Peers[1] ? new[] { "/s not for the party" } : [];
            if (!client.Fake.Chat.Sent.SequenceEqual(sent)) problems.Add($"{client.Name}'s game sent [{string.Join(", ", client.Fake.Chat.Sent)}], not [{string.Join(", ", sent)}]");
        }
        var left = run.Peers[1].Fake.Chat;
        if (left.FirstTab.Count(l => l.Sender.Length == 0) != 2) problems.Add($"{run.Peers[1].Name}'s first tab still hid the game's own lines after leaving");
        if (left.Claimed || left.FirstTabName != "General" || left.Channel == ChatLines.PartyChannel)
            problems.Add($"{run.Peers[1].Name}'s chat after leaving: tab \"{left.FirstTabName}\", channel {left.Channel}, still lent: {left.Claimed}");
        Assert.That(problems, Is.Empty, string.Join(Environment.NewLine, problems));
    }
}

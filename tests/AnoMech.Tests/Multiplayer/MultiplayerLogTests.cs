using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Umad.P3BlackHole;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What each player's log tells of a multiplayer run. A host and two guests.
public class MultiplayerLogTests
{
    private const uint Rampart = 7531;

    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA);
    private static readonly PlayerSeat[] Guests = [new(PartyRole.MainTank), new(PartyRole.CasterDps)];

    private static MultiplayerRun Play(double seconds, params (double At, int Client, Action<TestClient> Input)[] inputs) => Play(seconds, _ => { }, inputs);

    private static MultiplayerRun Play(double seconds, Action<TestRelay> interrupt, params (double At, int Client, Action<TestClient> Input)[] inputs)
    {
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Guests, immortal: true, interrupt: interrupt,
            inputs: [.. inputs, (seconds, 0, c => c.Game.Reset())]);
        Assert.That(run.Failure, Is.Null);
        return run;
    }

    // What that client logged with all of these in it.
    private static List<string> Lines(TestClient client, params string[] words)
        => client.Log.Lines.Where(line => words.All(word => line.Contains(word, StringComparison.Ordinal))).ToList();

    [Test]
    public void PartyChatIsLoggedOnceOnEveryClient()
    {
        var run = Play(4,
            (1, 1, c => c.Fake.Chat.Type("pull at 3")),
            (2, 0, c => c.Fake.Chat.Type("/p ok")),
            (2.5, 2, c => c.Fake.Chat.Type("/s not for the party")));
        foreach (var client in run.Peers.Prepend(run.Host))
        {
            Assert.That(Lines(client, $"Party chat, {run.Peers[0].Name}: pull at 3"), Has.Count.EqualTo(1), client.Name);
            Assert.That(Lines(client, $"Party chat, {run.Host.Name}: ok"), Has.Count.EqualTo(1), client.Name);
            Assert.That(Lines(client, "Party chat"), Has.Count.EqualTo(2), client.Name);
        }
    }

    [Test]
    public void WhatAGuestDoesIsLoggedOnTheHost()
    {
        var run = Play(3, (1, 1, c => ((FakeUserActions)Natives.UserActions).Act(
            new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, Rampart, c.Game.World.Party.Get(PartyRole.CasterDps)!.EntityId))));
        Assert.That(Lines(run.Host, "Host: MainTank's", $"({Rampart})", "on CasterDps"), Has.Count.EqualTo(1));
    }

    [Test]
    public void TheConnectionIsLoggedEveryTenSecondsForEveryGuest()
    {
        var run = Play(25);
        var host = Lines(run.Host, "[Multiplayer] Connection over 10 s");
        Assert.That(host, Has.Count.EqualTo(2));
        foreach (var guest in new[] { "MainTank", "CasterDps" }) Assert.That(host[0], Does.Match(guest + @" 0\.\d s behind, \d+ ms, [1-9]\d* messages/s"));
        foreach (var guest in run.Peers) Assert.That(Lines(guest, "[Multiplayer] Connection over 10 s", "host heard"), Has.Count.EqualTo(2), guest.Name);
    }

    [Test]
    public void WhoSitsWhereIsLoggedOnceOnEveryClient()
    {
        var run = Play(25);
        foreach (var client in run.Peers.Prepend(run.Host))
            Assert.That(Lines(client, "[Multiplayer] Lobby:", "MainTank Peer1", "MeleeDpsA Host (host)", "CasterDps Peer2"), Has.Count.EqualTo(1), client.Name);
    }

    // The first guest hears nothing for a while; their connection holds.
    [Test]
    public void AGuestWhoFallsBehindIsLoggedAtOnce()
    {
        TestRelay relay = null!;
        var run = Play(20, r => relay = r, (3, 0, _ => relay.Schedule(1, relay.Now, new DownloadsHang(4))));
        Assert.That(run.Host.Log.Lines.Where(line => System.Text.RegularExpressions.Regex.IsMatch(line, @"Connection over [1-3] s: MainTank [2-9]\.\d s behind")), Is.Not.Empty);
    }

    [Test]
    public void ALostConnectionLogsHowLongItWasAwayAndWhatWasSentAgain()
    {
        var run = Play(20, relay => relay.DropAfterSending(1, sent => sent.Message is PartyChatMessage, new LinkDrops(2)),
            (3, 1, c => c.Fake.Chat.Type("lost on the way")));
        Assert.That(Lines(run.Peers[0], "Reconnected to session", " after "), Has.Count.EqualTo(1));
        Assert.That(Lines(run.Host, "MainTank missed messages from #", "again"), Is.Not.Empty);
        Assert.That(Lines(run.Peers[0], "MeleeDpsA missed messages from #", "again"), Is.Not.Empty);
    }
}

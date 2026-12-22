using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Umad;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Windows;

namespace AnoMech.Tests;

// A strat's self-marks in a session, on UMAD's JP Black Hole: the host's bots press for themselves and
// for a guest's debug bot, every person presses their own, and every client shows the same numbers,
// which the seats then play by.
public class SelfMarkTests
{
    private const int Jp = 3;
    private static readonly PlayerSeat Host = new(PartyRole.MeleeDpsA, BotControlled: false);
    private static readonly PlayerSeat[] Peers =
        [new(PartyRole.MainTank, BotControlled: false), new(PartyRole.CasterDps, BotControlled: false), new(PartyRole.RegenHealer)];
    // Bots press between 9.4 and 17.4; whoever has no sign gets one at 24, a peer shows it a trip later.
    private const float BeforeLastCall = 23.5f, EveryoneMarked = 25f;
    private const float FirstTetherShot = 32.2f, StopAt = 40f;

    private static readonly ConnectionProfile LongLine = TestRelay.Perfect with
    {
        Name = "250 ms ping", UploadLatency = 0.125, DownloadLatency = 0.125, DownloadJitter = 0.03,
    };

    // MT presses first, C once two others have: both keep what they pressed, also where a bot takes
    // the number while the press is on its way. The host's player never presses, and is numbered only
    // at the last moment.
    [Test]
    public void EveryClientShowsTheSameNumbersWhoeverPressedThem([Range(1, 4)] int seed, [Values] bool longLine)
    {
        var early = new Dictionary<string, Dictionary<Sign, PartyRole>>();
        var settled = new Dictionary<string, Dictionary<Sign, PartyRole>>();
        var pressed = new Dictionary<PartyRole, Sign>();
        var firstTether = new List<Sign?>();
        PartyRole[] roles = [];
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), Jp, seed, Host, Peers, peerLink: longLine ? LongLine : null, immortal: true, beforeFrame: client =>
        {
            var elapsed = client.Game.Events.Elapsed;
            if (client.Game.ActiveScenario == null) return;
            if (client.IsHost && elapsed is > 8.5f and < 9f) roles = ((UmadP3BlackHoleScenario)client.Game.ActiveScenario).LastState!.Roles.List;
            if (client.IsHost && elapsed >= StopAt) client.Game.Reset();
            if (roles.Length == 0) return;

            // Waits in the middle, as anyone whose turn it isn't.
            if (IsPerson(client.Seat)) client.Game.World.Party.Get(client.Seat)!.SetPosition(Vector3.Zero);
            var family = Family(roles, client.Seat);
            var takenByOthers = family.Count(s => Natives.Markings.SignTarget(s) != 0);
            if (!pressed.ContainsKey(client.Seat) && (client.Seat == PartyRole.MainTank && elapsed > 8.7f
                                                      || client.Seat == PartyRole.CasterDps && (takenByOthers == 2 || elapsed > 18f))
                && PlayerMacro.NextFree(family) is { } next)
            {
                PlayerMacro.Press(client.Game.World.Party.Get(client.Seat)!, next);
                pressed[client.Seat] = next;
            }
            if (elapsed >= BeforeLastCall) early.TryAdd(client.Name, SignsOnSeats(client));
            if (elapsed >= EveryoneMarked) settled.TryAdd(client.Name, SignsOnSeats(client));
            if (client.IsHost && elapsed >= FirstTetherShot && firstTether.Count == 0)
                firstTether.AddRange(client.Game.World.Children.OfType<SimTether>()
                    .Where(t => t is { IsActive: true, TetherId: UmadConstants.TetherId.GrabbyTether, B: not null }).Select(t => client.Game.World.Party.SignOn(t.B!)));
        });
        Assert.That(run.Failure, Is.Null);

        var onHost = settled[run.Host.Name];
        TestContext.Out.WriteLine(string.Join(" ", onHost.Select(s => $"{s.Key}={s.Value}")));
        Assert.Multiple(() =>
        {
            Assert.That(early[run.Host.Name].Values, Does.Not.Contain(Host.Role), "the host's player before the last call");
            foreach (var peer in run.Peers) Assert.That(settled[peer.Name], Is.EquivalentTo(onHost), peer.Name);
            foreach (var (seat, sign) in pressed) Assert.That(onHost.GetValueOrDefault(sign), Is.EqualTo(seat), $"{seat} pressed {sign}");
            Assert.That(pressed.Keys, Is.EquivalentTo(new[] { PartyRole.MainTank, PartyRole.CasterDps }));
            foreach (var (sign, seat) in onHost) Assert.That(Family(roles, seat), Does.Contain(sign), $"{seat} is in another line");
            Assert.That(onHost, Has.Count.EqualTo(8));
            if (!IsPerson(onHost[Sign.Attack1])) Assert.That(firstTether, Is.EqualTo(new Sign?[] { Sign.Attack1 }));
        });

        // Nobody reports the sim's own marks as a player's edit, and the host passes on only the players'.
        var edits = run.Network.Sends.Where(s => s.Message is MarkingEditMessage { Signs: not null }).Select(s => s.From).ToList();
        Assert.That(edits, Is.EquivalentTo(new[] { 1, 2 }), "each guest who pressed told the host once");
        Assert.That(run.Network.Sends.Count(s => s.From == 0 && s.Message is MarkingStateMessage), Is.LessThanOrEqualTo(pressed.Count), "the host's tables sent");
    }

    // Everyone's own card, the guests' too, on whom the sim's own statuses never land: their macro by
    // the debuff they got, then what the sign everyone shows on them does.
    [TestCase(typeof(UmadP3BlackHoleScenario), Jp, 8.9f, 25f)]
    [TestCase(typeof(FruP3UltimateRelativityScenario), -1, 12.6f, 20f)]
    public void EveryPersonsCardTellsTheirOwnMacroAndSign(Type scenarioType, int strat, float debuffed, float marked)
    {
        if (strat < 0) strat = new FruP3UltimateRelativityScenario().AiStrats.ToList().FindIndex(s => s is FruP3UltimateRelativityJpAi);
        var before = new Dictionary<PartyRole, SelfMarkPrompt?>();
        var after = new Dictionary<PartyRole, SelfMarkPrompt?>();
        var signs = new Dictionary<PartyRole, Sign?>();
        var run = MultiplayerRun.Play(scenarioType, strat, 1, Host, Peers, peerLink: LongLine, immortal: true, beforeFrame: client =>
        {
            if (client.Game.ActiveScenario == null) return;
            var elapsed = client.Game.Events.Elapsed;
            if (IsPerson(client.Seat) && elapsed >= debuffed) before.TryAdd(client.Seat, SelfMarkCard.Current());
            if (IsPerson(client.Seat) && elapsed >= marked && !after.ContainsKey(client.Seat))
            {
                after[client.Seat] = SelfMarkCard.Current();
                signs[client.Seat] = client.Game.World.Party.SignOn(client.Game.World.Party.Get(client.Seat)!);
            }
            if (client.IsHost && elapsed >= marked + 2f) client.Game.Reset();
        });
        Assert.That(run.Failure, Is.Null);
        Assert.Multiple(() =>
        {
            foreach (var seat in new[] { Host.Role }.Concat(Peers.Where(p => !p.BotControlled).Select(p => p.Role)))
            {
                Assert.That(before[seat]?.Press, Is.Not.Null, $"{seat} is told a macro");
                Assert.That(signs[seat], Is.Not.Null, $"{seat} was given a sign");
                Assert.That(before[seat]?.Press?.Marks.Select(m => m.Sign), Does.Contain(signs[seat]!.Value), $"{seat}'s macro is their debuff's");
                Assert.That(after[seat]?.Mark?.Sign, Is.EqualTo(signs[seat]), $"{seat}'s job is their sign's");
            }
        });
    }

    // The host's player places a sign in the very frame one of the bots does.
    [Test]
    public void ASignThePlayerPlacesInTheSameFrameAsABotReachesEveryone()
    {
        var before = new Dictionary<int, float>();
        MultiplayerRun Play(Action<TestClient, float> onHost) => MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), Jp, 1, Host, Peers, immortal: true, beforeFrame: client =>
        {
            if (client.Game.ActiveScenario == null) return;
            if (client.IsHost) onHost(client, client.Game.Events.Elapsed);
            if (client.IsHost && client.Game.Events.Elapsed >= 20f) client.Game.Reset();
        });
        float previous = 0f;
        float? markedDuring = null;
        Play((client, elapsed) =>
        {
            if (markedDuring is null && SignsOnSeats(client).Count > 0) markedDuring = previous;
            previous = elapsed;
        });
        Assert.That(markedDuring, Is.Not.Null, "the frame a bot marks itself in");

        var placed = false;
        var shown = new Dictionary<string, uint>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), Jp, 1, Host, Peers, immortal: true, beforeFrame: client =>
        {
            if (client.Game.ActiveScenario == null) return;
            var elapsed = client.Game.Events.Elapsed;
            if (client.IsHost && !placed && elapsed >= markedDuring)
            {
                PlayerMacro.Press(client.Game.World.Party.Get(PartyRole.OffTank)!, Sign.Square);
                placed = true;
            }
            if (elapsed >= markedDuring + 1f) shown.TryAdd(client.Name, Natives.Markings.SignTarget(Sign.Square) == client.Game.World.Party.Get(PartyRole.OffTank)!.EntityId ? 1u : 0u);
            if (client.IsHost && elapsed >= 20f) client.Game.Reset();
        });
        Assert.That(run.Failure, Is.Null);
        Assert.That(shown, Has.Count.EqualTo(1 + Peers.Length));
        Assert.That(shown.Values, Is.All.EqualTo(1u), string.Join(" ", shown.Select(s => $"{s.Key}={s.Value}")));
    }

    private static bool IsPerson(PartyRole role) => role == Host.Role || Peers.Any(p => p.Role == role && !p.BotControlled);

    // First in Line attacks, Second binds, Third ignores: slots 0 3 4, 1 5 7 and 2 6 of the roll.
    private static Sign[] Family(PartyRole[] roles, PartyRole seat) => Array.IndexOf(roles, seat) switch
    {
        0 or 3 or 4 => [Sign.Attack1, Sign.Attack2, Sign.Attack3],
        1 or 5 or 7 => [Sign.Bind1, Sign.Bind2, Sign.Bind3],
        _ => [Sign.Ignore1, Sign.Ignore2],
    };

    private static Dictionary<Sign, PartyRole> SignsOnSeats(TestClient client)
    {
        var party = client.Game.World.Party;
        return Enum.GetValues<Sign>()
            .SelectMany(s => PerRole.All.Where(r => party.Get(r) is { EntityId: not 0 } m && m.EntityId == client.Fake.Markings.SignTarget(s)).Select(r => (Sign: s, Role: r)))
            .ToDictionary(s => s.Sign, s => s.Role);
    }
}

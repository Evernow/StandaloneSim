using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Relay;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// The host's Start in offline mode can be pressed whatever the players are doing: each client shows a
// notice and takes none of its player's input until its run is up or StartHoldSeconds have gone,
// whichever is first, or until the player lets go. Whatever keeps anyone out of a run (a jump, a cast,
// the settle after it) passes under the hold, and nobody enters until it has for everyone; what
// doesn't pass refuses the start. A player in a pose, which wouldn't pass, is made to jump out of it.
// In the game, a player still busy refuses the start as before, and nobody is held. The players hold
// a movement key the whole time (walking a ring).
public class StartHoldTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MainTank, BotControlled: false);
    private static readonly PlayerSeat[] Peers = [new(PartyRole.CasterDps, BotControlled: false)];

    private const float WalkSpeed = 6f;
    // A frame's step is far below this; a placement (an entry, a run's start) is a jump past it.
    private const float MaxStep = 0.5f;
    private const float StopAfter = 4f;
    // The longest a peer's notice may come after the host's Start on a perfect link.
    private const double MaxNoticeDelay = 0.5;
    private const double FrameSlack = 0.05;
    private const float CastSeconds = 2.4f;
    // Anyone's entry after the last player is done: the settle, and at most the messages on top.
    private const double MinEntryDelay = 0.4, MaxEntryDelay = 1;
    // From a pose's end to its jump counting as one; the player looks free in between.
    private const float JumpCountedAfter = 0.1f;

    private sealed record Sample(double At, float? HoldLeft, Vector3 Position, bool Jumping, bool Casting, bool InZone);

    private sealed class Session(Func<double> now)
    {
        public readonly Dictionary<string, List<Sample>> Samples = [];
        public readonly Dictionary<string, List<double>> RunsUp = [];
        public Func<double> Now { get; } = now;

        public void Watch(TestClient client)
        {
            Samples[client.Name] = [];
            RunsUp[client.Name] = [];
            client.Game.RunStarted += (_, _) => RunsUp[client.Name].Add(Now());
        }

        public void Record(TestClient client)
        {
            var player = client.Fake.BattleCharas.Player;
            Samples[client.Name].Add(new(Now(), client.Multiplayer.StartHoldLeft, player.Position, client.Fake.PlayerInput.IsJumping, player.IsCasting, client.Fake.Zone.IsActive));
        }

        public bool HoldEnded(TestClient client) => Holds(Samples[client.Name]).Any(h => h.End != null);
    }

    [Test]
    public void TheHostsStartHoldsEveryPlayerUntilTheirRunIsUpOrForThreeSeconds()
    {
        Session? session = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers, runs: 2, between: 2,
            network: net => session = new Session(() => net.Now),
            configure: client =>
            {
                Offline(client, session!);
                client.Fake.Zone.LoadSeconds = 3;
            },
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
                // Pressing on until the hold lets them, then, in the inn, waiting for the entry.
                if (client.Fake.Zone.IsActive || !session.HoldEnded(client)) client.Fake.PlayerInput.Jump();
                StopEachRunEarly(client);
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Fights, Has.Count.EqualTo(2));
        var starts = HostStarts(run);
        Assert.That(starts, Has.Count.EqualTo(2), "the host's Starts");

        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                var samples = session!.Samples[client.Name];
                var holds = Holds(samples);
                Assert.That(holds, Has.Count.EqualTo(2), $"{client.Name}: a notice for each Start");
                if (holds.Count != 2) continue;
                for (var i = 0; i < 2; i++)
                {
                    var (begin, end) = (holds[i].Begin, holds[i].End ?? double.PositiveInfinity);
                    var runUp = session.RunsUp[client.Name].Where(at => at >= begin).DefaultIfEmpty(double.PositiveInfinity).Min();
                    var expectedEnd = Math.Min(begin + MultiplayerManager.StartHoldSeconds, runUp);
                    var what = $"{client.Name}, Start {i + 1}";
                    TestContext.Out.WriteLine($"{what}: notice {begin - starts[i]:F2}s after the Start, for {end - begin:F2}s; run up {runUp - begin:F2}s in.");
                    Assert.That(begin - starts[i], Is.InRange(0, MaxNoticeDelay), $"{what}: the notice after the host's Start");
                    Assert.That(end, Is.EqualTo(expectedEnd).Within(FrameSlack), $"{what}: the notice's end, at its run's start or {MultiplayerManager.StartHoldSeconds}s");
                    Assert.That(Walked(samples, begin, end), Is.LessThan(0.25f), $"{what}: walked while held");
                    Assert.That(TakeOffs(samples, begin, end), Is.Empty, $"{what}: jumps begun while held");
                    Assert.That(Walked(samples, end, end + 1), Is.GreaterThan(2f), $"{what}: walking again once let go");
                }
                // From the inn the zone's load takes longer than the hold; a restart in the stay is up first.
                var firstRunUp = session.RunsUp[client.Name].First(at => at >= holds[0].Begin);
                Assert.That(firstRunUp, Is.GreaterThan(holds[0].Begin + MultiplayerManager.StartHoldSeconds), $"{client.Name}: the first run up after the hold");
                var secondRunUp = session.RunsUp[client.Name].First(at => at >= holds[1].Begin);
                Assert.That(secondRunUp, Is.LessThan(holds[1].Begin + MultiplayerManager.StartHoldSeconds), $"{client.Name}: the restart up within the hold");
            }
        });
    }

    public enum Doing { Jumping, Casting, Dancing, Sitting }

    // CharacterModes, with an EmoteMode row.
    private static readonly Dictionary<Doing, (byte Mode, byte Param)> Poses = new() { [Doing.Dancing] = (3, 4), [Doing.Sitting] = (11, 1) };

    // At it up to the Start, each jump and cast begun just as the last ends; a pose only a jump ends.
    [TestCase(Doing.Jumping, true, false)]
    [TestCase(Doing.Jumping, false, true)]
    [TestCase(Doing.Casting, true, false)]
    [TestCase(Doing.Casting, false, true)]
    [TestCase(Doing.Casting, true, true)]
    [TestCase(Doing.Dancing, true, false)]
    [TestCase(Doing.Dancing, false, true)]
    [TestCase(Doing.Sitting, true, true)]
    public void NobodyEntersUntilWhatAnyoneWasDoingAtTheStartHasPassed(Doing doing, bool host, bool peer)
    {
        Session? session = null;
        bool Busy(TestClient client) => client.IsHost ? host : peer;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            network: net => session = new Session(() => net.Now),
            configure: client =>
            {
                Offline(client, session!);
                if (!Busy(client) || !Poses.TryGetValue(doing, out var pose)) return;
                client.Fake.Emotes.OwnLoop = pose;
                client.Fake.PlayerInput.CountedAfter = JumpCountedAfter;
            },
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
                if (Busy(client) && !client.Fake.Zone.IsActive && !session.HoldEnded(client))
                {
                    if (doing == Doing.Jumping) client.Fake.PlayerInput.Jump();
                    if (doing == Doing.Casting) Cast(client);
                }
                StopEachRunEarly(client);
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Fights, Has.Count.EqualTo(1));
        var clients = run.Peers.Prepend(run.Host).ToList();
        var start = HostStarts(run).Single();
        // When the last of them was done with it.
        var clear = clients.Where(Busy).Max(client => session!.Samples[client.Name].TakeWhile(s => !s.InZone).Last(s => s.Jumping || s.Casting).At);
        Assert.That(clear - start, Is.InRange(0.3, MultiplayerManager.StartHoldSeconds), "the last of it after the host's Start");
        Assert.Multiple(() =>
        {
            foreach (var client in clients)
            {
                var entered = session!.Samples[client.Name].First(s => s.InZone).At;
                TestContext.Out.WriteLine($"{client.Name}: clear {clear - start:F2}s after the Start, in the zone at {entered - start:F2}s.");
                Assert.That(entered - clear, Is.InRange(MinEntryDelay, MaxEntryDelay), $"{client.Name}: in the zone after everyone was done");
                if (doing is Doing.Jumping) continue;
                var jumps = TakeOffs(session.Samples[client.Name], 0, double.MaxValue);
                Assert.That(jumps, Has.Count.EqualTo(Poses.ContainsKey(doing) && Busy(client) ? 1 : 0), $"{client.Name}: jumps");
            }
        });
    }

    [Test]
    public void WhatDoesNotPassRefusesTheStart([Values] bool host)
    {
        Session? session = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            network: net => session = new Session(() => net.Now),
            configure: client =>
            {
                Offline(client, session!);
                client.Fake.Zone.AccessoryOut = client.IsHost == host;
            },
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
            });
        Assert.That(run.Failure, Does.Contain("cannot start").And.Contain("accessory"), "the host's start");
        Assert.That(run.Fights, Is.Empty);
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                Assert.That(session!.Samples[client.Name].Where(s => s.InZone), Is.Empty, $"{client.Name}: in the zone");
                Assert.That(client.Multiplayer.StartHoldLeft, Is.Null, $"{client.Name}: the notice once it was refused");
                Assert.That(client.Fake.PlayerInput.InputHeld, Is.False, $"{client.Name}: the controls once it was refused");
            }
        });
    }

    // Clear at the check, a player who lets go can be in the air again as the start goes out.
    [Test]
    public void AJumpAsTheStartGoesOutOnlyDelaysThatPlayersEntry()
    {
        Session? session = null;
        var jumped = false;
        var hostCast = false;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            network: net => session = new Session(() => net.Now),
            configure: client => Offline(client, session!),
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
                if (client.IsHost)
                {
                    if (!client.Fake.Zone.IsActive && !session.HoldEnded(client)) Cast(client);
                    hostCast = client.Fake.BattleCharas.Player.IsCasting;
                }
                else if (!jumped && !hostCast && client.Multiplayer.StartHoldLeft != null)
                {
                    jumped = true;
                    client.Multiplayer.ReleaseStartHold();
                    client.Fake.PlayerInput.Jump();
                }
                StopEachRunEarly(client);
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(run.Fights, Has.Count.EqualTo(1));
        var peer = session!.Samples[run.Peers[0].Name];
        var hostEntered = session.Samples[run.Host.Name].First(s => s.InZone).At;
        Assert.That(peer.Any(s => s.Jumping && s.At >= hostEntered), "the peer in the air as the host went in");
        Assert.That(peer.First(s => s.InZone).At, Is.GreaterThan(peer.TakeWhile(s => !s.InZone).Last(s => s.Jumping).At), "the peer in the zone once landed");
    }

    [Test]
    public void LettingGoEndsTheHoldAtOnce()
    {
        Session? session = null;
        double? letGoAt = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            network: net => session = new Session(() => net.Now),
            configure: client => Offline(client, session!),
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
                if (!client.IsHost && letGoAt == null && client.Multiplayer.StartHoldLeft is { } left
                    && left <= MultiplayerManager.StartHoldSeconds - 1)
                {
                    letGoAt = session.Now();
                    client.Multiplayer.ReleaseStartHold();
                    client.Fake.PlayerInput.Jump();
                }
                if (client.IsHost && !session.HoldEnded(client)) client.Fake.PlayerInput.Jump();
                StopEachRunEarly(client);
            });
        Assert.That(run.Failure, Is.Null);
        Assert.That(letGoAt, Is.Not.Null, "the peer let go");
        var peer = run.Peers[0];
        var samples = session!.Samples[peer.Name];
        var holds = Holds(samples);
        Assert.That(holds, Has.Count.EqualTo(1), "the peer's notice");
        var end = holds[0].End ?? double.PositiveInfinity;
        Assert.Multiple(() =>
        {
            Assert.That(end - letGoAt!.Value, Is.InRange(0, FrameSlack), "the notice gone as the peer let go");
            Assert.That(TakeOffs(samples, letGoAt.Value, end + 1), Is.Not.Empty, "the peer's jump as they let go");
            Assert.That(Walked(samples, end, end + 1), Is.GreaterThan(2f), "the peer walking once let go");
            Assert.That(session.HoldEnded(run.Host), "the host's own hold ran on");
        });
    }

    [Test]
    public void ABusyPlayerStillRefusesTheStartForAnythingElse()
    {
        Session? session = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, [new PlayerSeat(PartyRole.OffTank, BotControlled: false)],
            network: net => session = new Session(() => net.Now),
            configure: client =>
            {
                Offline(client, session!);
                if (!client.IsHost) client.Fake.BattleCharas.Player.ClassJob = (byte)JobId.Dragoon;
            },
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
                if (!client.IsHost) client.Fake.PlayerInput.Jump();
            });
        Assert.That(run.Failure, Is.Not.Null.And.Contains("not on a tank job"), "the host's start");
        Assert.That(run.Fights, Is.Empty);
        // As the host's start fails.
        var peer = run.Peers[0];
        Assert.Multiple(() =>
        {
            Assert.That(peer.Multiplayer.StartHoldLeft, Is.Null, "the peer's notice once they refused");
            Assert.That(peer.Fake.PlayerInput.InputHeld, Is.False, "the peer's controls once they refused");
        });
    }

    [Test]
    public void InTheGameABusyPlayerStillRefusesTheStartAndNobodyIsHeld()
    {
        Session? session = null;
        var taken = new List<double>();
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            network: net => session = new Session(() => net.Now),
            configure: client =>
            {
                session!.Watch(client);
                client.Multiplayer.IsOfflineMode = () => false;
                client.Fake.Zone.GatesOnInput = true;
                if (!client.IsHost) client.Fake.PlayerInput.Pressed += () => taken.Add(session.Now());
            },
            beforeFrame: client =>
            {
                session!.Record(client);
                Walk(client, session.Now());
                if (!client.IsHost) client.Fake.PlayerInput.PressAction();
            });
        Assert.That(run.Failure, Does.Contain("cannot start"), "the host's start");
        Assert.That(run.Fights, Is.Empty);
        var start = HostStarts(run).Single();
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
            {
                var samples = session!.Samples[client.Name];
                Assert.That(samples.Where(s => s.HoldLeft != null), Is.Empty, $"{client.Name}: a hold notice");
                Assert.That(Walked(samples, start, start + 2), Is.GreaterThan(6f), $"{client.Name}: walking through the start check");
            }
            Assert.That(taken.Count(at => at >= start && at <= start + 2), Is.GreaterThan(60), "the peer's actions through the start check");
        });
    }

    [Test]
    public void InTheGameAPoseRefusesTheStartAndNobodyIsMadeToJump()
    {
        Session? session = null;
        var run = MultiplayerRun.Play(typeof(UmadP3BlackHoleScenario), 0, 1, Host, Peers,
            network: net => session = new Session(() => net.Now),
            configure: client =>
            {
                session!.Watch(client);
                client.Multiplayer.IsOfflineMode = () => false;
                client.Fake.Zone.GatesOnInput = true;
                if (!client.IsHost) client.Fake.Emotes.OwnLoop = Poses[Doing.Sitting];
            },
            beforeFrame: client => session!.Record(client));
        Assert.That(run.Failure, Does.Contain("cannot start").And.Contain("seated"), "the host's start");
        Assert.That(run.Fights, Is.Empty);
        Assert.Multiple(() =>
        {
            foreach (var client in run.Peers.Prepend(run.Host))
                Assert.That(session!.Samples[client.Name].Where(s => s.Jumping), Is.Empty, $"{client.Name}: in the air");
            Assert.That(run.Peers[0].Fake.Emotes.OwnLoop, Is.EqualTo(Poses[Doing.Sitting]), "the peer's pose");
        });
    }

    private static void Offline(TestClient client, Session session)
    {
        session.Watch(client);
        client.Multiplayer.IsOfflineMode = () => true;
        client.Fake.Zone.GatesOnInput = true;
        client.Fake.Zone.SettleSeconds = (float)ZoneControl.OfflineSettleSeconds;
    }

    // A press the hold takes nothing of; the client runs the bar.
    private static void Cast(TestClient client)
    {
        var player = client.Fake.BattleCharas.Player;
        if (player.IsCasting || client.Fake.PlayerInput.InputHeld) return;
        player.CurrentCastTime = 0;
        player.TotalCastTime = CastSeconds;
        player.IsCasting = true;
    }

    // A movement key held round a ring.
    private static void Walk(TestClient client, double now)
    {
        var angle = (float)(now * WalkSpeed / 12);
        client.Fake.PlayerInput.Steer(new Vector2(MathF.Cos(angle), MathF.Sin(angle)), WalkSpeed);
    }

    // The host's Stop a few seconds into each run.
    private static void StopEachRunEarly(TestClient client)
    {
        if (client.IsHost && client.Game.ActiveScenario != null && client.Game.Events.Elapsed > StopAfter) client.Game.Reset();
    }

    private static List<double> HostStarts(MultiplayerRun run)
        => run.Network.Sends.Where(c => c is { From: 0, Message: StartCheckMessage, Resent: false }).Select(c => c.At).ToList();

    private static List<(double Begin, double? End)> Holds(List<Sample> samples)
    {
        var holds = new List<(double Begin, double? End)>();
        double? begin = null;
        foreach (var s in samples)
        {
            if (s.HoldLeft != null && begin == null) begin = s.At;
            else if (s.HoldLeft == null && begin is { } b)
            {
                holds.Add((b, s.At));
                begin = null;
            }
        }
        if (begin is { } open) holds.Add((open, null));
        return holds;
    }

    // The ground walked between from and until, a placement left out.
    private static float Walked(List<Sample> samples, double from, double until)
    {
        var within = samples.Where(s => s.At >= from && s.At <= until).ToList();
        return within.Zip(within.Skip(1), (a, b) => Vector2.Distance(new(a.Position.X, a.Position.Z), new(b.Position.X, b.Position.Z)))
            .Where(step => step < MaxStep).Sum();
    }

    private static List<double> TakeOffs(List<Sample> samples, double from, double until)
    {
        var within = samples.Where(s => s.At >= from && s.At <= until).ToList();
        return within.Zip(within.Skip(1), (a, b) => (a, b)).Where(p => !p.a.Jumping && p.b.Jumping).Select(p => p.b.At).ToList();
    }
}

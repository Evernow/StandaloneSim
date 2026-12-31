using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Feedback;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// What the log of someone who saw a body go missing, or whose own did, says about it afterwards.
public class BodyLogTests
{
    private const uint Warp = 0xF1;
    // A rewind's fade.
    private const float ShortFade = 0.7f;
    private const PartyRole Victim = PartyRole.CasterDps;

    private PluginServicesState services = null!;
    private SoloStay stay = null!;
    private VirtualClock clock = null!;
    private BodyLog log = null!;

    [SetUp]
    public void Enter()
    {
        services = new PluginServicesState();
        stay = new SoloStay(typeof(UmadP3BlackHoleScenario));
        clock = new VirtualClock();
        clock.AdvanceTo(1);
        log = new BodyLog(stay.Game, clock);
        stay.AfterFrame = () =>
        {
            clock.AdvanceTo(clock.Now + ScenarioRun.FrameSeconds);
            log.Tick();
        };
        stay.Start(typeof(UmadP3BlackHoleScenario), 1);
        RunFor(0.5f);
    }

    [TearDown]
    public void Leave()
    {
        log.Dispose();
        stay.Dispose();
        services.Dispose();
    }

    private void RunFor(float seconds)
    {
        for (var frames = 0; frames < seconds / ScenarioRun.FrameSeconds; frames++) stay.Frame();
    }

    private SimCharacter Member(PartyRole role) => stay.Game.World.Party.Get(role)!;

    private FakeCharacter Drawn(PartyRole role) => stay.Fake.BattleCharas.Find(Member(role).EntityId)!;

    private static List<string> Lines(params string[] words)
        => DiagnosticLog.Snapshot().Where(line => words.All(word => line.Contains(word, StringComparison.Ordinal))).ToList();

    [Test]
    public void AShortFadeIsLoggedBothWaysAndNoMore()
    {
        Drawn(Victim).Opacity = 0f;
        RunFor(ShortFade);
        Drawn(Victim).Opacity = 1f;
        RunFor(3f);
        Assert.That(Lines("[Body]", $"{Victim}: went invisible: opacity 0.00"), Has.Count.EqualTo(1));
        Assert.That(Lines("[Body]", $"{Victim}: visible again after 0.7 s"), Has.Count.EqualTo(1));
        Assert.That(Lines("no visible body"), Is.Empty);
        Assert.That(Lines("The missing body"), Is.Empty);
    }

    private static readonly Dictionary<string, Action<FakeCharacter>> Hidings = new()
    {
        ["faded"] = c => c.Opacity = 0f,
        ["no model"] = c => c.HasDrawObject = false,
        ["nothing loaded"] = c => c.PartsLoaded = false,
        ["switched off"] = c => c.IsDrawObjectVisible = false,
        ["drawn elsewhere"] = c => c.ModelStandsOff = 20f,
    };

    [TestCase("faded", "opacity 0.00")]
    [TestCase("no model", "it has no model")]
    [TestCase("nothing loaded", "no part of its model is loaded")]
    [TestCase("switched off", "its model is switched off, switches 0x2")]
    [TestCase("drawn elsewhere", "its model stands 20.0 y away")]
    public void ABodyThatStaysGoneIsReportedOnceWithTheReasonAndWhatItWasLastSent(string hiding, string reason)
    {
        Member(Victim).ActorControl.Send(Warp, 7, 8);
        Hidings[hiding](Drawn(Victim));
        RunFor(6f);
        var reports = Lines("[Body]", $"{Victim} has had no visible body for 2.0 s", reason);
        Assert.That(reports, Has.Count.EqualTo(1));
        Assert.That(reports[0], Does.Contain("Not visible: nobody"), "everyone else is there");
        var details = Lines($"The missing body of {Victim}");
        Assert.That(details, Has.Count.EqualTo(1));
        foreach (var fact in new[] { $"0x{Member(Victim).EntityId:X} at slot", "0xF1(7,8)", $"went invisible: {reason}", "Statuses: ", "Look: customize " })
            Assert.That(details[0], Does.Contain(fact));
    }

    [Test]
    public void ThePlayersOwnBodyIsFollowedTooAndNamedAsTheirs()
    {
        stay.Fake.BattleCharas.Player.Opacity = 0f;
        RunFor(3f);
        Assert.That(Lines("[Body]", "MainTank (this player) has had no visible body", "opacity 0.00"), Has.Count.EqualTo(1));
    }

    [Test]
    public void ABodyStillGoneAfterTheRunIsListedAtItsEndAndInAReport()
    {
        Drawn(Victim).Opacity = 0f;
        RunFor(3f);
        stay.Reset();
        log.LogEveryone("Feedback sent", inDetail: true);
        foreach (var moment in new[] { "Run ended.", "Feedback sent." })
        {
            var lines = Lines("[Body]", moment);
            Assert.That(lines, Has.Count.EqualTo(1), moment);
            Assert.That(lines[0], Does.Match($"Visible: .*MainTank \\(this player\\).*Not visible: {Victim} for 3\\.\\d s \\(opacity 0\\.00\\)\\.$"));
        }
        var details = Lines("Every body, Feedback sent");
        Assert.That(details, Has.Count.EqualTo(1));
        Assert.That(details[0], Does.Contain("MainTank (this player): ").And.Contain($"{Victim}: "));
    }

    [Test]
    public void AFrozenRunListsEveryone()
    {
        stay.Game.GodMode = false;
        Member(Victim).Die(7);
        while (stay.Game.LastRun is { Paused: false }) stay.Frame();
        RunFor(1f);
        var frozen = Lines("[Body]", "Run frozen.");
        Assert.That(frozen, Has.Count.EqualTo(1));
        foreach (var role in Enum.GetValues<PartyRole>()) Assert.That(frozen[0], Does.Contain($"{role}"));
        Assert.That(frozen[0], Does.Contain("Not visible: nobody."));
    }

    [Test]
    public void AFeedbackReportKeepsAllTheLogSaysOfABody()
    {
        Drawn(Victim).Appearance = new NpcAppearance(0x7272000100030862, 0x727200D700010897, Customize: new byte[26]);
        Drawn(Victim).Opacity = 0f;
        RunFor(3f);
        var details = Lines($"The missing body of {Victim}").Single();
        Assert.That(details, Does.Contain("weapons 2146-3-1 dyes 114/114 and 2199-1-215 dyes 114/114"));
        Assert.That(new LogMask([]).Of(details), Is.EqualTo(details));
    }

    [Test]
    public void ABodyThatFlickersDoesntFloodTheLog()
    {
        for (var i = 0; i < 300; i++)
        {
            Drawn(Victim).Opacity = i % 2;
            stay.Frame();
        }
        Assert.That(Lines("[Body]", $"{Victim}: "), Has.Count.LessThanOrEqualTo(30));
        Assert.That(Lines("[Body]", "Changes too often"), Has.Count.EqualTo(1));
    }

    private static Action<TestClient> FollowBodies()
    {
        var logs = new Dictionary<TestClient, BodyLog>();
        return client =>
        {
            if (!logs.TryGetValue(client, out var bodies)) logs[client] = bodies = new BodyLog(client.Game, client.Multiplayer.Time);
            bodies.Tick();
        };
    }

    private static readonly PlayerSeat Host = new(PartyRole.MainTank), Guest = new(PartyRole.RegenHealer);

    // The mechanic the invisible player was reported in, its rewind included.
    [Test]
    public void EveryClientSeesEveryBodyInAFightWithARewind()
    {
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, Host, [Guest], beforeFrame: FollowBodies());
        Assert.That(run.Failure, Is.Null);
        foreach (var client in run.Peers.Prepend(run.Host))
        {
            var lines = client.Log.Lines.Where(line => line.Contains("[Body]", StringComparison.Ordinal)).ToList();
            Assert.That(lines.Where(line => line.Contains("no visible body", StringComparison.Ordinal) || line.Contains("nobody plays it", StringComparison.Ordinal)), Is.Empty, client.Name);
            var started = lines.Single(line => line.Contains("Run started.", StringComparison.Ordinal));
            Assert.That(started, Does.Contain("Not visible: nobody.").And.Not.Contain("Not there"), client.Name);
            foreach (var role in Enum.GetValues<PartyRole>()) Assert.That(started, Does.Contain($"{role}"), client.Name);
        }
        Assert.That(run.Host.Log.Lines, Has.Some.Contains($"{Guest.Role} (a bot elsewhere): there after"));
    }

    // Given up on before the client made it, it arrives with nobody to show it.
    [Test]
    public void AnotherPlayersCharacterThatArrivedTooLateIsReportedByWhoCantSeeThem()
    {
        const int TooLate = SimNpc.PacketSpawnTimeoutFrames + 5;
        // Quick enough that all of it is over before the run starts: that seats everyone anew, and one still on its way comes to its new seat.
        var quick = TestRelay.Perfect with { HostFps = 2 * TooLate };
        var run = MultiplayerRun.Play(typeof(FruP4CrystallizeTimeScenario), 0, 1, Host, [Guest], quick, stopAt: 5f, timeout: 60, configure: client =>
        {
            if (!client.IsHost) return;
            client.Fake.BattleCharas.PacketSpawnFrames = (TooLate, TooLate);
            client.Fake.BattleCharas.DespawnMissesArrivals = true;
        }, beforeFrame: FollowBodies());
        Assert.That(run.Host.Log.Lines, Has.Some.Match($@"\[Body\] .*{Guest.Role} \(.*\)'s character is still there .* not visible \(its model is switched off, .*nobody plays it"));
        Assert.That(run.Peers[0].Log.Lines, Has.None.Contains("nobody plays it"));
    }
}

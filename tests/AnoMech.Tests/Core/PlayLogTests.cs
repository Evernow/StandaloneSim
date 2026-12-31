using AnoMech.Core;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Feedback;
using AnoMech.PingSimulation;
using AnoMech.Scenarios.Umad.P3BlackHole;
using AnoMech.Tests.PingSimulation;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// What the plugin's log tells someone who only has the log about what a player did. One player's own
// run with bots, nobody hurt unless a test does it.
public class PlayLogTests
{
    private const uint SomeEnemy = 9020;
    private const uint Rampart = 7531, Attack = 7;
    private const ushort RampartStatus = 1191;
    private const float Seconds = 20f;
    private const double OwnSeconds = 0.004;

    private PluginServicesState services = null!;
    private SoloStay stay = null!;
    private VirtualClock clock = null!;
    private PlayLog log = null!;

    [SetUp]
    public void Enter()
    {
        services = new PluginServicesState();
        stay = new SoloStay(typeof(UmadP3BlackHoleScenario));
        clock = new VirtualClock();
        clock.AdvanceTo(1);
        log = new PlayLog(stay.Game, clock);
        stay.AfterFrame = () =>
        {
            clock.AdvanceTo(clock.Now + ScenarioRun.FrameSeconds - OwnSeconds);
            log.FrameBegins();
            clock.AdvanceTo(clock.Now + OwnSeconds);
            log.Tick();
        };
    }

    [TearDown]
    public void Leave()
    {
        log.Dispose();
        stay.Dispose();
        services.Dispose();
    }

    private void Start() => stay.Start(typeof(UmadP3BlackHoleScenario), 1);

    private SimCharacter Player => stay.Game.World.Party.Player!;

    private void RunFor(float seconds)
    {
        for (var frames = 0; frames < seconds / ScenarioRun.FrameSeconds; frames++) stay.Frame();
    }

    // The run's lines so far with all of these in them.
    private static List<string> Lines(params string[] words)
        => DiagnosticLog.Snapshot().Where(line => words.All(word => line.Contains(word, StringComparison.Ordinal))).ToList();

    [Test]
    public void ARunIsLoggedFromItsStartToItsEnd()
    {
        DalamudServices.Install(nameof(Plugin.Ping), new PingSetting(new Configuration { SimulatePing = true, SimulatedPingSource = PingSetting.Custom, CustomPingMs = 120 }, new FakeProbe()));
        Start();
        var started = Lines("[Run] Started");
        Assert.That(started, Has.Count.EqualTo(1));
        foreach (var fact in new[] { stay.Game.LastRun!.Name, "MainTank", "single player", "god mode on", "simulated ping 120 ms", stay.Game.LastRun!.InWords })
            Assert.That(started[0], Does.Contain(fact));
        RunFor(3f);
        stay.Reset();
        var ended = Lines("[Run] Ended");
        Assert.That(ended, Has.Count.EqualTo(1));
        Assert.That(ended[0], Does.Match(@"Ended at 3\.\d s: stopped before its end, 0 mistake\(s\)"));
        Assert.That(ended[0], Does.Contain($"{ScenarioRun.FrameSeconds * 1000:F1} ms on average ({OwnSeconds * 1000:F1} ms the sim's)"));
    }

    [Test]
    public void ARunAndItsEndAreInOneFileOfTheLog()
    {
        using var folder = new LogFolder();
        Start();
        RunFor(1f);
        stay.Game.Leave();
        stay.Frame();
        DiagnosticLog.Info("back in the inn");
        DiagnosticLog.Flush();
        using var packed = new MemoryStream();
        RecentLogs.Pack(packed, folder.Sources, DateTime.Now.AddHours(-1), "", CancellationToken.None);
        packed.Position = 0;
        var files = LogFolder.Unpack(packed).Values.ToList();
        var run = files.Single(file => file.Contains("[Run] Started"));
        Assert.That(run, Does.Contain("[Run] Ended").And.Not.Contain("back in the inn"));
        Assert.That(files, Has.Some.Contains("back in the inn"));
    }

    [Test]
    public void ADeathLogsWhereEveryoneStoodOnce()
    {
        stay.Game.GodMode = false;
        Start();
        RunFor(1f);
        var victim = stay.Game.World.Party.Get(PartyRole.CasterDps)!;
        var at = victim.Position;
        victim.Die(Attack);
        RunFor(1f);
        var places = Lines("[Run]", "everyone at");
        Assert.That(places, Has.Count.EqualTo(1));
        foreach (var role in Enum.GetValues<PartyRole>()) Assert.That(places[0], Does.Contain($"{role} ("));
        Assert.That(places[0], Does.Contain($"CasterDps ({at.X:F1},{at.Z:F1}) down"));
    }

    [Test]
    public void TheirOwnBuffsAreLoggedAsTheyChangeOnly()
    {
        Start();
        Player.AddStatus(RampartStatus, Seconds);
        RunFor(2f);
        Assert.That(Lines("[Own status] Gained", $"({RampartStatus})", $"{Seconds:F1} s"), Has.Count.EqualTo(1));
        Assert.That(Lines("[Own status]", $"({RampartStatus})"), Has.Count.EqualTo(1), "nothing while it only counts down");

        Player.AddStatus(RampartStatus, Seconds);
        RunFor(1f);
        Assert.That(Lines("[Own status]", $"({RampartStatus})", "went up from 18.", $"to {Seconds:F1} s"), Has.Count.EqualTo(1));

        Player.RemoveStatus(RampartStatus);
        RunFor(1f);
        Assert.That(Lines("[Own status] Lost", $"({RampartStatus})", "still showing"), Has.Count.EqualTo(1));
    }

    [Test]
    public void ABuffThatRanOutIsntSaidToHaveBeenCutShort()
    {
        Start();
        Player.AddStatus(RampartStatus, 1f);
        RunFor(3f);
        var lost = Lines("[Own status] Lost", $"({RampartStatus})");
        Assert.That(lost, Has.Count.EqualTo(1));
        Assert.That(lost[0], Does.Not.Contain("still showing"));
    }

    [Test]
    public void TheirOwnActionsAreLoggedWithTheirTargetButNotAutoAttacks()
    {
        Start();
        RunFor(1f);
        var ally = stay.Game.World.Party.Get(PartyRole.OffTank)!;
        void Act(uint action, ulong target) => ((FakeUserActions)Natives.UserActions).Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, action, target));
        Act(Rampart, ally.EntityId);
        Act(JobActions.AttackActionId, ally.EntityId);
        Assert.That(Lines(", own action ", $"({Rampart})", "used on OffTank"), Has.Count.EqualTo(1));
        Assert.That(Lines(", own action "), Has.Count.EqualTo(1));
    }

    [Test]
    public void SettingsChangedMidRunAreLogged()
    {
        Start();
        stay.Game.GodMode = false;
        RunFor(1f);
        Assert.That(Lines("[Player] God mode: off"), Has.Count.EqualTo(1));
    }

    [Test]
    public void ALongFrameAndAHangAreLogged()
    {
        Start();
        log.WatchForHangs();
        clock.AdvanceTo(clock.Now + 1);
        stay.Frame();
        Assert.That(Lines("[Frames] One frame took 1.0", "of it compiling code"), Has.Count.EqualTo(1));
        Assert.That(Lines("[Frames] No frame"), Is.Empty);
        for (var i = 0; i < 100; i++) clock.AdvanceTo(clock.Now + 0.1);
        Assert.That(Lines("[Frames] No frame"), Has.Count.EqualTo(1));
    }

    [Test]
    public void WhatAnEnemyMissedBeforeItArrivedIsLogged()
    {
        Start();
        stay.Fake.BattleCharas.PacketSpawnFrames = (5, 5);
        var enemy = stay.Game.World.SpawnEnemy(new EnemySpawnConfig(SomeEnemy))!;
        enemy.SetModelState(3);
        RunFor(1f);
        enemy.SetModelState(4);
        RunFor(1f);
        Assert.That(Lines($"0x{enemy.EntityId:X} arrived after ", "lost on the way", "0x3F"), Has.Count.EqualTo(1));
    }

    private sealed class Swapping(params SimCharacter[] holders) : DynamicEnd
    {
        public int Swaps { get; private set; } = -1;

        public override SimCharacter Resolve(SimCharacter? self, SimCharacter? other, TetherContext ctx) => holders[++Swaps % holders.Length];
    }

    [Test]
    public void ATetherSwappedEveryFrameIsCountedNotRepeated()
    {
        Start();
        var world = stay.Game.World;
        var end = new Swapping(world.Party.Get(PartyRole.MainTank)!, world.Party.Get(PartyRole.OffTank)!);
        var tether = world.Tether(end, world.SpawnEnemy(new EnemySpawnConfig(SomeEnemy))!, 9);
        RunFor(3.5f);
        tether.Despawn();
        var lines = Lines("Tether 9 ");
        Assert.That(lines, Has.Count.LessThan(6));
        Assert.That(lines[0], Does.Contain("goes from MainTank to OffTank"));
        Assert.That(1 + lines.Skip(1).Sum(line => int.Parse(line.Split("changed hands ")[1].Split(' ')[0])), Is.EqualTo(end.Swaps));
    }

    [Test]
    public void WhoAnEnemyTurnsToIsLoggedWhenItChanges()
    {
        Start();
        var enemy = stay.Game.World.SpawnEnemy(new EnemySpawnConfig(SomeEnemy))!;
        foreach (var role in new[] { PartyRole.MainTank, PartyRole.MainTank, PartyRole.OffTank })
            enemy.SetTarget(stay.Game.World.Party.Get(role), follow: false);
        Assert.That(Lines($"(0x{enemy.EntityId:X}) targets"), Is.EqualTo(new[]
        {
            Lines($"(0x{enemy.EntityId:X}) targets MainTank, nobody before").Single(),
            Lines($"(0x{enemy.EntityId:X}) targets OffTank, MainTank before").Single(),
        }));
    }
}

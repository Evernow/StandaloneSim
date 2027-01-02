using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.M12s;
using AnoMech.Scenarios.Ucob;

namespace AnoMech.Tests;

// Spectating: a bot plays the player's seat while the player only watches. They have their controls
// back once the run is over, or as soon as they ask.
public class SpectateTests
{
    private const PartyRole Seat = PartyRole.PhysRangedDps;
    private const float RunTimeoutSeconds = 600f;

    private static IEnumerable<TestCaseData> EveryWatchableStrat()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is FruZone or M12sZone or UcobZone)
            .SelectMany(s => s.AiStrats.Select((ai, strat) => new TestCaseData(s.GetType(), strat).SetName($"{{m}}({s.DisplayName()}, {ai.Group} {ai.Name})")));

    [Test]
    public void EveryFruM12sAndUcobScenarioCanBeSpectatedAndNoOtherYet()
        => Assert.That(ScenarioCatalog.Create().Scenarios.Where(s => RunController.CanSpectate(s, solo: false)).Select(s => s.FullName()),
            Is.EquivalentTo(ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is FruZone or M12sZone or UcobZone).Select(s => s.FullName())));

    [TestCaseSource(nameof(EveryWatchableStrat))]
    public void TheMechanicIsPlayedForAPlayerWhoTouchesNothing(Type scenario, int strat)
    {
        using var table = new Table(scenario, strat);
        table.Start(spectate: true);
        var walked = 0f;
        var before = table.At;
        table.UntilOver(() => { walked += Vector2.Distance(before, table.At); before = table.At; });
        Assert.That(table.Game.LastRun!.Issues, Is.Empty);
        Assert.That(table.Game.Status, Is.EqualTo(SessionStatus.Succeeded));
        Assert.That(walked, Is.GreaterThan(10f), "how far their character walked");
        AssertInControl(table, "once it's over");
    }

    // With somebody watching, their character presses the limit breaks too.
    [Test]
    public void EveryStartOfPandoraCanBeWatched([Values(PartyRole.MainTank, PartyRole.MeleeDpsA)] PartyRole seat, [Values] P5Practice part)
    {
        using var table = new Table(typeof(FruP5PandoraScenario), 0, (int)part, seat);
        table.Start(spectate: true);
        table.UntilOver();
        Assert.That(table.Game.LastRun!.Issues, Is.Empty);
        Assert.That(table.Game.Status, Is.EqualTo(SessionStatus.Succeeded));
        AssertInControl(table, "once it's over");
    }

    [Test]
    public void EveryStartOfM12sCanBeWatched([Values(PartyRole.MainTank, PartyRole.MeleeDpsA)] PartyRole seat, [Values] M12sPart part)
    {
        using var table = new Table(M12sPull.Fight(part), 0, M12sPull.StartAt(part).Picked, seat);
        table.Start(spectate: true);
        table.UntilOver();
        Assert.That(table.Game.LastRun!.Issues, Is.Empty);
        Assert.That(table.Game.Status, Is.EqualTo(SessionStatus.Succeeded));
        AssertInControl(table, "once it's over");
    }

    private static IEnumerable<TestCaseData> UcobStarts()
        => from scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.Phase.Zone is UcobZone && s.StartPoints is not null).Select(s => s.GetType())
           let starts = ((IScenario)Activator.CreateInstance(scenario)!).StartPoints!.All
           from start in Enumerable.Range(1, starts.Count - 1)
           from seat in new[] { PartyRole.MainTank, PartyRole.MeleeDpsA }
           select new TestCaseData(scenario, start, seat).SetName($"{{m}}({scenario.Name}, {starts[start].Label}, {seat})");

    [TestCaseSource(nameof(UcobStarts))]
    public void EveryStartOfUcobCanBeWatched(Type scenario, int start, PartyRole seat)
    {
        using var table = new Table(scenario, 0, start, seat);
        table.Start(spectate: true);
        table.UntilOver();
        Assert.That(table.Game.LastRun!.Issues, Is.Empty);
        Assert.That(table.Game.Status, Is.EqualTo(SessionStatus.Succeeded));
        AssertInControl(table, "once it's over");
    }

    [Test]
    public void ThePlayersOwnPressesDoNothingWhileTheyWatch()
    {
        using var table = new Table(typeof(FruP2LightRampantScenario), 0);
        table.Start(spectate: true);
        table.Play(5f);
        var pressed = 0;
        table.Fake.PlayerInput.Pressed = () => pressed++;
        table.Fake.PlayerInput.PressAction();
        Assert.That(pressed, Is.Zero);
        table.Game.Spectate(false);
        table.Play(0.1f);
        table.Fake.PlayerInput.PressAction();
        Assert.That(pressed, Is.EqualTo(1), "after taking over");
    }

    [Test]
    public void TakingOverStopsTheCharacterAndTheRunGoesOn()
    {
        using var table = new Table(typeof(FruP2LightRampantScenario), 0);
        table.Start(spectate: true);
        table.PlayUntil(() => table.Fake.PlayerInput.SteerDirection is not null && table.Game.World.Events.Elapsed > 8f);
        table.Game.Spectate(false);
        table.Play(0.05f);
        AssertInControl(table, "after taking over");
        var stood = table.At;
        table.Play(3f);
        Assert.That(Vector2.Distance(table.At, stood), Is.LessThan(0.01f));
        Assert.That(table.Game.ActiveScenario, Is.Not.Null);
        Assert.That(table.Game.Status, Is.Not.EqualTo(SessionStatus.InZone));
    }

    // They step out for a moment and give it back, anywhere in the mechanic: it's where the strat wants it again soon after.
    [TestCaseSource(nameof(EveryWatchableStrat))]
    public void TickingItAgainMidPullGivesTheCharacterBackToTheBot(Type scenario, int strat)
    {
        using var table = new Table(scenario, strat);
        table.Game.GodMode = true;
        table.Start(spectate: true);
        for (var at = 5f; ; at += 6f)
        {
            table.PlayUntil(() => table.Game.World.Events.Elapsed > at || !table.Game.Spectating);
            if (!table.Game.Spectating) break;
            table.Game.Spectate(false);
            table.Play(1.5f);
            AssertInControl(table, $"after unticking it at {at:F0} s");
            table.Game.Spectate(true);
            table.Play(0.05f);
            if (table.Over) break;
            Assert.That(table.Game.Spectating, Is.True);
            var closest = float.MaxValue;
            for (var t = 0f; t < 6f && closest >= 1f && table.Game.Spectating; t += ScenarioRun.FrameSeconds)
            {
                table.Play(ScenarioRun.FrameSeconds);
                closest = MathF.Min(closest, table.OffTheStratsWay);
            }
            if (table.Game.Spectating) Assert.That(closest, Is.LessThan(1f), $"how near it came to the strat's way after {at:F0} s");
        }
    }

    [Test]
    public void TickingItInAPullOfTheirOwnGivesTheCharacterToTheBot()
    {
        using var table = new Table(typeof(FruP2LightRampantScenario), 0);
        table.Start(spectate: false);
        table.Play(3f);
        var stood = table.At;
        table.Game.Spectate(true);
        table.UntilOver();
        Assert.That(table.Game.Status, Is.EqualTo(SessionStatus.Succeeded));
        Assert.That(Vector2.Distance(table.At, stood), Is.GreaterThan(1f));
        Assert.That(table.Loop.Streak, Is.Zero, "the bot's clear isn't theirs");
    }

    [Test]
    public void TickingItAfterThePullIsOverWaitsForTheNext()
    {
        using var table = new Table(typeof(FruP5PandoraScenario), 0, (int)P5Practice.FulgentBladeOne);
        table.Start(spectate: true);
        table.UntilOver();
        table.Game.Spectate(true);
        table.Play(0.1f);
        AssertInControl(table, "with the pull over");
    }

    public enum Ending { Stop, Leave, Restart, Wipe }

    [Test]
    public void HoweverTheRunEndsTheControlsComeBack([Values] Ending ending)
    {
        using var table = new Table(typeof(FruP2LightRampantScenario), 0);
        table.Start(spectate: true);
        table.PlayUntil(() => table.Fake.PlayerInput.SteerDirection is not null && table.Game.World.Events.Elapsed > 8f);
        Assert.That(table.Game.Spectating, Is.True);
        switch (ending)
        {
            case Ending.Stop: table.Game.Reset(); break;
            case Ending.Leave: table.Game.Leave(); break;
            case Ending.Restart: table.Start(spectate: false); break;
            case Ending.Wipe:
                table.Game.World.Party.Get(PartyRole.MainTank)!.Die(0u);
                table.PlayUntil(() => table.Game.Paused);
                break;
        }
        table.Play(0.1f);
        AssertInControl(table, $"after {ending}");
    }

    // Diamond Dust's bots hold the stick for a moment to start sliding, and a wiped pull can freeze right then.
    [Test]
    public void APullFreezingAsTheySetOffOnTheIceLetsGoOfTheStick()
    {
        const float freezesAfter = 5f;
        float setsOff;
        using (var clean = new Table(typeof(FruP2DiamondDustScenario), 0))
        {
            clean.Start(spectate: true);
            clean.PlayUntil(() => clean.Fake.PlayerInput is { SteerDirection: not null, SteerSpeed: 0f });
            setsOff = clean.Game.World.Events.Elapsed;
        }
        using var table = new Table(typeof(FruP2DiamondDustScenario), 0);
        table.Start(spectate: true);
        table.PlayUntil(() => table.Game.World.Events.Elapsed > setsOff - freezesAfter + 0.05f);
        table.Game.World.Party.Get(PartyRole.MainTank)!.Die(0u);
        var held = false;
        table.PlayUntil(() => table.Game.Paused, () => held = table.Game.Paused ? held : table.Fake.PlayerInput is { SteerDirection: not null, SteerSpeed: 0f });
        Assert.That(held, Is.True, "the stick was held as the pull froze");
        AssertInControl(table, "after the wipe");
    }

    [Test]
    public void OnlyThePlayersOwnRunsMakeAStreak()
    {
        using var table = new Table(typeof(FruP5PandoraScenario), 0, (int)P5Practice.FulgentBladeOne);
        table.Start(spectate: true);
        table.UntilOver();
        Assert.That(table.Loop.Streak, Is.Zero);
    }

    [Test]
    public void AutoRestartFollowsTheBoxAsItStandsAtEachRestart()
    {
        using var table = new Table(typeof(FruP5PandoraScenario), 0, (int)P5Practice.FulgentBladeOne, then: AfterStart.Repeat);
        var box = true;
        table.Loop.Picks = () => table.Params(box);
        table.Loop.AutoDisableAutoRestart = false;
        var starts = 0;
        table.Game.RunStarted += (_, _) => starts++;
        table.Start(spectate: true);
        foreach (var ticked in new[] { true, false, true })
        {
            var run = starts;
            table.PlayUntil(() => table.Game.World.Events.Elapsed > 1f && starts >= run);
            box = ticked;
            if (!ticked) table.Game.Spectate(false);
            run = starts;
            table.PlayUntil(() => starts > run);
            Assert.That(table.Game.Spectating, Is.EqualTo(ticked), $"the run after the box was {(ticked ? "ticked" : "unticked")}");
        }
    }

    [Test]
    public void SoloIgnoresTheBox()
    {
        var scenario = new FruP5PandoraScenario();
        scenario.StartPoints!.Picked = (int)P5Practice.FulgentBladeOne;
        Assert.That(RunController.Params(new ScenarioSelection(scenario, 0, 0, 1, Seat, Spectate: true), solo: true)!.Spectate, Is.False);
    }

    private static void AssertInControl(Table table, string when)
    {
        Assert.Multiple(() =>
        {
            Assert.That(table.Game.Spectating, Is.False, $"still watching {when}");
            Assert.That(table.Fake.PlayerInput.BotPlays, Is.False, $"their controls are off {when}");
            Assert.That(table.Fake.PlayerInput.SteerDirection, Is.Null, $"their character is walked {when}");
            Assert.That(DebugBotControl.Enabled, Is.False, $"the strat drives them {when}");
        });
    }

    internal sealed class Table : IDisposable
    {
        private readonly PluginServicesState services = new();
        private readonly IScenario scenario;
        private readonly int strat;
        private readonly PartyRole seat;

        public FakeGame Fake { get; }
        public Game Game { get; }
        public PracticeLoop Loop { get; }
        public Vector2 At => new(Game.World.Party.Player!.Position.X, Game.World.Party.Player.Position.Z);

        public float OffTheStratsWay
        {
            get
            {
                var player = Game.World.Party.Player!;
                return player.StratPath is { } path ? Vector2.Distance(At, new(path.Position.X, path.Position.Z)) : 0f;
            }
        }
        public bool Over => Game.Status is SessionStatus.Succeeded or SessionStatus.CompletedWithMistake or SessionStatus.CompletedFailed or SessionStatus.Frozen;

        public Table(Type scenarioType, int strat, int? part = null, PartyRole seat = Seat, AfterStart then = AfterStart.Stop, MitPlanMode mit = MitPlanMode.Off, byte level = 100)
        {
            (this.strat, this.seat) = (strat, seat);
            Fake = FakeGame.Install();
            Fake.BattleCharas.Player.ClassJob = (byte)(seat switch { PartyRole.MainTank => JobId.Warrior, PartyRole.MeleeDpsA => JobId.Dragoon, PartyRole.ShieldHealer => JobId.Scholar, _ => JobId.Bard });
            Game? game = null;
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f));
            DalamudServices.Install(nameof(Plugin.Config), new Configuration { MitPlanMode = mit });
            if (mit != MitPlanMode.Off) (Fake.UserActions.Enabled, Fake.PlayerActionState.Level) = (true, level);
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = true;
            Game = game = new Game();
            DalamudServices.Install(nameof(Plugin.Game), game);
            Loop = new PracticeLoop(game);
            scenario = game.Catalog.Scenarios.Single(s => s.GetType() == scenarioType);
            if (part is { } picked) (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = (picked, then);
            game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        }

        public RunScenarioParams Params(bool spectate, PartyRole? sits = null) => RunController.Params(new ScenarioSelection(scenario, strat, 0, 1, sits ?? seat, spectate), solo: false)!;

        public void Start(bool spectate)
        {
            Game.StartScenario(Params(spectate));
            Play(0.05f);
            Assert.That(Game.Spectating, Is.EqualTo(spectate));
        }

        public void Play(float seconds)
        {
            for (var t = 0f; t < seconds; t += ScenarioRun.FrameSeconds) Fake.Frame(ScenarioRun.FrameSeconds, Game.Tick);
        }

        public void PlayUntil(Func<bool> over, Action? each = null)
        {
            for (var t = 0f; !over(); t += ScenarioRun.FrameSeconds)
            {
                Assert.That(t, Is.LessThan(RunTimeoutSeconds), "it never came");
                Fake.Frame(ScenarioRun.FrameSeconds, Game.Tick);
                each?.Invoke();
            }
        }

        public void UntilOver(Action? each = null)
            => PlayUntil(() => Over, each);

        public void Dispose()
        {
            PerRole.ForceSeats = false;
            Game.Dispose();
            services.Dispose();
        }
    }
}

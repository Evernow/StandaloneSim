using System.Reflection;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using AnoMech.Windows;
using NUnit.Framework.Interfaces;

namespace AnoMech.Tests;

// Every mechanic there is, a new one included, started from the menu with every window of the plugin on screen.
// In game an error in one of them takes them all away, and one that is only logged costs the player something else.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class EveryScenarioOnScreenTests
{
    private const float LongestMechanic = 1500f;
    // Under the height of any button.
    private const float ControlStep = 12f;

    private MenuScreen screen = null!;
    private ThrownErrors errors = null!;

    [SetUp]
    public void OpenMenu()
    {
        // Its marks off, a failed mechanic brings up the banner.
        screen = new MenuScreen(offlineApp: true, new Configuration { EnableMechanicResultMarks = false });
        screen.Job = JobId.Warrior;
        Natives.UserActions.Enable();
        errors = new ThrownErrors();
    }

    [TearDown]
    public void CloseScreen()
    {
        errors.Dispose();
        screen.Dispose();
        // NUnit's own, once a test has failed.
        if (TestContext.CurrentContext.Result.Outcome.Status == TestStatus.Passed) Assert.That(errors.All, Is.Empty, "errors that nobody saw");
    }

    private static IEnumerable<TestCaseData> EveryScenario()
        => ScenarioCatalog.Create().Scenarios.Select(s => new TestCaseData(s.GetType()).SetName($"{{m}}({s.FullName()})"));

    // One without strats counts as well: the menu starts it with the first.
    private static IEnumerable<TestCaseData> EveryStrat()
        => ScenarioCatalog.Create().Scenarios.SelectMany(s => Enumerable.Range(0, Math.Max(1, s.AiStrats.Count))
            .Select(i => new TestCaseData(s.GetType(), i).SetName($"{{m}}({s.FullName()}{(s.AiStrats.Count > 0 ? $" [{s.AiStrats[i].Name}]" : "")})")));

    private IScenario Pick(Type type, int strat = 0)
    {
        var scenario = screen.Game.Catalog.Scenarios.Single(s => s.GetType() == type);
        screen.Select(scenario, strat);
        screen.EnterArena();
        return scenario;
    }

    private void Start(IScenario scenario)
    {
        screen.Watch();
        screen.Type("/anomech start");
        screen.Play(0.5f);
        Assert.That(screen.Game.ActiveScenario, Is.SameAs(scenario), "it never started");
    }

    private void Wipe()
    {
        screen.Game.World.Fail("the test");
        screen.Play(0.5f);
        Assert.That(screen.IsShown<FailureBanner>(), Is.True, "nothing said that a mechanic failed");
        screen.Game.Kill(screen.Game.World.Party.Player!, "the test");
        for (var i = 0; i < 20 && screen.Game.Status != SessionStatus.Frozen; i++) screen.Play(0.5f);
        Assert.That(screen.Game.Status, Is.EqualTo(SessionStatus.Frozen), "the pull never stood still");
    }

    [TestCaseSource(nameof(EveryStrat))]
    public void AWipeAndTheNextPull(Type type, int strat)
    {
        var scenario = Pick(type, strat);
        for (var pull = 1; pull <= 2; pull++)
        {
            Start(scenario);
            for (var i = 0; i < 20; i++) screen.Play(0.5f);
            Wipe();
            // Not every mechanic's pulls are reviewed.
            if (Plugin.Pulls.Latest is { } wipe) screen.OpenReplay(wipe);
            Assert.That(screen.MenuNeverLeft, Is.True, $"the menu went away in pull {pull}");
        }
    }

    [Test]
    public void TheNextMitButtonsShowOnlyOnceTurnedOn()
    {
        Plugin.Config.MitPlanMode = MitPlanMode.Flexible;
        var scenario = Pick(typeof(FruP1FatebreakerScenario));
        Assert.That(ShowsNextButtons(), Is.False);

        foreach (var window in screen.Windows) window.IsOpen = window is ConfigWindow or MitPlanStrip;
        screen.Frames();
        screen.Click(screen.Settings.First(line => line.Text.Contains("Show my next mitigation buttons")));
        Assert.That(ShowsNextButtons(), Is.True);

        bool ShowsNextButtons()
        {
            Start(scenario);
            var shown = false;
            for (var t = 0f; t < 30f; t += 0.5f)
            {
                screen.Play(0.5f);
                shown |= screen.IsShown<MitPlanStrip>();
            }
            screen.Type("/anomech reset");
            screen.Play(0.5f);
            return shown;
        }
    }

    [TestCaseSource(nameof(EveryStrat))]
    public void ToItsEnd(Type type, int strat)
    {
        var scenario = Pick(type, strat);
        DebugBotControl.Enabled = true;
        screen.Game.GodMode = true;
        Start(scenario);
        var (macro, card) = (scenario.AiStrats.ElementAtOrDefault(strat) is ISelfMarkingStrat { SelfMarks: not null }, false);
        for (var t = 0f; t < LongestMechanic && screen.Game.Status is SessionStatus.Running or SessionStatus.RunningWithMistake or SessionStatus.Failed; t += 0.5f)
        {
            screen.Play(0.5f);
            card |= screen.IsShown<SelfMarkCard>();
        }
        Assert.That(screen.Game.Status, Is.AnyOf(SessionStatus.Succeeded, SessionStatus.CompletedWithMistake, SessionStatus.CompletedFailed));
        Assert.That(screen.MenuNeverLeft, Is.True, "the menu went away");
        Assert.That(card, Is.EqualTo(macro), "the card with the player's own marker");
    }

    [TestCaseSource(nameof(EveryScenario))]
    public void AloneSpectatedAndFromEveryStart(Type type)
    {
        var scenario = Pick(type);
        if (scenario.SupportsSolo)
        {
            screen.Solo(true);
            screen.Type("/anomech start solo");
            for (var i = 0; i < 10; i++) screen.Play(0.5f);
            Assert.That(screen.Game.ActiveScenario, Is.SameAs(scenario), "alone");
            Wipe();
            screen.Solo(false);
        }
        if (scenario.Phase.Zone.CanSpectate)
        {
            screen.Spectate(true);
            Start(scenario);
            for (var i = 0; i < 10; i++) screen.Play(0.5f);
            Assert.That(screen.Game.Spectating, Is.True);
            screen.Spectate(false);
        }
        if (scenario.StartPoints is not { } starts) return;
        for (var from = 0; from < starts.All.Count; from++)
            foreach (var then in Enum.GetValues<AfterStart>())
            {
                (starts.Picked, starts.Then) = (from, then);
                Start(scenario);
                screen.Play(2f);
            }
    }

    [TestCaseSource(nameof(EveryScenario))]
    public void TheRotationOfEveryJob(Type type)
    {
        var scenario = Pick(type);
        foreach (var job in EveryUsualStart.Jobs)
        {
            foreach (var card in Enum.GetValues<RotationCard>())
            {
                RotationPicks.Set(scenario, job, new RotationPick { Card = card });
                // The window takes up a pick when the job changes to it.
                screen.Job = job == JobId.Warrior ? JobId.Paladin : JobId.Warrior;
                screen.Frames();
                screen.Job = job;
                screen.Frames();
                screen.OpenEverything();
                Assert.That(screen.RotationWindowOpen, Is.EqualTo(CommonStarts.Of(scenario, job) != null), $"{job}'s window");
            }
            Start(scenario);
            // The small menu of a run doesn't follow the job.
            screen.Game.Reset();
            BackTo(scenario);
        }
    }

    [TestCaseSource(nameof(EveryScenario))]
    public void UnderTheMouse(Type type)
    {
        var scenario = Pick(type);
        screen.OpenEverything();
        screen.HoverEverywhere(14f);
        Start(scenario);
        Wipe();
        screen.OpenEverything();
        screen.HoverEverywhere(14f);
    }

    [TestCaseSource(nameof(EveryScenario))]
    public void EveryControlClicked(Type type)
    {
        var scenario = Pick(type);
        Plugin.Config.CompactWhileRunning = true;
        Start(scenario);
        Assert.That(screen.MenuSmall, Is.True);
        var small = screen.ClickEverything(ControlStep, () =>
        {
            BackTo(scenario);
            Plugin.Config.CompactWhileRunning = true;
            Start(scenario);
        });
        Assert.That(small, Is.GreaterThanOrEqualTo(3));

        Plugin.Config.CompactWhileRunning = false;
        screen.Game.Reset();
        BackTo(scenario);
        var whole = screen.ClickEverything(ControlStep, () =>
        {
            screen.Play(0.1f);
            screen.Game.Reset();
            BackTo(scenario);
        });
        Assert.That(whole, Is.GreaterThanOrEqualTo(10));

        // Whatever was picked on the way starts too, unless the menu says it can't.
        screen.Type("/anomech start");
        screen.Play(0.5f);
        Assert.That(screen.Game.ActiveScenario != null, Is.EqualTo(scenario.SettingsConflicts.Count == 0), "the picks came up");
    }

    // In its arena, everything open.
    private void BackTo(IScenario scenario)
    {
        screen.Play(0.1f);
        if (screen.Game.Zone != scenario.Phase.Zone) Pick(scenario.GetType());
        else if (screen.Picks?.Scenario != scenario) screen.Select(scenario);
        screen.OpenEverything();
    }

    // Whatever a mechanic may leave out, this one does.
    [Test]
    public void AMechanicWithNothingOptional()
    {
        var bare = new Bare(screen.Game.Catalog.Scenarios[0].Phase);
        var catalog = typeof(ScenarioCatalog).GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic).Single().Invoke([new IScenario[] { bare }]);
        typeof(Game).GetField($"<{nameof(Game.Catalog)}>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(screen.Game, catalog);

        AWipeAndTheNextPull(typeof(Bare), 0);
        screen.OpenEverything();
        screen.HoverEverywhere(10f);
        EveryControlClicked(typeof(Bare));
    }

    private sealed class Bare(IPhase phase) : IScenario
    {
        public string Name => "Bare";
        public IPhase Phase => phase;
        public IReadOnlyList<IScenarioAi> AiStrats => [];
        public void Run(SimWorld world, int? selectedAi) { }
    }
}

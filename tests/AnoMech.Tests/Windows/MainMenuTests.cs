using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Umad.P3BlackHole;

namespace AnoMech.Tests;

// The menu is all the offline app has, so there it can be put away but never lost. In a normal game
// it closes like any other window.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class MainMenuTests
{
    public enum Way { X, Escape, GamepadClose, Command, Alias, InstallerButton, LeavingTheInn }

    private static readonly Way[] Closing = [Way.X, Way.Escape, Way.GamepadClose, Way.LeavingTheInn];
    private static readonly Way[] Toggling = [Way.Command, Way.Alias, Way.InstallerButton];
    private static readonly Way[] Every = [.. Closing, .. Toggling];

    private MenuScreen screen = null!;

    [TearDown]
    public void CloseScreen()
    {
        screen?.Dispose();
        screen = null!;
    }

    [Test]
    public void InTheAppTheMenuOutlastsEveryWayToCloseIt([ValueSource(nameof(Every))] Way way, [Values] bool minimized)
    {
        InTheApp();
        if (minimized) screen.DoubleClickTitle();
        Assert.That(screen.MenuMinimized, Is.EqualTo(minimized));

        screen.Watch();
        for (var i = 0; i < 3; i++) Do(way);
        Assert.That(screen.MenuNeverLeft, Is.True);
        Assert.That(screen.MenuShown, Is.True);
    }

    [TestCaseSource(nameof(Closing))]
    public void InTheAppTryingToCloseTheMenuChangesNothing(Way way)
    {
        InTheApp();
        screen.Watch();
        Do(way);
        Assert.That(screen.MenuExpanded, Is.True);
        Assert.That(screen.ScenariosNeverLeft, Is.True, "the scenarios beside it blinked");
    }

    [Test]
    public void InTheAppTheMenuHasNoXAndLeavesEscapeToTheGame()
    {
        InTheApp();
        Assert.That(screen.MenuHasX, Is.False);
        Assert.That(screen.EscapeReachesTheGame, Is.True);
    }

    [Test]
    public void InTheAppTheArrowMinimizesTheMenuAndBringsItBack()
    {
        InTheApp();
        screen.ClickArrow();
        Assert.That(screen.MenuMinimized, Is.True);
        screen.ClickArrow();
        Assert.That(screen.MenuExpanded, Is.True);
    }

    [TestCaseSource(nameof(Toggling))]
    public void InTheAppTheCommandAndTheInstallerButtonMinimizeTheMenuAndBringItBack(Way way)
    {
        InTheApp();
        Do(way);
        Assert.That(screen.MenuMinimized, Is.True);
        Do(way);
        Assert.That(screen.MenuExpanded, Is.True);
        Do(way);
        screen.ClickArrow();
        Assert.That(screen.MenuExpanded, Is.True, "the arrow after the command");
        screen.ClickArrow();
        Do(way);
        Assert.That(screen.MenuExpanded, Is.True, "the command after the arrow");
    }

    [TestCase("/anomech mp")]
    [TestCase("/anomech offline")]
    public void InTheAppACommandForAScreenBringsAMinimizedMenuBack(string command)
    {
        InTheApp();
        screen.ClickArrow();
        screen.Type(command);
        Assert.That(screen.MenuExpanded, Is.True);
        screen.Type(command);
        Assert.That(screen.MenuExpanded, Is.True);
    }

    [Test]
    public void InTheAppThePanelsBesideTheMenuGoAndComeBackWithIt([Values] bool byCommand)
    {
        InTheApp();
        screen.HostSession();
        Assert.That((screen.ScenariosShown, screen.PartyShown), Is.EqualTo((true, true)));
        Minimize();
        Assert.That((screen.ScenariosShown, screen.PartyShown), Is.EqualTo((false, false)));
        Minimize();
        Assert.That((screen.ScenariosShown, screen.PartyShown), Is.EqualTo((true, true)));

        void Minimize()
        {
            if (byCommand) Do(Way.Command);
            else screen.ClickArrow();
        }
    }

    [Test]
    public void InTheAppTheMenuIsThereWithOpeningItInTheInnTurnedOff()
    {
        InTheApp(new Configuration { OpenSimMenuOnInn = false });
        Assert.That(screen.MenuExpanded, Is.True);
        Assert.That(screen.ScenariosShown, Is.True);
    }

    // The game starts with the menu as the last one left it, behind the loading cover.
    [Test]
    public void InTheAppArrivingInTheInnOpensAMinimizedMenu()
    {
        InTheApp();
        screen.ClickArrow();
        screen.Covered = true;
        screen.Frames();
        Assert.That(screen.MenuShown, Is.False);
        screen.ArriveInInn();
        Assert.That(screen.MenuShown, Is.False);
        screen.Covered = false;
        screen.Frames();
        Assert.That(screen.MenuExpanded, Is.True);
    }

    [Test]
    public void InTheAppAnArenaKeepsItsOwnRules()
    {
        InTheApp();
        var scenario = screen.Game.Catalog.Scenarios.Single(s => s is UmadP3BlackHoleScenario);
        screen.Game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        screen.Play(1f);
        foreach (var way in Every)
        {
            Do(way);
            Assert.That(screen.MenuExpanded, Is.True, $"{way} before a run");
        }

        screen.Game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider(), 0, 0, 1));
        screen.Play(1f);
        Do(Way.Command);
        Assert.That(screen.MenuMinimized, Is.True, "minimized during a run");
        Do(Way.Command);
        Assert.That(screen.MenuExpanded, Is.True, "expanded during a run");
    }

    [Test]
    public void InANormalGameTheMenuStillCloses([ValueSource(nameof(Every))] Way way, [Values] bool minimized)
    {
        InANormalGame();
        screen.Type("/anomech");
        if (minimized) screen.DoubleClickTitle();
        Assert.That(screen.MenuMinimized, Is.EqualTo(minimized));
        Assert.That(screen.MenuHasX, Is.True);
        Do(way);
        Assert.That(screen.MenuShown, Is.False);
        Assert.That(screen.ScenariosShown, Is.False);
        screen.Type("/anomech");
        Assert.That(screen.MenuMinimized, Is.EqualTo(minimized), "opened again as it was");
    }

    [Test]
    public void InANormalGameTheMenuWaitsToBeOpened()
    {
        InANormalGame();
        screen.Frames(60);
        Assert.That(screen.MenuShown, Is.False);
    }

    private void InTheApp(Configuration? config = null) => screen = new MenuScreen(offlineApp: true, config);

    private void InANormalGame() => screen = new MenuScreen(offlineApp: false);

    private void Do(Way way)
    {
        switch (way)
        {
            case Way.X: screen.ClickX(); break;
            case Way.Escape: screen.PressEscape(); break;
            case Way.GamepadClose: screen.PressGamepadClose(); break;
            case Way.Command: screen.Type("/anomech"); break;
            case Way.Alias: screen.Type("/ano"); break;
            case Way.InstallerButton: screen.PressInstallerButton(); break;
            case Way.LeavingTheInn: screen.LeaveInn(); break;
        }
    }
}

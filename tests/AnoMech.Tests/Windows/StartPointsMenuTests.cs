using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Tea.P4PerfectAlexander;
using AnoMech.Scenarios.Top.P6AlphaOmega;

namespace AnoMech.Tests;

// Picking where a phase starts: the starts unfold under the phase in the list, the picked one stands above Start,
// and what follows that part is one of three buttons.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class StartPointsMenuTests
{
    private const string Fight = "The Omega Protocol", Phase = "P6 Alpha Omega";
    private static readonly StartPoint[] Parts = TopP6AlphaOmegaPractice.All;
    // Drawn dimmed when greyed out.
    private const float Greyed = 0.7f;

    private MenuScreen screen = null!;

    [TearDown]
    public void CloseScreen()
    {
        screen?.Dispose();
        screen = null!;
    }

    [Test]
    public void APhaseShowsHowManyStartsItHasBeforeItIsPicked()
    {
        Open();
        screen.Click(InList(Fight));
        Assert.That(Listed("11 starts"), Is.True);
        Assert.That(Parts.Where(part => Listed(part.Label)), Is.Empty, "the starts of a phase nobody picked");
    }

    [Test]
    public void PickingThePhaseUnfoldsItsStartsWithTheirTimesAndAnotherClickPutsThemAway()
    {
        Open();
        screen.Click(InList(Fight));
        screen.Click(InList(Phase));
        Assert.That(Parts.Where(part => !Listed(part.Label)), Is.Empty, "starts missing from the list");
        Assert.That(new[] { "0:47", "2:50", "3:55" }.Where(time => !Listed(time)), Is.Empty, "times missing from the list");
        Assert.That(Written(Parts[0].Label), Is.True, "the whole phase is what plays until a start is picked");
        Assert.That(new[] { "Stop", "Repeat", "Keep going" }.Where(Written), Is.Empty, "nothing follows the whole phase");

        screen.Click(InList(Phase));
        Assert.That(Parts.Where(part => Listed(part.Label)), Is.Empty);
        screen.Click(InList(Phase));
        Assert.That(Listed("Cosmo Meteor"), Is.True);
    }

    [Test]
    public void APickedStartSaysWhatItCoversAndPlaysFromThere()
    {
        Open();
        Pick("Cosmo Meteor");
        Assert.That(Written("Cosmo Meteor") && Written("2:50 into the phase"), Is.True);
        Assert.That(string.Join(' ', screen.Contents.Select(t => t.Text)), Does.Contain("Puddles, comets and meteors that need the caster"));

        screen.Game.ZoneIn(screen.Picks!.Scenario.Phase.Zone, SessionMode.Local);
        screen.Play(1f);
        screen.Game.StartScenario(screen.Picks!);
        screen.Play(1f);
        Assert.That(screen.Game.World.Events.Elapsed, Is.InRange(170f, 172f));
    }

    [Test]
    public void OnePartStopsByDefaultAndTheButtonsReplaceAutoRestart()
    {
        Open();
        Assert.That(StartsOf<TopP6AlphaOmegaScenario>().Then, Is.EqualTo(AfterStart.Stop));
        Pick("Cosmo Meteor");
        Assert.That(Lit(), Is.EqualTo("Stop"));
        Assert.That(Written("Auto-restart"), Is.False);

        screen.Click(InMenu("Repeat"));
        Assert.That((Lit(), Written("Auto-restart")), Is.EqualTo(("Repeat", false)));
        screen.Click(InMenu("Keep going"));
        Assert.That((Lit(), Written("Auto-restart")), Is.EqualTo(("Keep going", true)));
        screen.Click(InMenu("Stop"));
        Assert.That((Lit(), Written("Auto-restart")), Is.EqualTo(("Stop", false)));

        screen.Click(InList(Parts[0].Label));
        Assert.That(Written("Auto-restart"), Is.True, "the whole phase");
    }

    [Test]
    public void TheLastStartCanNotKeepGoing()
    {
        Open();
        Pick("Magic Number 2");
        screen.Click(InMenu("Keep going"));
        screen.Click(InList(Parts[^1].Label));
        Assert.That(Lit(), Is.EqualTo("Stop"));
        Assert.That(InMenu("Keep going").Strength, Is.LessThan(Greyed));
        screen.Click(InMenu("Keep going"));
        Assert.That(Lit(), Is.EqualTo("Stop"));
    }

    [Test]
    public void AHostCanNotRepeatAndPlaysOnePartOnceInstead()
    {
        Open();
        Pick("Cosmo Meteor");
        screen.Click(InMenu("Repeat"));
        screen.HostSession();
        Assert.That(Lit(), Is.EqualTo("Stop"));
        Assert.That(InMenu("Repeat").Strength, Is.LessThan(Greyed));
        screen.Click(InMenu("Repeat"));
        Assert.That(Lit(), Is.EqualTo("Stop"));
        screen.Click(InMenu("Keep going"));
        Assert.That(Lit(), Is.EqualTo("Keep going"));
        screen.Click(InList("Cosmo Dive 2"));
        Assert.That(Written("2:28 into the phase"), Is.True);
    }

    [Test]
    public void AGuestSeesTheHostsPickAndCanNotChangeIt()
    {
        Open();
        var starts = StartsOf<TopP6AlphaOmegaScenario>();
        (starts.Picked, starts.Then) = (8, AfterStart.KeepGoing);
        screen.JoinSession(screen.Game.Catalog.Scenarios.OfType<TopP6AlphaOmegaScenario>().Single());
        Assert.That(Written("2:50 into the phase"), Is.True);
        Assert.That(Lit(), Is.EqualTo("Keep going"));
        Assert.That(Parts.Where(part => InList(part.Label).Strength > Greyed).Select(part => part.Label), Is.EqualTo(new[] { "Cosmo Meteor" }), "lit in the list");
        Assert.That(InMenu("Stop").Strength, Is.LessThan(Greyed));

        foreach (var part in Parts) screen.Click(InList(part.Label));
        foreach (var button in new[] { "Stop", "Repeat", "Keep going" }) screen.Click(InMenu(button));
        Assert.That((starts.Picked, starts.Then), Is.EqualTo((8, AfterStart.KeepGoing)));
    }

    [Test]
    public void AListTallerThanTheScreenScrollsToItsEnd()
    {
        Open(height: 400f);
        screen.Click(InList(Fight));
        screen.ScrollScenarios(-20);
        screen.Click(InList(Phase));
        screen.ScrollScenarios(-20);
        Assert.That(Listed(Parts[^1].Label), Is.True);
        Assert.That(InList("The Unending Coil of Bahamut").Max.Y, Is.LessThan(400f));
        screen.Click(InList(Parts[^1].Label));
        Assert.That(Written("3:55 into the phase"), Is.True);
    }

    [Test]
    public void AGuestsListScrollsToWhatTheHostPicks()
    {
        Open(height: 400f);
        screen.JoinSession(screen.Game.Catalog.Scenarios.OfType<TopP6AlphaOmegaScenario>().Single());
        StartsOf<TopP6AlphaOmegaScenario>().Picked = Parts.Length - 1;
        screen.Frames();
        Assert.That(InList(Parts[^1].Label).Max.Y, Is.LessThan(400f));
    }

    [Test]
    public void EveryLabelLeavesRoomForItsTime()
    {
        Open();
        foreach (var (tab, fight, phase) in screen.Game.Catalog.Scenarios.Where(s => s.StartPoints != null).Select(s => (s.Phase.Zone.Kind, s.Phase.Zone.Name, s.DisplayName())))
        {
            if (!Listed(fight)) screen.Click(InList(tab.ToString()));
            if (!Listed(phase)) screen.Click(InList(fight));
            screen.Click(InList(phase));
            var rows = screen.ScenarioList.GroupBy(text => MathF.Round((text.Min.Y + text.Max.Y) / 2f / 8f)).Where(row => row.Count() > 1).ToList();
            Assert.That(rows, Is.Not.Empty);
            foreach (var row in rows.Select(row => row.OrderBy(text => text.Min.X).ToList()))
                for (var i = 1; i < row.Count; i++)
                    Assert.That(row[i].Min.X - row[i - 1].Max.X, Is.GreaterThan(4f), $"\"{row[i - 1].Text}\" runs into \"{row[i].Text}\"");
        }
    }

    [Test]
    public void RestartInTheSmallWindowPlaysFromTheStartPickedThere([Values] bool afterAWipe)
    {
        Open();
        foreach (var scenario in screen.Game.Catalog.Scenarios.Where(s => s.StartPoints != null).ToList())
        {
            var starts = scenario.StartPoints!;
            screen.Select(scenario);
            screen.EnterArena();
            screen.Click(InMenu("Start"));
            screen.Play(1f);
            if (afterAWipe) Wipe();
            // Once a wipe stands still, only one the menu can explain keeps the window small.
            if (!screen.MenuSmall) screen.Click(InMenu("Restart"));
            screen.Play(1f);
            Assert.That(screen.MenuSmall, Is.True, scenario.Name);

            var part = starts.All[^2];
            screen.Click(InMenu(starts.All[0].Label));
            screen.Click(Find(screen.Dropdown, $"{part.Label}  ({StartPointWords.Clock(part.Start)})"));
            screen.Click(InMenu("Keep going"));
            Assert.That((starts.Start, starts.Then), Is.EqualTo((part, AfterStart.KeepGoing)), scenario.Name);
            screen.Click(InMenu("Restart"));
            screen.Play(1f);
            Assert.That(screen.Game.LastRun!.Name, Does.EndWith($" from {part.Label}"), "the run that's playing");
            Assert.That(screen.Game.Status, Is.EqualTo(SessionStatus.Running), scenario.Name);
            screen.Game.LeaveNow();
        }
    }

    // ImGui goes by a control's hidden name, and gives the click to the first of two that share one.
    [Test]
    public void EveryControlHasTheMouseToItself([Values] bool smallWindow, [Values] bool asHost)
    {
        Open();
        var small = false;
        foreach (var scenario in screen.Game.Catalog.Scenarios.Where(s => s.StartPoints != null).ToList())
        {
            screen.Select(scenario);
            scenario.StartPoints!.Picked = 2;
            Plugin.Config.CompactWhileRunning = smallWindow;
            screen.EnterArena();
            screen.Click(InMenu("Start"));
            screen.Play(1f);
            Wipe();
            if (asHost) screen.HostSession();
            Assert.That(screen.MenuSmall, Is.EqualTo(smallWindow && (asHost || Plugin.Pulls.LatestIsOnScreen)), scenario.Name);
            Assert.That((Written("Restart"), Written("Return to inn")), Is.EqualTo((true, asHost)), scenario.Name);
            small |= screen.MenuSmall;
            Assert.That(screen.ControlsTakenForOne(), Is.Empty, scenario.Name);
            screen.LeaveSession();
            screen.Game.LeaveNow();
        }
        Assert.That(small, Is.EqualTo(smallWindow));
    }

    [Test]
    public void SoloGoesWithAStartThatCanNotBePlayedSoloAndComesBack()
    {
        Open();
        var scenario = new SoloFromOneStart(screen.Game.Catalog.Scenarios.OfType<TeaP4PerfectAlexanderScenario>().Single());
        screen.Select(scenario);
        scenario.StartPoints.Picked = 2;
        screen.Frames();
        screen.Click(InMenu("Solo"));
        Assert.That(screen.Picks!.SelectedAi, Is.Null, "a solo start");
        scenario.StartPoints.Picked = 3;
        screen.Frames();
        Assert.That(Written("Solo"), Is.False);
        Assert.That(screen.Picks!.SelectedAi, Is.Not.Null, "back with the bots");
        scenario.StartPoints.Picked = 2;
        screen.Frames();
        Assert.That(Written("Solo"), Is.True);
    }

    private void Open(float height = 1080f) => screen = new MenuScreen(offlineApp: true, height: height);

    private void Pick(string start)
    {
        screen.Click(InList(Fight));
        screen.Click(InList(Phase));
        screen.Click(InList(start));
    }

    // Until the run stands still.
    private void Wipe()
    {
        foreach (var member in Enum.GetValues<PartyRole>().Select(screen.Game.World.Party.Get).OfType<ISimPartyMember>()) screen.Game.Kill(member, "a wipe");
        screen.Play(6f);
        Assert.That(screen.Game.Status, Is.EqualTo(SessionStatus.Frozen));
    }

    private IStartPoints StartsOf<T>() where T : IScenario => screen.Game.Catalog.Scenarios.OfType<T>().Single().StartPoints!;

    private bool Listed(string text) => screen.ScenarioList.Any(t => t.Text == text);
    private bool Written(string text) => screen.Contents.Any(t => t.Text == text);

    private ShownText InList(string text) => Find(screen.ScenarioList, text);
    private ShownText InMenu(string text) => Find(screen.Contents, text);

    private static ShownText Find(IReadOnlyList<ShownText> shown, string text)
        => shown.FirstOrDefault(t => t.Text == text) ?? throw new AssertionException($"No \"{text}\" on screen, only: {string.Join(" | ", shown.Select(t => t.Text))}");

    // Which of the three buttons is the blue one.
    private string Lit() => string.Join(", ", new[] { "Stop", "Repeat", "Keep going" }.Where(button => screen.IsBlue(InMenu(button))));

    private sealed class SoloFromOneStart(TeaP4PerfectAlexanderScenario scenario) : IScenario
    {
        public string Name => "Solo from one start";
        public IPhase Phase => scenario.Phase;
        public IReadOnlyList<IScenarioAi> AiStrats => scenario.AiStrats;
        public IStartPoints StartPoints => (IStartPoints)scenario.SettingsOverrides;
        IStartPoints? IScenario.StartPoints => StartPoints;
        public bool SupportsSolo => StartPoints.Picked == 2;
        public void Run(SimWorld world, int? selectedAi) => scenario.Run(world, selectedAi);
    }
}

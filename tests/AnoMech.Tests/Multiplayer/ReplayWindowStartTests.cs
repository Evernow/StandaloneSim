using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;
using AnoMech.Scenarios.Top.P5Delta;
using AnoMech.Windows;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Tests;

// The replay window's "Retry this same pull" and "Restart" in a session, and the menu's own Restart, clicked while
// a pull still stands: the host's one click ends it for everyone and starts the next. One that can't start leaves
// the standing pull alone.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class ReplayWindowStartTests
{
    private static readonly PlayerSeat Host = new(PartyRole.MainTank);
    // Melee 1 never moves, which wipes the pull.
    private static readonly PlayerSeat[] Guests = [new(PartyRole.MeleeDpsA, BotControlled: false), new(PartyRole.OffTank)];
    private const int Dawdler = 1, Tank = 2;

    private const string AlreadyStarting = "A pull is already starting.";
    private static readonly ConnectionProfile Distant = TestRelay.Perfect with { Name = "50 ms each way", UploadLatency = 0.05, DownloadLatency = 0.05 };

    private ImGuiContextPtr imGui;

    // A window asks ImGui for its scale, and without it waits for Dalamud's forever.
    [SetUp]
    public unsafe void OpenImGui()
    {
        ImGui.SetCurrentContext(imGui = ImGui.CreateContext());
        var io = ImGui.GetIO();
        io.IniFilename = null;
        io.DisplaySize = new Vector2(800, 200);
        io.DeltaTime = 1f / 60f;
        io.Fonts.AddFontDefault();
        io.Fonts.Build();
    }

    [TearDown]
    public void CloseImGui() => ImGui.DestroyContext(imGui);

    // What one player has on screen: the replay window's two buttons, the menu's row of them, and its picks. Only
    // used in that client's own frames.
    private sealed class Screen
    {
        private readonly TestClient client;
        private readonly MainWindow main;
        private readonly RunController runs;

        public Screen(TestClient client)
        {
            this.client = client;
            var plugin = (Plugin)RuntimeHelpers.GetUninitializedObject(typeof(Plugin));
            typeof(Plugin).GetProperty("Runs", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!
                .SetValue(plugin, runs = new RunController(client.Game, client.Multiplayer));
            main = new MainWindow(plugin);
            Pick<FruP3UltimateRelativityScenario>();
        }

        public void Pick<T>() => typeof(MainWindow).GetMethod("SelectScenario", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(main, [client.Game.Catalog.Scenarios.Single(s => s is T), false]);

        // Null for a click that went through, else what the greyed-out button says.
        public string? Retry() => Click(client.Pulls.Pulls[0].SameAgain, solo: false);
        public string? Restart() => Click(main.Selection, main.SoloSelected);

        private string? Click(ScenarioSelection? selection, bool solo)
        {
            if (main.StartRefusal(selection, solo) is { } refusal) return refusal;
            main.Start(selection, solo);
            return null;
        }

        // The menu's buttons from left to right, the greyed-out ones in brackets.
        public string Menu => string.Join(" ", DrawMenu().Select(b => IsGrey(b) ? $"({b.Text})" : b.Text));

        public string? ClickInMenu(string button) => ClickInMenu(DrawMenu().Single(b => b.Text == button));
        public string? ClickLeftmostInMenu() => ClickInMenu(DrawMenu()[0]);

        private string? ClickInMenu(ShownText button)
        {
            var io = ImGui.GetIO();
            var at = (button.Min + button.Max) / 2f;
            io.AddMousePosEvent(at.X, at.Y);
            for (var i = 0; i < 3; i++) DrawMenu();
            var tooltip = ImGuiP.FindWindowByName("##Tooltip_00") is { IsNull: false, Active: true } shown ? string.Join(" ", ShownText.In(shown.DrawList).Select(t => t.Text)) : "";
            foreach (var down in new[] { true, false })
            {
                io.AddMouseButtonEvent(0, down);
                DrawMenu();
            }
            io.AddMousePosEvent(-1f, -1f);
            DrawMenu();
            return IsGrey(button) ? tooltip : null;
        }

        private static bool IsGrey(ShownText button) => button.Strength < 0.9f;

        private IReadOnlyList<ShownText> DrawMenu()
        {
            ImGui.NewFrame();
            ImGui.SetNextWindowPos(Vector2.Zero);
            ImGui.SetNextWindowSize(ImGui.GetIO().DisplaySize);
            ImGui.Begin("menu", ImGuiWindowFlags.NoTitleBar);
            main.DrawPrimaryActions(client.Game, client.Multiplayer.InSession, new Vector2(140, 32));
            ImGui.End();
            ImGui.Render();
            return ShownText.In(ImGuiP.FindWindowByName("menu").DrawList);
        }

        public void Stop() => runs.Reset();
        public void ReturnToInn() => runs.Leave();
        // The Leave button.
        public void LeaveSession()
        {
            client.Multiplayer.LeaveSession();
            client.Game.Leave();
        }

        // As the plugin does every frame.
        public void PublishPicks() => client.Multiplayer.PublishSelectedScenario(main.SelectedScenario, main.Selection?.Strat);
    }

    // A pull that Melee 1 wipes, and the host's click `ReadsFor` seconds after `WhenItIs`.
    private sealed class Evening
    {
        public double ReadsFor { get; init; } = 0.5;
        public SessionStatus WhenItIs { get; init; } = SessionStatus.Frozen;
        public Func<Screen, string?> Click { get; init; } = screen => screen.Retry();
        // What everyone sets on their own screen before the first pull.
        public Action<TestClient>? AtFirst { get; init; }
        public Action<Evening, Screen>? BeforeTheClick { get; init; }
        // What a client's player does (the host 0), and how long after the click.
        public IReadOnlyList<(double After, int Client, Action<TestClient, Screen> Do)> Then { get; init; } = [];
        public Action<Evening, TestClient, Screen>? EachFrameAfter { get; init; }
        public bool Offline { get; init; }
        public ConnectionProfile Link { get; init; } = TestRelay.Perfect;
        public double LastsFor { get; init; } = 10;

        private readonly Dictionary<TestClient, Screen> screens = [];
        private ScenarioSession? oldRun;
        private double? readFrom, clickedAt;

        public List<TestClient> Everyone { get; } = [];
        public MultiplayerRun Run { get; private set; } = null!;
        public TestRelay Relay { get; private set; } = null!;
        // What the button said to the click.
        public string? Greyed { get; private set; }
        public Dictionary<TestClient, List<(Type Scenario, PartyRole Seat)>> Pulls { get; } = [];
        // After the click.
        public HashSet<string> SeenInTheInn { get; } = [];
        public HashSet<string> HeldInTheOldPull { get; } = [];
        public HashSet<string> HeldForTheNext { get; } = [];
        public bool OldPullStands => oldRun is { Ended: false } && Everyone.All(c => c.Game.ActiveScenario != null);

        public Evening Play()
        {
            var done = new HashSet<int>();
            Run = MultiplayerRun.Play(typeof(FruP3UltimateRelativityScenario), 0, 1, Host, Guests, hostLink: Link, peerLink: Link, interrupt: relay => Relay = relay, after: LastsFor,
                configure: client =>
                {
                    Everyone.Add(client);
                    Pulls[client] = [];
                    client.Game.RunStarted += (run, _) => Pulls[client].Add((run.Scenario.GetType(), client.Game.World.Party.PlayerRole));
                    client.Multiplayer.IsOfflineMode = () => Offline;
                },
                beforeFrame: client =>
                {
                    var now = client.Fake.Timeline.Clock();
                    if (!screens.TryGetValue(client, out var screen))
                    {
                        screens[client] = screen = new Screen(client);
                        AtFirst?.Invoke(client);
                    }
                    if (client.IsHost) ReadAndClick(client, screen, now);
                    if (clickedAt is not { } at) return;
                    if (!client.Fake.Zone.IsActive) SeenInTheInn.Add(client.Name);
                    if (client.Multiplayer.StartHoldLeft != null) (oldRun!.Ended ? HeldForTheNext : HeldInTheOldPull).Add(client.Name);
                    for (var i = 0; i < Then.Count; i++)
                        if (Everyone[Then[i].Client] == client && now >= at + Then[i].After && done.Add(i)) Then[i].Do(client, screen);
                    EachFrameAfter?.Invoke(this, client, screen);
                    if (client.IsHost && client.Multiplayer.SessionCode != null) screen.PublishPicks();
                });
            Assert.That(Run.Failure, Is.Null);
            Assert.That(clickedAt, Is.Not.Null, "the host clicked");
            Assert.That(done, Has.Count.EqualTo(Then.Count), "everything the players do after it");
            return this;
        }

        private void ReadAndClick(TestClient host, Screen screen, double now)
        {
            if (clickedAt != null) return;
            if (readFrom == null)
            {
                if (host.Game.Status != WhenItIs || WhenItIs != SessionStatus.Running && host.Pulls.Latest == null) return;
                readFrom = now;
                BeforeTheClick?.Invoke(this, screen);
            }
            if (now < readFrom + ReadsFor) return;
            Assert.That(host.Game.Status, Is.EqualTo(WhenItIs), "the pull as the host clicks");
            oldRun = host.Game.LastRun;
            Greyed = Click(screen);
            clickedAt = now;
        }
    }

    // Another scenario is picked in the main window by then.
    [TestCase(SessionStatus.Frozen, false)]
    [TestCase(SessionStatus.Frozen, true)]
    [TestCase(SessionStatus.Failed, false)]
    public void OneClickOnRetryPlaysTheSamePullAgainForEveryone(SessionStatus whenItIs, bool offline)
    {
        var evening = new Evening { WhenItIs = whenItIs, Offline = offline, BeforeTheClick = (_, screen) => screen.Pick<FruP2DiamondDustScenario>(), LastsFor = 60 }.Play();
        EveryonePlaysItAgain(evening);
        Assert.That(evening.HeldInTheOldPull, Is.Empty, "held while the old pull still stood");
        Assert.That(evening.HeldForTheNext, Is.EquivalentTo(offline ? evening.Everyone.Select(c => c.Name) : []), "held as at any start");
    }

    private static readonly ConnectionProfile[] Rough = [BadConnections.CongestedUpload, BadConnections.BadWifiPeer, BadConnections.TransatlanticPeer];

    [TestCaseSource(nameof(Rough))]
    public void ItDoesOverARoughConnectionToo(ConnectionProfile link)
        => EveryonePlaysItAgain(new Evening { WhenItIs = SessionStatus.Failed, Link = link, LastsFor = 75 }.Play());

    private static void EveryonePlaysItAgain(Evening evening)
    {
        Assert.That(evening.Greyed, Is.Null, "the button");
        Assert.That(evening.SeenInTheInn, Is.Empty);
        Assert.Multiple(() =>
        {
            foreach (var client in evening.Everyone)
            {
                Assert.That(evening.Pulls[client], Is.EqualTo(Enumerable.Repeat((typeof(FruP3UltimateRelativityScenario), client.Seat), 2)), $"{client.Name}'s pulls");
                Assert.That(client.Pulls.Pulls, Has.Count.EqualTo(2), $"{client.Name}: both wiped");
                if (client.Pulls.Pulls.Count != 2) continue;
                var (again, first) = (client.Pulls.Pulls[0].View.Review, client.Pulls.Pulls[1].View.Review);
                Assert.That(again.Facts, Is.EqualTo(first.Facts), $"{client.Name}: what everyone got");
                Assert.That(again.Seats, Is.EqualTo(first.Seats), $"{client.Name}: who sat where");
            }
        });
    }

    [Test]
    public void RetryStartsEveryonesRotationWhereTheyPickedItAgain()
    {
        static IScenario Relativity(TestClient client) => client.Game.Catalog.Scenarios.Single(s => s is FruP3UltimateRelativityScenario);
        static JobId Job(TestClient client) => (JobId)client.Fake.BattleCharas.Player.ClassJob;
        var evening = new Evening
        {
            AtFirst = client =>
            {
                client.Fake.UserActions.Enabled = true;
                RotationPicks.Set(Relativity(client), Job(client), new RotationPick { Usual = 1 });
            },
        }.Play();
        foreach (var client in evening.Everyone)
        {
            var picked = CommonStarts.Of(Relativity(client), Job(client))!.Starts[1].Start;
            Assert.That(client.Fake.UserActions.Starts, Is.EqualTo(new[] { picked, picked }), client.Name);
        }
    }

    [Test]
    public void OneClickOnRestartPlaysTheHostsPicksForEveryone()
    {
        var evening = new Evening { BeforeTheClick = (_, screen) => screen.Pick<FruP2DiamondDustScenario>(), Click = screen => screen.Restart() }.Play();
        Assert.That(evening.Greyed, Is.Null, "the button");
        foreach (var client in evening.Everyone)
            Assert.That(evening.Pulls[client], Is.EqualTo(new[] { (typeof(FruP3UltimateRelativityScenario), client.Seat), (typeof(FruP2DiamondDustScenario), client.Seat) }), client.Name);
        Assert.That(evening.SeenInTheInn, Is.Empty);
    }

    [Test]
    public void OneClickOnTheMenusRestartPlaysTheHostsPicksForEveryone(
        [Values(SessionStatus.Running, SessionStatus.Failed, SessionStatus.Frozen)] SessionStatus whenItIs, [Values] bool pickedAnother)
    {
        var evening = new Evening
        {
            WhenItIs = whenItIs,
            BeforeTheClick = (_, screen) => { if (pickedAnother) screen.Pick<FruP2DiamondDustScenario>(); },
            Click = screen => screen.ClickInMenu(pickedAnother ? "Start" : "Restart"),
        }.Play();
        Assert.That(evening.Greyed, Is.Null, "the button");
        var next = pickedAnother ? typeof(FruP2DiamondDustScenario) : typeof(FruP3UltimateRelativityScenario);
        foreach (var client in evening.Everyone)
            Assert.That(evening.Pulls[client], Is.EqualTo(new[] { (typeof(FruP3UltimateRelativityScenario), client.Seat), (next, client.Seat) }), client.Name);
        Assert.That(evening.SeenInTheInn, Is.Empty);
    }

    // The pull's start is still on its way to the guests.
    [Test]
    public void ARestartRightAsThePullStartsLosesNobody([Values] bool offline)
    {
        var evening = new Evening { WhenItIs = SessionStatus.Running, ReadsFor = 0.05, Link = Distant, Offline = offline, Click = screen => screen.ClickInMenu("Restart") }.Play();
        Assert.That(evening.Greyed, Is.Null, "the button");
        foreach (var client in evening.Everyone)
        {
            Assert.That(evening.Pulls[client], Has.Count.EqualTo(2), client.Name);
            Assert.That(client.Game.ActiveScenario, Is.Not.Null, $"{client.Name} plays");
        }
        Assert.That(evening.SeenInTheInn, Is.Empty);
    }

    [Test]
    public void OnlyTheHostsMenuHasRestartAndItSaysWhileOneIsStarting()
    {
        List<string> host = [], guest = [];
        new Evening
        {
            WhenItIs = SessionStatus.Running,
            Link = Distant,
            BeforeTheClick = (_, screen) => host.Add(screen.Menu),
            Click = screen => screen.ClickInMenu("Restart"),
            EachFrameAfter = (evening, client, screen) =>
            {
                if (client != evening.Everyone[0] && client != evening.Everyone[Tank]) return;
                var seen = client.IsHost ? host : guest;
                if (screen.Menu is var menu && menu != seen.LastOrDefault()) seen.Add(menu);
            },
        }.Play();
        Assert.That(host, Is.EqualTo(new[]
        {
            "Restart Stop Return to inn", "(Waiting to start...) Stop Return to inn", "Waiting to start... Return to inn",
            "(Waiting to start...) Stop Return to inn", "Restart Stop Return to inn",
        }));
        Assert.That(guest, Is.EqualTo(new[] { "Stop Return to inn", "(Waiting for host) Return to inn", "Stop Return to inn" }));
    }

    [Test]
    public void ClickingOnInTheMenuUntilItStartsStillPlaysWhatWasClickedFirst([Values] bool retry)
    {
        var clicks = 0;
        var evening = new Evening
        {
            Link = Distant,
            BeforeTheClick = (_, screen) => { if (retry) screen.Pick<FruP2DiamondDustScenario>(); },
            Click = screen => retry ? screen.Retry() : screen.ClickInMenu("Restart"),
            EachFrameAfter = (evening, client, screen) =>
            {
                if (client.IsHost && evening.Pulls[client].Count < 2 && screen.ClickLeftmostInMenu() == null) clicks++;
            },
        }.Play();
        Assert.That(clicks, Is.GreaterThan(0), "clicks the menu took");
        foreach (var client in evening.Everyone)
            Assert.That(evening.Pulls[client].Select(p => p.Scenario), Is.EqualTo(Enumerable.Repeat(typeof(FruP3UltimateRelativityScenario), 2)), client.Name);
    }

    [Test]
    public void ClickingOnUntilItStartsStartsOnePullAndAGuestStartsNone()
    {
        HashSet<string?> host = [], guests = [];
        var evening = new Evening
        {
            Link = Distant,
            EachFrameAfter = (evening, client, screen) =>
            {
                if (!client.IsHost) guests.Add(screen.Restart());
                else if (evening.Pulls[client].Count < 2) host.Add(screen.Retry());
            },
        }.Play();
        foreach (var client in evening.Everyone) Assert.That(evening.Pulls[client], Has.Count.EqualTo(2), client.Name);
        Assert.That(host, Is.EqualTo(new[] { AlreadyStarting }), "the host's button after the first click");
        Assert.That(guests, Is.EqualTo(new[] { "Only the host can start a pull." }), "a guest's button");
    }

    private static IEnumerable<TestCaseData> Refusals()
    {
        yield return Refusal("someone without a seat", (evening, _) => evening.Everyone[Tank].Do(evening.Everyone[Tank].Multiplayer.ReleaseRole), screen => screen.Retry(), "hasn't taken a seat");
        yield return Refusal("someone without a seat, in the menu", (evening, _) => evening.Everyone[Tank].Do(evening.Everyone[Tank].Multiplayer.ReleaseRole), screen => screen.ClickInMenu("Restart"), "hasn't taken a seat");
        yield return Refusal("a fight in another arena", (_, screen) => screen.Pick<TopP5DeltaScenario>(), screen => screen.Restart(), "Return to the inn first");
        yield return Refusal("the host off their tank", (evening, _) => evening.Everyone[0].Fake.BattleCharas.Player.ClassJob = (byte)JobId.Dragoon, screen => screen.Retry(), "not on a tank job");

        static TestCaseData Refusal(string name, Action<Evening, Screen> before, Func<Screen, string?> click, string says)
            => new TestCaseData(before, click, says).SetArgDisplayNames(name);
    }

    [TestCaseSource(nameof(Refusals))]
    public void AStartThatCantBeMadeIsGreyedOutWithItsReason(object before, object click, string says)
    {
        var evening = new Evening { BeforeTheClick = (Action<Evening, Screen>)before, Click = (Func<Screen, string?>)click }.Play();
        Assert.That(evening.Greyed, Does.Contain(says));
        Assert.That(evening.OldPullStands, "the pull they were reading about");
    }

    [Test]
    public void AGuestWhoCantStartLeavesThePullStandingUntilTheyCan()
    {
        var (standing, told, again) = (false, "", (string?)"never clicked");
        void Job(Evening evening, JobId job) => evening.Everyone[Tank].Fake.BattleCharas.Player.ClassJob = (byte)job;
        Evening evening = null!;
        evening = new Evening
        {
            Link = Distant,
            BeforeTheClick = (e, _) => Job(e, JobId.Dragoon),
            Then =
            [
                (2, 0, (host, _) => (standing, told) = (evening.OldPullStands, host.Multiplayer.StartCheckFailureReason)),
                (2.5, 0, (_, _) => Job(evening, JobId.Warrior)),
                (3, 0, (_, screen) => again = screen.Retry()),
            ],
        };
        evening.Play();
        Assert.That(evening.Greyed, Is.Null, "the host can't tell yet");
        Assert.That(standing, "the pull, once the guest said no");
        Assert.That(told, Does.Contain("not on a tank job"));
        Assert.That(again, Is.Null, "the second click");
        foreach (var client in evening.Everyone) Assert.That(evening.Pulls[client], Has.Count.EqualTo(2), client.Name);
    }

    [Test]
    public void AGuestWhoDoesntAnswerLeavesThePullStanding()
    {
        var (standing, told) = (false, "");
        Evening evening = null!;
        evening = new Evening
        {
            BeforeTheClick = (e, _) => e.Relay.Schedule(Dawdler, 0, new UploadsDie(20, 0)),
            Then = [(5.5, 0, (host, _) => (standing, told) = (evening.OldPullStands, host.Multiplayer.StartCheckFailureReason))],
            LastsFor = 6,
        };
        evening.Play();
        Assert.That(standing, "the pull, once the host gave up on the guest");
        Assert.That(told, Does.Contain("no response"));
    }

    // While everyone is asked, while the old pull ends, while they're asked again, and on the way in.
    private static readonly double[] InBetween = [0, 0.15, 0.25, 0.45, 1.5];

    [Test]
    public void AGuestLeavingInBetweenDoesntStrandTheOthers([ValueSource(nameof(InBetween))] double after)
    {
        var evening = new Evening
        {
            Link = Distant,
            Then =
            [
                (after, Tank, (_, screen) => screen.LeaveSession()),
                (10, 0, (host, screen) => { if (host.Game.ActiveScenario == null) Assert.That(screen.Retry(), Is.Null, "the host's next click"); }),
            ],
            LastsFor = 20,
        }.Play();
        var stayed = evening.Everyone.Where((_, i) => i != Tank).ToList();
        foreach (var client in stayed)
        {
            Assert.That(client.Game.ActiveScenario, Is.TypeOf<FruP3UltimateRelativityScenario>(), $"{client.Name} plays");
            Assert.That(evening.Pulls[client], Has.Count.EqualTo(2), client.Name);
        }
        Assert.That(evening.Everyone[Tank].Fake.Zone.IsActive, Is.False, "whoever left is out");
    }

    [Test]
    public void TheHostLeavingInBetweenEndsItForEveryone([ValueSource(nameof(InBetween))] double after)
    {
        var evening = new Evening { Link = Distant, Then = [(after, 0, (_, screen) => screen.LeaveSession())] }.Play();
        foreach (var client in evening.Everyone)
        {
            Assert.That(client.Multiplayer.SessionCode, Is.Null, $"{client.Name}'s session");
            Assert.That(client.Fake.Zone.IsActive, Is.False, $"{client.Name} is in the inn");
            Assert.That(evening.Pulls[client], Has.Count.EqualTo(1), client.Name);
        }
    }

    [Test]
    public void AHostWhoLeftRightAfterTheClickStartsFromTheirNextSessionToo()
    {
        Evening evening = null!;
        evening = new Evening
        {
            Link = Distant,
            Then =
            [
                (0.05, 0, (_, screen) => screen.LeaveSession()),
                (2, 0, (host, _) => { host.Multiplayer.HostSession(evening.Relay.Address); host.Multiplayer.ClaimRole(Host.Role); }),
                (4, 0, (host, screen) =>
                {
                    Assert.That(host.Multiplayer.SessionCode, Is.Not.Null, "the next session");
                    Assert.That(screen.Restart(), Is.Null, "its button");
                }),
            ],
        };
        evening.Play();
        Assert.That(evening.Pulls[evening.Run.Host], Has.Count.EqualTo(2));
    }

    [Test]
    public void TheHostsStopRightAfterTheClickStopsAndStartsNothing()
    {
        var evening = new Evening { Link = Distant, Then = [(0.05, 0, (_, screen) => screen.Stop())] }.Play();
        foreach (var client in evening.Everyone)
        {
            Assert.That(client.Game.ActiveScenario, Is.Null, client.Name);
            Assert.That(evening.Pulls[client], Has.Count.EqualTo(1), client.Name);
        }
        Assert.That(evening.SeenInTheInn, Is.Empty);
        Assert.That(evening.Run.Host.Multiplayer.IsStartCheckPending, Is.False, "the host isn't left waiting");
    }

    [Test]
    public void AnyonesReturnToTheInnRightAfterTheClickTakesEveryoneThereAndStartsNothing([Values(0, Dawdler)] int who)
    {
        var evening = new Evening { Link = Distant, Then = [(0.05, who, (_, screen) => screen.ReturnToInn())] }.Play();
        foreach (var client in evening.Everyone)
        {
            Assert.That(client.Fake.Zone.IsActive, Is.False, $"{client.Name} is in the inn");
            Assert.That(client.Multiplayer.SessionCode, Is.Not.Null, $"{client.Name}'s session");
            Assert.That(evening.Pulls[client], Has.Count.EqualTo(1), client.Name);
        }
    }

    [Test]
    public void AGuestsStopAsTheHostClicksStillGivesTheHostTheirPull([Values(0, 0.1)] double after)
    {
        var evening = new Evening { Link = Distant, Then = [(after, Dawdler, (_, screen) => screen.Stop())] }.Play();
        foreach (var client in evening.Everyone) Assert.That(evening.Pulls[client], Has.Count.EqualTo(2), client.Name);
        Assert.That(evening.SeenInTheInn, Is.Empty);
    }
}

using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Windows;

namespace AnoMech.Tests;

// A host and a guest with every window of the plugin on their own screens, from the lobby through a wipe to the
// next pull. A guest has the host's mechanic and no strat of its own.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class SessionOnScreenTests
{
    private const double SecondsBetweenFrames = 0.25;
    private const float WipeAt = 8f;

    private static IEnumerable<TestCaseData> EveryScenario()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.SupportsMultiplayer).Select(s => new TestCaseData(s.GetType()).SetName($"{{m}}({s.FullName()})"));

    [TestCaseSource(nameof(EveryScenario))]
    public void HostAndGuestKeepTheirWindows(Type type)
    {
        using var services = new PluginServicesState();
        DalamudStandIns.Install();
        var screens = new Dictionary<TestClient, SessionScreen>();
        using var errors = new ThrownErrors();
        try
        {
            var run = MultiplayerRun.Play(type, 0, 1, new PlayerSeat(PartyRole.MainTank), [new PlayerSeat(PartyRole.RegenHealer)], runs: 2, lobby: 6, between: 2,
                configure: client =>
                {
                    client.Multiplayer.IsOfflineMode = () => true;
                    client.Config.EnableMechanicResultMarks = false;
                },
                beforeFrame: client => (screens.TryGetValue(client, out var screen) ? screen : screens[client] = new SessionScreen(client)).Frame());
            Assert.That(run.Failure, Is.Null);
            Assert.That(run.Fights, Has.Count.EqualTo(2));
            foreach (var (client, screen) in screens)
            {
                Assert.That(screen.Seen, Is.SupersetOf(new[] { typeof(PluginWindows.Menu), typeof(PartyPanelWindow), typeof(InnReadyCheckWindow), typeof(StartHoldNotice) }), client.Name);
                // Only the host is told of a failed mechanic nobody died to.
                if (client.IsHost) Assert.That(screen.Seen, Does.Contain(typeof(FailureBanner)));
                // Not every mechanic's pulls are reviewed.
                Assert.That(screen.Seen.Contains(typeof(PullReviewWindow)), Is.EqualTo(client.Pulls.Latest != null), $"what happened, for the {client.Name}");
            }
            Assert.That(errors.All, Is.Empty, "errors that nobody saw");
        }
        finally
        {
            foreach (var (client, screen) in screens) client.Do(screen.Dispose);
        }
    }

    private sealed class SessionScreen(TestClient client) : IDisposable
    {
        private readonly PluginWindows windows = new(offlineApp: true);
        private float next;
        private float clock;

        public HashSet<Type> Seen { get; } = [];

        public void Frame()
        {
            clock += PluginWindows.FrameSeconds;
            if (clock < next) return;
            next = clock + (float)SecondsBetweenFrames;
            var mp = client.Multiplayer;
            if (client.IsHost && !Seen.Contains(typeof(InnReadyCheckWindow)) && mp.Session.Names.Count > 1) mp.BeginInnReadyCheck();
            mp.AnswerInnReadyCheck(true);
            if (client.IsHost && client.Game is { ActiveScenario: not null, Events.Elapsed: > WipeAt, World.Party.Player: { Dead: false } player } game)
            {
                game.World.Fail("the test");
                game.Kill(player, "the test");
            }
            if (client.Game.Status == SessionStatus.Frozen && client.Pulls.Latest is { } wipe) windows.Plugin.PullReviewWindow.Show(wipe);
            windows.Main.IsOpen = true;
            windows.Draw();
            Seen.UnionWith(windows.All.Where(windows.IsShown).Select(w => w.GetType()));
        }

        public void Dispose() => windows.Dispose();
    }
}

using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Tests;

// The replay window's buttons played solo, clicked while the pull it shows still stands.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class ReplayWindowTests
{
    private MenuScreen screen = null!;

    [TearDown]
    public void CloseScreen()
    {
        screen?.Dispose();
        screen = null!;
    }

    [TestCase("Retry this same pull", SessionStatus.Failed, false)]
    [TestCase("Retry this same pull", SessionStatus.Frozen, false)]
    [TestCase("Retry this same pull", SessionStatus.Failed, true)]
    [TestCase("Restart", SessionStatus.Failed, false)]
    [TestCase("Restart", SessionStatus.Frozen, false)]
    public void OneClickEndsThePullAndStartsTheNext(string button, SessionStatus whenItIs, bool autoRestart)
    {
        screen = new MenuScreen(offlineApp: true);
        screen.Select(screen.Game.Catalog.Scenarios.Single(s => s is FruP3UltimateRelativityScenario));
        screen.EnterArena();
        List<int?> seeds = [];
        screen.Game.RunStarted += (_, _) => seeds.Add(screen.Game.LastRun!.Seed);
        Plugin.Practice.AutoDisableAutoRestart = false;
        Plugin.Practice.AutoRestart = autoRestart;
        screen.Game.StartScenario(screen.Picks!);
        screen.Play(5f);
        screen.Game.Kill(screen.Game.World.Party.Player!, "the test");
        for (var i = 0; i < 60 && (screen.Game.Status != whenItIs || Plugin.Pulls.Latest == null); i++) screen.Play(0.25f);
        Assert.That(screen.Game.Status, Is.EqualTo(whenItIs), "the pull as they click");

        screen.OpenReplay(Plugin.Pulls.Latest!);
        screen.Click(screen.Replay.Single(t => t.Text == button));
        screen.Play(1f);

        Assert.That(seeds, Has.Count.EqualTo(2), "one more pull");
        Assert.That(screen.Game.Status, Is.EqualTo(SessionStatus.Running));
        if (button != "Restart") Assert.That(seeds[1], Is.EqualTo(seeds[0]), "the same rolls");
        Assert.That(screen.Game.World.Party.PlayerRole, Is.EqualTo(Plugin.Pulls.Pulls[0].View.Viewer), "the same seat");
    }
}

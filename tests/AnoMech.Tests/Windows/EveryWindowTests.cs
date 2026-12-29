using AnoMech.Windows;
using Dalamud.Interface.Windowing;

namespace AnoMech.Tests;

// The windows on their own, before anything is picked. EveryScenarioOnScreenTests has them in a run.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class EveryWindowTests
{
    private MenuScreen screen = null!;

    [TearDown]
    public void CloseScreen()
    {
        screen?.Dispose();
        screen = null!;
    }

    [Test]
    public void NoWindowIsMissingFromTheTests()
    {
        screen = new MenuScreen(offlineApp: true);
        var missing = typeof(Plugin).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(Window)) && !type.IsAbstract && !screen.Windows.Any(type.IsInstanceOfType));
        Assert.That(missing.Select(type => type.Name), Is.Empty, "Add it to PluginWindows.All: an error in it takes every window off the player's screen.");
    }

    public enum Server { Default, Own, OwnWithoutAnAddress, NoAddressAtAll }

    [Test]
    public void EveryWindowDraws([Values] Server server, [Values] bool offlineApp, [Values] bool resolveActions)
    {
        var settings = new Configuration
        {
            UseCustomRelay = server != Server.Default,
            // Nothing listens there.
            RelayServerUrl = server switch { Server.Own => "127.0.0.1:1", Server.NoAddressAtAll => "not an address", _ => "" },
            EnableUserActions = resolveActions,
        };
        screen = new MenuScreen(offlineApp, settings);
        screen.Type("/anomech");
        screen.OpenEverything();
        Assert.That(screen.IsShown<ConfigWindow>() && screen.IsShown<PlayerPluginsWindow>(), Is.True);
        screen.HoverEverywhere(12f);
        if (server == Server.Default) return;
        // This screen asks the server about itself.
        screen.Type("/anomech mp");
        screen.HoverEverywhere(12f);
    }
}

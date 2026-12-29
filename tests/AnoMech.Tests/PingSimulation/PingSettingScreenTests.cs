using AnoMech.PingSimulation;
using AnoMech.Windows;

namespace AnoMech.Tests.PingSimulation;

// The setting on the settings window, by mouse.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class PingSettingScreenTests
{
    private const string Box = "Simulate ping (experimental)", Own = "My own number";

    private MenuScreen screen = null!;
    private FakeFramework framework = null!;
    private VirtualClock clock = null!;
    private FakeProbe probe = null!;

    [SetUp]
    public void OpenSettings()
    {
        screen = new MenuScreen(offlineApp: true);
        DalamudServices.Install(nameof(Plugin.Framework), framework = FakeFramework.Create());
        DalamudServices.Install(nameof(Plugin.Ping), new PingSetting(Plugin.Config, probe = new FakeProbe(), clock = new VirtualClock()));
        foreach (var window in screen.Windows) window.IsOpen = window is ConfigWindow;
        screen.Frames();
    }

    [TearDown]
    public void CloseScreen()
    {
        Plugin.Ping.Dispose();
        screen.Dispose();
    }

    private void Wait(double seconds)
    {
        for (var end = clock.Now + seconds; clock.Now < end;)
        {
            clock.AdvanceTo(clock.Now + 0.05);
            framework.RunPending();
            screen.Frames(1);
        }
    }

    private bool Says(string text) => screen.Settings.Any(line => line.Text.Contains(text));
    private void Click(string text) => screen.Click(screen.Settings.First(line => line.Text.Contains(text)));

    [Test]
    public void OffItIsOneBoxAndAsksNobody()
    {
        Wait(6);
        Assert.That((Says(Box), Says("Japan"), Says("Measure again"), Plugin.Ping.Enabled, probe.Asked.Count), Is.EqualTo((true, false, false, false, 0)));
    }

    [Test]
    public void TickingItMeasuresThenShowsEveryRegionAndWhatItDoes()
    {
        Click(Box);
        Wait(1);
        Assert.That(Says("Measuring your ping..."), Is.True);
        Wait(5);
        Assert.That(new[] { "76 ms", "97 ms", "174 ms", "203 ms", "Attacks hit where you were 0.16 s ago.", "Your buttons take effect after 0.18 s." }.Where(text => !Says(text)), Is.Empty);

        Click("Japan");
        Assert.That((Plugin.Ping.Choice, Plugin.Ping.Ms), Is.EqualTo(("JP", (int?)174)));
        Click(Own);
        Assert.That(Plugin.Ping.Choice, Is.EqualTo(PingSetting.Custom));
        screen.HoverEverywhere(10f);

        Click(Box);
        Assert.That((Plugin.Ping.Enabled, Plugin.Ping.Timing, Says("Japan")), Is.EqualTo((false, (AnoMech.Core.Ping.PingTiming?)null, false)));
    }

    [Test]
    public void WithNoAnswerItSaysSoAndTakesANumber()
    {
        probe.Answer = _ => null;
        Click(Box);
        Wait(6);
        Assert.That(Says("No server answered."), Is.True);
        screen.HoverEverywhere(10f);
        Click(Own);
        Assert.That((Says("No server answered."), Plugin.Ping.Timing is not null), Is.EqualTo((false, true)));
    }
}

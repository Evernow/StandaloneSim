using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Ucob;
using AnoMech.Scenarios.Ucob.P5Golden;

namespace AnoMech.Tests;

// The drop-downs for who takes each Akh Morn, in the real menu. NA is picked first.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class UcobTankMenuTests
{
    private MenuScreen screen = null!;
    private UcobP5GoldenScenario scenario = null!;

    [SetUp]
    public void OpenTheSettings()
    {
        screen = new MenuScreen(offlineApp: true);
        scenario = screen.Game.Catalog.Scenarios.OfType<UcobP5GoldenScenario>().Single();
        screen.Select(scenario, 0);
        if (!Says(Row(1))) screen.Click(Text("Scenario settings"));
        screen.Frames();
    }

    [TearDown]
    public void CloseScreen() => screen.Dispose();

    private static string Row(int akhMorn) => $"Akh Morn {akhMorn}:";
    private bool Says(string text) => screen.Contents.Any(t => t.Text.Trim() == text);
    private ShownText Text(string text) => screen.Contents.FirstOrDefault(t => t.Text.Trim() == text) ?? throw new AssertionException($"\"{text}\" is not on the menu: {string.Join(" / ", screen.Contents.Select(t => t.Text))}");

    // What the row's drop-down stands on: the text beside its label.
    private ShownText Pick(int akhMorn)
    {
        var row = Text(Row(akhMorn));
        return screen.Contents.Where(t => t.Min.X > row.Max.X && MathF.Abs(t.Min.Y - row.Min.Y) < 6f).MinBy(t => t.Min.X)!;
    }

    private void Choose(int akhMorn, string option)
    {
        screen.Click(Pick(akhMorn));
        screen.Click(screen.Dropdown.FirstOrDefault(t => t.Text.Trim() == option) ?? throw new AssertionException($"\"{option}\" is not in the list: {string.Join(" / ", screen.Dropdown.Select(t => t.Text))}"));
        screen.Frames();
    }

    private IEnumerable<string> Picks() => Enumerable.Range(1, 4).Select(akhMorn => Pick(akhMorn).Text.Trim());

    [Test]
    public void EachRegionStartsOnItsMostCommonWay()
    {
        const string both = "Both tanks share it (default)", mt = "MT invulns (default)", ot = "OT invulns (default)";
        Assert.That(Picks(), Is.EqualTo(new[] { both, mt, ot, both }), "NA");
        screen.Click(Text("JP"));
        screen.Frames();
        Assert.That(Picks(), Is.EqualTo(new[] { both, mt, ot, both }), "JP");
    }

    [Test]
    public void ATankWhoWasInvulnerableCanNotBeAgain()
    {
        Choose(1, "MT invulns");
        Assert.That(Picks(), Is.EqualTo(new[] { "MT invulns", "Both tanks share it (default)", "OT invulns (default)", "Both tanks share it (default)" }));
        Choose(4, "MT invulns");
        Assert.That(((UcobTankPicks)scenario.SettingsOverrides)[3], Is.Null);
    }

    [TestCase(P5Start.AkhMorn3, AfterStart.Stop, new[] { 3 })]
    [TestCase(P5Start.AkhMorn3, AfterStart.KeepGoing, new[] { 3, 4 })]
    [TestCase(P5Start.Exaflares4, AfterStart.KeepGoing, new int[0])]
    public void OnlyTheOnesTheRunComesToAreAsked(P5Start start, AfterStart then, int[] asked)
    {
        ((IStartPoints)scenario.SettingsOverrides).Pick = new StartPick((int)start + 1, then);
        screen.Frames();
        Assert.That(Enumerable.Range(1, 4).Where(akhMorn => Says(Row(akhMorn))), Is.EqualTo(asked));
        Assert.That(scenario.SettingsSummary.Skip(1).Select(line => line.Split(':')[0] + ":"), Is.EqualTo(asked.Select(Row)), "in the lobby");
    }
}

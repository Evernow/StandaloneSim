using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;

namespace AnoMech.Tests;

// The drop-downs for what the bot tanks do, in the real menu. NA is picked first.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class TankPlanMenuTests
{
    private const string First = "First Powder Mark Trail:", Second = "Second Powder Mark Trail:", Mark = "Second Burn Mark:";

    private MenuScreen screen = null!;
    private FruP1FatebreakerScenario scenario = null!;

    [SetUp]
    public void OpenTheSettings()
    {
        screen = new MenuScreen(offlineApp: true);
        scenario = screen.Game.Catalog.Scenarios.OfType<FruP1FatebreakerScenario>().Single();
        screen.Select(scenario, 0);
        if (!Says(First)) screen.Click(Text("Scenario settings"));
        screen.Frames();
    }

    [TearDown]
    public void CloseScreen() => screen.Dispose();

    private bool Says(string text) => screen.Contents.Any(t => t.Text.Trim() == text);
    private ShownText Text(string text) => screen.Contents.FirstOrDefault(t => t.Text.Trim() == text) ?? throw new AssertionException($"\"{text}\" is not on the menu: {string.Join(" / ", screen.Contents.Select(t => t.Text))}");

    // What the row's drop-down stands on: the text beside its label.
    private ShownText Pick(string label)
    {
        var row = Text(label);
        return screen.Contents.Where(t => t.Min.X > row.Max.X && MathF.Abs(t.Min.Y - row.Min.Y) < 6f).MinBy(t => t.Min.X)!;
    }

    private void Choose(string label, string option)
    {
        screen.Click(Pick(label));
        screen.Click(screen.Dropdown.FirstOrDefault(t => t.Text.Trim() == option) ?? throw new AssertionException($"\"{option}\" is not in the list: {string.Join(" / ", screen.Dropdown.Select(t => t.Text))}"));
        screen.Frames();
    }

    [Test]
    public void EachRegionStartsOnItsMostCommonWay()
    {
        Assert.That((Pick(First).Text.Trim(), Pick(Second).Text.Trim(), Says(Mark)), Is.EqualTo(("MT invulns and keeps him (default)", "MT mitigates, OT provokes (default)", false)));
        screen.Click(Text("EU"));
        screen.Frames();
        Assert.That((Pick(First).Text.Trim(), Pick(Second).Text.Trim(), Pick(Mark).Text.Trim()), Is.EqualTo(("MT mitigates, OT provokes (default)", "OT invulns, MT provokes (default)", "Tanks apart (default)")));
    }

    [Test]
    public void TheSecondFollowsFromThePickForTheFirst()
    {
        Choose(First, "MT mitigates, OT provokes");
        Assert.That((Pick(First).Text.Trim(), Pick(Second).Text.Trim()), Is.EqualTo(("MT mitigates, OT provokes", "OT invulns, MT provokes (default)")));
        Assert.That(((FruP1FatebreakerSettings)scenario.SettingsOverrides!).FirstTrail, Is.EqualTo(P1Trail.MitigatedThenSwap));
    }

    [TestCase(P1Practice.WholePhase, AfterStart.Stop, true)]
    [TestCase(P1Practice.CyclonicBreak, AfterStart.Stop, false)]
    [TestCase(P1Practice.CyclonicBreak, AfterStart.KeepGoing, true)]
    [TestCase(P1Practice.FallOfFaith, AfterStart.Repeat, false)]
    [TestCase(P1Practice.LastTowers, AfterStart.Stop, true)]
    public void TheSecondOnlyShowsWhereItIsPlayed(P1Practice start, AfterStart then, bool shows)
    {
        ((IStartPoints)scenario.SettingsOverrides!).Pick = new StartPick((int)start, then);
        screen.Frames();
        Assert.That((Says(First), Says(Second)), Is.EqualTo((true, shows)));
        Assert.That(scenario.SettingsSummary.Any(line => line.StartsWith(Second)), Is.EqualTo(shows), "in the lobby");
    }

    [Test]
    public void ASecondInvulnerabilityCanNotBePicked()
    {
        Choose(Second, "MT invulns, OT provokes");
        Assert.That(((FruP1FatebreakerSettings)scenario.SettingsOverrides!).SecondTrail, Is.Null);
    }
}

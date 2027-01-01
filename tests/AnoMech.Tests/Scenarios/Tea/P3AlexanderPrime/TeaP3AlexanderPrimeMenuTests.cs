using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Tea.P3AlexanderPrime;

namespace AnoMech.Tests;

// A part's settings in the real menu: its own, and a line that says so where it has none.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class TeaP3AlexanderPrimeMenuTests
{
    private static readonly string[] OfInception = ["Restraining Order tank:", "Inception Alexander Prime:", "Inception Sacrament:", "Your Inception role:", "Your Inception debuff (DPS):"];
    private static readonly string[] OfWormhole = ["Wormhole Brute Justice:", "Wormholes:", "Your Wormhole number:", "Your Enumeration (DPS):"];

    [TestCase(P3Practice.WholePhase, AfterStart.Stop, true, true)]
    [TestCase(P3Practice.ChasteningHeatOne, AfterStart.Stop, false, false)]
    [TestCase(P3Practice.Inception, AfterStart.Stop, true, false)]
    [TestCase(P3Practice.Inception, AfterStart.KeepGoing, true, true)]
    [TestCase(P3Practice.ChasteningHeatTwo, AfterStart.KeepGoing, false, true)]
    [TestCase(P3Practice.Wormhole, AfterStart.Repeat, false, true)]
    [TestCase(P3Practice.MegaHolyAndDivineJudgment, AfterStart.Stop, false, false)]
    public void TheSettingsAreThoseOfWhatIsPlayed(P3Practice practice, AfterStart then, bool inception, bool wormhole)
    {
        using var screen = new MenuScreen(offlineApp: true);
        var scenario = screen.Game.Catalog.Scenarios.OfType<TeaP3AlexanderPrimeScenario>().Single();
        screen.Select(scenario, 0);
        (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = ((int)practice, then);
        screen.Frames();
        if (!Texts().Intersect([.. OfInception, .. OfWormhole, "Nothing to set for this part."]).Any()) screen.Click(screen.Contents.First(t => t.Text.Trim() == "Scenario settings"));
        screen.Frames();
        Assert.That(Texts().Intersect([.. OfInception, .. OfWormhole]), Is.EquivalentTo((inception ? OfInception : []).Concat(wormhole ? OfWormhole : [])));
        Assert.That(Texts().Contains("Nothing to set for this part."), Is.EqualTo(!inception && !wormhole));

        IEnumerable<string> Texts() => screen.Contents.Select(t => t.Text.Trim());
    }
}

using AnoMech.Scenarios.Tea.P4PerfectAlexander;

namespace AnoMech.Tests;

// The eight clocks round Perfect Alexander's arena are lit in his phase and dark in every other one,
// whatever was played in the stay before.
public class TeaClockTests
{
    private const string Dark = "4";
    // He lights them a second in.
    private const float LitBy = 1.1f;
    private const int Seed = 1;

    private static readonly Type Alexander = typeof(TeaP4PerfectAlexanderScenario);
    private static readonly Type?[] Before = [null, Alexander];
    private static IEnumerable<Type> OtherPhases() => ArenaLeavings.SameFight(Alexander).Where(s => s != Alexander);

    [Test]
    public void NoOtherPhaseShowsThemLit([ValueSource(nameof(OtherPhases))] Type phase, [ValueSource(nameof(Before))] Type? before)
        => Assert.That(Clocks(phase, before).SelectMany(l => l.Clocks), Is.All.EqualTo(Dark));

    [Test]
    public void AlexanderLightsThemAndKeepsThemLit([ValueSource(nameof(Before))] Type? before)
    {
        var looks = Clocks(Alexander, before);
        Assert.Multiple(() =>
        {
            Assert.That(looks[0].Clocks, Is.All.EqualTo(Dark), "as the run starts");
            Assert.That(looks.Last(l => l.At <= LitBy).Clocks, Has.None.EqualTo(Dark), $"{LitBy} s in");
            Assert.That(looks.Where(l => l.At > LitBy).SelectMany(l => l.Clocks), Has.None.EqualTo(Dark), "for the rest of the run");
        });
    }

    private static List<(float At, List<string> Clocks)> Clocks(Type phase, Type? before)
    {
        using var stay = new SoloStay(phase);
        if (before is not null)
        {
            stay.Start(before, Seed);
            stay.PlayTo(ScenarioRun.TimeoutSeconds);
        }
        stay.Start(phase, Seed);
        stay.PlayTo(ScenarioRun.TimeoutSeconds);
        var looks = stay.RunLooks.Select(l => (l.At, l.Look.Where(piece => piece.Key.StartsWith("piece", StringComparison.Ordinal)).Select(piece => piece.Value).ToList())).ToList();
        Assert.That(looks.Select(l => l.Item2.Count), Is.All.EqualTo(8));
        return looks;
    }
}

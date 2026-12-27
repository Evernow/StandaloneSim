using AnoMech.Scenarios.Uwu.P3TitanGaols;
using AnoMech.Scenarios.Uwu.UltimateAnnihilation;
using AnoMech.Scenarios.Uwu.UltimatePredation;
using AnoMech.Scenarios.Uwu.UltimateSuppression;

namespace AnoMech.Tests;

// Ultima's platform is under her and under nobody else, whatever was played in the stay before.
public class UltimaPlatformTests
{
    private const string Hidden = "0x40";
    // She raises it a second in.
    private const float UpBy = 1.1f;
    private const int Seed = 1;

    private static readonly Type[] Ultima = [typeof(UltimatePredationScenario), typeof(UltimateAnnihilationScenario), typeof(UltimateSuppressionScenario)];
    private static readonly Type?[] Before = [null, typeof(UwuP3TitanGaolsScenario), .. Ultima];

    [Test]
    public void TitansArenaNeverShowsIt([ValueSource(nameof(Before))] Type? before)
        => Assert.That(Platform(typeof(UwuP3TitanGaolsScenario), before).Select(p => p.Look), Is.All.EqualTo(Hidden));

    [Test]
    public void UltimaRaisesItAndKeepsItUp([ValueSource(nameof(Ultima))] Type ultima, [ValueSource(nameof(Before))] Type? before)
    {
        var looks = Platform(ultima, before);
        Assert.Multiple(() =>
        {
            Assert.That(looks[0].Look, Is.EqualTo(Hidden), "as the run starts");
            Assert.That(looks.Last(l => l.At <= UpBy).Look, Is.Not.EqualTo(Hidden), $"{UpBy} s in");
            Assert.That(looks.Where(l => l.At > UpBy).Select(l => l.Look), Has.None.EqualTo(Hidden), "for the rest of the run");
        });
    }

    private static List<(float At, string Look)> Platform(Type scenario, Type? before)
    {
        using var stay = new SoloStay(scenario);
        if (before is not null)
        {
            stay.Start(before, Seed);
            stay.PlayTo(ScenarioRun.TimeoutSeconds);
        }
        stay.Start(scenario, Seed);
        stay.PlayTo(ScenarioRun.TimeoutSeconds);
        return stay.RunLooks.Select(l => (l.At, l.Look[FakeArena.Director])).ToList();
    }
}

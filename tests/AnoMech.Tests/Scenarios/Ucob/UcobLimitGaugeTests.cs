using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Ucob.P1Twintania;
using AnoMech.Scenarios.Ucob.P2Nael;
using AnoMech.Scenarios.Ucob.P3Bahamut;
using AnoMech.Scenarios.Ucob.P4Adds;
using AnoMech.Scenarios.Ucob.P5Golden;

namespace AnoMech.Tests;

// The limit break gauge everyone sees.
public class UcobLimitGaugeTests
{
    private const int Naur = 0, Jp = 1;

    private static readonly (Type Phase, int Strat, float Begins, (float At, float Bars, float Within)[] Shows)[] Phases =
    [
        (typeof(UcobP1TwintaniaScenario), Naur, -P1Timeline.OpeningLead, [(0f, 0f, 0.01f), (15f, 0.11f, 0.03f), (17f, 0.86f, 0.05f), (130f, 1.9f, 0.3f)]),
        (typeof(UcobP2NaelScenario), Naur, P2Timeline.MusicChanges, [(-16f, 2.02f, 0.05f), (5f, 2.22f, 0.1f), (143.3f, 3f, 0.01f)]),
        (typeof(UcobP2NaelScenario), Jp, P2Timeline.MusicChanges, [(125f, 3f, 0.01f), (139f, 0.05f, 0.08f)]),
        (typeof(UcobP3BahamutScenario), Naur, P3Timeline.MusicChanges, [(-14f, 3f, 0.01f), (-5f, 0f, 0.01f), (-2.5f, 0.9f, 0.05f), (15f, 1.16f, 0.1f), (107f, 2.08f, 0.15f), (277f, 3f, 0.01f), (319f, 0.02f, 0.05f), (330f, 0.39f, 0.1f)]),
        (typeof(UcobP4AddsScenario), Naur, P4Timeline.OriginOf(P4Start.LiquidHell1), [(0.5f, 0.45f, 0.05f), (51.7f, 1f, 0.1f), (71.7f, 1.43f, 0.1f)]),
        (typeof(UcobP5GoldenScenario), Naur, P5Timeline.OriginOf(P5Start.MornAfah1), [(0f, 3f, 0.01f)]),
    ];

    private static IEnumerable<TestCaseData> Cases()
        => Phases.Select(p => new TestCaseData(p.Phase, p.Strat, p.Begins, p.Shows).SetArgDisplayNames(p.Phase.Name, p.Strat == Jp ? "JP" : "NAUR"));

    [TestCaseSource(nameof(Cases))]
    public void ItFillsAsTheRealOneDoes(Type phase, int strat, float begins, (float At, float Bars, float Within)[] shows)
    {
        var seen = new List<float>();
        var run = ScenarioRun.Execute(phase, strat, 4177, new ScenarioRunOptions
        {
            StopAt = shows[^1].At - begins + 0.5f,
            Probe = p =>
            {
                if (seen.Count < shows.Length && p.Time + begins >= shows[seen.Count].At)
                    seen.Add(Natives.LimitBreak.Read() is { BarUnits: > 0 } gauge ? (float)gauge.CurrentUnits / gauge.BarUnits : 0f);
            },
        });
        Assert.That(seen, Has.Count.EqualTo(shows.Length), run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var ((at, bars, within), held) in shows.Zip(seen)) Assert.That(held, Is.EqualTo(bars).Within(within), $"at {at} s");
        });
    }
}

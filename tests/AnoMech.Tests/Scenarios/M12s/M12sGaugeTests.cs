using System.Globalization;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.M12s;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// What the party's gauge holds, against 900 recorded clears of each phase.
public class M12sGaugeTests
{
    // What the smallest of the hits adds.
    private const float AHit = 300f;

    private static readonly (float At, float Units)[]
        First = [(60f, 7556f), (96f, 12869f), (121f, 16503f), (216f, 23467f), (251f, 28346f)],
        Second = [(60f, 7013f), (75f, 9098f), (190f, 17720f), (201f, 18799f), (225f, 20486f), (241f, 23451f)];

    [TestCase(M12sPart.MortalSlayer), TestCase(M12sPart.Replication1)]
    public void ItFillsAsInRecordedPulls(M12sPart phase)
    {
        var recorded = phase == M12sPart.MortalSlayer ? First : Second;
        var shown = ShownRun.Execute(Fight(phase), Na, 1, new ScenarioRunOptions
        {
            Start = StartAt(phase, AfterStart.KeepGoing), StopAt = On(recorded[^1].At + 1f, phase), WriteArtifactsOnFailure = false,
        });
        var sent = shown.Of("ac_self").Concat(shown.Of("ac")).Where(r => r["id"] == "0x1F9" && r["p"].Contains(',')).Select(r => (At: ShownRun.Time(r), Units: Units(r))).OrderBy(g => g.At).ToList();
        Assert.Multiple(() =>
        {
            foreach (var (at, units) in recorded)
                Assert.That(sent.Last(g => g.At <= On(at, phase)).Units, Is.EqualTo(units).Within(AHit), $"at {at} s");
        });
    }

    // From 304 s, or 455 s of the second phase, for a party that has just used all of it.
    [TestCase(false, 304f, 350f, 5020f), TestCase(false, 304f, 380f, 8310f), TestCase(false, 304f, 400f, 11240f)]
    [TestCase(true, 455f, 470f, 2900f), TestCase(true, 455f, 490f, 5340f), TestCase(true, 455f, 520f, 7430f)]
    public void ItFillsAgainAfterALateLimitBreak(bool secondPhase, float from, float to, float units)
    {
        var gauge = new M12sGauge(secondPhase, from);
        gauge.Spend(3);
        gauge.Advance(to);
        Assert.That(gauge.Units, Is.EqualTo(units).Within(AHit));
    }

    private static float Units(Dictionary<string, string> row) => uint.Parse(row["p"].Split(',')[1][2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

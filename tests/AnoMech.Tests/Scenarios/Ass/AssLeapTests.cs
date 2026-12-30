using System.Globalization;
using System.Numerics;
using AnoMech.Scenarios.Ass;
using ActionId = AnoMech.Scenarios.Ass.AssConstants.ActionId;

namespace AnoMech.Tests;

// Firesteel Strike as retail shows it: each leap's effect turns the boss toward its landing from where
// it stands, and the boss is placed there only after the jump (the server moves it 1.2 s later). Placed
// with the effect, the next jump took off from where it should have landed.
public class AssLeapTests
{
    private static IEnumerable<TestCaseData> Runs()
        => from part in new[] { ZelessPractice.CrypticPortal, ZelessPractice.MirrorPortals }
           from seed in new[] { 1, 2, 3 }
           select new TestCaseData(part, seed);

    [TestCaseSource(nameof(Runs))]
    public void EachLeapFacesItsLandingAndLandsAfterTheJump(ZelessPractice part, int seed)
    {
        var shown = ShownRun.Execute(typeof(AssZelessScenario), strat: 0, seed: seed, new ScenarioRunOptions { Start = ZelessRuns.Only(part), StopAt = ZelessRuns.At(part, 33f) });
        var boss = shown.Of("spawn").First(row => row["actor_name"].Contains("Zeless"))["actor"];
        var leaps = shown.Of("ability").Where(row => row["actor"] == boss
            && row["id"] is var id && (id == ActionId.FiresteelStrikeFirst.ToString() || id == ActionId.FiresteelStrikeSecond.ToString())).ToList();
        var placed = shown.Rows.Where(row => row["actor"] == boss && row["kind"] is "set_pos" or "move").ToList();
        Assert.That(leaps, Has.Count.EqualTo(2), "the two leaps");
        Assert.Multiple(() =>
        {
            foreach (var leap in leaps)
            {
                var t = ShownRun.Time(leap);
                var landing = Ground(leap["ae_pos"]);
                var from = new Vector2(ShownRun.Number(leap, "x"), ShownRun.Number(leap, "z"));
                var heading = MathF.Atan2(landing.X - from.X, landing.Y - from.Y);
                var off = MathF.Abs(MathF.IEEERemainder(ShownRun.Number(leap, "rot") - heading, 2f * MathF.PI));
                Assert.That(off, Is.LessThan(0.05f), $"leap at {t:F2} from ({from.X:F1}, {from.Y:F1}) to ({landing.X:F1}, {landing.Y:F1}): facing");
                var there = placed.Where(row => Vector2.Distance(new(ShownRun.Number(row, "x"), ShownRun.Number(row, "z")), landing) < 0.5f
                                                && ShownRun.Time(row) >= t - 0.01f).Select(ShownRun.Time).ToList();
                Assert.That(there, Is.Not.Empty, $"leap at {t:F2}: the boss never placed at its landing");
                Assert.That(there, Is.All.GreaterThanOrEqualTo(t + 1f), $"leap at {t:F2}: the boss placed at its landing before the jump ended");
            }
        });
    }

    private static Vector2 Ground(string position)
    {
        var parts = position.Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return new Vector2(parts[0], parts[2]);
    }
}

using System.Globalization;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;

namespace AnoMech.Tests;

// Whatever a run was in the middle of when it was stopped, the next one shows what it would have
// shown after a run stopped before anything had happened in it.
public partial class RestartTests
{
    private const float BeforeAnythingHappens = 0.1f;
    // The stay's own opening, the duty's barrier coming down, is over by then.
    private const float StayOpened = 2.5f;
    // The pets keep one clock for the whole stay, which rounds.
    private const float AFrame = 1.5f * ScenarioRun.FrameSeconds;

    // In shares of the run's length.
    private static readonly float[] Cuts = [0.09f, 0.17f, 0.27f, 0.38f, 0.5f, 0.63f, 0.77f, 0.92f];

    private static IEnumerable<TestCaseData> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.AiStrats.Count > 0).Select(s => new TestCaseData(s.GetType()).SetName($"NothingIsLeftOverFrom({s.FullName()})"));

    [TestCaseSource(nameof(Scenarios))]
    public void NothingIsLeftOverFrom(Type scenario)
    {
        var (cutShort, next) = (Random.Shared.Next(), Random.Shared.Next());
        var (length, expected) = Shown(scenario, next, cutShort, BeforeAnythingHappens);
        Assert.Multiple(() =>
        {
            foreach (var cut in Cuts)
                Assert.That(Difference(Shown(scenario, next, cutShort, cut * length).Rows, expected), Is.Null, $"seed {cutShort} cut short at {cut * length:F1} s, then seed {next}");
        });
    }

    private static (float Length, List<(float Time, string What)> Rows) Shown(Type scenario, int seed, int cutShort, float at)
    {
        var rows = new List<(float, string)>();
        var run = ScenarioRun.Execute(scenario, 0, seed, new ScenarioRunOptions
        {
            PlayerRole = PartyRole.MainTank, Before = [(cutShort, StayOpened), (cutShort, at)], WriteArtifactsOnFailure = false,
            Finished = fake => rows.AddRange(fake.Timeline.RunRows.Select(r => (float.Parse(r["t"], CultureInfo.InvariantCulture), What(r)))),
        });
        Assert.That(run.Failure, Is.Null);
        return (run.Elapsed, rows);
    }

    private static string What(Dictionary<string, string> row)
    {
        var what = EntityIds().Replace(string.Join(' ', new[] { "kind", "actor_name", "id", "name", "target_name", "x", "z", "rot", "p", "detail" }.Select(c => row.GetValueOrDefault(c, ""))), "@");
        // A tank's limit break reaches the party in an order no seed decides.
        if (row["id"] == $"{TopConstants.StatusId.LandWaker}" || row.GetValueOrDefault("p", "").Contains($"0x{TopConstants.StatusId.LandWaker:X}")) what = what.Replace(row["actor_name"], "someone");
        return Warps().Replace(what, "$1");
    }

    private static string? Difference(List<(float Time, string What)> actual, List<(float Time, string What)> expected)
    {
        var due = expected.GroupBy(r => r.What).ToDictionary(g => g.Key, g => g.Select(r => r.Time).ToList());
        var extra = new List<(float Time, string What)>();
        foreach (var row in actual)
        {
            var index = due.TryGetValue(row.What, out var times) ? times.FindIndex(t => MathF.Abs(t - row.Time) <= AFrame) : -1;
            if (index < 0) extra.Add(row);
            else times!.RemoveAt(index);
        }
        var missing = due.SelectMany(d => d.Value.Select(t => (Time: t, What: d.Key))).OrderBy(r => r.Time).ToList();
        return extra.Count + missing.Count == 0 ? null : $"{extra.Count} left over and {missing.Count} missing{Listed("left over", extra)}{Listed("missing", missing)}";
    }

    private static string Listed(string what, List<(float Time, string What)> rows) => string.Concat(rows.Take(5).Select(r => $"{Environment.NewLine}{what} t={r.Time:F2}: {r.What}"));

    [GeneratedRegex(@"\b[0-9A-F]{8}\b")]
    private static partial Regex EntityIds();

    // Every warp in the stay is numbered, one up from the last.
    [GeneratedRegex(@"^(ac(?:_self)? .* 0xF1 .*),0x[0-9A-F]+(?= |$)")]
    private static partial Regex Warps();
}

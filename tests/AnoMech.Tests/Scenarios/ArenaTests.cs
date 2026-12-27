using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// What a run did to its arena is still there for the next one, which has to put back whatever any
// scenario of the fight touches. Every scenario of every fight is stopped where it leaves the most, and
// every other one, itself too, started in its place: from the first frames the arena has to be the
// one that scenario starts on in a zone nobody has played in. FakeArena is what lasts.
public class ArenaTests
{
    // A run's own setup is up on its first tick.
    private const float Begun = 3 * ScenarioRun.FrameSeconds;

    private static IEnumerable<TestCaseData> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Select(s => new TestCaseData(s.GetType()).SetName($"TheNextRunStartsOnItsOwnArenaAfter({s.FullName()})"));

    [TestCaseSource(nameof(Scenarios))]
    public void TheNextRunStartsOnItsOwnArenaAfter(Type before)
    {
        var (seed, nextSeed) = (Random.Shared.Next(), Random.Shared.Next());
        var moments = ArenaLeavings.Moments(before, seed);
        Assert.Multiple(() =>
        {
            foreach (var next in ArenaLeavings.SameFight(before))
            {
                var expected = Started(next, nextSeed);
                foreach (var (moment, i) in moments.Select((m, i) => (m, i)))
                {
                    var reset = i % 2 == 1;
                    Assert.That(FakeArena.Difference(Started(next, nextSeed, before, seed, moment, reset), expected), Is.Null,
                        $"{next.Name} seed {nextSeed}, started {(reset ? "after a Reset of" : "over")} {before.Name} seed {seed} at {moment:F2} s");
                }
            }
        });
    }

    private static IReadOnlyDictionary<string, string> Started(Type next, int nextSeed, Type? before = null, int seed = 0, float moment = 0f, bool reset = false)
    {
        using var stay = new SoloStay(next);
        if (before is not null)
        {
            stay.Start(before, seed);
            stay.PlayTo(moment);
            if (reset) stay.Reset();
        }
        stay.Start(next, nextSeed);
        stay.PlayTo(Begun);
        return stay.Arena;
    }
}

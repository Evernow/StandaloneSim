using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Scenarios.Fru.P5FulgentBlade.FruP5FulgentBladeState;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// The bots wait, step and gather when real players do, each at a moment of their own. The expected moments are
// medians over real pulls.
public class FruP5FulgentBladeHumanBotsTests
{
    private const float LinesAppear = 9.45f;
    private const float FirstLinesLightUp = 11.45f;

    private sealed class Walked
    {
        private readonly List<float> times = [];
        private readonly Dictionary<PartyRole, List<Vector3>> at = PerRole.All.ToDictionary(r => r, _ => new List<Vector3>());

        public Vector3 SafeSpot { get; set; }

        public void Add(ScenarioProbe p)
        {
            times.Add(p.Time - Opens);
            foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position ?? default);
        }

        public Vector3 At(PartyRole role, float time) => at[role][Frame(time)];

        public Vector3 PartyAt(float time) => PerRole.All.Aggregate(Vector3.Zero, (sum, r) => sum + At(r, time) / 8f);
        public Vector3 BehindHerAt(float time) => PerRole.All.Where(r => r != PartyRole.MainTank).Aggregate(Vector3.Zero, (sum, r) => sum + At(r, time) / 7f);

        public float LeavesAfter(PartyRole role, float time)
        {
            var stood = At(role, time);
            for (var i = Frame(time); i < times.Count; i++)
                if (Vector3.Distance(at[role][i], stood) > 0.1f) return times[i];
            return times[^1];
        }

        private int Frame(float time) => Math.Max(times.FindIndex(t => t >= time), 0);
    }

    private static readonly Dictionary<int, Walked> walked = [];

    // Every place, turn and mirror of the pattern, once each.
    private static IEnumerable<int> Patterns => Enumerable.Range(0, 32);

    private static Walked Walk(int pattern)
    {
        if (walked.TryGetValue(pattern, out var known)) return known;
        var walk = new Walked();
        var run = Play(pattern, new ScenarioRunOptions { Probe = walk.Add });
        Assert.That(run.Passed, Is.True, $"pattern {pattern}: {run}");
        walk.SafeSpot = FromNetworkReplay(pattern % 4, pattern / 4 % 4, pattern >= 16, 0)!.Origin;
        return walked[pattern] = walk;
    }

    private static ScenarioRun Play(int pattern, ScenarioRunOptions options)
        => ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 700 + pattern, options with
        {
            WriteArtifactsOnFailure = false, PlayerRole = (PartyRole)(pattern % 8),
            Overrides = Pinned(pattern),
        });

    private static Action<object> Pinned(int pattern)
        => FulgentBlade(o => (o.PositionIndex, o.RotationIndex, o.Mirrored) = (pattern % 4, pattern / 4 % 4, pattern >= 16));

    private static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;

    private static List<float> OverEveryone(Func<Walked, PartyRole, float> measure)
        => Patterns.SelectMany(p => PerRole.All.Select(r => measure(Walk(p), r))).ToList();

    [Test]
    public void TheyWaitSouthOfTheBossUntilTheLinesAppearAndTheMainTankNorth()
    {
        Assert.That(Patterns.Select(p => Walk(p).BehindHerAt(9f)), Has.All.Matches<Vector3>(at => Vector3.Distance(at, new(0f, 0f, 5.6f)) < 1.5f));
        Assert.That(Patterns.Select(p => Walk(p).At(PartyRole.MainTank, 9f)), Has.All.Matches<Vector3>(at => Vector3.Distance(at, new(0f, 0f, -4.7f)) < 2.2f));
        Assert.That(OverEveryone((w, r) => Vector3.Distance(w.At(r, 6.5f), w.At(r, LinesAppear + 0.3f))), Has.All.LessThan(0.1f));
    }

    [Test]
    public void TheyreInTheSafeSpotWellBeforeTheFirstStripsHit()
        => Assert.That(Median(OverEveryone((w, r) => Vector3.Distance(w.At(r, 15f), w.SafeSpot))), Is.LessThan(2.6f));

    [TestCase(20.67f, 0.8f)]
    [TestCase(24.77f, 0.8f)]
    [TestCase(28.87f, 0.8f)]
    public void EachStepsAMomentAfterTheSecondHit(float hit, float median)
    {
        var reactions = OverEveryone((w, r) => w.LeavesAfter(r, hit - 0.1f) - hit);
        Assert.Multiple(() =>
        {
            Assert.That(reactions.Min(), Is.GreaterThan(0.3f), "too soon to have seen it hit");
            Assert.That(Median(reactions), Is.EqualTo(median).Within(0.2f));
            Assert.That(Patterns.Average(p => PerRole.All.Max(r => Walk(p).LeavesAfter(r, hit - 0.1f)) - PerRole.All.Min(r => Walk(p).LeavesAfter(r, hit - 0.1f))), Is.InRange(0.3f, 1f), "first to last in a party");
        });
    }

    [TestCase(21.9f, 24.7f)]
    [TestCase(26f, 28.8f)]
    public void EachPlaceLastsThemTwoHits(float steppedBy, float secondHit)
        => Assert.That(Patterns.SelectMany(p => PerRole.All.Select(r => Vector3.Distance(Walk(p).At(r, steppedBy + 0.75f), Walk(p).At(r, secondHit)))), Has.All.LessThan(0.1f));

    [Test]
    public void TheyStandInALooseClump()
        => Assert.That(Median(new[] { 18.6f, 20.6f, 24.6f, 28.6f }.SelectMany(t => OverEveryone((w, r) => Vector3.Distance(w.At(r, t), w.PartyAt(t))))), Is.EqualTo(0.65f).Within(0.2f));

    [Test]
    public void TheyRunToAkhMornASecondOrTwoAfterTheLastStep()
        => Assert.That(Median(OverEveryone((w, r) => w.LeavesAfter(r, 31.3f))), Is.EqualTo(32.4f).Within(0.4f));

    // The same pull with the lines somewhere else looks the same until there's something to see.
    [Test]
    public void NoBotKnowsAPatternBeforeItShows()
    {
        Vector3[] At(int pattern, float time)
        {
            var at = new Vector3[8];
            ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 77, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false, StopAt = Opens + time,
                Overrides = Pinned(pattern),
                Probe = p => { foreach (var r in PerRole.All) at[(int)r] = p.Member(r)!.Position; },
            });
            return at;
        }

        var before = Patterns.Select(p => At(p, LinesAppear + 0.3f)).ToList();
        Assert.That(before.Select(at => Enumerable.Range(0, 8).Max(i => Vector3.Distance(at[i], before[0][i]))), Has.All.LessThan(0.01f), "went before the lines appeared");
        // Which two light up first only shows with the turn.
        foreach (var place in Enumerable.Range(0, 4))
        {
            var turns = Enumerable.Range(0, 4).Select(turn => At(place + 4 * turn, FirstLinesLightUp + 0.3f)).ToList();
            Assert.That(turns.Select(at => Enumerable.Range(0, 8).Max(i => Vector3.Distance(at[i], turns[0][i]))), Has.All.LessThan(0.01f), "knew which lines come first");
        }
    }
}

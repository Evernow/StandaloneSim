using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using AnoMech.Scenarios.Fru.P2LightRampant;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using AnoMech.Scenarios.Fru.P5Pandora;

namespace AnoMech.Tests;

// For a few seconds at a random moment one person wanders off, stands still or goes to somebody else's spot, and
// everyone else plays it right. Whatever dies of it, the replay window has to say why, and that it was them.
public class EveryWipeExplainedTests
{
    private const int Pulls = 3, ExplicitPulls = 12;

    private static IEnumerable<TestCaseData> Few() => Strats(Pulls);
    private static IEnumerable<TestCaseData> Many() => Strats(ExplicitPulls);

    private static IEnumerable<TestCaseData> Strats(int pulls)
    {
        foreach (var scenario in ScenarioCatalog.Create().Scenarios.Where(s => s.GetType().GetMethod(nameof(IScenario.Review)) is not null))
            for (var strat = 0; strat < scenario.AiStrats.Count; strat++)
                foreach (var part in scenario.StartPoints is { } starts ? Enumerable.Range(0, starts.All.Count).Cast<int?>() : [null])
                    yield return new TestCaseData(scenario.GetType(), strat, pulls, part).SetArgDisplayNames(scenario.GetType().Name, scenario.AiStrats[strat].Name, part is { } picked ? scenario.StartPoints!.All[picked].Label : "");
    }

    [TestCaseSource(nameof(Few))]
    public void WanderingOffIsExplainedAndNamed(Type scenario, int strat, int pulls, int? part) => Wander(scenario, strat, pulls, firstSeed: 1, part: part);

    [TestCaseSource(nameof(Few))]
    public void BeingWrongJustAsSomethingHitsIsExplainedAndNamed(Type scenario, int strat, int pulls, int? part) => Wander(scenario, strat, pulls, firstSeed: 1, part: part, atAHit: true);

    // Healer 2 runs over the edge of a Path of Light between the frame it's aimed and the one it hits.
    [TestCase(typeof(FruP4DarklitDragonsongScenario), 3, 91002)]
    // Ranged 1 dies at the front of the first wing, so the second one reaches a tank the first one already hit.
    [TestCase(typeof(FruP4CrystallizeTimeScenario), 0, 20049)]
    // The head catches the Off Tank too late to get away from an hourglass.
    [TestCase(typeof(FruP4CrystallizeTimeScenario), 0, 111477)]
    // A healer drops a Sinbound Holy puddle across the slide behind the mirror copy: everyone's, then only some people's.
    [TestCase(typeof(FruP2DiamondDustScenario), 0, 400778)]
    [TestCase(typeof(FruP2DiamondDustScenario), 1, 300689)]
    // The bots go by where their healer is, so the healer is the only one off their place: their stack comes apart,
    // one of them is caught in a puddle, or the puddles leave the other group no way to slide.
    [TestCase(typeof(FruP2DiamondDustScenario), 0, 300004)]
    [TestCase(typeof(FruP2DiamondDustScenario), 0, 3002842)]
    [TestCase(typeof(FruP2DiamondDustScenario), 1, 2002050)]
    [TestCase(typeof(FruP2DiamondDustScenario), 0, 500339)]
    // Melee 2 cuts across the first dark line as it hits, which leaves them unable to take the second.
    [TestCase(typeof(FruP5PandoraScenario), 0, 521933, (int)P5Practice.ParadiseRegainedOne)]
    public void NarrowMissesAreExplainedAndNamed(Type scenario, int strat, int seed, int? part = null)
        => Assert.That(Wander(scenario, strat, pulls: 1, firstSeed: seed, part: part), Is.EqualTo(1), "the strat changed, and this pull no longer goes wrong");

    // The head never catches Melee 1, which also leaves the Unholy Darkness stack one short.
    [TestCase(typeof(FruP4CrystallizeTimeScenario), 0, 91584)]
    public void NobodyElseIsBlamedForWhatFollows(Type scenario, int strat, int seed)
    {
        var length = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions { WriteArtifactsOnFailure = false }).Elapsed;
        var (run, role, _) = PlayWrong(scenario, strat, seed, length);
        Assert.That(run.Review!.Mistakes.SelectMany(m => m.By).Distinct(), Is.EqualTo(new[] { role }));
    }

    // For whoever writes or changes a review. ANOMECH_WANDER_SEED starts it somewhere else.
    [Explicit, TestCaseSource(nameof(Many))]
    public void ManyWaysOfWanderingOffAreExplained(Type scenario, int strat, int pulls, int? part)
        => Wander(scenario, strat, pulls, int.TryParse(Environment.GetEnvironmentVariable("ANOMECH_WANDER_SEED"), out var seed) ? seed : 1000, part: part);

    [Explicit, TestCaseSource(nameof(Many))]
    public void ManyWaysOfBeingWrongJustAsSomethingHitsAreExplained(Type scenario, int strat, int pulls, int? part)
        => Wander(scenario, strat, pulls, int.TryParse(Environment.GetEnvironmentVariable("ANOMECH_WANDER_SEED"), out var seed) ? seed : 1000, part: part, atAHit: true);

    [Explicit, TestCaseSource(nameof(Many))]
    public void ManyWaysOfWanderingOffInGodModeAreExplained(Type scenario, int strat, int pulls, int? part)
        => Wander(scenario, strat, pulls, int.TryParse(Environment.GetEnvironmentVariable("ANOMECH_WANDER_SEED"), out var seed) ? seed : 1000, part: part, godMode: true);

    // A strat's walk ends when its person dies. In god mode nobody's does, so a tip that then names another place was wrong.
    [TestCaseSource(nameof(Few))]
    public void ATipNamesTheSamePlacesWhenNobodyDies(Type scenario, int strat, int pulls, int? part) => WithAndWithoutDeaths(scenario, strat, pulls, firstSeed: 500, part: part);

    // Ranged 1 dies halfway to the Powerful Light stack.
    [TestCase(typeof(FruP2LightRampantScenario), 0, 160002)]
    public void ATipNamesWhereTheStackIsToSomeoneWhoDiedOnTheWay(Type scenario, int strat, int seed) => WithAndWithoutDeaths(scenario, strat, pulls: 1, firstSeed: seed);

    // Healer 1 runs over the rim of a puddle that a hammer player dropped on the run.
    [TestCase(typeof(FruP2LightRampantScenario), 2, 1008)]
    public void SteppingOnTheRimOfAPuddleIsExplained(Type scenario, int strat, int seed) => Wander(scenario, strat, pulls: 1, firstSeed: seed);

    [Explicit, TestCaseSource(nameof(Many))]
    public void ManyTipsNameTheSamePlacesWhenNobodyDies(Type scenario, int strat, int pulls, int? part)
        => WithAndWithoutDeaths(scenario, strat, pulls, int.TryParse(Environment.GetEnvironmentVariable("ANOMECH_WANDER_SEED"), out var seed) ? seed : 1000, part: part);

    private static void WithAndWithoutDeaths(Type scenario, int strat, int pulls, int firstSeed, int? part = null)
    {
        var clean = ScenarioRun.Execute(scenario, strat, firstSeed, new ScenarioRunOptions { Start = From(part), WriteArtifactsOnFailure = false });
        var wrong = new List<string>();
        for (var seed = firstSeed; seed < firstSeed + pulls; seed++)
        {
            var (run, role, how) = PlayWrong(scenario, strat, seed, clean.Elapsed, part: part, began: clean.StartedAt);
            var (god, _, _) = PlayWrong(scenario, strat, seed, clean.Elapsed, godMode: true, part: part, began: clean.StartedAt);
            if (run.Review is not { Mistakes: [var mistake, ..] } died || god.Review is not { Mistakes: [var same, ..] } lived || mistake.What != same.What) continue;
            foreach (var (fix, whole) in mistake.Fixes.Zip(same.Fixes))
                if (fix.Instead != whole.Instead || fix.Why != whole.Why)
                    wrong.Add($"seed {seed}, {role} {how}: {Say(died, mistake, role)}{Environment.NewLine}  {fix.Instead} | {fix.Why}{Environment.NewLine}  and with nobody dying{Environment.NewLine}  {whole.Instead} | {whole.Why}");
        }
        Assert.That(wrong, Is.Empty, () => string.Join(Environment.NewLine, wrong));
    }

    // How many went wrong.
    private static int Wander(Type scenario, int strat, int pulls, int firstSeed, bool godMode = false, bool atAHit = false, int? part = null)
    {
        Pull? pull = null;
        var clean = ScenarioRun.Execute(scenario, strat, firstSeed, new ScenarioRunOptions { Start = From(part), WriteArtifactsOnFailure = false, Probe = p => pull ??= p.World.SimEvents.Recorder?.Pull });
        var hits = atAHit ? pull!.Hits.Select(h => h.Time).Where(t => t > clean.StartedAt + 6f).Distinct().ToList() : null;
        var wrong = new List<string>();
        var wipes = 0;
        for (var seed = firstSeed; seed < firstSeed + pulls; seed++)
        {
            var (run, role, how) = PlayWrong(scenario, strat, seed, clean.Elapsed, godMode: godMode, hits: hits, part: part, began: clean.StartedAt);
            if (run.Review is { } said)
            {
                wipes++;
                TestContext.Out.WriteLine($"seed {seed}, {role} {how}: {string.Join(" / ", said.Mistakes.Select(m => Say(said, m, role)))}{Tips(said)}");
            }
            if (Problem(run, role) is { } problem) wrong.Add($"seed {seed}, {role} {how}: {problem}");
        }
        TestContext.Out.WriteLine($"{wipes} of {pulls} went wrong");
        Assert.That(wrong, Is.Empty, () => string.Join(Environment.NewLine, wrong));
        return wipes;
    }

    internal static (ScenarioRun Run, PartyRole Role, string How) PlayWrong(Type scenario, int strat, int seed, float length, Action<ScenarioProbe>? watch = null, bool godMode = false, IReadOnlyList<float>? hits = null, int? part = null, float began = 0f)
    {
        var random = new Random(seed);
        var role = (PartyRole)random.Next(8);
        var from = began + 6f + (float)random.NextDouble() * (length - began - 9f);
        var until = from + 1.5f + 3f * (float)random.NextDouble();
        var off = Vector2.Transform(new Vector2(3f + 12f * (float)random.NextDouble(), 0f), Matrix3x2.CreateRotation(MathF.Tau * (float)random.NextDouble()));
        var other = (PartyRole)(((int)role + random.Next(1, 8)) % 8);
        if (hits is not null) (from, until) = hits[random.Next(hits.Count)] is var hit ? (hit - 2.5f, hit + 0.3f) : default;
        Vector2 theirs = default;
        Vector2? stuck = null;
        var (how, walk) = (seed % 3) switch
        {
            0 => ($"off by ({off.X:F1},{off.Y:F1})", Astray.Walk(role, from, until, home => Inside(home + off))),
            1 => ("standing still", Astray.Walk(role, from, until, home => stuck ??= home)),
            _ => ($"on the spot of {other}", Astray.Walk(role, from, until, _ => theirs)),
        };
        var run = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            Start = From(part), PlayerRole = role, GodMode = godMode, WriteArtifactsOnFailure = false, Takeovers = [new Takeover(from - 1f, null)],
            Probe = p =>
            {
                if (p.Member(other)?.StratPath is { } path) theirs = new Vector2(path.Position.X, path.Position.Z);
                walk(p);
                watch?.Invoke(p);
            },
        });
        return (run, role, $"{how} from {from:F1}s to {until:F1}s");
    }

    // Null: the whole of it.
    private static StartPick? From(int? part) => part is { } picked ? new StartPick(picked, AfterStart.Stop) : null;

    private static Vector2 Inside(Vector2 at) => at.Length() <= 19f ? at : Vector2.Normalize(at) * 19f;

    private static string? Problem(ScenarioRun run, PartyRole role)
    {
        if (run.Failure is { } crashed) return crashed.ToString();
        // God mode kills nobody: only the review has its deaths.
        if (run.Deaths.Count == 0 && run.MechanicFailures.Count == 0 && run.Review is not { GodMode: true, Deaths.Count: > 0 }) return run.Review is { Mistakes.Count: > 0 } clean ? $"nothing went wrong, but it says {Say(clean, clean.Mistakes[0], role)}" : null;
        if (run.Review is not { Mistakes.Count: > 0 } review) return run.Warnings.FirstOrDefault(w => w.Contains("No review of this run")) ?? "nothing explains it";
        if (review.Mistakes.FirstOrDefault(m => !m.Explained) is { } unexplained) return $"no reason given: {Say(review, unexplained, role)}";
        if (!review.Mistakes[0].By.Contains(role)) return $"it blames {string.Join(", ", review.Mistakes[0].By)}: {Say(review, review.Mistakes[0], role)}";
        return run.FirstReviewProblem();
    }

    private static string Tips(PullReview review)
        => string.Concat(review.Mistakes.SelectMany(m => m.Fixes).Select(f => $"{Environment.NewLine}    {Voice.ShortName(f.Role)}: {Voice.Render($"{f.Instead} | {f.Why ?? "-"}", f.Role, review.Seats)}"));

    private static string Say(PullReview review, Mistake mistake, PartyRole viewer)
        => $"{mistake.Time:F1}s {review.Steps[mistake.Step].Name}: {Voice.Render($"{mistake.What} {mistake.How}", viewer, review.Seats)}";
}

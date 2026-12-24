using System.Numerics;
using System.Text.Json;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Fru.P5FulgentBlade;

namespace AnoMech.Tests;

// The party stands on four places around the middle of the safe spot and steps to the next one with every hit. Whichever
// step somebody gets wrong, the tip has to say which one and how, and its small pictures have to be true.
public class FruP5FulgentBladeReviewTests
{
    private const PartyRole Player = PartyRole.MeleeDpsA;
    private const int Steps = 6;

    // When the strips hit that the nth step has to be out of.
    private static float HitOf(int step) => FruP5FulgentBladeState.HitAt(0, step + 1);

    private static readonly Dictionary<int, Vector2[]> walks = [];

    // Where the party stands for each step of this pull.
    private static Vector2[] Walk(int seed)
    {
        if (walks.TryGetValue(seed, out var known)) return known;
        var places = new Vector2[Steps];
        ScenarioRun.Execute(typeof(FruP5FulgentBladeScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = Player, WriteArtifactsOnFailure = false, StopAt = HitOf(Steps),
            Probe = p =>
            {
                for (var step = 0; step < Steps; step++)
                    if (p.Crossed(HitOf(step) - 0.05f)) places[step] = p.Member(PartyRole.OffTank)!.Position is var at ? new(at.X, at.Z) : default;
            },
        });
        return walks[seed] = places;
    }

    private static string Direction(Vector2 way)
        => MathF.Abs(way.X) > MathF.Abs(way.Y) ? way.X > 0f ? "east" : "west" : way.Y > 0f ? "south" : "north";

    // Everything they could do wrong with a step: where they go instead, and what the window should call it.
    private static IEnumerable<(string Name, Takeover[] Moves, string Told)> Wrong(int step, Vector2[] walk)
    {
        var middle = (walk[0] + walk[1]) / 2f;
        string To(int n) => Direction(walk[n] - middle);
        var hit = HitOf(step);
        var before = step == 0 ? middle : walk[step - 1];
        // The bots take the first step before the first hit already.
        var from = step == 0 ? 16.5f : hit - 1.2f;
        if (step + 1 < Steps) yield return ("early", [new(hit - 1.2f, walk[step]), new(hit - 0.5f, walk[step + 1])], $"You stepped {To(step + 1)} one hit too early.");
        if (step + 1 < Steps) yield return ("the wrong way", [new(from, before), new(hit - 0.5f, walk[step + 1])], $"You stepped {To(step + 1)} instead of {To(step)}.");
        yield return ("not at all", [new(from, before)], step == 0 ? $"You didn't step {To(step)} when the first two lines lit up." : $"You didn't step {To(step)} when the strips hit next to you.");
        yield return ("late", [new(from, before), new(hit + 0.02f, walk[step])], step == 0 ? $"You didn't step {To(step)} when the first two lines lit up." : $"You stepped {To(step)} too late.");
        if (step > 0) yield return ("not far enough", [new(from, before), new(hit - 0.5f, middle + 0.2f * (before - middle))], $"You didn't step far enough {To(step)}.");
        yield return ("too far out", [new(hit - 0.5f, middle + 5f * Vector2.Normalize(walk[1] - middle))], "You were too far out of the safe spot when the strips hit.");
    }

    [Test]
    public void EveryWrongStepIsCalledWhatItWas([Range(0, Steps - 1)] int step, [Values(1, 2, 3)] int seed)
    {
        var walk = Walk(seed);
        foreach (var (name, moves, told) in Wrong(step, walk))
        {
            var run = ScenarioRun.Execute(typeof(FruP5FulgentBladeScenario), 0, seed, new ScenarioRunOptions { PlayerRole = Player, WriteArtifactsOnFailure = false, Takeovers = moves });
            if (run.Review is not { Mistakes: [var mistake, ..] } review) { TestContext.Out.WriteLine($"{name}: nobody died"); continue; }
            var fix = mistake.Fixes.Single(f => f.Role == Player);
            TestContext.Out.WriteLine($"{name}: {Voice.Render(mistake.What, Player, review.Seats)} {Voice.Render(mistake.How, Player, review.Seats)}\n    {fix.Instead}\n    {fix.Why}\n    {string.Join(" / ", fix.Pictures.Select(p => $"{p.Title}: {p.Caption}"))}");
            Assert.That(Voice.Render(mistake.What, Player, review.Seats), Is.EqualTo(told), name);
            Assert.That(run.FirstReviewProblem(), Is.Null, name);
            // Farther out they can live a hit longer.
            var died = review.Steps[mistake.Step].Name;
            if (name != "too far out") Assert.That(died, Is.EqualTo($"Dodge {step + 1}"), name);
            AssertTrue(fix, walk, int.Parse(died[^1..]) - 1, name);
        }
    }

    [Test]
    public void EveryoneInTheSessionGetsTheSamePictures()
    {
        var walk = Walk(1);
        var run = ScenarioRun.Execute(typeof(FruP5FulgentBladeScenario), 0, 1, new ScenarioRunOptions { PlayerRole = Player, WriteArtifactsOnFailure = false, Takeovers = Wrong(0, walk).First().Moves });
        string Pictures(PullReview? review) => JsonSerializer.Serialize(review!.Mistakes[0].Fixes[0].Pictures);
        var received = ReviewGuard.Checked(JsonSerializer.Deserialize<PullReview>(JsonSerializer.Serialize(run.Review)));
        Assert.That(received?.Mistakes[0].Fixes[0].Pictures, Has.Count.EqualTo(3));
        Assert.That(Pictures(received), Is.EqualTo(Pictures(run.Review)));
    }

    private const uint HittingNow = 0xFFA640, JustHit = 0x8D8D93;

    private static void AssertTrue(Fix fix, Vector2[] walk, int step, string name)
    {
        Assert.That(fix.Pictures, Has.Count.EqualTo(3), name);
        foreach (var picture in fix.Pictures)
        {
            bool On(Vector2 at, uint color) => picture.Marks.Any(m => m.Kind == MarkKind.Rect && m.Color == color && Covers(m, at));
            Assert.That(On(picture.At.At, HittingNow), Is.False, $"{name}, {picture.Title}: stands in a strip");
            if (picture.Marks.Any(m => m.Color == JustHit)) Assert.That(On(picture.At.At, JustHit), Is.True, $"{name}, {picture.Title}: steps onto ground nothing has hit");
            foreach (var cross in picture.Marks.Where(m => m.Kind == MarkKind.Cross)) Assert.That(On(cross.At.At, HittingNow), Is.True, $"{name}, {picture.Title}: the X is where nothing hit");
        }
        var end = name == "early" ? step + 1 : step;
        Assert.That(Vector2.Distance(fix.Pictures[^1].At.At, walk[end]), Is.LessThan(0.1f), $"{name}: the last picture isn't where the party stands");
    }

    private static bool Covers(MapMark strip, Vector2 at)
    {
        var ahead = Vector2.Dot(at - strip.At.At, new Vector2(MathF.Sin(strip.Angle), MathF.Cos(strip.Angle)));
        return ahead >= 0f && ahead <= strip.Size;
    }
}

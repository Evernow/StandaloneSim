using System.Numerics;
using System.Text.Json;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Multiplayer;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// The party stands on one side of the safe spot after another, for two hits each. Whichever step somebody gets wrong, the
// tip has to say which one and how, and its small pictures have to be true.
public class FruP5FulgentBladeReviewTests
{
    private const PartyRole Player = PartyRole.MeleeDpsA;
    private const int Places = 4;

    // When the strips hit that a place has to be out of. The first one of all lands farther out than the safe spot.
    private static float FirstHit(int place) => Opens + FruP5FulgentBladeState.HitAt(0, place == 0 ? 1 : place * 2);
    private static float SecondHit(int place) => Opens + FruP5FulgentBladeState.HitAt(0, place * 2 + 1);

    private static readonly Dictionary<int, Vector2[]> walks = [];

    // The middle of the party at each place of this pull.
    private static Vector2[] Walk(int seed)
    {
        if (walks.TryGetValue(seed, out var known)) return known;
        var places = new Vector2[Places];
        ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, seed, new ScenarioRunOptions
        {
            Overrides = FulgentBlade(), PlayerRole = Player, WriteArtifactsOnFailure = false, StopAt = SecondHit(Places - 1),
            Probe = p =>
            {
                for (var place = 0; place < Places; place++)
                    if (p.Crossed(FirstHit(place))) places[place] = PerRole.All.Select(r => p.Member(r)!.Position).Aggregate(Vector2.Zero, (sum, at) => sum + new Vector2(at.X, at.Z) / 8f);
            },
        });
        return walks[seed] = places;
    }

    // The pocket they all lie around, whichever way the pattern is turned.
    private static Vector2 Middle(Vector2[] walk) => (walk[0] + walk[1] + walk[2] + walk[3]) / 4f;

    // Halfway between two directions has a name of its own.
    private static string Direction(Vector2 way)
    {
        var (upDown, sideways) = (way.Y > 0f ? "south" : "north", way.X > 0f ? "east" : "west");
        var (x, y) = (MathF.Abs(way.X), MathF.Abs(way.Y));
        return MathF.Min(x, y) / MathF.Max(x, y) > 0.55f ? upDown + sideways : x > y ? sideways : upDown;
    }

    // Everything they could do wrong with a place: where they go instead, and what the window should call it.
    private static IEnumerable<(string Name, Takeover[] Moves, string Told)> Wrong(int place, Vector2[] walk)
    {
        var middle = Middle(walk);
        string To(int n) => Direction(walk[n] - (n == 0 ? middle : walk[n - 1]));
        string Past(int n) => Direction(walk[n + 1] - (n == 0 ? middle : walk[n - 1]));
        var hit = FirstHit(place);
        var before = place == 0 ? middle + 0.4f * (walk[1] - middle) : walk[place - 1];
        var from = place == 0 ? Opens + 12.9f : SecondHit(place - 1) - 0.5f;
        if (place + 1 < Places) yield return ("early", [new(hit - 0.2f, walk[place]), new(SecondHit(place) - 1.1f, walk[place + 1])], $"You stepped {To(place + 1)} one hit too early.");
        if (place + 1 < Places) yield return ("the wrong way", [new(from, before), new(place == 0 ? SecondHit(0) - 1.2f : SecondHit(place - 1) + 0.3f, walk[place + 1])], $"You stepped {Past(place)} instead of {To(place)}.");
        yield return ("not at all", [new(from, before)], place == 0 ? $"You didn't go to the {To(place)} side of the safe spot when the first two lines lit up." : $"You didn't step {To(place)} when the strips hit next to you.");
        yield return ("late", [new(from, before), new(hit + 0.02f, walk[place])], place == 0 ? $"You didn't go to the {To(place)} side of the safe spot when the first two lines lit up." : $"You stepped {To(place)} too late.");
        if (place > 0) yield return ("not far enough", [new(from, before), new(hit - 0.7f, middle + 0.2f * (before - middle))], $"You didn't step far enough {To(place)}.");
        yield return ("too far out", [new(hit - 1.2f, middle + 8f * Vector2.Normalize(walk[1] - middle))], "You were too far out of the safe spot when the strips hit.");
    }

    [Test]
    public void EveryWrongStepIsCalledWhatItWas([Range(0, Places - 1)] int place, [Values(1, 2, 3)] int seed)
    {
        var walk = Walk(seed);
        foreach (var (name, moves, told) in Wrong(place, walk))
        {
            var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, seed, new ScenarioRunOptions { Overrides = FulgentBlade(), PlayerRole = Player, WriteArtifactsOnFailure = false, Takeovers = moves });
            if (run.Review is not { Mistakes: [var mistake, ..] } review) { TestContext.Out.WriteLine($"{name}: nobody died"); continue; }
            var fix = mistake.Fixes.Single(f => f.Role == Player);
            TestContext.Out.WriteLine($"{name}: {Voice.Render(mistake.What, Player, review.Seats)} {Voice.Render(mistake.How, Player, review.Seats)}\n    {fix.Instead}\n    {fix.Why}\n    {string.Join(" / ", fix.Pictures.Select(p => $"{p.Title}: {p.Caption}"))}");
            Assert.That(Voice.Render(mistake.What, Player, review.Seats), Is.EqualTo(told), name);
            Assert.That(run.FirstReviewProblem(), Is.Null, name);
            // Farther out they can live a hit longer.
            var died = review.Steps[mistake.Step].Name;
            if (name != "too far out") Assert.That(died, Is.EqualTo($"Dodge {place + 1}"), name);
            AssertTrue(fix, walk, int.Parse(died[^1..]) - 1, name);
        }
    }

    [Test]
    public void EveryoneInTheSessionGetsTheSamePictures()
    {
        var walk = Walk(1);
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, 1, new ScenarioRunOptions { Overrides = FulgentBlade(), PlayerRole = Player, WriteArtifactsOnFailure = false, Takeovers = Wrong(0, walk).First().Moves });
        string Pictures(PullReview? review) => JsonSerializer.Serialize(review!.Mistakes[0].Fixes[0].Pictures);
        var received = ReviewGuard.Checked(JsonSerializer.Deserialize<PullReview>(JsonSerializer.Serialize(run.Review)));
        Assert.That(received?.Mistakes[0].Fixes[0].Pictures, Has.Count.EqualTo(3));
        Assert.That(Pictures(received), Is.EqualTo(Pictures(run.Review)));
    }

    private const uint HittingNow = 0xFFA640, JustHit = 0x8D8D93;

    private static void AssertTrue(Fix fix, Vector2[] walk, int place, string name)
    {
        Assert.That(fix.Pictures, Has.Count.EqualTo(3), name);
        foreach (var picture in fix.Pictures)
        {
            bool On(Vector2 at, uint color) => picture.Marks.Any(m => m.Kind == MarkKind.Rect && m.Color == color && Covers(m, at));
            Assert.That(On(picture.At.At, HittingNow), Is.False, $"{name}, {picture.Title}: stands in a strip");
            if (picture.Marks.Any(m => m.Color == JustHit)) Assert.That(On(picture.At.At, JustHit), Is.True, $"{name}, {picture.Title}: steps onto ground nothing has hit");
            if (picture.Title.StartsWith("Now step ") && picture.Marks.Single(m => m.Kind == MarkKind.Arrow) is var arrow)
                Assert.That(picture.Title, Is.EqualTo($"Now step {Direction(arrow.To.At - arrow.At.At)}"), name);
            foreach (var cross in picture.Marks.Where(m => m.Kind == MarkKind.Cross)) Assert.That(On(cross.At.At, HittingNow), Is.True, $"{name}, {picture.Title}: the X is where nothing hit");
        }
        var end = name == "early" ? place + 1 : place;
        Assert.That(Vector2.Distance(fix.Pictures[^1].At.At, walk[end]), Is.LessThan(1f), $"{name}: the last picture isn't where the party stands");
    }

    private static bool Covers(MapMark strip, Vector2 at)
    {
        var ahead = Vector2.Dot(at - strip.At.At, new Vector2(MathF.Sin(strip.Angle), MathF.Cos(strip.Angle)));
        return ahead >= 0f && ahead <= strip.Size;
    }
}

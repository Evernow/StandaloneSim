using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A pull one person gets wrong between two moments, what the replay window tells them about it, and where they stood when it went wrong. Null when nobody died of it.
internal sealed record WrongPull(PullReview Review, Mistake Mistake, Fix Fix, string Told, string Tip, Vector2 StoodAt)
{
    public static WrongPull? Play(Type scenario, int strat, int seed, PartyRole player, float from, float until, Func<Vector2, Vector2> astray, Action<object>? overrides = null, Takeover? dash = null, params IReadOnlyList<Takeover> bots)
    {
        var walk = Astray.Walk(player, from, until, astray);
        var trail = new List<(float Time, Vector2 At)>();
        var run = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player, WriteArtifactsOnFailure = false, Overrides = overrides, Takeovers = [.. bots.Append(new Takeover(from - 1f, null)).Concat(dash is null ? [] : [dash]).OrderBy(t => t.At)],
            Probe = p =>
            {
                walk(p);
                if (p.Member(player) is { } me && me.IsAlive()) trail.Add((p.Time, new Vector2(me.Position.X, me.Position.Z)));
            },
        });
        if (run.Review is not { Mistakes.Count: > 0 } review) return null;
        Assert.That(run.FirstReviewProblem(), Is.Null);
        var mistake = review.Mistakes[0];
        if (mistake.Fixes.SingleOrDefault(f => f.Role == player) is not { } fix) return null;
        string Say(string text) => Voice.Render(text, player, review.Seats);
        var wrong = new WrongPull(review, mistake, fix, Say($"{mistake.What} {mistake.How}"), Say(fix.Instead), trail.MinBy(t => MathF.Abs(t.Time - mistake.Time)).At);
        TestContext.Out.WriteLine($"{wrong.Told}\n    {wrong.Tip}\n    {Say(fix.Why)}\n    {string.Join(" / ", fix.Pictures.Select(p => $"{p.Title}: {Say(p.Caption)}"))}");
        return wrong;
    }

    // A picture that puts them in a puddle they should have walked out of.
    public static bool InAPuddle(Picture picture) => picture.Marks.Any(m => m is { Kind: MarkKind.Circle, Filled: true } && Vector2.Distance(m.At.At, picture.At.At) < m.Size);

    // Where the X is, on whichever picture has it.
    public Vector2 X => Fix.Pictures.SelectMany(p => p.Marks).First(m => m.Kind == MarkKind.Cross).At.At;
}

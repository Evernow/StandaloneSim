using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P2LightRampant;

namespace AnoMech.Tests;

// The tip for a missed tower tells the walk the strat's bots make: around the middle first where they even out there,
// and as far out in the tower as they stand. The one for the stack after it goes around the wall.
public class FruP2LightRampantReviewTests
{
    private const float EvenedOutAt = 12.3f, JustBeforeTheTowers = 18.7f;
    private const float AroundTheMiddle = 8f, OnTheOuterEdge = 17f;
    private static readonly string[] Octants = ["north", "northeast", "east", "southeast", "south", "southwest", "west", "northwest"];

    [Test]
    public void TheTowerTipIsTheWalkTheBotsMake([Range(0, 2)] int strat, [Values] PartyRole seat)
    {
        var early = new Dictionary<PartyRole, Vector2>();
        var late = new Dictionary<PartyRole, Vector2>();
        var chained = new List<PartyRole>();
        var stray = Astray.Walk(seat, 16.5f, 19.5f, home => home * 0.3f);
        var run = ScenarioRun.Execute(typeof(FruP2LightRampantScenario), strat, 1 + (int)seat, new ScenarioRunOptions
        {
            PlayerRole = seat,
            WriteArtifactsOnFailure = false,
            Overrides = o =>
            {
                var duty = ((FruP2LightRampantStateOverrides)o).Duty;
                duty[seat] = LightRampantDuty.Tether;
                duty[PerRole.All[((int)seat + 3) % 8]] = LightRampantDuty.Bait;
                duty[PerRole.All[((int)seat + 6) % 8]] = LightRampantDuty.Bait;
                chained.AddRange(PerRole.All.Where(r => r != PerRole.All[((int)seat + 3) % 8] && r != PerRole.All[((int)seat + 6) % 8]));
            },
            Takeovers = [new Takeover(15.5f, null)],
            Probe = p =>
            {
                if (p.Crossed(EvenedOutAt)) foreach (var role in chained) early[role] = Flat(p.Member(role)!.Position);
                if (p.Crossed(JustBeforeTheTowers)) foreach (var role in chained) late[role] = Flat(p.Member(role)!.Position);
                stray(p);
            },
        });
        Assert.That(run.Review?.Mistakes, Is.Not.Null.And.Not.Empty, run.ToString);
        var fix = run.Review!.Mistakes[0].Fixes.Single(f => f.Role == seat);
        var tip = Voice.Render(fix.Instead, seat, run.Review.Seats);
        TestContext.Out.WriteLine($"{tip}\n{Voice.Render(fix.Why, seat, run.Review.Seats)}");

        var evenOut = early.Values.All(at => at.Length() < AroundTheMiddle);
        var place = Octants[(int)MathF.Round(MathF.Atan2(early[seat].X, -early[seat].Y) / (MathF.Tau / 8f) + 8f) % 8];
        Assert.Multiple(() =>
        {
            Assert.That(tip, evenOut ? Does.Contain($"small diamond around the middle, three north and three south. Your place in it was {place}") : Does.Not.Contain("diamond"));
            Assert.That(tip, late.Where(m => m.Key != seat).All(m => m.Value.Length() > OnTheOuterEdge) ? Does.Contain("outer edge") : Does.Not.Contain("outer edge"));
        });
    }

    private const float TowersAt = 19f, StacksAt = 25f, ChainsHold = 25f, ClearOfTheMiddle = 10.5f;
    private const uint Green = 0x59D973;

    private static Action<object> Chained(PartyRole seat, bool withTheHammers = false) => o =>
    {
        var duty = ((FruP2LightRampantStateOverrides)o).Duty;
        duty[withTheHammers ? PerRole.All[((int)seat + 1) % 8] : seat] = LightRampantDuty.Tether;
        duty[withTheHammers ? seat : PerRole.All[((int)seat + 3) % 8]] = LightRampantDuty.Bait;
        duty[PerRole.All[((int)seat + 6) % 8]] = LightRampantDuty.Bait;
    };

    [Test]
    public void TheWayToTheStackGoesAroundTheWall([Range(0, 2)] int strat, [Values] PartyRole seat, [Values] bool withTheHammers)
    {
        var setup = Chained(seat, withTheHammers);
        var left = withTheHammers ? FruP2LightRampantState.HammerAt(FruP2LightRampantState.HammerWaves - 1) : TowersAt;
        var places = CleanPull.At(typeof(FruP2LightRampantScenario), strat, 1, seat, setup, left, StacksAt - 0.05f);
        Vector2? stuck = null;
        const string around = "Go around the hammer puddles on the way to your stack", still = "Don't stand still where a hammer hits", soon = "As soon as your tower goes off, run along the wall";
        // Along the wall from the tower, on the stack's side of it or the other.
        Func<Vector2, Vector2> AlongTheWall(bool towardTheStack)
        {
            var (turned, angle) = (MathF.IEEERemainder(Angle(places[1][seat]) - Angle(places[0][seat]), MathF.Tau), Angle(places[0][seat]));
            return _ =>
            {
                angle += MathF.Sign(turned) * (towardTheStack ? 1f : -1f) * 6.5f / OnTheOuterEdge * ScenarioRun.FrameSeconds;
                return new Vector2(MathF.Sin(angle), -MathF.Cos(angle)) * places[0][seat].Length();
            };
        }

        // Where the tower is next to the stack, staying there is no mistake.
        var staysPut = Vector2.Distance(places[0][seat], places[1][seat]) > 10f;
        (string[] Opens, float Until, Func<Vector2, Vector2> Astray)[] ways = withTheHammers
            ? [([still], 27f, home => stuck ??= home), (["As soon as your fifth hammer hit lands, run along the wall", around], 27f, _ => -places[1][seat])]
            : [.. staysPut ? [([soon, around, still], 27f, _ => places[0][seat])] : Array.Empty<(string[], float, Func<Vector2, Vector2>)>(),
                (["Keep to the wall on the way to your stack", around], 24.5f, _ => -places[1][seat] * 0.5f),
                (["Go the other way around the wall", around], 27f, AlongTheWall(false)), (["Stop at your own stack", "You were in the right stack, so just stay in it", soon, around], 27f, AlongTheWall(true))];
        foreach (var (allowed, until, astray) in ways)
        {
            var opens = allowed[0];
            var wrong = WrongPull.Play(typeof(FruP2LightRampantScenario), strat, 1, seat, left + 0.1f, until, astray, setup);
            Assert.That(wrong, Is.Not.Null, $"nobody died of the one for \"{opens}\"");
            Assert.That(allowed.Any(wrong!.Tip.StartsWith), $"{opens}: {wrong.Tip}");
            Assert.That(wrong.Tip, Does.Contain("until Powerful Light goes off"));
            var pictures = wrong.Fix.Pictures;
            Assert.That(pictures, Has.Count.EqualTo(3), opens);
            Assert.That(pictures.Skip(1).Any(WrongPull.InAPuddle), Is.False, $"{opens}: in a puddle");
            Assert.That(Vector2.Distance(pictures[0].At.At, places[0][seat]), Is.LessThan(1.5f), $"{opens}: where they start");
            Assert.That(Vector2.Distance(pictures[2].At.At, places[1][seat]), Is.LessThan(1.5f), $"{opens}: the stack");
            var way = pictures[1].Marks.Where(m => m.Color == Green && m.Kind is MarkKind.Line or MarkKind.Arrow).ToList();
            Assert.That(way.SelectMany(m => new[] { m.At.At, m.To.At }).Min(at => at.Length()), Is.GreaterThan(ClearOfTheMiddle), $"{opens}: the way there");
            Assert.That(Vector2.Distance(way[^1].To.At, places[1][seat]), Is.LessThan(1.5f), $"{opens}: where the way ends");
            foreach (var chain in pictures[2].Marks.Where(m => m.Kind == MarkKind.Line)) Assert.That(Vector2.Distance(chain.At.At, chain.To.At), Is.GreaterThan(ChainsHold), $"{opens}: a chain");
            Assert.That(pictures[2].Marks.Count(m => m.Kind == MarkKind.Line), Is.EqualTo(withTheHammers ? 0 : 2), $"{opens}: how many chains");
        }
    }

    private static float Angle(Vector2 at) => MathF.Atan2(at.X, -at.Y);
    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
}

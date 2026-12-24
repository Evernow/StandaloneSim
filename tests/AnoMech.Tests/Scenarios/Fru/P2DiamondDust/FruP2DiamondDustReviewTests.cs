using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Tests;

// The tip for whoever is left behind at the Sinbound Holies tells the walk their group makes: which way round
// the wall, and whether it stops for each hit.
public class FruP2DiamondDustReviewTests
{
    private const float Standing = 1.5f;

    [Test]
    public void TheHolyTipIsTheWalkTheBotsMake([Range(0, 2)] int strat, [Values(MainTank, OffTank, MeleeDpsA, CasterDps)] PartyRole seat, [Range(0, 7)] int mirror)
    {
        var pattern = new DiamondDustPattern(mirror << 5 | ((int)seat & 3) << 3 | (int)seat & 3);
        var (clockwise, stops) = Walk(strat, pattern, seat);

        // The bots wait for whoever falls behind, so this one says nothing about the walk.
        var stray = Astray.Walk(seat, HolyAt(1), HolyAt(3), _ => Vector2.Zero);
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1 + mirror, new ScenarioRunOptions
        {
            PlayerRole = seat,
            WriteArtifactsOnFailure = false,
            Overrides = o => pattern.Pin((RollPins)o),
            Takeovers = [new Takeover(HolyAt(1) - 1f, null)],
            Probe = stray,
        });
        Assert.That(run.Review?.Mistakes, Is.Not.Null.And.Not.Empty, run.ToString);
        var fix = run.Review!.Mistakes[0].Fixes.Single(f => f.Role == seat);
        var tip = Voice.Render(fix.Instead, seat, run.Review.Seats);
        TestContext.Out.WriteLine($"{tip}\n{Voice.Render(fix.Why, seat, run.Review.Seats)}");

        Assert.Multiple(() =>
        {
            Assert.That(tip, Does.Contain(clockwise ? " clockwise along the wall" : " counterclockwise along the wall"));
            Assert.That(tip, stops ? Does.Contain("stop for the next one") : Does.Contain("Don't stop"));
        });
    }

    // Still where one hit, back to an old puddle, or out of the stack: the tip opens with what to change, and its pictures go the bots' way.
    [Test]
    public void EachWayOfGettingTheWalkWrongOpensWithWhatToChange([Range(0, 2)] int strat, [Values(MainTank, MeleeDpsB)] PartyRole seat, [Values(1, 3, 6)] int mirror, [Range(0, 2)] int wave)
    {
        var pattern = new DiamondDustPattern(mirror << 5 | ((int)seat & 3) << 3 | (int)seat & 3);
        void Pin(object o) => pattern.Pin((RollPins)o);
        var (clockwise, stops) = Walk(strat, pattern, seat);
        var places = CleanPull.At(typeof(FruP2DiamondDustScenario), strat, 1, seat, Pin, [.. Enumerable.Range(0, HolyWaves).Select(HolyAt)]);
        Vector2? stuck = null;
        var ways = new List<(string Opens, float From, float Until, Func<Vector2, Vector2> Astray)>
        {
            (stops ? $"Walk on the moment the {Nth[wave]} Sinbound Holy hits you" : "Don't stop walking this time", HolyAt(wave), HolyAt(wave) + 4f, home => stuck ??= home),
        };
        if (wave > 0) ways.Add(("Be with your group every time a Sinbound Holy hits.", HolyAt(wave) - 1.4f, HolyAt(wave) + 0.1f, _ => Vector2.Zero));
        if (wave == 2) ways.Add(("Never walk back", HolyAt(3) + 0.1f, HolyAt(3) + 4f, _ => places[1][seat]));
        foreach (var (opens, from, until, astray) in ways)
        {
            var wrong = WrongPull.Play(typeof(FruP2DiamondDustScenario), strat, 1, seat, from, until, astray, Pin);
            if (wrong is null) { TestContext.Out.WriteLine($"nobody died of the one for \"{opens}\""); continue; }
            // Standing still can also leave the next stack short, or bring the frozen floor.
            if (!opens.StartsWith("Be with") && wrong.Tip.StartsWith("Be with")) continue;
            Assert.That(wrong.Tip, Does.StartWith(opens));
            var pictures = wrong.Fix.Pictures;
            var start = pictures[0].At.At;
            Assert.That(pictures.Skip(1).Any(WrongPull.InAPuddle), Is.False, $"{opens}: in a puddle");
            Assert.That(places.Min(p => Vector2.Distance(p[seat], start)), Is.LessThan(4f), $"{opens}: the hit");
            Assert.That(start.X * pictures[1].At.At.Y - start.Y * pictures[1].At.At.X, clockwise ? Is.GreaterThan(0f) : Is.LessThan(0f), $"{opens}: the way round");
            if (pictures.Count > 2) Assert.That(places.Min(p => Vector2.Distance(p[seat], pictures[2].At.At)), Is.LessThan(4f), $"{opens}: the next hit");
        }
    }

    private static readonly string[] Nth = ["first", "second", "third", "fourth"];

    // Whoever's spot it is moves over, and both are still hit twice: by the cones, or by the stones they carry.
    [TestCase(800030, MeleeDpsB, PhysRangedDps, "House of Light")]
    [TestCase(1800053, CasterDps, PhysRangedDps, "House of Light")]
    [TestCase(900140, MeleeDpsB, MeleeDpsA, "Frigid Stone")]
    public void StandingOnSomebodysSpotIsNamedAlthoughTheyMovedOver(int seed, PartyRole seat, PartyRole other, string what)
    {
        Vector2 theirs = default;
        var walk = Astray.Walk(seat, 18.1f, 20.9f, _ => theirs);
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = seat,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(17.1f, null)],
            Probe = p =>
            {
                if (p.Member(other)?.StratPath is { } path) theirs = new Vector2(path.Position.X, path.Position.Z);
                walk(p);
            },
        });
        Assert.That(run.Review?.Mistakes, Is.Not.Null.And.Not.Empty, run.ToString);
        var mistake = run.Review!.Mistakes[0];
        Assert.Multiple(() =>
        {
            Assert.That(mistake.By, Is.EqualTo(new[] { seat }));
            Assert.That(Voice.Render(mistake.What, seat, run.Review.Seats), Does.StartWith("You went over to ").And.Contain($"side before {what}"));
            Assert.That(run.FirstReviewProblem(), Is.Null);
        });
    }

    // The bots look for a gap between the lines of the ice stars where they really are, so another star hits them.
    [Test]
    public void AStoneThatLeavesNoGapIsNamedAlthoughAnotherStarHitsThem()
    {
        const float before = 21.8f, after = 23.6f;
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), 2, 780010, new ScenarioRunOptions
        {
            PlayerRole = RegenHealer,
            WriteArtifactsOnFailure = false,
            Takeovers = [new Takeover(before - 2.5f, null)],
            Probe = Astray.Walk(RegenHealer, before, after, home => home + new Vector2(-6.3f, 1.2f)),
        });
        Assert.That(run.Review?.Mistakes, Is.Not.Null.And.Not.Empty, run.ToString);
        var mistake = run.Review!.Mistakes[0];
        Assert.Multiple(() =>
        {
            Assert.That(mistake.By, Is.EqualTo(new[] { RegenHealer }));
            Assert.That(Voice.Render(mistake.What, RegenHealer, run.Review.Seats), Does.StartWith("You dropped your Frigid Stone in the wrong place"));
            Assert.That(run.FirstReviewProblem(), Is.Null);
        });
    }

    private static (bool Clockwise, bool Stops) Walk(int strat, DiamondDustPattern pattern, PartyRole seat)
    {
        Vector2 start = default, end = default, last = default;
        var slowest = float.PositiveInfinity;
        var run = ScenarioRun.Execute(typeof(FruP2DiamondDustScenario), strat, 1, new ScenarioRunOptions
        {
            PlayerRole = seat,
            Overrides = o => pattern.Pin((RollPins)o),
            StopAt = HolyAt(3),
            Probe = p =>
            {
                var position = p.Member(DiamondDustPeople.HealerOf(seat))!.Position;
                var at = new Vector2(position.X, position.Z);
                if (p.Crossed(HolyAt(0))) start = at;
                if (p.Time > HolyAt(1) && p.Time < HolyAt(2)) slowest = MathF.Min(slowest, Vector2.Distance(at, last) / ScenarioRun.FrameSeconds);
                if (p.Crossed(HolyAt(2))) end = at;
                last = at;
            },
        });
        Assert.That(run.Deaths, Is.Empty, run.ToString);
        return (start.X * end.Y - start.Y * end.X > 0f, slowest < Standing);
    }
}

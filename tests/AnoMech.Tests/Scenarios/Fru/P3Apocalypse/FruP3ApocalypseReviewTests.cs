using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Fru.P3Apocalypse;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P3Apocalypse.FruP3ApocalypseState;

namespace AnoMech.Tests;

// Out to the safe line and back in: each way of getting it wrong opens with what to change, and the small pictures show
// the spots the strat's bots take.
public class FruP3ApocalypseReviewTests
{
    private const float DarkEruptionAt = 36f, Close = 0.6f, AroundTheMiddle = 5.5f;
    private const uint Green = 0x59D973;

    private static IEnumerable<(string Opens, float From, float Until, Func<Vector2, Vector2> Astray)> Wrong(Vector2 mine, Vector2 next, bool atTheWall)
    {
        yield return ("Be out on the safe line before the explosions start.", 29f, 45f, _ => new Vector2(0.4f, 0.4f));
        yield return ("Don't go back in before the Dark Eruption circles have gone off", 33.4f, 45f, _ => Vector2.Zero);
        yield return ("Keep to your own place for Dark Eruption", 33.5f, 45f, _ => next);
        yield return ("You were right to wait out there, but go back in the moment", 35.9f, 45f, _ => mine);
        yield return ("The moment the Dark Eruption circles go off, go straight back in", 36.05f, 45f, _ => Vector2.Transform(mine, Matrix3x2.CreateRotation(MathF.PI / 2f)) * (atTheWall ? 1f : 1.6f));
    }

    [Test]
    public void EachWayOfGettingItWrongOpensWithWhatToChange([Range(0, 1)] int strat, [Values(MainTank, ShieldHealer, MeleeDpsB, CasterDps)] PartyRole seat, [Values(1, 2)] int seed)
    {
        var places = CleanPull.At(typeof(FruP3ApocalypseScenario), strat, seed, seat, null, WaterAt(1), DarkEruptionAt - 0.05f);
        var mine = places[1][seat];
        var next = places[1].Where(p => p.Key != seat).MinBy(p => Vector2.Distance(p.Value, mine)).Value;
        foreach (var (opens, from, until, astray) in Wrong(mine, next, mine.Length() > 15f))
        {
            var wrong = WrongPull.Play(typeof(FruP3ApocalypseScenario), strat, seed, seat, from, until, astray);
            Assert.That(wrong, Is.Not.Null, $"nobody died of the one for \"{opens}\"");
            var pictures = wrong!.Fix.Pictures;
            Assert.That(wrong.Tip, Does.StartWith(opens));
            Assert.That(pictures, Has.Count.EqualTo(3), opens);
            Assert.That(Vector2.Distance(pictures[0].At.At, places[0][seat]), Is.LessThan(Close), $"{opens}: watching the lights");
            Assert.That(Vector2.Distance(pictures[1].At.At, mine), Is.LessThan(Close), $"{opens}: out on the line");
            Assert.That(pictures[2].At.At.Length(), Is.LessThan(AroundTheMiddle), $"{opens}: back in");
            Assert.That(Vector2.Dot(pictures[2].At.At, mine), Is.GreaterThan(0f), $"{opens}: back in on the other side");
            Assert.That(Vector2.Distance(wrong.X, wrong.StoodAt), Is.LessThan(0.5f), $"{opens}: the X");

            // Somebody waits on each end of the line that's drawn as the safe one.
            var line = pictures[0].Marks.Single(m => m.Kind == MarkKind.Line && m.Color == Green);
            foreach (var end in new[] { line.At.At, line.To.At })
                Assert.That(places[1].Values.Min(at => Vector2.Dot(at, end) > 0f ? MathF.Abs(at.X * end.Y - at.Y * end.X) / end.Length() : 99f), Is.LessThan(1f), $"{opens}: nobody stands on the green line");
        }
    }
}

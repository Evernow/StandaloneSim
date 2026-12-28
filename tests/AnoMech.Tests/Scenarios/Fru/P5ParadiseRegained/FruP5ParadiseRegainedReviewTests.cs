using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// Everyone's place changes with each pair of lines: behind whoever is in front, in front, or on the other side after that.
// The tip and its small pictures have to send people where the strat's bots stand.
public class FruP5ParadiseRegainedReviewTests
{
    public enum Slip { ForTheLines, ForTheEcho, BackTooSoon }

    private const int Rounds = 4;
    private const float Close = 0.5f;

    private static readonly Dictionary<int, IReadOnlyList<IReadOnlyDictionary<PartyRole, Vector2>>> clean = [];

    private static (IReadOnlyDictionary<PartyRole, Vector2> Lines, IReadOnlyDictionary<PartyRole, Vector2> Gap) Right(int strat, int round)
    {
        if (!clean.TryGetValue(strat, out var places))
            clean[strat] = places = CleanPull.At(typeof(FruP5PandoraScenario), strat, 1, MainTank, ParadiseRegained(),
                [.. Enumerable.Range(0, Rounds).SelectMany(r => new[] { LinesAt(r) - 0.12f, EchoAt(r) - 0.05f })]);
        return (places[round * 2], places[round * 2 + 1]);
    }

    [Test]
    public void TheLineTipSendsThemWhereTheBotsStand([Range(0, 2)] int strat, [Values(MainTank, MeleeDpsB, PhysRangedDps, ShieldHealer)] PartyRole seat, [Range(0, Rounds - 1)] int round, [Values] Slip slip)
    {
        var (lines, gap) = Right(strat, round);
        var mine = lines[seat];
        var (from, until) = slip switch
        {
            Slip.ForTheLines => (LinesAt(round) - (round == 0 ? 2.5f : 1.9f), LinesAt(round) + 0.4f),
            Slip.ForTheEcho => (LinesAt(round) + 0.3f, EchoAt(round) + 0.2f),
            _ => (EchoAt(round) - 0.2f, EchoAt(round) + 0.2f),
        };
        var wrong = WrongPull.Play(typeof(FruP5PandoraScenario), strat, 1, seat, from, until, _ => slip != Slip.ForTheLines ? mine : new Vector2(-mine.X, mine.Y) * 1.3f, ParadiseRegained(),
            dash: slip == Slip.BackTooSoon ? new Takeover(from, mine) : null);
        Assert.That(wrong, Is.Not.Null, "nobody died");

        // Whoever is closest to her on each side is the one in front.
        var front = lines.Where(l => l.Value.X < 0f == mine.X < 0f).MinBy(l => l.Value.Length()).Key;
        var (tip, pictures) = (wrong!.Tip, wrong.Fix.Pictures);
        Assert.Multiple(() =>
        {
            // The tank who has her goes round her side instead of into the last gap.
            if (slip != Slip.ForTheLines && round == Rounds - 1 && gap[seat].Y < 3f) Assert.That(tip, Does.StartWith("That was the last pair, and she's on you").And.Contain(mine.X < 0f ? "her west side" : "her east side"));
            else if (slip != Slip.ForTheLines) Assert.That(tip, Does.StartWith(slip == Slip.ForTheEcho ? "The moment the two lines hit, step into the gap" : "You were right to step into the gap, but don't leave it before the echo."));
            else
            {
                Assert.That(tip, Does.Contain(mine.X < 0f ? "southwest" : "southeast").And.Not.Contain(mine.X < 0f ? "southeast" : "southwest"));
                Assert.That(tip, front == seat ? Does.StartWith("This pair was yours") : Does.Contain($"behind {Named(front)} ("));
            }
            Assert.That(pictures, Has.Count.EqualTo(round + 1 < Rounds ? 3 : 2));
            Assert.That(Vector2.Distance(pictures[0].At.At, mine), Is.LessThan(Close), "for the lines");
            Assert.That(Vector2.Distance(pictures[1].At.At, gap[seat]), Is.LessThan(Close), "for the echo");
            if (round + 1 < Rounds) Assert.That(Vector2.Distance(pictures[2].At.At, Right(strat, round + 1).Lines[seat]), Is.LessThan(Close), "for the next pair");
        });
    }

    // A line is aimed at whoever is closest to her, and a moment later whoever is furthest forward in it can't take that colour again.
    [Test]
    public void CrossingInFrontAsALineHitsIsWhatKilledThemInTheNext([Range(0, 2)] int strat, [Values] bool west)
        => AheadInTheLine(strat, 0, west, LinesAt(0) - 0.55f, "stepped in front of", "just as", "You were already in the right spot, so stay there: ");

    [Test]
    public void StandingTooFarForwardInALineIsWhatKilledThemInTheNext([Range(0, 2)] int strat, [Range(0, Rounds - 2)] int round, [Values] bool west)
        => AheadInTheLine(strat, round, west, LinesAt(round) - (round == 0 ? 3.5f : 1.9f), "were in front of", "when", "You had the correct side, but you were too far forward. ");

    private static void AheadInTheLine(int strat, int round, bool west, float from, string did, string when, string fix)
    {
        string[] nth = ["first", "second", "third", "fourth"];
        var (colour, side) = (west ? "light" : "dark", Right(strat, round).Lines.Where(l => l.Value.X < 0f == west).OrderBy(l => l.Value.Length()).ToList());
        var turn = side[0];
        var ahead = Vector2.Transform(turn.Value * 1.04f, Matrix3x2.CreateRotation(MathF.Sign(turn.Value.X) * MathF.PI / 8f));
        foreach (var (seat, mine) in side.Skip(1))
        {
            var wrong = WrongPull.Play(typeof(FruP5PandoraScenario), strat, 1, seat, from, LinesAt(round) + 0.35f, _ => ahead, ParadiseRegained());
            Assert.That(wrong, Is.Not.Null, "nobody died");
            Assert.Multiple(() =>
            {
                Assert.That(wrong!.Mistake.By, Is.EqualTo(new[] { seat }));
                Assert.That(wrong.Told, Does.StartWith($"You {did} {Named(turn.Key)} (").And.Contain($") {when} the {nth[round]} {colour} line hit.").And.Contain($"so the {nth[round + 1]} {colour} line killed you. It goes by how far along the line you were, "));
                Assert.That(wrong.Tip, Does.StartWith(fix).And.Contain($"{(west ? "southwest, toward waymark 4" : "southeast, toward waymark 3")}, ").And.Contain($"behind {Named(turn.Key)} ("));
                Assert.That(Vector2.Distance(wrong.Fix.Pictures[0].At.At, mine), Is.LessThan(Close), "for the lines");
                Assert.That(Vector2.Distance(wrong.X, ahead), Is.LessThan(Close), "the X");
            });
        }
    }

    // A line came in crooked, and they dodged to where the gap usually is. The gap is where the lines really left one.
    [Test]
    public void ACrookedLineSendsThemToTheGapItReallyLeft([Range(0, 2)] int strat, [Range(0, Rounds - 1)] int round, [Values] bool west, [Values] bool outOfTurn)
    {
        var (lines, gap) = Right(strat, round);
        var side = lines.Where(l => l.Value.X < 0f == west).OrderBy(l => l.Value.Length()).ToList();
        var (turn, behind) = (side[0], side[^1].Key);
        var aimedBy = outOfTurn ? behind : turn.Key;
        var crooked = Vector2.Transform(turn.Value, Matrix3x2.CreateRotation(MathF.Sign(turn.Value.X) * MathF.PI / 10f));
        var aimed = LinesAt(round) - 0.15f;
        Takeover[] bots = outOfTurn ? [new(aimed, turn.Value * 1.5f, Bot: turn.Key), new(aimed, crooked, Bot: behind)] : [new(aimed, crooked, Bot: turn.Key)];
        var died = 0;
        foreach (var (seat, _) in side.Where(l => l.Key != turn.Key && l.Key != aimedBy))
        {
            if (WrongPull.Play(typeof(FruP5PandoraScenario), strat, 1, seat, LinesAt(round) + 0.3f, EchoAt(round) + 0.2f, _ => gap[seat], ParadiseRegained(), bots: bots) is not { } wrong) continue;
            died++;
            var shown = wrong.Fix.Pictures[1];
            var seen = shown.Marks.Where(m => m.Kind == MarkKind.Rect).ToList();
            Assert.Multiple(() =>
            {
                Assert.That(wrong.Mistake.By, Is.EqualTo(new[] { seat }));
                Assert.That(wrong.Told, Does.StartWith($"You went to the usual gap, but the {(west ? "light" : "dark")} line had gone through it, and its echo hit you.")
                    .And.Contain(Named(aimedBy)).IgnoreCase.And.Contain(outOfTurn ? "was in front for that one, and it wasn't their turn." : "aimed that one from the wrong spot."));
                Assert.That(wrong.Tip, Does.StartWith($"You were right to step into the gap, but this time the {(west ? "light" : "dark")} line came in crooked and covered part of it.")
                    .And.Match($"This time that was a step or two farther (south)?{(west ? "east" : "west")}: "));
                Assert.That(Vector2.Distance(shown.At.At, gap[seat]), Is.InRange(0.5f, 3f), "a step or two");
                Assert.That(Vector2.Distance(wrong.X, gap[seat]), Is.LessThan(Close), "the X");
                Assert.That(seen.Select(m => OffTheLine(m, shown.At.At)), Is.All.GreaterThan(0f), "clear of both lines");
                Assert.That(seen.Select(m => OffTheLine(m, wrong.X)), Has.Some.LessThan(0f), "the X in one of them");
            });
        }
        Assert.That(died, Is.GreaterThan(0), "nobody died");
    }

    // Each tank takes one wing and the other one's tether, so whoever is left gets two of the same. Without the off
    // tank she turns back to the main tank for the second wing, across the party.
    [Test]
    public void WhoeverMadeOneTankTakeBothKilledThemToo([Values(P5Practice.ParadiseRegainedOne, P5Practice.ParadiseRegainedTwo)] P5Practice round, [Values(MainTank, OffTank)] PartyRole gone)
    {
        var left = gone == MainTank ? OffTank : MainTank;
        var both = new HashSet<string>();
        foreach (var (seed, at) in from seed in Enumerable.Range(1, 6) from at in new[] { 15.1f, 15.2f, 15.4f, 15.6f, 15.9f, 16.1f, 17f, 18f, 19f } select (seed, at))
        {
            var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), 0, seed, new ScenarioRunOptions
            {
                PlayerRole = gone, WriteArtifactsOnFailure = false, Overrides = From(round), Takeovers = [new Takeover(at - 0.5f, null), new Takeover(at, new Vector2(0f, 20.3f))],
            });
            Assert.That(run.FirstReviewProblem(), Is.Null);
            var mistakes = run.Review!.Mistakes;
            Assert.That(mistakes.Select(m => Voice.Render(m.What, gone, run.Review.Seats)), Is.EqualTo(new[] { "You walked into the wall." }), $"seed {seed}, {at:F2}");
            var how = Voice.Render(mistakes[0].How, gone, run.Review.Seats);
            if (Regex.Match(how, $@"That left {Named(left)} \([\w ]+\) to take both (wings|tethers), and nobody lives through two in a row\.") is { Success: true } said) both.Add(said.Groups[1].Value);
            if (gone == OffTank && how.Contains("That turned Pandora to somebody else")) both.Add("turned");
        }
        Assert.That(both, Is.EquivalentTo(gone == MainTank ? new[] { "wings", "tethers" } : ["turned"]));
    }

    private static float OffTheLine(MapMark line, Vector2 at)
        => MathF.Abs(at.X * MathF.Cos(line.Angle) - at.Y * MathF.Sin(line.Angle)) - line.Width / 2f;

    private static string Named(PartyRole role) => role switch
    {
        MainTank => "the Main Tank", OffTank => "the Off Tank", RegenHealer => "Healer 1", ShieldHealer => "Healer 2",
        MeleeDpsA => "Melee 1", MeleeDpsB => "Melee 2", PhysRangedDps => "Ranged 1", _ => "Ranged 2",
    };
}

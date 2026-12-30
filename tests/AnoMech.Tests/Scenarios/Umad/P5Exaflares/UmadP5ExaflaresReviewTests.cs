using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// Whichever fire or spread somebody gets wrong, the replay window has to name it, and its pictures have to be true.
public class UmadP5ExaflaresReviewTests
{
    private const PartyRole Player = PartyRole.MeleeDpsA;
    private const float SpreadAt = 25.09f;
    private static readonly string[] Nth = ["first", "second", "third", "fourth", "fifth", "sixth"];

    private static float FirstBurst(int fire) => 7.58f + 2.5f * fire;

    // A spot in the middle of one of a fire's two lines, as near to the boss as that line gets.
    private static Vector2 OnALine(int seed, int fire, int which)
    {
        UmadP5ExaflaresState? state = null;
        ScenarioRun.Execute(typeof(UmadP5KefkaScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = Player, WriteArtifactsOnFailure = false, StopAt = 2f, Overrides = KefkaPart.Exaflares(),
            Probe = p => state ??= KefkaPart.Rolled(p)?.Exaflares,
        });
        var line = (fire % 2 == 0 ? state!.LeftOrder : state!.RightOrder).Skip(fire / 2 * 2).Take(2).OrderBy(l => MathF.Abs(l - 3.5f)).ElementAt(which);
        var beside = (10f * line - 35f) / MathF.Sqrt(2f);
        return beside * Vector2.Normalize(fire % 2 == 0 ? new Vector2(1f, -1f) : new Vector2(1f, 1f));
    }

    [Test]
    public void StandingInALineIsNamedForItsFire([Range(0, 5)] int fire, [Values(1, 2, 3)] int seed)
    {
        var line = OnALine(seed, fire, 0);
        var wrong = WrongPull.Play(typeof(UmadP5KefkaScenario), 0, seed, Player, FirstBurst(fire) - 0.6f, FirstBurst(fire) + 2f, _ => line, KefkaPart.Exaflares());
        Assert.That(wrong, Is.Not.Null, "nobody died");
        Assert.That(wrong!.Told, Does.Contain($"the {Nth[fire]} fire").Or.Contain($"the {Nth[Math.Max(0, fire - 1)]} fire"));
        Assert.That(wrong.Mistake.By, Is.EqualTo(new[] { Player }));
        foreach (var picture in wrong.Fix.Pictures)
            Assert.That(picture.Marks.Where(m => m.Kind == MarkKind.Rect).Any(m => Covers(m, picture.At.At)), Is.False, $"{picture.Title}: it sends them into the fire");
    }

    [Test]
    public void WaitingInALineOfTheFirstFireIsCalledOutsideTheGap([Values(1, 2, 3)] int seed)
    {
        var line = OnALine(seed, 0, 0);
        var wrong = WrongPull.Play(typeof(UmadP5KefkaScenario), 0, seed, Player, 2f, 9.8f, _ => line, KefkaPart.Exaflares());
        Assert.That(wrong?.Told, Does.StartWith("You were outside the gap of the first fire."));
    }

    [Test]
    public void TwoOnOneSpotForTheSpreadIsBlamedOnWhoeverWentThere([Values(1, 2, 3)] int seed)
    {
        Vector2 theirs = default;
        ScenarioRun.Execute(typeof(UmadP5KefkaScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = Player, WriteArtifactsOnFailure = false, Overrides = KefkaPart.Exaflares(),
            Probe = p => { if (p.Crossed(SpreadAt - 0.1f)) theirs = new Vector2(p.Member(PartyRole.CasterDps)!.Position.X, p.Member(PartyRole.CasterDps)!.Position.Z); },
        });
        var wrong = WrongPull.Play(typeof(UmadP5KefkaScenario), 0, seed, Player, SpreadAt - 0.3f, SpreadAt + 0.2f, _ => theirs, KefkaPart.Exaflares(), dash: new Takeover(SpreadAt - 0.3f, theirs));
        Assert.That(wrong, Is.Not.Null, "nobody died");
        Assert.That(wrong!.Mistake.By, Does.Contain(Player));
        Assert.That(wrong.Told, Does.Contain("the spread"));
    }

    private static bool Covers(MapMark strip, Vector2 at)
    {
        var way = new Vector2(MathF.Sin(strip.Angle), MathF.Cos(strip.Angle));
        var ahead = Vector2.Dot(at - strip.At.At, way);
        return ahead >= 0f && ahead <= strip.Size && MathF.Abs(way.X * (at.Y - strip.At.At.Y) - way.Y * (at.X - strip.At.At.X)) < strip.Width / 2f;
    }
}

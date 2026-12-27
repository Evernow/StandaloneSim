using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Tests.NegativeRun;
using static AnoMech.Tests.PandoraPart;

namespace AnoMech.Tests;

// Whoever is in front rarely stands on the exact spot when the lines are aimed. As long as the three behind them
// are still in their line, everyone can step clear of where it really went.
public class FruP5ParadiseRegainedBaitTests
{
    private const int Rounds = 4;
    private const float RunSpeed = 6f;
    // From here on the line misses the people behind.
    private const float MostDegreesOff = 20f;

    private static float AimedAt(int round) => LinesAt(round) - 0.1f;

    private static IParadiseStrat Strat(int strat) => ParadiseStrat(strat);

    private static Vector2 Flat(Vector3? spot) => new(spot!.Value.X, spot.Value.Z);

    // Towards the south, where everyone dodges to, for positive degrees.
    private static Vector2 Inwards(Vector2 bait, float degrees)
        => Vector2.Transform(bait, Matrix3x2.CreateRotation(MathF.Sign(bait.X) * degrees * MathF.PI / 180f));

    private static ScenarioRun Play(int strat, int seed, Func<int, bool, float> degreesOff)
    {
        var baits = from round in Enumerable.Range(0, Rounds)
                    from role in PerRole.All.Where(r => Strat(strat).BaitsRound(r) == round)
                    let bait = Flat(Strat(strat).LineSpot(role, round))
                    select new Takeover(AimedAt(round) - 0.05f, Inwards(bait, degreesOff(round, bait.X < 0f)), Bot: role);
        return ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, seed, new ScenarioRunOptions { Overrides = ParadiseRegained(), Takeovers = baits.ToList() });
    }

    // 13 is a player's own bait, sliding in on the last moment of a cast.
    [Test]
    public void BaitsALittleOffKillNobody([Range(0, 2)] int strat, [Values(MostDegreesOff, 13f, 0f, -MostDegreesOff)] float light, [Values(MostDegreesOff, 13f, 0f, -MostDegreesOff)] float dark)
    {
        var run = Play(strat, Random.Shared.Next(), (_, west) => west ? light : dark);
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void EveryPairOffInItsOwnWayKillsNobody([Range(0, 2)] int strat)
    {
        var seed = Random.Shared.Next();
        var rng = new Random(seed);
        var off = Enumerable.Range(0, Rounds * 2).Select(_ => (rng.NextSingle() * 2f - 1f) * MostDegreesOff).ToArray();
        var run = Play(strat, seed, (round, west) => off[round * 2 + (west ? 0 : 1)]);
        Assert.That(run.Passed, Is.True, () => $"off by {string.Join(", ", off.Select(o => $"{o:F1}"))}: {run}");
    }

    // They leave the gap for their bait too late, so the line is aimed while they still walk.
    [Test]
    public void ABaitStillOnTheWayKillsNobody([Range(0, 2)] int strat, [Values] PartyRole player, [Values(0.1f, 0.25f)] float late)
    {
        var round = Strat(strat).BaitsRound(player);
        var bait = Flat(Strat(strat).LineSpot(player, round));
        var gap = new Vector2(MathF.Sign(bait.X) * 1.2f, 7.6f);
        var from = AimedAt(round) - 1.8f;
        var walk = Astray.Walk(player, from, AimedAt(round) + late - Vector2.Distance(gap, bait) / RunSpeed, _ => gap);
        var run = ScenarioRun.Execute(typeof(FruP5PandoraScenario), strat, Random.Shared.Next(), new ScenarioRunOptions
        {
            Overrides = ParadiseRegained(), PlayerRole = player, Takeovers = [new Takeover(from - 1f, null)], Probe = walk,
        });
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    // Then nobody but them is in it.
    [Test]
    public void ABaitTooFarOffKillsWhoeverAimedIt([Values] PartyRole player, [Values(30f, -30f)] float degrees)
    {
        var round = Strat(0).BaitsRound(player);
        var west = Strat(0).StandsWest(player, round);
        Negative<FruP5PandoraScenario>(player)
            .Overrides<object>(ParadiseRegained())
            .StrayFrom(LinesAt(round) - 1.7f, LinesAt(round) + 0.4f, home => Inwards(home, degrees))
            .ShouldKill(west ? ActionId.CruelPathOfLight : ActionId.CruelPathOfDarkness, player);
    }
}

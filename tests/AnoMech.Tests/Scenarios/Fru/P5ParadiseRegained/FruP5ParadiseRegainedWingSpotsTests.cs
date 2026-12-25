using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// NA and LPDU, first tower south: a light wing's buster goes to the farthest player, so the party
// stands in and the tank out; a dark wing's goes to the nearest, so the party stands out and the tank
// in. The spots are where real players stand, turned with the towers.
public class FruP5ParadiseRegainedWingSpotsTests
{
    private const float JustBeforeFirstBuster = 16.45f;
    private const float JustBeforeSecondBuster = 20.15f;
    private const float AfterTheLastTower = 24f;
    private const float Near = 1.5f;

    private static readonly PartyRole[] Healers = [RegenHealer, ShieldHealer];
    private static readonly PartyRole[] Dps = [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];
    private static readonly int[] Strats = new FruP5ParadiseRegainedScenario().AiStrats
        .Select((ai, index) => (ai, index))
        .Where(s => s.ai.Group is "NA" or "EU")
        .Select(s => s.index)
        .ToArray();

    [Test]
    public void PlayerTankOnTheGuidesSpotsTakesEachBusterAlone([ValueSource(nameof(Strats))] int strat, [Values(MainTank, OffTank)] PartyRole tank,
        [Values(0, 1, 2)] int rotation, [Values] bool eastSecond, [Values] bool darkFirst)
    {
        var (first, second) = (tank, darkFirst) switch
        {
            (MainTank, true) => (new Vector2(-6.1f, -3.4f), new Vector2(0, -9.9f)),
            (MainTank, false) => (new Vector2(6.1f, -3.5f), new Vector2(0, -1.7f)),
            (_, true) => (new Vector2(0, 1.8f), new Vector2(-6f, 3.5f)),
            _ => (new Vector2(6.9f, 6.8f), new Vector2(8.6f, 4.9f)),
        };
        var run = Play(strat, tank, rotation, eastSecond, darkFirst, _ => { },
            new Takeover(14f, Turned(first, rotation)), new Takeover(17.5f, Turned(second, rotation)));
        Assert.That(run.Passed, Is.True, run.ToString);
    }

    [Test]
    public void PartyStandsInForLightAndOutForDark([ValueSource(nameof(Strats))] int strat,
        [Values(0, 1, 2)] int rotation, [Values] bool eastSecond, [Values] bool darkFirst)
    {
        var at = new Dictionary<float, Dictionary<PartyRole, Vector2>>();
        var run = Play(strat, MainTank, rotation, eastSecond, darkFirst, p =>
        {
            foreach (var time in new[] { JustBeforeFirstBuster, JustBeforeSecondBuster })
                if (p.Crossed(time))
                    at[time] = PerRole.All.ToDictionary(role => role, role => new Vector2(p.Member(role)!.Position.X, p.Member(role)!.Position.Z));
        });
        Assert.That(run.Passed, Is.True, run.ToString);
        Assert.Multiple(() =>
        {
            foreach (var role in Dps)
                if (darkFirst)
                    Assert.That(at[JustBeforeFirstBuster][role].Length(), Is.GreaterThan(7f), $"{role} waits out at {at[JustBeforeFirstBuster][role]}");
                else
                    ExpectNear(at[JustBeforeFirstBuster][role], Turned(role is MeleeDpsA or PhysRangedDps ? new(-3.5f, 4.8f) : new(2.5f, 3.4f), rotation), role);
            foreach (var role in Healers)
                ExpectNear(at[JustBeforeSecondBuster][role], Turned(new(0, darkFirst ? -4.2f : -8f), rotation), role);
        });
    }

    private static ScenarioRun Play(int strat, PartyRole player, int rotation, bool eastSecond, bool darkFirst, Action<ScenarioProbe> probe, params Takeover[] takeovers)
        => ScenarioRun.Execute(typeof(FruP5ParadiseRegainedScenario), strat, 1, new ScenarioRunOptions
        {
            PlayerRole = player,
            StopAt = AfterTheLastTower,
            WriteArtifactsOnFailure = false,
            Takeovers = takeovers,
            Probe = probe,
            Overrides = o =>
            {
                var overrides = (FruP5ParadiseRegainedStateOverrides)o;
                overrides.Rotation = rotation;
                overrides.EastSecond = eastSecond;
                overrides.DarkFirst = darkFirst;
            },
        });

    // Each rotation turns the towers a third clockwise.
    private static Vector2 Turned(Vector2 spot, int rotation)
        => Vector2.Transform(spot, Matrix3x2.CreateRotation(rotation * 2f * MathF.PI / 3f));

    private static void ExpectNear(Vector2 actual, Vector2 expected, PartyRole role)
        => Assert.That(Vector2.Distance(actual, expected), Is.LessThan(Near), $"{role} at {actual}, expected {expected}");
}

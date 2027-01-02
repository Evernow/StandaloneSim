using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Ucob.P2Nael;
using AnoMech.Scenarios.Ucob.P3Bahamut;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// The middle of each region's party, and of its tanks, where that region's groups stand.
public class UcobPlacesTests
{
    private const float Near = 2.5f;
    private const float P2 = P2Timeline.MusicChanges, P3 = P3Timeline.MusicChanges;
    private const float Knockback = P2Timeline.Heavensfall - 0.5f, BeforeTheQuote = 15.5f;
    private const float Umbral = P3Timeline.SeventhUmbralEra - 0.5f, Flare = 6.15f, LastFlatten = P3Timeline.Tenstrike + 45.73f;

    [TestCase(typeof(UcobP2NaelScenario), 0, Knockback - P2, 0f, 9f, 0f, 9f)]
    [TestCase(typeof(UcobP2NaelScenario), 1, Knockback - P2, 0f, 9f, 0f, 9f)]
    [TestCase(typeof(UcobP2NaelScenario), 2, Knockback - P2, 0f, 8.5f, 0f, -7.5f)]
    [TestCase(typeof(UcobP2NaelScenario), 0, BeforeTheQuote - P2, 0f, 5.3f, null, null)]
    [TestCase(typeof(UcobP2NaelScenario), 1, BeforeTheQuote - P2, 0f, 0f, null, null)]
    [TestCase(typeof(UcobP2NaelScenario), 2, BeforeTheQuote - P2, 0f, -4f, null, null)]
    [TestCase(typeof(UcobP3BahamutScenario), 0, Umbral - P3, 0f, 9f, 0f, 9f)]
    [TestCase(typeof(UcobP3BahamutScenario), 1, Umbral - P3, 0f, 9f, 0f, 9f)]
    [TestCase(typeof(UcobP3BahamutScenario), 2, Umbral - P3, -7.3f, -4f, -7.3f, -4f)]
    [TestCase(typeof(UcobP3BahamutScenario), 0, Flare - P3, 0f, 4.8f, 0f, -2.3f)]
    [TestCase(typeof(UcobP3BahamutScenario), 1, Flare - P3, 0.3f, 4.7f, 0f, -1.2f)]
    [TestCase(typeof(UcobP3BahamutScenario), 2, Flare - P3, -4.4f, 0.6f, 0.1f, 0.5f)]
    [TestCase(typeof(UcobP3BahamutScenario), 0, LastFlatten - P3, 0f, -4.2f, 0f, 1.2f)]
    [TestCase(typeof(UcobP3BahamutScenario), 1, LastFlatten - P3, 0.5f, -4.3f, -0.4f, 2f)]
    [TestCase(typeof(UcobP3BahamutScenario), 2, LastFlatten - P3, 0.2f, -5.2f, 0.2f, 1.8f)]
    public void ThePartyStandsWhereItsRegionsGroupsDo(Type phase, int strat, float at, float partyX, float partyY, float? tanksX, float? tanksY)
    {
        Vector2? party = null, tanks = null;
        var run = ScenarioRun.Execute(phase, strat, 1, new ScenarioRunOptions
        {
            StopAt = at + 0.1f,
            Probe = p =>
            {
                if (p.Time > at) return;
                party = Middle(p, RegenHealer, ShieldHealer, MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps);
                tanks = Middle(p, MainTank, OffTank);
            },
        });
        Assert.Multiple(() =>
        {
            Assert.That(Vector2.Distance(party!.Value, new(partyX, partyY)), Is.LessThan(Near), () => $"the party at {party:F1}{Environment.NewLine}{run}");
            if (tanksX is { } x) Assert.That(Vector2.Distance(tanks!.Value, new(x, tanksY!.Value)), Is.LessThan(Near), () => $"the tanks at {tanks:F1}{Environment.NewLine}{run}");
        });
    }

    private static Vector2? Middle(ScenarioProbe p, params PartyRole[] roles)
    {
        var at = roles.Select(role => p.Member(role)).Where(member => member is not null).Select(member => new Vector2(member!.Position.X, member.Position.Z)).ToList();
        return at.Count == 0 ? null : new Vector2(Median(at.Select(a => a.X)), Median(at.Select(a => a.Y)));
    }

    private static float Median(IEnumerable<float> values)
    {
        var sorted = values.Order().ToList();
        return (sorted[(sorted.Count - 1) / 2] + sorted[sorted.Count / 2]) / 2f;
    }
}

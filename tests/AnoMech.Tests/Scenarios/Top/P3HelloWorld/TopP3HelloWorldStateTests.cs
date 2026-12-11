using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P3HelloWorld;

namespace AnoMech.Tests;

// A peer's rebuild of what the host sent, with no fight running.
public class TopP3HelloWorldStateTests
{
    private static readonly bool[] Intercardinal = [false, true, true, false];
    private static readonly int[] RedStart = [0, 1, 2, 3];

    [Test]
    public void APeerRebuildsTheRollItWasSent()
    {
        var state = TopP3HelloWorldState.FromNetworkReplay(SimParty.Empty, PerRole.All, defamationIsRed: false, Intercardinal, RedStart);

        Assert.That(state, Is.Not.Null);
        Assert.That(state!.Pairs.List, Is.EqualTo(PerRole.All));
        Assert.That(state.DefamationColor, Is.SameAs(RotColor.Blue));
        Assert.That(state.Towers, Is.EqualTo(new[]
        {
            new HelloWorldTowers(false, 0), new HelloWorldTowers(true, 1), new HelloWorldTowers(true, 2), new HelloWorldTowers(false, 3),
        }));
        Assert.That(Enumerable.Range(0, 4).Select(patch => state.RoleIn(PartyRole.OffTank, patch)),
            Is.EqualTo(new[] { HelloWorldRole.Defamation, HelloWorldRole.Remote, HelloWorldRole.Stack, HelloWorldRole.Local }));
    }

    private static IEnumerable<TestCaseData> Garbled()
    {
        yield return Case("no pairs", null, Intercardinal, RedStart);
        yield return Case("seven seats", PerRole.All.Take(7).ToArray(), Intercardinal, RedStart);
        yield return Case("a seat twice", [.. PerRole.All.Take(7), PartyRole.MainTank], Intercardinal, RedStart);
        yield return Case("no such seat", [.. PerRole.All.Take(7), (PartyRole)9], Intercardinal, RedStart);
        yield return Case("no tower layouts", PerRole.All, null, RedStart);
        yield return Case("three tower layouts", PerRole.All, Intercardinal.Take(3).ToArray(), RedStart);
        yield return Case("no red towers", PerRole.All, Intercardinal, null);
        yield return Case("three red towers", PerRole.All, Intercardinal, RedStart.Take(3).ToArray());
        yield return Case("a red tower past the fourth", PerRole.All, Intercardinal, [4, .. RedStart.Skip(1)]);
        yield return Case("a red tower before the first", PerRole.All, Intercardinal, [-1, .. RedStart.Skip(1)]);
    }

    private static TestCaseData Case(string name, PartyRole[]? pairs, bool[]? intercardinal, int[]? redStart)
        => new TestCaseData(pairs, intercardinal, redStart).SetArgDisplayNames(name);

    [TestCaseSource(nameof(Garbled))]
    public void APeerRefusesAGarbledRoll(PartyRole[]? pairs, bool[]? intercardinal, int[]? redStart)
        => Assert.That(TopP3HelloWorldState.FromNetworkReplay(SimParty.Empty, pairs, defamationIsRed: true, intercardinal, redStart), Is.Null);
}

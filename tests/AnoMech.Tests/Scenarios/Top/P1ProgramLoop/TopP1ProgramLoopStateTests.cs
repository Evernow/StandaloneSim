using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top.P1ProgramLoop;

namespace AnoMech.Tests;

// The State's own roll, and a peer's rebuild of what the host sent, with no fight running.
public class TopP1ProgramLoopStateTests
{
    private static readonly int[] Cardinals = [0, 2, 1, 3, 1, 3, 0, 2];
    private static readonly int[] Shifts = [1, -1, 1, -1];

    [Test]
    public void EveryTowerSpotIsUsedOnceAndEachShiftTwice()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            var towers = new TopP1ProgramLoopState(new Rng(seed), SimParty.Empty, new TopP1ProgramLoopStateOverrides()).Towers;
            var spots = towers.SelectMany(set => set.Cardinals.Select(cardinal => (cardinal, set.Shift))).ToList();
            Assert.That(spots.Distinct().Count(), Is.EqualTo(8), $"seed {seed}");
            Assert.That(towers.Count(set => set.Shift == 1), Is.EqualTo(2), $"seed {seed}");
        }
    }

    [Test]
    public void APeerRebuildsTheRollItWasSent()
    {
        var state = TopP1ProgramLoopState.FromNetworkReplay(SimParty.Empty, PerRole.All, Cardinals, Shifts);

        Assert.That(state, Is.Not.Null);
        Assert.That(state!.InLine.List, Is.EqualTo(PerRole.All));
        Assert.That(state.Towers, Is.EqualTo(new[]
        {
            new LoopTowerSet(0, 2, 1), new LoopTowerSet(1, 3, -1), new LoopTowerSet(1, 3, 1), new LoopTowerSet(0, 2, -1),
        }));
    }

    private static IEnumerable<TestCaseData> Garbled()
    {
        yield return Case("no In Line", null, Cardinals, Shifts);
        yield return Case("seven In Line", PerRole.All.Take(7).ToArray(), Cardinals, Shifts);
        yield return Case("a seat twice", [.. PerRole.All.Take(7), PartyRole.MainTank], Cardinals, Shifts);
        yield return Case("no such seat", [.. PerRole.All.Take(7), (PartyRole)9], Cardinals, Shifts);
        yield return Case("seven cardinals", PerRole.All, Cardinals.Take(7).ToArray(), Shifts);
        yield return Case("a fifth cardinal", PerRole.All, [4, .. Cardinals.Skip(1)], Shifts);
        yield return Case("a set on one cardinal", PerRole.All, [0, 0, .. Cardinals.Skip(2)], Shifts);
        yield return Case("three shifts", PerRole.All, Cardinals, Shifts.Take(3).ToArray());
        yield return Case("no shift", PerRole.All, Cardinals, [0, .. Shifts.Skip(1)]);
    }

    private static TestCaseData Case(string name, PartyRole[]? inLine, int[]? cardinals, int[]? shifts)
        => new TestCaseData(inLine, cardinals, shifts).SetArgDisplayNames(name);

    [TestCaseSource(nameof(Garbled))]
    public void APeerRefusesAGarbledRoll(PartyRole[]? inLine, int[]? cardinals, int[]? shifts)
        => Assert.That(TopP1ProgramLoopState.FromNetworkReplay(SimParty.Empty, inLine, cardinals, shifts), Is.Null);
}

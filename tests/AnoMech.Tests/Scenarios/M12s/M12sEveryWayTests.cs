using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Tests.M12sPull;

namespace AnoMech.Tests;

// Everything the window lets a host pick, in every region's hands.
public class M12sEveryWayTests
{
    private static IEnumerable<TestCaseData> Ways()
    {
        foreach (var strat in new[] { Na, Eu, Jp })
        {
            foreach (var part in new[] { M12sPart.MortalSlayer, M12sPart.SecondMortalSlayer })
                foreach (var plan in Enum.GetValues<MortalSlayerPlan>()) yield return Way(strat, part, plan, s => s.MortalSlayer = plan);
            foreach (var plan in Enum.GetValues<Act1BusterPlan>()) yield return Way(strat, M12sPart.Act1, plan, s => s.Act1Busters = plan);
            foreach (var plan in Enum.GetValues<HeadsPlan>()) yield return Way(strat, M12sPart.Act3, plan, s => s.Heads = plan);
            foreach (var plan in Enum.GetValues<Replication1Plan>()) yield return Way(strat, M12sPart.Replication1, plan, s => s.Replication1Way = plan);
            foreach (var plan in Enum.GetValues<Replication2Plan>()) yield return Way(strat, M12sPart.Replication2, plan, s => s.Replication2Way = plan);
            foreach (var part in new[] { M12sPart.IdyllicDream, M12sPart.IdyllicTowers })
                foreach (var plan in Enum.GetValues<IdyllicDreamPlan>()) yield return Way(strat, part, plan, s => s.IdyllicDreamWay = plan);
            foreach (var plan in Enum.GetValues<SobatPlan>())
            {
                yield return Way(strat, M12sPart.Replication1, plan, s => s.FirstSobat = plan);
                yield return Way(strat, M12sPart.MutatingCells, plan, s => s.SecondSobat = plan);
                yield return Way(strat, M12sPart.ArcadianHell, plan, s => s.ThirdSobat = plan);
            }
        }
    }

    private static TestCaseData Way(int strat, M12sPart part, Enum plan, Action<M12sSettings> pick)
        => new TestCaseData(strat, part, pick).SetArgDisplayNames($"{strat}", $"{part}", $"{plan.GetType().Name}.{plan}");

    [TestCaseSource(nameof(Ways))]
    public void TheBotsClearIt(int strat, M12sPart part, Action<M12sSettings> pick)
    {
        foreach (var seed in Enumerable.Range(11, 2))
        {
            var run = ScenarioRun.Execute(Fight(part), strat, Seed(seed), new ScenarioRunOptions
            {
                Start = StartAt(part), Settings = s => pick((M12sSettings)s), PacketSpawnFrames = (10, 10),
            });
            Assert.That(run.Passed, run.ToString());
        }
    }
}

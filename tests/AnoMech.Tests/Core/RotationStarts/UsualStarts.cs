using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Every common start the app offers, by the mechanic it is for.
internal static class EveryUsualStart
{
    public static readonly JobId[] Jobs =
    [
        JobId.Paladin, JobId.Warrior, JobId.DarkKnight, JobId.Gunbreaker, JobId.WhiteMage, JobId.Scholar, JobId.Astrologian, JobId.Sage, JobId.Monk, JobId.Dragoon,
        JobId.Ninja, JobId.Samurai, JobId.Reaper, JobId.Viper, JobId.Bard, JobId.Machinist, JobId.Dancer, JobId.BlackMage, JobId.Summoner, JobId.RedMage, JobId.Pictomancer,
    ];

    // The fights with starts of their own: every one of their mechanics has to have them.
    private static readonly string[] Fights = ["The Weapon's Refrain", "The Epic of Alexander", "The Omega Protocol", "Another Sil'dihn Subterrane", "Futures Rewritten", "Dancing Mad", "AAC Heavyweight M4 (Savage)"];

    public static IEnumerable<IScenario> Scenarios => ScenarioCatalog.Create().Scenarios.Where(s => Fights.Contains(s.Phase.Zone.Name));

    // The scenario as picked for each of its mechanics.
    public static IEnumerable<IScenario> Mechanics()
    {
        foreach (var scenario in Scenarios)
        {
            yield return scenario;
            for (var i = 1; i < (scenario.StartPoints?.All.Count ?? 0); i++)
            {
                scenario.StartPoints!.Picked = i;
                yield return scenario;
            }
        }
    }

    private static readonly DataminingGameData Data = new(new FakeRsvFunctions(new SimTimeline()));

    public static IEnumerable<(string Name, RotationStart Start, int Level)> Of(JobId job)
        => from scenario in Mechanics()
           let usual = CommonStarts.Of(scenario, job)
           from card in Enumerable.Range(0, usual?.Starts.Count ?? 0)
           select ($"{CommonStarts.PointOf(scenario)}, card {card + 1}", usual!.Starts[card].Start, (int)(Data.DutyLevel(scenario.Phase.Zone.TerritoryId) ?? 100));
}

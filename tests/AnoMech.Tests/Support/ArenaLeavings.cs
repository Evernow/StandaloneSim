using AnoMech.Scenarios;

namespace AnoMech.Tests;

// The moments of a scenario that between them leave everything it ever does to its arena, for a
// test to stop it at. As few as do it.
internal static class ArenaLeavings
{
    private const float AFrame = 1.5f * ScenarioRun.FrameSeconds;

    // The one that leaves the most comes first.
    public static IReadOnlyList<float> Moments(Type scenario, int seed)
    {
        using var stay = new SoloStay(scenario);
        stay.Start(scenario, seed);
        stay.PlayTo(ScenarioRun.TimeoutSeconds);
        var looks = stay.RunLooks;
        var left = looks.SelectMany(l => l.Look).ToHashSet();
        var moments = new List<float>();
        while (left.Count > 0)
        {
            var (at, look) = looks.MaxBy(l => l.Look.Count(left.Contains));
            left.ExceptWith(look);
            moments.Add(at + AFrame);
        }
        return moments;
    }

    // The scenarios that share its zone, itself included: a player goes from one to the next without leaving it.
    public static IReadOnlyList<Type> SameFight(Type scenario)
    {
        var scenarios = ScenarioCatalog.Create().Scenarios;
        var zone = scenarios.Single(s => s.GetType() == scenario).Phase.Zone;
        return scenarios.Where(s => s.Phase.Zone == zone).Select(s => s.GetType()).ToList();
    }
}

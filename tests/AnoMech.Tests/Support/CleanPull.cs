using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// Where everyone stands at some moments of a pull nobody gets wrong.
internal static class CleanPull
{
    public static IReadOnlyList<IReadOnlyDictionary<PartyRole, Vector2>> At(Type scenario, int strat, int seed, PartyRole player, Action<object>? overrides, params float[] moments)
    {
        var places = moments.Select(_ => new Dictionary<PartyRole, Vector2>()).ToList();
        var run = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player, WriteArtifactsOnFailure = false, StopAt = moments.Max() + 0.5f, Overrides = overrides,
            Probe = p =>
            {
                for (var i = 0; i < moments.Length; i++)
                    if (p.Crossed(moments[i]))
                        foreach (var role in PerRole.All) places[i][role] = p.Member(role)!.Position is var at ? new(at.X, at.Z) : default;
            },
        });
        Assert.That(run.Deaths, Is.Empty, run.ToString);
        return places;
    }
}

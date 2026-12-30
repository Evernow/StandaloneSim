using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// One pull, and where everyone stood in it.
internal sealed class WalkedPull
{
    private readonly List<float> times = [];
    private readonly Dictionary<PartyRole, List<Vector3>> at = PerRole.All.ToDictionary(r => r, _ => new List<Vector3>());

    public required ScenarioRun Run { get; init; }

    public static WalkedPull Play(Type scenario, int strat, int seed, Action<object>? pins = null, float? stopAt = null, PartyRole? player = null, Action<ScenarioProbe>? people = null)
    {
        var (times, at) = (new List<float>(), PerRole.All.ToDictionary(r => r, _ => new List<Vector3>()));
        var run = ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false, StopAt = stopAt, PlayerRole = player ?? (PartyRole)(seed % 8), Overrides = pins,
            Probe = p =>
            {
                people?.Invoke(p);
                times.Add(p.Time);
                foreach (var role in PerRole.All) at[role].Add(p.Member(role)?.Position ?? (at[role].Count > 0 ? at[role][^1] : default));
            },
        });
        var pull = new WalkedPull { Run = run };
        pull.times.AddRange(times);
        foreach (var role in PerRole.All) pull.at[role].AddRange(at[role]);
        return pull;
    }

    public Vector3 At(PartyRole role, float time) => at[role][Frame(time)];

    public Vector3 PartyAt(float time) => PerRole.All.Aggregate(Vector3.Zero, (sum, r) => sum + At(r, time) / 8f);

    public float FromTheParty(PartyRole role, float time) => Vector3.Distance(At(role, time), PartyAt(time));

    public float LeavesAfter(PartyRole role, float time)
    {
        var gone = at[role].FindIndex(Frame(time), where => Vector3.Distance(where, At(role, time)) > 0.1f);
        return gone < 0 ? times[^1] : times[gone];
    }

    // How far apart two pulls are at their most different, up to that moment.
    public float FarthestFrom(WalkedPull other, float upTo)
        => Enumerable.Range(0, Math.Min(Frame(upTo), other.Frame(upTo))).SelectMany(i => PerRole.All.Select(r => Vector3.Distance(at[r][i], other.at[r][i]))).DefaultIfEmpty().Max();

    private int Frame(float time)
    {
        var next = times.BinarySearch(time);
        return Math.Clamp(next < 0 ? ~next : next, 0, times.Count - 1);
    }

    public static float Median(IEnumerable<float> values) => values.Order().ToList() is var sorted ? sorted[sorted.Count / 2] : 0f;
}

internal static class HeldBots
{
    // A bot moved somewhere else walks back; this one stays there until then.
    public static NegativeRun<T> HoldBotAt<T>(this NegativeRun<T> run, float from, float until, PartyRole bot, Vector2 to) where T : IScenario
    {
        for (var time = from; time < until; time += ScenarioRun.FrameSeconds)
            run = run.At(time, p =>
            {
                p.Member(bot)?.StopMoving();
                p.Member(bot)?.SetPosition(new Vector3(to.X, 0f, to.Y));
            });
        return run;
    }
}

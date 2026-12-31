using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.M12s;
using static AnoMech.Tests.NegativeRun;

namespace AnoMech.Tests;

// Pulls of M12S. Times are those of the phase the part is in: seconds from the first The Fixer's or from Arcadia
// Aflame's cast.
internal static class M12sPull
{
    // In AiStrats' order.
    public const int Na = 0, Eu = 1, Jp = 2;

    // The client creates a spawned enemy this many frames late.
    private static readonly (int, int) ArrivesLate = (10, 10);

    // How many seeds each strat clears without anything pinned.
    public static int Seeds => TestContext.Parameters.Get("M12sSeeds", 3);

    // Of a run by its number: seeds in a row make for related rolls.
    public static int Seed(int number)
    {
        var x = unchecked((ulong)number * 0x9E3779B97F4A7C15);
        x = unchecked((x ^ x >> 30) * 0xBF58476D1CE4E5B9);
        x = unchecked((x ^ x >> 27) * 0x94D049BB133111EB);
        return (int)((x ^ x >> 31) & int.MaxValue);
    }

    // On the clock of a run from that start.
    public static float On(float time, M12sPart start)
        => time - M12sSettings.Of(start).Start + (M12sSettings.IsInTheSecondPhase(start) ? M12sState.ArcadiaAflameAfterPull : M12sState.TheFixerAfterPull);

    // The phase a part is of, and that part in its menu.
    public static Type Fight(M12sPart part) => M12sSettings.IsInTheSecondPhase(part) ? typeof(M12sP2LindwurmIIScenario) : typeof(M12sP1LindwurmScenario);
    public static StartPick StartAt(M12sPart part, AfterStart then = AfterStart.Stop) => new(((IStartPoints)new M12sSettings { Part = part }).Picked, then);

    // The host's fight is set to that part, and every guest told.
    public static void HostPicks(TestClient client, M12sPart part, Action<M12sSettings>? pick = null)
    {
        if (!client.IsHost || client.Game.Catalog.Scenarios.Single(s => s.GetType() == Fight(part)) is not { StartPoints: M12sSettings settings } fight || settings.Part == part) return;
        settings.Part = part;
        pick?.Invoke(settings);
        client.Multiplayer.PublishScenarioSettings(fight);
    }

    // The bots get through every one of these alive.
    public static void Clears(int strat, M12sPart start, float until, IEnumerable<Action<RollPins>> cases)
    {
        var failed = new List<string>();
        var seed = 0;
        foreach (var pin in cases)
        {
            var run = ScenarioRun.Execute(Fight(start), strat, Seed(++seed), new ScenarioRunOptions
            {
                Start = StartAt(start), StopAt = On(until, start), Overrides = o => pin((RollPins)o), WriteArtifactsOnFailure = failed.Count == 0,
                PacketSpawnFrames = ArrivesLate,
            });
            if (!run.Passed) failed.Add(run.ToString());
        }
        Assert.That(failed, Is.Empty, $"{failed.Count} of {seed}:{Environment.NewLine}{string.Join(Environment.NewLine, failed.Take(6))}");
    }

    public static void Clears(int strat, M12sPart start, float until) => Clears(strat, start, until, Enumerable.Range(0, Seeds).Select(_ => (Action<RollPins>)(_ => { })));

    public static Vector3 Where(Dictionary<string, string> row) => new(ShownRun.Number(row, "x") - 100f, 0f, ShownRun.Number(row, "z") - 100f);

    // How many of these leaps there were, each of whoever leaps with their face to the place.
    public static int LookWhereTheyLeap(ShownRun shown, params uint[] leaps)
    {
        var all = leaps.SelectMany(leap => shown.Of("ability", leap)).ToList();
        foreach (var leap in all)
        {
            var to = leap["ae_pos"].Split(',').Select(v => float.Parse(v, CultureInfo.InvariantCulture)).ToArray();
            var way = new Vector3(to[0] - 100f, 0f, to[2] - 100f) - Where(leap);
            if (way.Length() < 0.1f) continue;
            var looks = ShownRun.Number(leap, "rot");
            var off = MathF.IEEERemainder(looks - MathF.Atan2(way.X, way.Z), MathF.Tau);
            Assert.That(off, Is.EqualTo(0f).Within(0.03f), $"{leap["name"]} at {ShownRun.Time(leap):F1}s from {Where(leap)} by {way}, looking {looks:F2}");
        }
        return all.Count;
    }

    // One seat played wrong from that start; times on it are the run's, so go through On.
    public static NegativeRun<M12sScenario> From(M12sPart start, PartyRole player, Action<RollPins> pin)
        => Negative<M12sScenario>(Fight(start), player).Overrides<RollPins>(pin).From(StartAt(start));
}

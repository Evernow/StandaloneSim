using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

// The usual starts of a job at a mechanic, most common first, out of `Players` clears.
public sealed record UsualStarts(int Players, IReadOnlyList<CommonStart> Starts)
{
    // A mechanic the fight is pulled with has no starts but a fresh pull: when the party opens with its raid buffs.
    public IReadOnlyDictionary<uint, float>? AtPull { get; init; }

    // Fewer players than wanted ever cleared it with this job.
    public bool AllThereAre { get; init; }
}

// Where real players' rotations stand at each mechanic (Data, one file a fight).
public static class CommonStarts
{
    private static readonly Dictionary<string, Dictionary<string, Dictionary<string, UsualStarts>>?> fights = [];

    // The mechanic a run of the scenario begins at: its own name, or the picked part's. A whole phase goes by
    // the part it opens with, if that is one of them.
    public static string PointOf(IScenario scenario)
    {
        if (scenario.StartPoints is not { } points) return scenario.Name;
        var start = points.Picked > 0 ? points.Start : points.All.Skip(1).FirstOrDefault(s => s.Start == points.Start.Start) ?? points.Start;
        return $"{scenario.Name}: {start.Label}";
    }

    // What everyone is synced to there.
    public static int LevelOf(IScenario scenario) => Natives.Data.DutyLevel(scenario.Phase.Zone.TerritoryId) ?? JobSheets.Full;

    // Null for a fight, mechanic or job nobody has looked at.
    public static UsualStarts? Of(IScenario scenario, JobId job)
        => Fight(scenario.Phase.Zone.Name)?.GetValueOrDefault(PointOf(scenario))?.GetValueOrDefault(job.ToString());

    private static Dictionary<string, Dictionary<string, UsualStarts>>? Fight(string zone)
    {
        if (fights.TryGetValue(zone, out var known)) return known;
        using var stream = typeof(CommonStarts).Assembly.GetManifestResourceStream($"AnoMech.RotationStarts.{zone}.json");
        return fights[zone] = stream is null ? null : Read(stream);
    }

    private static Dictionary<string, Dictionary<string, UsualStarts>> Read(Stream stream)
    {
        using var json = JsonDocument.Parse(stream);
        return json.RootElement.EnumerateObject().ToDictionary(point => point.Name, point => point.Value.EnumerateObject().ToDictionary(job => job.Name, job =>
            new UsualStarts(job.Value.GetProperty("players").GetInt32(), job.Value.GetProperty("starts").EnumerateArray().Select(StartOf).ToList())
            {
                AtPull = job.Value.TryGetProperty("pull", out var pull) ? Times(pull) : null,
                AllThereAre = job.Value.TryGetProperty("all", out _),
            }));
    }

    private static CommonStart StartOf(JsonElement start) => new(start.GetProperty("share").GetSingle(), new RotationStart
    {
        Gauge = start.GetProperty("gauge").GetBytesFromBase64(),
        Own = Held(start.GetProperty("own")),
        OnBoss = Held(start.GetProperty("boss")),
        Recasts = Times(start.GetProperty("recasts")),
        PartyTimes = Times(start.GetProperty("party")),
        Combo = start.TryGetProperty("combo", out var combo) ? combo[0].GetUInt32() : 0,
        ComboSeconds = start.TryGetProperty("combo", out combo) ? combo[1].GetSingle() : 0f,
        Mp = start.GetProperty("mp").GetInt32(),
    });

    private static List<HeldStatus> Held(JsonElement statuses)
        => statuses.EnumerateArray().Select(s => new HeldStatus(s[0].GetUInt16(), s[1].GetSingle(), s[2].GetInt32())).ToList();

    private static Dictionary<uint, float> Times(JsonElement times)
        => times.EnumerateObject().ToDictionary(t => uint.Parse(t.Name), t => t.Value.GetSingle());
}

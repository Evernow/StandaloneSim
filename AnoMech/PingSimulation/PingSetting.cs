using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Core.Ping;

namespace AnoMech.PingSimulation;

// The player's ping simulation: off unless they switch it on, which measures their ping to every
// region and picks the closest.
internal sealed class PingSetting(Configuration configuration, IPingProbe probe, TimeProvider? time = null) : IDisposable
{
    public const string Custom = "custom";

    private CancellationTokenSource? cancel;
    private PingMeasurement? running;

    public bool Enabled => configuration.SimulatePing;
    public string Choice => configuration.SimulatedPingSource;
    public int CustomMs => configuration.CustomPingMs;
    public PingMeasurement? Measuring => running;
    public bool Measured { get; private set; }
    private HashSet<string> silent = [];

    public int? Ms => Choice == Custom ? CustomMs : configuration.MeasuredPings.TryGetValue(Choice, out var ms) ? ms : null;

    // Null while off, and until there is a ping to go by.
    public PingTiming? Timing => Enabled && Ms is { } ms ? PingTiming.Of(ms) : null;

    public int? Of(ServerRegion region)
        => running is { } now ? now.Average(region) : configuration.MeasuredPings.TryGetValue(region.Key, out var ms) ? ms : null;

    // It didn't answer when last asked: what is known of it is older.
    public bool Silent(ServerRegion region) => running is null && silent.Contains(region.Key);

    public void Enable(bool on)
    {
        configuration.SimulatePing = on;
        configuration.Save();
        if (on) Measure();
        else Cancel();
    }

    public void Choose(string source)
    {
        configuration.SimulatedPingSource = source;
        configuration.Save();
    }

    public void SetCustom(int ms)
    {
        configuration.CustomPingMs = Math.Clamp(ms, 0, PingTiming.MaxMs);
        configuration.Save();
    }

    public void Measure()
    {
        if (!Enabled || running != null) return;
        cancel = new CancellationTokenSource();
        var measurement = running = PingMeasurement.Start(probe, cancel.Token, time);
        _ = measurement.Done.ContinueWith(done => Plugin.Framework.Run(() => Finish(measurement, done.Exception)),
            TaskContinuationOptions.ExecuteSynchronously | TaskContinuationOptions.NotOnCanceled);
    }

    private void Finish(PingMeasurement measurement, Exception? error)
    {
        // Switched off, or started afresh, since.
        if (running != measurement) return;
        Cancel();
        if (error != null) DiagnosticLog.Warn($"[Ping] Measuring failed: {error.GetBaseException()}");
        Measured = true;
        var seen = ServerRegion.All.Select(r => (r.Key, Ms: measurement.Average(r))).ToArray();
        DiagnosticLog.Info($"[Ping] Measured {string.Join(", ", seen.Select(s => $"{s.Key} {s.Ms?.ToString() ?? "no answer"}"))}.");
        silent = seen.Where(s => s.Ms == null).Select(s => s.Key).ToHashSet();
        var known = new Dictionary<string, int>(configuration.MeasuredPings);
        foreach (var (key, ms) in seen)
            if (ms is { } answered) known[key] = answered;
        configuration.MeasuredPings = known;
        // Only a first pick is made for the player; theirs stays theirs, even when it didn't answer.
        if (Choice == "" && configuration.MeasuredPings.Count > 0)
            configuration.SimulatedPingSource = configuration.MeasuredPings.MinBy(p => p.Value).Key;
        configuration.Save();
    }

    // Off means nothing more is sent.
    private void Cancel()
    {
        running = null;
        cancel?.Cancel();
        cancel = null;
    }

    public void Dispose() => Cancel();
}

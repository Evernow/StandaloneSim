using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace AnoMech.PingSimulation;

// Pings every region at once for a few seconds and averages what came back.
internal sealed class PingMeasurement
{
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Every = TimeSpan.FromMilliseconds(500);

    private readonly object gate = new();
    private readonly Dictionary<string, List<double>> samples = ServerRegion.All.ToDictionary(r => r.Key, _ => new List<double>());
    private readonly TimeProvider time;
    private readonly long startedAt;

    private PingMeasurement(TimeProvider time)
    {
        this.time = time;
        startedAt = time.GetTimestamp();
    }

    public Task Done { get; private set; } = Task.CompletedTask;

    public float Progress => Done.IsCompleted ? 1f : (float)Math.Clamp(time.GetElapsedTime(startedAt) / Length, 0, 1);

    public static PingMeasurement Start(IPingProbe probe, CancellationToken cancel, TimeProvider? time = null)
    {
        var measurement = new PingMeasurement(time ?? TimeProvider.System);
        measurement.Done = Task.WhenAll(ServerRegion.All.Select(r => measurement.Sample(probe, r, cancel)));
        return measurement;
    }

    // The average so far, in whole milliseconds; null while a region hasn't answered.
    public int? Average(ServerRegion region)
    {
        lock (gate) return samples[region.Key] is { Count: > 0 } seen ? (int)Math.Round(seen.Average()) : null;
    }

    private async Task Sample(IPingProbe probe, ServerRegion region, CancellationToken cancel)
    {
        for (var next = TimeSpan.Zero; next < Length;)
        {
            var wait = next - time.GetElapsedTime(startedAt);
            if (wait > TimeSpan.Zero) await Task.Delay(wait, time, cancel).ConfigureAwait(false);
            if (await probe.Once(region.Host, cancel).ConfigureAwait(false) is { } ms)
                lock (gate) samples[region.Key].Add(ms);
            // A slow answer skips turns rather than sending the missed ones in a burst.
            var elapsed = time.GetElapsedTime(startedAt);
            next = next + Every > elapsed ? next + Every : elapsed;
        }
        var left = Length - time.GetElapsedTime(startedAt);
        if (left > TimeSpan.Zero) await Task.Delay(left, time, cancel).ConfigureAwait(false);
    }
}

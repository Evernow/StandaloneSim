using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.Network;

namespace AnoMech.Relay;

// Takes the feedback players send from a plugin, for whoever the operator named for that plugin.
// The logs go from the socket to the disk unread; only the report beside them is parsed.
internal sealed class RelayFeedback
{
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan UploadTimeout = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan Hour = TimeSpan.FromHours(1), Day = TimeSpan.FromDays(1);

    private readonly RelayFeedbackOptions options;
    private readonly IRelayLog log;
    private readonly TimeProvider time;
    private readonly FeedbackMailer? mailer;

    private readonly object gate = new();
    private readonly Dictionary<IPAddress, Queue<(DateTimeOffset At, long Bytes)>> sentBy = new();
    private readonly HashSet<IPAddress> limitLogged = [];
    private int uploads;

    public RelayFeedback(RelayFeedbackOptions options, IRelayLog log, TimeProvider time, Func<long>? freeBytes = null, TimeSpan[]? retryMailAfter = null)
    {
        this.options = options;
        this.log = log;
        this.time = time;
        Store = new FeedbackStore(options, log, freeBytes);
        if (options.Mail is { } mail)
            mailer = retryMailAfter is null ? new FeedbackMailer(mail, Store, log, time) : new FeedbackMailer(mail, Store, log, time) { RetryAfter = retryMailAfter };
    }

    public FeedbackStore Store { get; }

    public Task RunAsync(CancellationToken token)
    {
        log.Info($"[feedback] taking feedback into {Store.Root}: {Store.Reports} reports, {Store.StoredBytes / (1024 * 1024)} MB there now, "
                 + $"up to {options.MaxStoredGB:0.##} GB with {options.KeepFreeGB:0.##} GB of the disk left free. "
                 + (options.Mail is { } mail ? $"Mailed through {mail.Server}:{mail.Port} for {string.Join(", ", mail.To.Keys)}." : "Nobody is mailed about them."));
        return mailer?.RunAsync(token) ?? Task.CompletedTask;
    }

    // The request is one the relay would let in; `key` is the address its limits are counted by.
    public async Task ServeAsync(Stream stream, RelayHttpRequest request, IPAddress key, CancellationToken token)
    {
        if (request.Method != "POST" || request.Header("Transfer-Encoding") != null
            || !long.TryParse(request.Header("Content-Length"), out var length)
            || !int.TryParse(request.Header(FeedbackWire.ReportLengthHeader), out var reportLength)
            || reportLength is < 2 or > FeedbackWire.MaxReportJsonBytes || length < reportLength)
        {
            await RefuseAsync(stream, 400, $"Feedback is a POST with a Content-Length and {FeedbackWire.ReportLengthHeader}.", token);
            return;
        }
        var logBytes = length - reportLength;
        if (logBytes > options.MaxReportBytes)
        {
            log.Warn($"[feedback] [LIMIT] refused {logBytes / 1024} KB of logs: over the {options.MaxReportMB:0.##} MB a report may have.");
            await RefuseAsync(stream, 413, $"The logs can be {options.MaxReportBytes} bytes at most.", token);
            return;
        }
        if (!Admit(key, length))
        {
            await RefuseAsync(stream, 429, "That's a lot of feedback from one address. Try again later.", token);
            return;
        }
        if (!Store.HasRoomFor(length))
        {
            log.Warn($"[feedback] [LIMIT] refused a report of {length / 1024} KB: the disk has no room for it with {options.KeepFreeGB:0.##} GB left free.");
            await RefuseAsync(stream, 507, "There's no room for feedback right now.", token);
            return;
        }
        if (Interlocked.Increment(ref uploads) > options.MaxUploadsAtOnce)
        {
            Interlocked.Decrement(ref uploads);
            log.Warn($"[feedback] [LIMIT] refused a report: {options.MaxUploadsAtOnce} are arriving already.");
            await RefuseAsync(stream, 503, "Too much feedback is arriving at once. Try again in a minute.", token);
            return;
        }
        try
        {
            await ReceiveAsync(stream, request, reportLength, logBytes, token);
        }
        finally
        {
            Interlocked.Decrement(ref uploads);
        }
    }

    private async Task ReceiveAsync(Stream stream, RelayHttpRequest request, int reportLength, long logBytes, CancellationToken token)
    {
        using var deadline = new CancellationTokenSource(UploadTimeout, time);
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(token, deadline.Token);
        if (string.Equals(request.Header("Expect"), "100-continue", StringComparison.OrdinalIgnoreCase))
            await RelayHttp.WriteContinueAsync(stream, limit.Token);

        string? receiving = null, id = null;
        var body = new Body(stream, request.Buffered, time);
        try
        {
            var json = new byte[reportLength];
            await body.ReadExactlyAsync(json, limit.Token);
            FeedbackReport report;
            try
            {
                report = FeedbackWire.Parse(json);
            }
            catch (InvalidDataException e)
            {
                log.Detail($"[feedback] refused a report: {e.Message}");
                await RefuseAsync(stream, 400, $"Not a report: {e.Message}", token);
                return;
            }

            receiving = Store.Receive();
            if (logBytes > 0)
                await using (var file = new FileStream(Store.LogsIn(receiving), FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await body.CopyToAsync(file, logBytes, limit.Token);

            var route = options.Mail?.RouteFor(report.Plugin);
            var (name, feedback) = Store.Keep(receiving, report, logBytes, time.GetUtcNow().UtcDateTime, unsent: route != null);
            receiving = null;
            log.Info($"[feedback] {name}: {report.Kind ?? "feedback"} from {report.Plugin} {report.Version}, {logBytes / 1024} KB of logs"
                     + (options.Mail != null && route == null ? ". Nobody is set to be mailed about this plugin." : "."));
            if (route != null) mailer!.Add(name, route);
            id = feedback.Id;
        }
        catch (EndOfStreamException)
        {
            log.Info($"[feedback] a report was cut off after {body.Taken / 1024} of {(reportLength + logBytes) / 1024} KB; dropped.");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            log.Info($"[feedback] a report stalled after {body.Taken / 1024} of {(reportLength + logBytes) / 1024} KB; dropped.");
            await RefuseAsync(stream, 408, "The report took too long to arrive.", token);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            log.Warn($"[feedback] a report couldn't be stored: {e.Message}");
            await RefuseAsync(stream, 507, "The report couldn't be stored.", token);
        }
        finally
        {
            if (receiving != null) Store.Drop(receiving);
        }
        if (id != null) await RelayHttp.WriteJsonAsync(stream, JsonSerializer.Serialize(new { id }, FeedbackWire.Json), token);
    }

    private bool Admit(IPAddress key, long bytes)
    {
        lock (gate)
        {
            var now = time.GetUtcNow();
            foreach (var (address, sent) in sentBy.ToList())
            {
                while (sent.Count > 0 && now - sent.Peek().At >= Day) sent.Dequeue();
                if (sent.Count == 0) sentBy.Remove(address);
            }
            if (!sentBy.TryGetValue(key, out var mine)) sentBy[key] = mine = new Queue<(DateTimeOffset, long)>();
            var thisHour = mine.Count(report => now - report.At < Hour);
            var today = mine.Sum(report => report.Bytes);
            if (thisHour < options.MaxReportsPerHour && today + bytes <= options.MaxBytesPerDay + FeedbackWire.MaxReportJsonBytes)
            {
                mine.Enqueue((now, bytes));
                limitLogged.Remove(key);
                return true;
            }
            var line = $"[feedback] [LIMIT] refused a report: its address sent {thisHour} in the last hour (at most {options.MaxReportsPerHour}), "
                       + $"{today / (1024 * 1024)} MB in the last day (at most {options.MaxMBPerDay:0.##}).";
            if (limitLogged.Add(key)) log.Warn(line);
            else log.Detail(line);
            return false;
        }
    }

    // Closing on unread bytes resets the connection, and the answer with it, so some of what a
    // client is already sending is read first.
    private static async Task RefuseAsync(Stream stream, int status, string why, CancellationToken token)
    {
        const int most = 256 * 1024;
        await RelayHttp.WriteTextAsync(stream, status, why, token);
        using var brief = CancellationTokenSource.CreateLinkedTokenSource(token);
        brief.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            var ignored = new byte[16 * 1024];
            for (var read = 0; read < most;)
            {
                var got = await stream.ReadAsync(ignored, brief.Token);
                if (got == 0) return;
                read += got;
            }
        }
        catch (Exception e) when (e is OperationCanceledException or IOException) { }
    }

    // A request's body from where its headers ended. Each read may take StallTimeout.
    private sealed class Body(Stream stream, byte[] buffered, TimeProvider time)
    {
        private int bufferedTaken;

        public long Taken { get; private set; }

        public async Task ReadExactlyAsync(Memory<byte> into, CancellationToken token)
        {
            while (into.Length > 0) into = into[await ReadAsync(into, token)..];
        }

        public async Task CopyToAsync(Stream to, long bytes, CancellationToken token)
        {
            var chunk = new byte[64 * 1024];
            while (bytes > 0)
            {
                var read = await ReadAsync(chunk.AsMemory(0, (int)Math.Min(chunk.Length, bytes)), token);
                await to.WriteAsync(chunk.AsMemory(0, read), token);
                bytes -= read;
            }
        }

        private async Task<int> ReadAsync(Memory<byte> into, CancellationToken token)
        {
            var read = Math.Min(into.Length, buffered.Length - bufferedTaken);
            if (read > 0)
            {
                buffered.AsMemory(bufferedTaken, read).CopyTo(into);
                bufferedTaken += read;
            }
            else
            {
                using var stall = new CancellationTokenSource(StallTimeout, time);
                using var either = CancellationTokenSource.CreateLinkedTokenSource(token, stall.Token);
                try { read = await stream.ReadAsync(into, either.Token); }
                catch (IOException) { read = 0; }
                if (read == 0) throw new EndOfStreamException();
            }
            Taken += read;
            return read;
        }
    }
}

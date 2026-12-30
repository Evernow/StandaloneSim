using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.Core;
using AnoMech.Multiplayer;
using AnoMech.Network;

namespace AnoMech.Feedback;

internal enum FeedbackState { Idle, Packing, Sending, Sent, Failed }

// Sends one report at a time to the relay at `relayUrl`, with the logs in one file. All of it runs
// off the frame; what a window shows of it can be read at any time.
internal sealed class FeedbackSender(string relayUrl) : IDisposable
{
    private static readonly HttpClient Http = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false, UseCookies = false, ConnectTimeout = TimeSpan.FromSeconds(15), Expect100ContinueTimeout = TimeSpan.FromSeconds(10),
    }) { Timeout = Timeout.InfiniteTimeSpan };

    // Without a byte sent or answered for this long, the connection counts as gone.
    private static readonly TimeSpan StallTimeout = TimeSpan.FromSeconds(60);

    private CancellationTokenSource? sending;
    private volatile FeedbackState state;
    private volatile string failure = "";
    private volatile string? reportNumber;
    private volatile string? savedCopy;
    private long sentBytes, totalBytes = 1;

    public FeedbackState State => state;
    public bool Busy => state is FeedbackState.Packing or FeedbackState.Sending;
    // Why it wasn't sent, for the player.
    public string Failure => failure;
    // What the last one sent was stored under; null when the server didn't say.
    public string? ReportNumber => reportNumber;
    // A ZIP of what wasn't sent, for the player to pass on; null when it couldn't be written either.
    public string? SavedCopy => savedCopy;
    public float Progress => Math.Clamp((float)Interlocked.Read(ref sentBytes) / Interlocked.Read(ref totalBytes), 0f, 1f);

    // logs: null to send none, else those written in the last `logSpan`. What can't be sent is left
    // in the folder `keepIn`.
    public void Send(FeedbackReport report, LogSources? logs, TimeSpan logSpan, string keepIn)
    {
        if (Busy) return;
        sending?.Dispose();
        sending = new CancellationTokenSource();
        state = FeedbackState.Packing;
        // The relay takes no longer ones, and a run with a lot pinned has them.
        report = report with { Details = report.Details?.ToDictionary(d => d.Key, d => d.Value.Length <= FeedbackWire.MaxDetailLength ? d.Value : d.Value[..FeedbackWire.MaxDetailLength]) };
        var token = sending.Token;
        Task.Run(() => SendAsync(report, logs, logSpan, keepIn, token), CancellationToken.None);
    }

    // Back to the form, whatever became of the last one.
    public void Reset()
    {
        if (!Busy) state = FeedbackState.Idle;
    }

    public void Cancel() => sending?.Cancel();

    public void Dispose() => Cancel();

    private sealed class NotSentException(string why) : Exception(why);

    private async Task SendAsync(FeedbackReport report, LogSources? logs, TimeSpan logSpan, string keepIn, CancellationToken token)
    {
        try
        {
            await TrySendAsync(report, logs, logSpan, token).ConfigureAwait(false);
            DropSavedCopy();
            state = FeedbackState.Sent;
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            DiagnosticLog.Warn($"[Feedback] Not sent: {(e is NotSentException ? e.Message : e)}");
            failure = e is NotSentException ? e.Message : "Something went wrong while sending.";
            state = FeedbackState.Packing;
            SaveCopy(report, logs, logSpan, keepIn, token);
            if (token.IsCancellationRequested) CalledOff();
            else state = FeedbackState.Failed;
        }
        catch (Exception)
        {
            CalledOff();
        }
    }

    private void CalledOff()
    {
        DiagnosticLog.Info("[Feedback] Sending was called off.");
        state = FeedbackState.Idle;
    }

    private async Task TrySendAsync(FeedbackReport report, LogSources? logs, TimeSpan logSpan, CancellationToken token)
    {
        var info = await FetchInfoAsync(token).ConfigureAwait(false) ?? throw new NotSentException("The feedback server can't be reached right now.");
        if (info.Feedback is not { } taken) throw new NotSentException("The server isn't taking feedback right now.");
        using var packed = logs == null ? new MemoryStream() : Pack(ref report, logs, logSpan, taken.MaxLogBytes, token);
        var id = await UploadAsync(JsonSerializer.SerializeToUtf8Bytes(report, FeedbackWire.Json), packed, info.Encrypted, token).ConfigureAwait(false);
        DiagnosticLog.Info($"[Feedback] Sent as {id ?? "?"}, with {packed.Length / 1024} KB of logs.");
        reportNumber = id;
    }

    // One at a time: of a report tried again, only the last.
    private void SaveCopy(FeedbackReport report, LogSources? logs, TimeSpan logSpan, string keepIn, CancellationToken token)
    {
        DropSavedCopy();
        var now = DateTime.Now;
        // Without spaces, which some Wine versions lose on the way to Linux's file manager.
        var path = Path.Combine(keepIn, $"{report.Plugin}-feedback-{now:yyyy-MM-dd-HH-mm-ss}.zip");
        try
        {
            Directory.CreateDirectory(keepIn);
            DiagnosticLog.Flush();
            using (var zip = new FileStream(path, FileMode.Create))
                RecentLogs.Zip(zip, logs, now - logSpan, InWords(logs == null ? report : Covering(report, now - logSpan, now)), token);
            savedCopy = path;
            DiagnosticLog.Info($"[Feedback] Saved as {Path.GetFileName(path)} instead.");
        }
        catch (Exception e)
        {
            if (!token.IsCancellationRequested) DiagnosticLog.Warn($"[Feedback] It couldn't be saved either: {e}");
            Delete(path);
        }
    }

    private void DropSavedCopy()
    {
        if (savedCopy is { } old) Delete(old);
        savedCopy = null;
    }

    private static void Delete(string path)
    {
        try { File.Delete(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    private static FeedbackReport Covering(FeedbackReport report, DateTime since, DateTime now)
        => report with { Details = new Dictionary<string, string>(report.Details ?? []) { ["Logs"] = $"{since:yyyy-MM-dd HH:mm:ss} to {now:yyyy-MM-dd HH:mm:ss}, UTC{now:zzz}" } };

    // Null, too, when it doesn't answer in time.
    private async Task<RelayInfo?> FetchInfoAsync(CancellationToken token)
    {
        try { return await RelayClient.FetchInfoAsync(relayUrl, token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (!token.IsCancellationRequested) { return null; }
    }

    // A file that deletes itself once closed. Over what the relay takes, the logs cover less time.
    private static Stream Pack(ref FeedbackReport report, LogSources logs, TimeSpan logSpan, long maxBytes, CancellationToken token)
    {
        DiagnosticLog.Flush();
        var now = DateTime.Now;
        for (var span = logSpan; span >= TimeSpan.FromMinutes(1); span /= 2)
        {
            var since = now - span;
            var covering = Covering(report, since, now);
            var packed = RecentLogs.TempFile();
            try
            {
                RecentLogs.Pack(packed, logs, since, InWords(covering), token);
            }
            catch
            {
                packed.Dispose();
                throw;
            }
            if (packed.Length <= maxBytes)
            {
                report = covering;
                packed.Position = 0;
                return packed;
            }
            DiagnosticLog.Warn($"[Feedback] The logs of the last {span.TotalMinutes:0.#} minutes are {packed.Length / 1024} KB, and the server takes {maxBytes / 1024} KB; trying half as long.");
            packed.Dispose();
        }
        throw new NotSentException("The logs are too large to send. Try it without them.");
    }

    // The report itself, for whoever opens the logs on their own.
    private static string InWords(FeedbackReport report)
    {
        var words = new StringBuilder($"{report.Plugin} {report.Version}, {report.Kind}\r\n\r\n{report.Description?.ReplaceLineEndings("\r\n")}\r\n\r\n");
        foreach (var (name, value) in report.Details ?? []) words.Append($"{name}: {value}\r\n");
        return words.ToString();
    }

    private async Task<string?> UploadAsync(byte[] report, Stream packed, bool encrypted, CancellationToken token)
    {
        Interlocked.Exchange(ref sentBytes, 0);
        Interlocked.Exchange(ref totalBytes, report.Length + packed.Length);
        state = FeedbackState.Sending;
        using var alive = CancellationTokenSource.CreateLinkedTokenSource(token);
        alive.CancelAfter(StallTimeout);
        var uri = RelayClient.ResolveHttpUris(relayUrl, FeedbackWire.Path).First(candidate => candidate.Scheme == Uri.UriSchemeHttps == encrypted);
        using var request = new HttpRequestMessage(HttpMethod.Post, uri);
        request.Content = new Body(report, packed, sent =>
        {
            Interlocked.Add(ref sentBytes, sent);
            alive.CancelAfter(StallTimeout);
        });
        request.Headers.Add(FeedbackWire.ReportLengthHeader, report.Length.ToString());
        // So a refusal arrives before the logs are sent for nothing.
        request.Headers.ExpectContinue = true;
        try
        {
            using var response = await Http.SendAsync(request, alive.Token).ConfigureAwait(false);
            var answer = await response.Content.ReadAsStringAsync(alive.Token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode) return IdIn(answer);
            DiagnosticLog.Warn($"[Feedback] The server answered {(int)response.StatusCode}: {NetGuard.Clean(answer)}");
            throw new NotSentException(response.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => "A lot of feedback came from your address already. Try again in an hour.",
                HttpStatusCode.RequestEntityTooLarge => "The logs are too large to send. Try it without them.",
                HttpStatusCode.InsufficientStorage or HttpStatusCode.ServiceUnavailable => "The server can't take feedback right now. Try again later.",
                _ => $"The server didn't accept it ({(int)response.StatusCode}).",
            });
        }
        catch (Exception e) when (!token.IsCancellationRequested && e is HttpRequestException or IOException or OperationCanceledException)
        {
            DiagnosticLog.Warn($"[Feedback] The upload broke off after {Interlocked.Read(ref sentBytes) / 1024} KB: {e.Message}");
            throw new NotSentException("The connection to the server was lost.");
        }
    }

    private static string? IdIn(string answer)
    {
        try { return JsonDocument.Parse(answer).RootElement.GetProperty("id").GetString() is { Length: > 0 and <= 16 } id && id.All(char.IsAsciiLetterOrDigit) ? id : null; }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }

    private sealed class Body(byte[] report, Stream packed, Action<int> sent) : HttpContent
    {
        protected override bool TryComputeLength(out long length)
        {
            length = report.Length + packed.Length;
            return true;
        }

        protected override Task SerializeToStreamAsync(Stream stream, TransportContext? context) => SerializeToStreamAsync(stream, context, CancellationToken.None);

        protected override async Task SerializeToStreamAsync(Stream stream, TransportContext? context, CancellationToken token)
        {
            await stream.WriteAsync(report, token).ConfigureAwait(false);
            sent(report.Length);
            var chunk = new byte[32 * 1024];
            for (int read; (read = await packed.ReadAsync(chunk, token).ConfigureAwait(false)) > 0; sent(read))
                await stream.WriteAsync(chunk.AsMemory(0, read), token).ConfigureAwait(false);
        }
    }
}

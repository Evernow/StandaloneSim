using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Mail;
using System.Net.Mime;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using AnoMech.Network;

namespace AnoMech.Relay;

// Tells the operator's own list about reports, one after another. What hasn't gone out is marked
// in the store, so a mail server that is down, or a restart, only delays it.
internal sealed class FeedbackMailer(RelayMailOptions options, FeedbackStore store, IRelayLog log, TimeProvider time)
{
    private static readonly TimeSpan Window = TimeSpan.FromHours(1);
    private static readonly TimeSpan SendTimeout = TimeSpan.FromMinutes(5);
    // Above this many waiting for the same people, they go out as one mail without the logs.
    private const int MailedOneByOne = 5;
    private const int MostInOneMail = 50;
    private const int SubjectTextLength = 60;

    // Waits after failures in a row, the last one from then on.
    internal TimeSpan[] RetryAfter { get; init; } =
        [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)];

    private readonly object gate = new();
    private readonly List<(string Name, string Route)> waiting = [];
    private readonly Dictionary<string, Queue<DateTimeOffset>> sentTo = new();
    private readonly HashSet<string> heldBack = [];
    private readonly SemaphoreSlim added = new(0);
    private int failures;
    private TimeSpan NextTry => RetryAfter[Math.Min(failures, RetryAfter.Length) - 1];

    public void Add(string name, string route)
    {
        lock (gate) waiting.Add((name, route));
        added.Release();
    }

    public async Task RunAsync(CancellationToken token)
    {
        foreach (var name in store.Unsent())
            if (store.Read(name) is { } feedback && options.RouteFor(feedback.Report.Plugin) is { } route) Add(name, route);
        try
        {
            while (true)
            {
                var (batch, route, wait) = Next();
                if (batch.Count > 0)
                {
                    if (!await SendAsync(batch, route, token)) await Task.Delay(NextTry, time, token);
                    continue;
                }
                if (wait is not { } pause) await added.WaitAsync(token);
                else
                {
                    using var early = CancellationTokenSource.CreateLinkedTokenSource(token);
                    await Task.WhenAny(Task.Delay(pause, time, early.Token), added.WaitAsync(early.Token));
                    early.Cancel();
                    token.ThrowIfCancellationRequested();
                }
            }
        }
        catch (OperationCanceledException) { }
    }

    // What to mail now, or how long until something may be; no wait means nothing is waiting.
    private (List<string> Batch, string Route, TimeSpan? Wait) Next()
    {
        lock (gate)
        {
            var now = time.GetUtcNow();
            TimeSpan? wait = null;
            foreach (var group in waiting.GroupBy(report => report.Route))
            {
                if (!sentTo.TryGetValue(group.Key, out var sent)) sentTo[group.Key] = sent = new Queue<DateTimeOffset>();
                while (sent.Count > 0 && now - sent.Peek() >= Window) sent.Dequeue();
                if (sent.Count >= options.MaxMailsPerHour)
                {
                    var until = sent.Peek() + Window - now;
                    if (wait is null || until < wait) wait = until;
                    if (heldBack.Add(group.Key))
                        log.Warn($"[feedback] [LIMIT] {options.MaxMailsPerHour} mails an hour reached for \"{group.Key}\": its reports are kept, and mailed together in {until.TotalMinutes:F0} minutes.");
                    continue;
                }
                heldBack.Remove(group.Key);
                var names = group.Select(report => report.Name).ToList();
                return (names.Count > MailedOneByOne ? names : names[..1], group.Key, null);
            }
            return ([], "", wait);
        }
    }

    private async Task<bool> SendAsync(List<string> names, string route, CancellationToken token)
    {
        var reports = names.Select(name => (Name: name, Feedback: store.Read(name))).Where(report => report.Feedback != null)
            .Select(report => (report.Name, Feedback: report.Feedback!)).ToList();
        if (reports.Count == 0)
        {
            Done(names);
            return true;
        }
        var what = names.Count == 1 ? names[0] : $"{names.Count} reports";
        try
        {
            if (reports.Count > 1) await SendAsync(options, Together(reports), route, log, token);
            else await SendWithLogsAsync(reports[0].Name, reports[0].Feedback, route, token);
        }
        catch (Exception e) when (!token.IsCancellationRequested)
        {
            failures++;
            // To the back, so one report the server won't have doesn't hold up the others.
            lock (gate)
            {
                waiting.RemoveAll(report => names.Contains(report.Name));
                waiting.AddRange(names.Select(name => (name, route)));
            }
            log.Warn($"[feedback] the mail about {what} couldn't be sent (next try in {NextTry.TotalMinutes:F0} minutes): {Reason(e)}");
            return false;
        }
        failures = 0;
        lock (gate) sentTo[route].Enqueue(time.GetUtcNow());
        foreach (var name in names) store.MarkSent(name);
        Done(names);
        log.Info($"[feedback] mailed {what} to the {options.To[route].Length} address(es) under \"{route}\".");
        return true;
    }

    private void Done(List<string> names)
    {
        lock (gate) waiting.RemoveAll(report => names.Contains(report.Name));
    }

    private async Task SendWithLogsAsync(string name, StoredFeedback feedback, string route, CancellationToken token)
    {
        var logs = store.LogsOf(name);
        if (logs != null && feedback.LogBytes <= options.MaxAttachmentBytes)
        {
            using var mail = Alone(feedback, $"Logs: attached ({Size(feedback.LogBytes)}).");
            mail.Attachments.Add(new Attachment(logs, new ContentType(MediaTypeNames.Application.Octet) { Name = $"{FileName(feedback.Report.Plugin)}-{feedback.Id}.tar.br" }));
            try
            {
                await SendAsync(options, mail, route, log, token);
                return;
            }
            // Refused as it is, by a server that answers: most likely for the attachment.
            catch (SmtpException e) when (e.StatusCode is SmtpStatusCode.ExceededStorageAllocation or SmtpStatusCode.TransactionFailed or SmtpStatusCode.MailboxUnavailable)
            {
                log.Warn($"[feedback] {name}: the mail server refused the mail with its logs, so they stay on the relay: {Reason(e)}");
            }
        }
        using var bare = Alone(feedback, logs == null ? "Logs: none were sent." : $"Logs: {Size(feedback.LogBytes)}, too large for this mail. On the relay: {logs}");
        await SendAsync(options, bare, route, log, token);
    }

    // Plain text only: the words are a stranger's.
    private static MailMessage Alone(StoredFeedback feedback, string logs) => new()
    {
        Subject = OneLine($"[{feedback.Report.Plugin}] {Kind(feedback.Report)}: {Shortened(feedback.Report.Description)} ({feedback.Id})"),
        Body = Text(feedback) + $"\n{logs}\n",
    };

    private MailMessage Together(List<(string Name, StoredFeedback Feedback)> reports)
    {
        var body = new StringBuilder($"{reports.Count} reports waited to be mailed, so they come together and without their logs. Those are on the relay, in {store.Root}.\n");
        foreach (var (name, feedback) in reports.Take(MostInOneMail))
            body.Append($"\n==== {name} ====\n").Append(Text(feedback));
        if (reports.Count > MostInOneMail) body.Append($"\n{reports.Count - MostInOneMail} more are only on the relay.\n");
        return new MailMessage { Subject = $"{reports.Count} feedback reports", Body = body.ToString() };
    }

    private static string Text(StoredFeedback feedback)
    {
        var report = feedback.Report;
        var text = new StringBuilder($"{Kind(report)} from {OneLine($"{report.Plugin} {report.Version}")}\n")
            .Append($"Report {feedback.Id}, received {feedback.ReceivedUtc:yyyy-MM-dd HH:mm} UTC\n\n")
            .Append(string.IsNullOrWhiteSpace(report.Description) ? "(no description)" : report.Description.Trim()).Append("\n\n");
        foreach (var (key, value) in report.Details ?? [])
            text.Append($"{OneLine(key)}: {OneLine(value)}\n");
        return text.ToString();
    }

    private static string Kind(FeedbackReport report)
        => string.IsNullOrWhiteSpace(report.Kind) ? "Feedback" : char.ToUpperInvariant(report.Kind[0]) + OneLine(report.Kind[1..]);

    private static string Shortened(string? description)
    {
        var line = OneLine(description ?? "").Trim();
        return line.Length == 0 ? "no description" : line.Length <= SubjectTextLength ? line : line[..SubjectTextLength].TrimEnd() + "...";
    }

    // Also what keeps a sender from adding headers of their own.
    private static string OneLine(string text) => new([.. text.Select(c => char.IsControl(c) || c is '\u2028' or '\u2029' ? ' ' : c)]);

    private static string FileName(string plugin) => new([.. plugin.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_')]);

    private static string Size(long bytes) => bytes < 1024 * 1024 ? $"{(bytes + 1023) / 1024} KB" : $"{bytes / (1024.0 * 1024):F1} MB";

    internal static string Reason(Exception e) => e.GetBaseException() is var root && root != e ? $"{e.Message} {root.Message}" : e.Message;

    private static async Task SendAsync(RelayMailOptions options, MailMessage mail, string route, IRelayLog? log, CancellationToken token)
    {
        mail.From = new MailAddress(options.From);
        foreach (var address in options.To[route]) mail.To.Add(address);
        mail.SubjectEncoding = mail.BodyEncoding = Encoding.UTF8;
        using var client = new SmtpClient(options.Server, options.Port) { EnableSsl = options.Encrypted, DeliveryMethod = SmtpDeliveryMethod.Network };
        if (!string.IsNullOrEmpty(options.Username)) client.Credentials = new NetworkCredential(options.Username, options.Password);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(SendTimeout);
        try
        {
            await client.SendMailAsync(mail, timeout.Token);
        }
        catch (SmtpFailedRecipientsException e) when (e.InnerExceptions.Length < mail.To.Count)
        {
            log?.Warn($"[feedback] the mail server took the mail, but not for {e.InnerExceptions.Length} of its {mail.To.Count} addresses under \"{route}\".");
        }
        catch (SmtpFailedRecipientException) when (mail.To.Count > 1)
        {
            log?.Warn($"[feedback] the mail server took the mail, but not for one of its {mail.To.Count} addresses under \"{route}\".");
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"{options.Server} didn't take the mail within {SendTimeout.TotalMinutes:F0} minutes.");
        }
    }

    // --check-feedback: a mail to everyone under one entry of To, saying what it is.
    public static async Task SendTestAsync(RelayMailOptions options, string route, CancellationToken token)
    {
        using var mail = new MailMessage { Subject = "Feedback test from the relay", Body = $"The relay can mail you. Reports filed under \"{route}\" will come to this address.\n" };
        await SendAsync(options, mail, route, null, token);
    }
}

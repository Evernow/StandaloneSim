using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using AnoMech.Core;
using AnoMech.Feedback;
using AnoMech.Network;
using AnoMech.Relay;

namespace AnoMech.Tests;

// The form's sender against the real relay on this machine.
public class FeedbackSenderTests
{
    private LogFolder folder = null!;
    private string Stored => Path.Combine(folder.Root, "feedback");

    [SetUp]
    public void NewFolder() => folder = new LogFolder();

    [TearDown]
    public void DeleteFolder() => folder.Dispose();

    private static int FreePort()
    {
        using var unused = new TcpListener(IPAddress.Loopback, 0);
        unused.Start();
        return ((IPEndPoint)unused.LocalEndpoint).Port;
    }

    private RelayServer StartRelay(RelayFeedbackOptions? feedback, int port = 0)
    {
        var server = new RelayServer(new RelayOptions { BindAddress = IPAddress.Loopback, Port = port, Feedback = feedback }, new QuietLog());
        server.Start();
        return server;
    }

    private RelayFeedbackOptions Taking(double maxReportMB = 50) => new() { Folder = Stored, KeepFreeGB = 0, MaxReportMB = maxReportMB };

    private string Unsent => Path.Combine(folder.Root, "unsent");
    private string[] UnsentFiles => Directory.Exists(Unsent) ? Directory.GetFiles(Unsent) : [];

    private async Task<FeedbackSender> Send(string relay, LogSources? logs, string job = "Dragoon")
    {
        var sender = new FeedbackSender(relay);
        await Send(sender, logs, job);
        return sender;
    }

    private async Task Send(FeedbackSender sender, LogSources? logs, string job = "Dragoon")
    {
        sender.Send(new FeedbackReport("StandaloneSim", "0.0.12.0", "issue", "It broke.", new() { ["Job"] = job }), logs, TimeSpan.FromHours(1), Unsent);
        for (var i = 0; i < 600 && sender.Busy; i++) await Task.Delay(50);
    }

    private static string UrlOf(RelayServer server) => $"ws://127.0.0.1:{server.LocalEndPoint!.Port}";

    private JsonElement StoredReport() => JsonDocument.Parse(File.ReadAllText(Path.Combine(Directory.GetDirectories(Stored).Single(), "report.json"))).RootElement.GetProperty("report");

    private Dictionary<string, string> StoredLogs()
    {
        using var packed = File.OpenRead(Path.Combine(Directory.GetDirectories(Stored).Single(), "logs.tar.br"));
        return LogFolder.Unpack(packed);
    }

    [Test]
    public async Task ReportArrivesWithTheLogs()
    {
        folder.LogAt(DateTime.Now, "something happened");
        await using var relay = StartRelay(Taking());
        DiagnosticLog.Info("just now");
        using var sender = await Send(UrlOf(relay), folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Sent), sender.Failure);
        Assert.That(sender.Progress, Is.EqualTo(1f));
        Assert.That(StoredReport().GetProperty("plugin").GetString(), Is.EqualTo("StandaloneSim"));
        Assert.That(StoredReport().GetProperty("details").GetProperty("Job").GetString(), Is.EqualTo("Dragoon"));
        Assert.That(StoredReport().GetProperty("details").GetProperty("Logs").GetString(), Does.Match(@"^\d{4}-\d\d-\d\d \d\d:\d\d:\d\d to \d{4}-\d\d-\d\d \d\d:\d\d:\d\d, UTC[+-]\d\d:\d\d$"));
        Assert.That(LogFolder.Sessions(StoredLogs()), Does.Contain("something happened").And.Contain("just now"));
        Assert.That(StoredLogs()["report.txt"], Does.Contain("It broke.").And.Contain("Job: Dragoon"));
        Assert.That(Directory.GetFiles(Path.GetTempPath(), "anomech-feedback-*"), Is.Empty, "no copy of the logs stays behind");
        Assert.That(UnsentFiles, Is.Empty);
    }

    [Test]
    public async Task WithoutLogsNoneAreSent()
    {
        folder.LogAt(DateTime.Now, "something happened");
        await using var relay = StartRelay(Taking());
        using var sender = await Send(UrlOf(relay), null);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Sent), sender.Failure);
        Assert.That(Directory.GetFiles(Directory.GetDirectories(Stored).Single()).Select(Path.GetFileName), Is.EqualTo(new[] { "report.json" }));
        Assert.That(StoredReport().GetProperty("details").TryGetProperty("Logs", out _), Is.False);
    }

    [Test]
    public async Task OverlongDetailIsCutRatherThanRefused()
    {
        await using var relay = StartRelay(Taking());
        using var sender = await Send(UrlOf(relay), null, "Dragoon" + new string('!', 5000));
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Sent), sender.Failure);
        Assert.That(StoredReport().GetProperty("details").GetProperty("Job").GetString(), Does.StartWith("Dragoon!!!"));
    }

    [Test]
    public async Task RelayThatTakesNoFeedbackIsSaid()
    {
        await using var relay = StartRelay(null);
        using var sender = await Send(UrlOf(relay), folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Failed));
        Assert.That(sender.Failure, Is.EqualTo("The server isn't taking feedback right now."));
    }

    [Test]
    public async Task ServerNobodyAnswersOnIsSaid()
    {
        using var sender = await Send($"ws://127.0.0.1:{FreePort()}", folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Failed));
        Assert.That(sender.Failure, Is.EqualTo("The feedback server can't be reached right now."));
    }

    [Test]
    public async Task WhatCantBeSentIsLeftInOneFileUntilItCan()
    {
        folder.LogAt(DateTime.Now, "something happened");
        var port = FreePort();
        using var sender = new FeedbackSender($"ws://127.0.0.1:{port}");
        for (var i = 0; i < 2; i++)
        {
            await Send(sender, folder.Sources, $"Dragoon{i}");
            Assert.That(sender.State, Is.EqualTo(FeedbackState.Failed));
            Assert.That(UnsentFiles, Is.EqualTo(new[] { sender.SavedCopy }), "only the last try's");
            Assert.That(Path.GetFileName(sender.SavedCopy), Does.Match(@"^StandaloneSim-feedback-\d{4}-\d\d-\d\d-\d\d-\d\d-\d\d\.zip$"));
            var saved = LogFolder.Unzip(sender.SavedCopy!);
            Assert.That(saved["report.txt"], Does.Contain("It broke.").And.Contain($"Job: Dragoon{i}").And.Contain("Logs: "));
            Assert.That(LogFolder.Sessions(saved), Does.Contain("something happened"));
            await Task.Delay(1100);
        }
        await using var relay = StartRelay(Taking(), port);
        await Send(sender, folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Sent), sender.Failure);
        Assert.That(UnsentFiles, Is.Empty);
        Assert.That(sender.SavedCopy, Is.Null);
    }

    [Test]
    public async Task WithoutLogsNoneAreLeftEither()
    {
        folder.LogAt(DateTime.Now, "something happened");
        using var sender = await Send($"ws://127.0.0.1:{FreePort()}", null);
        Assert.That(LogFolder.Unzip(sender.SavedCopy!).Keys, Is.EqualTo(new[] { "report.txt" }));
    }

    [Test]
    public async Task FolderThatCantBeWrittenToOnlyMeansNoFile()
    {
        await File.WriteAllTextAsync(Unsent, "in the way");
        using var sender = await Send($"ws://127.0.0.1:{FreePort()}", folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Failed));
        Assert.That(sender.Failure, Is.EqualTo("The feedback server can't be reached right now."));
        Assert.That(sender.SavedCopy, Is.Null);
    }

    // Lines no compression helps with, so the file is about as large as they are.
    private void LogNoise(int minutesAgo, int kilobytes)
    {
        var at = DateTime.Now.AddMinutes(-minutesAgo);
        for (var i = 0; i < kilobytes; i++) folder.LogAt(at, $"noise{minutesAgo} {Convert.ToBase64String(RandomNumberGenerator.GetBytes(768))}");
    }

    [Test]
    public async Task LogsOverTheRelaysLimitCoverLessTime()
    {
        LogNoise(45, 300);
        LogNoise(20, 300);
        LogNoise(5, 100);
        folder.Now = null;
        await using var relay = StartRelay(Taking(maxReportMB: 0.25));
        using var sender = await Send(UrlOf(relay), folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Sent), sender.Failure);
        var log = LogFolder.Sessions(StoredLogs());
        Assert.That(log, Does.Contain("noise5 ").And.Not.Contain("noise45 ").And.Not.Contain("noise20 "));
    }

    [Test]
    public async Task ConnectionLostHalfwayIsSaid()
    {
        LogNoise(5, 2000);
        folder.Now = null;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        _ = Task.Run(async () =>
        {
            using (var info = await listener.AcceptTcpClientAsync())
            {
                await info.GetStream().ReadAsync(new byte[4096]);
                const string answer = """{"relayVersion":1,"requiresToken":false,"feedback":{"maxLogBytes":50000000}}""";
                await info.GetStream().WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 200 OK\r\nContent-Length: {answer.Length}\r\nConnection: close\r\n\r\n{answer}"));
            }
            using var upload = await listener.AcceptTcpClientAsync();
            upload.LingerState = new LingerOption(true, 0);
            await upload.GetStream().ReadAsync(new byte[4096]);
            await upload.GetStream().WriteAsync("HTTP/1.1 100 Continue\r\n\r\n"u8.ToArray());
            for (var read = 0; read < 300_000;) read += await upload.GetStream().ReadAsync(new byte[16 * 1024]);
        });
        using var sender = await Send($"ws://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}", folder.Sources);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Failed));
        Assert.That(sender.Failure, Is.EqualTo("The connection to the server was lost."));
        Assert.That(Directory.GetFiles(Path.GetTempPath(), "anomech-feedback-*"), Is.Empty);
    }

    [Test]
    public async Task TooManyFromOneAddressIsSaid()
    {
        await using var relay = StartRelay(Taking() with { MaxReportsPerHour = 1 });
        using var first = await Send(UrlOf(relay), null);
        Assert.That(first.State, Is.EqualTo(FeedbackState.Sent), first.Failure);
        using var second = await Send(UrlOf(relay), null);
        Assert.That(second.Failure, Is.EqualTo("A lot of feedback came from your address already. Try again in an hour."));
    }

    [Test]
    public async Task CancelLeavesNothingBehind()
    {
        LogNoise(5, 2000);
        folder.Now = null;
        await using var relay = StartRelay(Taking());
        using var sender = new FeedbackSender(UrlOf(relay));
        sender.Send(new FeedbackReport("StandaloneSim", null, null, "Never mind.", null), folder.Sources, TimeSpan.FromHours(1), Unsent);
        sender.Cancel();
        for (var i = 0; i < 200 && sender.Busy; i++) await Task.Delay(50);
        Assert.That(sender.State, Is.EqualTo(FeedbackState.Idle));
        await Task.Delay(200);
        Assert.That(Directory.Exists(Stored) ? Directory.GetDirectories(Stored) : [], Is.Empty);
        Assert.That(UnsentFiles, Is.Empty);
    }
}

using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using AnoMech.Network;

namespace AnoMech.Relay.Tests;

public class RelayFeedbackTests
{
    private string folder = "";
    private QuietLog log = new();

    [SetUp]
    public void NewFolder()
    {
        folder = Path.Combine(Directory.CreateTempSubdirectory("anomech-relay-feedback-").FullName, "feedback");
        log = new QuietLog();
    }

    [TearDown]
    public void DeleteFolder() => Directory.Delete(Path.GetDirectoryName(folder)!, true);

    private RelayFeedbackOptions Options(RelayMailOptions? mail = null) => new() { Folder = folder, KeepFreeGB = 0, Mail = mail };

    private static RelayMailOptions Mail(int port, params (string Plugin, string To)[] to) => new()
    {
        Server = "127.0.0.1", Port = port, Encrypted = false, From = "relay@example.test",
        To = to.ToDictionary(entry => entry.Plugin, entry => entry.To.Split(' ')),
    };

    private RelayServer Start(RelayFeedbackOptions feedback, Func<long>? freeBytes = null, TimeSpan? retryMailAfter = null, Action<RelayOptions>? also = null, TimeProvider? time = null)
    {
        var options = new RelayOptions { BindAddress = IPAddress.Loopback, Port = 0, Feedback = feedback };
        also?.Invoke(options);
        Assert.That(options.Validate(), Is.Null);
        var server = new RelayServer(options, log, TimeProvider.System, TimeSpan.FromSeconds(30),
            new RelayFeedback(feedback, log, time ?? TimeProvider.System, freeBytes, retryMailAfter is { } wait ? [wait] : null));
        server.Start();
        return server;
    }

    private static byte[] Logs(int bytes)
    {
        var logs = new byte[bytes];
        new Random(bytes).NextBytes(logs);
        return logs;
    }

    private static async Task<(HttpStatusCode Status, string Body)> Send(RelayServer server, object report, byte[] logs, Action<HttpRequestMessage>? also = null)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(report, FeedbackWire.Json);
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, $"http://127.0.0.1:{server.LocalEndPoint!.Port}/feedback")
        {
            Content = new ByteArrayContent([.. json, .. logs]),
        };
        request.Headers.Add(FeedbackWire.ReportLengthHeader, json.Length.ToString());
        request.Headers.ExpectContinue = true;
        also?.Invoke(request);
        using var response = await http.SendAsync(request);
        return (response.StatusCode, await response.Content.ReadAsStringAsync());
    }

    private static FeedbackReport Report(string plugin = "SomeSim", string description = "The boss fell over.")
        => new(plugin, "1.2.3", "issue", description, new() { ["Scenario"] = "P1 Something", ["Played in"] = "the app" });

    private string[] StoredFolders() => Directory.Exists(folder) ? [.. Directory.GetDirectories(folder).Select(path => Path.GetFileName(path)!).Order()] : [];

    private async Task Until(Func<bool> done, string what)
    {
        for (var i = 0; i < 200 && !done(); i++) await Task.Delay(50);
        Assert.That(done(), Is.True, $"{what}\n{string.Join("\n", log.Lines)}");
    }

    [Test]
    public async Task ReportIsKeptWithItsLogsExactlyAsSent()
    {
        await using var server = Start(Options());
        var logs = Logs(300_000);
        var (status, body) = await Send(server, new { plugin = "SomeSim", version = "1.2.3", kind = "issue", description = "Käse 'n' \"quotes\"", details = new Dictionary<string, string> { ["Seed"] = "42" }, extra = 7 }, logs);
        Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
        var id = JsonDocument.Parse(body).RootElement.GetProperty("id").GetString()!;
        var stored = StoredFolders();
        Assert.That(stored, Has.Length.EqualTo(1));
        Assert.That(stored[0], Does.EndWith(id));
        Assert.That(File.ReadAllBytes(Path.Combine(folder, stored[0], "logs.tar.br")), Is.EqualTo(logs));
        var report = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, stored[0], "report.json"))).RootElement.GetProperty("report");
        Assert.That(report.GetProperty("description").GetString(), Is.EqualTo("Käse 'n' \"quotes\""));
        Assert.That(report.GetProperty("details").GetProperty("Seed").GetString(), Is.EqualTo("42"));
        Assert.That(report.GetProperty("extra").GetInt32(), Is.EqualTo(7), "a field the relay doesn't know is kept");
    }

    [Test]
    public async Task ReportWithoutLogsIsKept()
    {
        await using var server = Start(Options());
        Assert.That((await Send(server, Report(), [])).Status, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(File.Exists(Path.Combine(folder, StoredFolders().Single(), "logs.tar.br")), Is.False);
    }

    [Test]
    public async Task InfoSaysWhetherFeedbackIsTaken()
    {
        await using var taking = Start(Options() with { MaxReportMB = 7 });
        await using var plain = new RelayServer(new RelayOptions { BindAddress = IPAddress.Loopback, Port = 0 }, log);
        plain.Start();
        using var http = new HttpClient();
        async Task<JsonElement> Info(RelayServer server) => JsonDocument.Parse(await http.GetStringAsync($"http://127.0.0.1:{server.LocalEndPoint!.Port}/info")).RootElement;

        Assert.That((await Info(taking)).GetProperty("feedback").GetProperty("maxLogBytes").GetInt64(), Is.EqualTo(7 * 1024 * 1024));
        var info = await Info(plain);
        Assert.That(info.TryGetProperty("feedback", out _), Is.False);
        Assert.That((await Info(taking)).GetProperty("relayVersion").GetInt32(), Is.EqualTo(info.GetProperty("relayVersion").GetInt32()));
        Assert.That((await Send(plain, Report(), Logs(10))).Status, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task PlayersConnectTheSameToARelayThatTakesFeedback()
    {
        await using var taking = Start(Options());
        await using var plain = new RelayServer(new RelayOptions { BindAddress = IPAddress.Loopback, Port = 0 }, log);
        plain.Start();
        Assert.That(await Greeting(taking), Is.EqualTo(await Greeting(plain)));

        static async Task<string> Greeting(RelayServer server)
        {
            using var socket = new ClientWebSocket();
            socket.Options.SetRequestHeader("X-AnoMech-Peer-Secret", new string('a', 64));
            socket.Options.SetRequestHeader("X-AnoMech-Protocol", RelayWire.Version.ToString());
            await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{server.LocalEndPoint!.Port}/host"), CancellationToken.None);
            var buffer = new byte[4096];
            var got = await socket.ReceiveAsync(buffer, CancellationToken.None);
            var greeting = Encoding.UTF8.GetString(buffer, 0, got.Count);
            return greeting.Replace(JsonDocument.Parse(greeting).RootElement.GetProperty("sessionCode").GetString()!, "CODE");
        }
    }

    [TestCase(20, TestName = "CutOffInsideTheReport")]
    [TestCase(150_000, TestName = "CutOffInsideTheLogs")]
    public async Task UploadCutOffHalfwayLeavesNothingBehind(int sentBytes)
    {
        await using var server = Start(Options());
        var json = JsonSerializer.SerializeToUtf8Bytes(Report(), FeedbackWire.Json);
        byte[] body = [.. json, .. Logs(400_000)];
        using (var client = new TcpClient())
        {
            await client.ConnectAsync(IPAddress.Loopback, server.LocalEndPoint!.Port);
            await client.GetStream().WriteAsync(Encoding.ASCII.GetBytes(
                $"POST /feedback HTTP/1.1\r\nHost: x\r\nContent-Length: {body.Length}\r\n{FeedbackWire.ReportLengthHeader}: {json.Length}\r\n\r\n"));
            await client.GetStream().WriteAsync(body.AsMemory(0, sentBytes));
        }
        await Until(() => log.Lines.Any(line => line.Contains("cut off")), "the relay notices");
        Assert.That(StoredFolders(), Is.Empty);
        Assert.That((await Send(server, Report(), Logs(10))).Status, Is.EqualTo(HttpStatusCode.OK), "and takes the next one");
        Assert.That(StoredFolders(), Has.Length.EqualTo(1));
    }

    [Test]
    public async Task OldestReportsMakeRoomForNewOnes()
    {
        const double fiveReports = 5 * 100_000 / (1024.0 * 1024 * 1024);
        var options = Options() with { MaxStoredGB = fiveReports * 1.05, MaxReportMB = 0.2 };
        List<string> ids = [];
        var time = new SteppingTime();
        await using (var server = Start(options, time: time))
            for (var i = 0; i < 6; i++) ids.Add(await SendForId(server));
        Assert.That(StoredFolders().Select(Id), Is.EquivalentTo(ids.TakeLast(5)));

        await using var restarted = Start(options, time: time);
        ids.Add(await SendForId(restarted));
        Assert.That(StoredFolders().Select(Id), Is.EquivalentTo(ids.TakeLast(5)), "a restarted relay counts what is there");

        static string Id(string name) => name.Split('-')[^1];

        async Task<string> SendForId(RelayServer server)
        {
            var (status, body) = await Send(server, Report(), Logs(100_000));
            Assert.That(status, Is.EqualTo(HttpStatusCode.OK));
            return JsonDocument.Parse(body).RootElement.GetProperty("id").GetString()!;
        }
    }

    [Test]
    public async Task DiskKeepsItsFreeSpace()
    {
        const long gigabyte = 1024L * 1024 * 1024;
        var otherFiles = 0L;
        long Free() => 5 * gigabyte + 250_000 - otherFiles - (Directory.Exists(folder) ? new DirectoryInfo(folder).GetFiles("*", SearchOption.AllDirectories).Sum(file => file.Length) : 0);
        await using var server = Start(Options() with { KeepFreeGB = 5 }, Free);
        for (var i = 0; i < 4; i++)
        {
            Assert.That((await Send(server, Report(), Logs(100_000))).Status, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(Free(), Is.GreaterThanOrEqualTo(5 * gigabyte));
        }
        Assert.That(StoredFolders(), Has.Length.EqualTo(2));

        otherFiles = 400_000;
        Assert.That((await Send(server, Report(), Logs(100_000))).Status, Is.EqualTo(HttpStatusCode.InsufficientStorage));
        Assert.That(StoredFolders(), Has.Length.EqualTo(2), "nothing is deleted for a report there's no room for anyway");
    }

    [Test]
    public async Task EachPluginsReportsGoToItsOwnPeople()
    {
        using var mail = new FakeMailServer();
        await using var server = Start(Options(Mail(mail.Port, ("SomeSim", "one@example.test two@example.test"), ("OtherSim", "other@example.test"), ("*", "rest@example.test"))));
        var logs = Logs(50_000);

        await Send(server, Report("somesim"), logs);
        var first = mail.Next();
        Assert.That(first.To, Is.EqualTo(new[] { "one@example.test", "two@example.test" }));
        Assert.That(first.Subject, Does.StartWith("[somesim] Issue: The boss fell over. ("));
        Assert.That(first.Text, Does.Contain("The boss fell over.").And.Contain("Scenario: P1 Something").And.Contain("Played in: the app"));
        Assert.That(first.Attachment, Is.EqualTo(logs));
        Assert.That(first.Raw, Does.Match(@"name=""?[\w-]+\.tar\.br"));

        await Send(server, Report("OtherSim"), logs);
        Assert.That(mail.Next().To, Is.EqualTo(new[] { "other@example.test" }));
        await Send(server, Report("NeverHeardOfIt"), logs);
        Assert.That(mail.Next().To, Is.EqualTo(new[] { "rest@example.test" }));
    }

    [Test]
    public async Task PluginNobodyIsListedForIsStoredAndNotMailed()
    {
        using var mail = new FakeMailServer();
        await using var server = Start(Options(Mail(mail.Port, ("SomeSim", "one@example.test"))));
        Assert.That((await Send(server, Report("NeverHeardOfIt"), Logs(10))).Status, Is.EqualTo(HttpStatusCode.OK));
        await Send(server, Report(), Logs(10));
        Assert.That(mail.Next().Subject, Does.StartWith("[SomeSim]"));
        Assert.That(mail.Mails, Is.Empty);
        Assert.That(StoredFolders(), Has.Length.EqualTo(2));
    }

    [Test]
    public async Task AddressInAReportIsNeverMailed()
    {
        using var mail = new FakeMailServer();
        await using var server = Start(Options(Mail(mail.Port, ("*", "rest@example.test"))));
        await Send(server, new
        {
            plugin = "SomeSim", description = "Hello\r\nBcc: victim@example.test\r\n\r\nBody", to = "victim@example.test", kind = "issue\r\nBcc: victim@example.test",
            details = new Dictionary<string, string> { ["To\r\nCc"] = "victim@example.test" },
        }, []);
        var got = mail.Next();
        Assert.That(got.To, Is.EqualTo(new[] { "rest@example.test" }));
        Assert.That(got.HeaderLines, Has.None.Match("(?i)^(b?cc:|to:.*victim)"));
    }

    [Test]
    public async Task LargeLogsStayOnTheRelayAndTheMailSaysWhere()
    {
        using var mail = new FakeMailServer();
        await using var server = Start(Options(Mail(mail.Port, ("*", "rest@example.test")) with { MaxAttachmentMB = 0.1 }));
        await Send(server, Report(), Logs(200_000));
        var got = mail.Next();
        Assert.That(got.Attachment, Is.Null);
        Assert.That(got.Text, Does.Contain(Path.Combine(folder, StoredFolders().Single(), "logs.tar.br")));
    }

    [Test]
    public async Task MailTheServerFindsTooLargeGoesOutWithoutItsLogs()
    {
        using var mail = new FakeMailServer { RefuseAbove = 100_000 };
        await using var server = Start(Options(Mail(mail.Port, ("*", "rest@example.test"))));
        await Send(server, Report(), Logs(200_000));
        var got = mail.Next();
        Assert.That(got.Attachment, Is.Null);
        Assert.That(got.Text, Does.Contain("The boss fell over.").And.Contain("logs.tar.br"));
    }

    [Test]
    public async Task MailWaitsForAMailServerThatIsDown()
    {
        int port;
        using (var gone = new FakeMailServer()) port = gone.Port;
        var options = Options(Mail(port, ("*", "rest@example.test")));
        await using (var server = Start(options, retryMailAfter: TimeSpan.FromSeconds(0.3)))
        {
            Assert.That((await Send(server, Report(description: "First"), Logs(1_000))).Status, Is.EqualTo(HttpStatusCode.OK), "the player isn't held up");
            await Until(() => log.Lines.Count(line => line.Contains("couldn't be sent")) >= 2, "tried again");
            Assert.That(StoredFolders(), Has.Length.EqualTo(1));
            using var back = new FakeMailServer(port);
            Assert.That(back.Next().Text, Does.Contain("First"));
        }

        await using (var server = Start(options, retryMailAfter: TimeSpan.FromMinutes(5)))
        {
            await Send(server, Report(description: "Second"), Logs(1_000));
            await Until(() => log.Lines.Count(line => line.Contains("couldn't be sent")) >= 3, "failed once more");
        }
        using var later = new FakeMailServer(port);
        await using var restarted = Start(options);
        Assert.That(later.Next().Text, Does.Contain("Second"), "a restarted relay still sends it");
        await Task.Delay(300);
        Assert.That(later.Mails, Is.Empty, "and only that one");
    }

    [Test]
    public async Task FloodOfReportsDoesntFloodTheInbox()
    {
        using var mail = new FakeMailServer();
        await using var server = Start(Options(Mail(mail.Port, ("*", "rest@example.test")) with { MaxMailsPerHour = 3 }) with { MaxReportsPerHour = 100 });
        for (var i = 0; i < 3; i++)
        {
            await Send(server, Report(description: $"Report {i}"), []);
            mail.Next();
        }
        for (var i = 3; i < 15; i++) await Send(server, Report(description: $"Report {i}"), []);
        await Until(() => log.Lines.Any(line => line.Contains("[LIMIT] 3 mails an hour")), "the limit is logged");
        await Task.Delay(500);
        Assert.That(mail.Mails, Is.Empty);
        Assert.That(StoredFolders(), Has.Length.EqualTo(15), "every report is kept");
    }

    [Test]
    public async Task ReportsThatHadToWaitComeInOneMail()
    {
        int port;
        using (var gone = new FakeMailServer()) port = gone.Port;
        await using var server = Start(Options(Mail(port, ("*", "rest@example.test"))) with { MaxReportsPerHour = 100 }, retryMailAfter: TimeSpan.FromSeconds(2));
        for (var i = 0; i < 12; i++) await Send(server, Report(description: $"Report number {i}."), Logs(1_000));
        await Until(() => log.Lines.Any(line => line.Contains("couldn't be sent")), "the first try fails");
        using var back = new FakeMailServer(port);
        var got = back.Next();
        Assert.That(got.Subject, Is.EqualTo("12 feedback reports"));
        for (var i = 0; i < 12; i++) Assert.That(got.Text, Does.Contain($"Report number {i}."));
        Assert.That(got.Attachment, Is.Null);
        await Task.Delay(300);
        Assert.That(back.Mails, Is.Empty);
    }

    [Test]
    public async Task OneAddressCanOnlySendSoMuch()
    {
        await using var server = Start(Options() with { MaxReportsPerHour = 2 });
        for (var i = 0; i < 2; i++) Assert.That((await Send(server, Report(), [])).Status, Is.EqualTo(HttpStatusCode.OK));
        for (var i = 0; i < 2; i++) Assert.That((await Send(server, Report(), [])).Status, Is.EqualTo(HttpStatusCode.TooManyRequests));
        Assert.That(StoredFolders(), Has.Length.EqualTo(2));
        Assert.That(log.Lines.Count(line => line.Contains("[LIMIT]")), Is.GreaterThanOrEqualTo(1));
    }

    [Test]
    public async Task OversizedLogsAreRefusedBeforeTheyAreSent()
    {
        await using var server = Start(Options() with { MaxReportMB = 0.1 });
        Assert.That((await Send(server, Report(), Logs(200_000))).Status, Is.EqualTo(HttpStatusCode.RequestEntityTooLarge));
        Assert.That(StoredFolders(), Is.Empty);
        Assert.That(log.Lines, Has.Some.Contains("[LIMIT]"));
    }

    [Test]
    public async Task UnreadableReportsAreRefused()
    {
        await using var server = Start(Options());
        foreach (var bad in new object[] { new { version = "1" }, new { plugin = "" }, new { plugin = "a\nb" }, new { plugin = "SomeSim", description = new string('x', FeedbackWire.MaxDescriptionLength + 1) }, new { plugin = 5 }, "text" })
            Assert.That((await Send(server, bad, Logs(1_000))).Status, Is.EqualTo(HttpStatusCode.BadRequest), JsonSerializer.Serialize(bad));
        Assert.That(StoredFolders(), Is.Empty);
    }

    [Test]
    public async Task RelaysPasswordCoversFeedbackToo()
    {
        const string token = "a long enough password";
        await using var server = Start(Options(), also: options =>
        {
            options.AccessToken = token;
            options.TrustedProxies.Add(IPNetwork.Parse("192.0.2.0/24"));
        });
        Assert.That((await Send(server, Report(), [])).Status, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await Send(server, Report(), [], request => request.Headers.Add("X-AnoMech-Relay-Token", token))).Status, Is.EqualTo(HttpStatusCode.OK));
    }

    [Test]
    public async Task PausedRelayTakesNone()
    {
        await using var server = Start(Options());
        server.ApplyAdminAction(new AdminActionRequest("pause", null, null, null, null, null));
        Assert.That((await Send(server, Report(), [])).Status, Is.EqualTo(HttpStatusCode.ServiceUnavailable));
        server.ApplyAdminAction(new AdminActionRequest("resume", null, null, null, null, null));
        server.ApplyAdminAction(new AdminActionRequest("ban-ip", null, null, "127.0.0.1", null, null));
        Assert.That((await Send(server, Report(), [])).Status, Is.EqualTo(HttpStatusCode.Forbidden));
    }

    [Test]
    public void OperatorsFileIsReadAndChecked()
    {
        var options = RelayFeedbackOptions.Parse("""
            {
              // Where the reports go.
              "folder": "/srv/feedback",
              "mail": {
                "server": "mail.example.test", "username": "me", "password": "secret", "from": "relay@example.test",
                "to": { "SomeSim": ["one@example.test"], "*": ["rest@example.test"] },
              },
            }
            """);
        Assert.That(options.Validate(), Is.Null);
        Assert.That(options.MaxStoredGB, Is.EqualTo(50));
        Assert.That($"{options}", Does.Not.Contain("secret"));

        Assert.That(() => RelayFeedbackOptions.Parse("""{ "folder": "x", "maxStoredGb": 1, "foldr": 2 }"""), Throws.InstanceOf<JsonException>(), "a misspelled setting is said");
        Assert.That(new RelayFeedbackOptions().Validate(), Does.Contain("folder"));
        foreach (var mail in new[]
                 {
                     options.Mail! with { Port = 465 }, options.Mail! with { From = "nobody" }, options.Mail! with { To = [] },
                     options.Mail! with { To = new() { ["*"] = ["nobody"] } }, options.Mail! with { Password = null }, options.Mail! with { Encrypted = false },
                 })
            Assert.That((options with { Mail = mail }).Validate(), Does.StartWith("\"mail\""));
    }

    // A second passes between any two looks at it, so no two reports are the same age.
    private sealed class SteppingTime : TimeProvider
    {
        private readonly DateTimeOffset start = System.GetUtcNow();
        private int looks;
        public override DateTimeOffset GetUtcNow() => start.AddSeconds(Interlocked.Increment(ref looks));
    }
}

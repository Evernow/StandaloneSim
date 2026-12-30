using System.Globalization;
using System.Net;
using System.Text.Json;
using AnoMech.PingSimulation;
using AnoMech.Relay;
using AnoMech.Scenarios.Fru.P3UltimateRelativity;

namespace AnoMech.Tests;

// The form as a player uses it: opened, written in and sent, to the real relay on this machine.
public class FeedbackWindowTests
{
    private LogFolder logs = null!;
    private MenuScreen screen = null!;
    private RelayServer? relay;
    private string folder = "";

    private void Open(bool relayTakesFeedback = true, bool typed = true)
    {
        folder = Directory.CreateTempSubdirectory("anomech-feedback-").FullName;
        relay = new RelayServer(new RelayOptions
        {
            BindAddress = IPAddress.Loopback, Port = 0, Feedback = relayTakesFeedback ? new RelayFeedbackOptions { Folder = folder, KeepFreeGB = 0 } : null,
        }, new QuietLog());
        relay.Start();
        logs = new LogFolder();
        screen = new MenuScreen(offlineApp: true, feedbackRelay: $"ws://127.0.0.1:{relay.LocalEndPoint!.Port}");
        if (typed) screen.Type("/anomech feedback");
    }

    [TearDown]
    public async Task Close()
    {
        screen.Dispose();
        logs.Dispose();
        await relay!.DisposeAsync();
        Directory.Delete(folder, true);
    }

    private ShownText Text(string text) => screen.Feedback.Single(t => t.Text == text);

    private void WaitFor(string text)
    {
        for (var i = 0; i < 200 && screen.Feedback.All(t => !t.Text.Contains(text)); i++)
        {
            Thread.Sleep(50);
            screen.Frames();
        }
        Assert.That(screen.Feedback.Select(t => t.Text), Has.Some.Contains(text));
    }

    private JsonElement[] Reports() => [.. Directory.GetDirectories(folder).Order()
        .Select(report => JsonDocument.Parse(File.ReadAllText(Path.Combine(report, "report.json"))).RootElement.GetProperty("report"))];

    [Test]
    public void WordsAndWhatWasPlayedArrive()
    {
        Open();
        screen.Select(screen.Game.Catalog.Scenarios.Single(s => s is FruP3UltimateRelativityScenario));
        foreach (var held in (string[])["character names", "party chat", "plugins"])
            Assert.That(screen.Feedback.Select(t => t.Text), Has.Some.Contains(held), "the form says what the logs hold");
        screen.WriteFeedback("The boss fell over.");
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");

        var report = Reports().Single();
        Assert.That(report.GetProperty("plugin").GetString(), Is.EqualTo("StandaloneSim"));
        Assert.That(report.GetProperty("kind").GetString(), Is.EqualTo("issue"));
        Assert.That(report.GetProperty("description").GetString(), Is.EqualTo("The boss fell over."));
        var details = report.GetProperty("details");
        Assert.That(details.GetProperty("Scenario").GetString(), Does.StartWith("Futures Rewritten: P3 Ultimate Relativity"));
        Assert.That(details.GetProperty("Multiplayer").GetString(), Is.EqualTo("no"));
        Assert.That(details.GetProperty("Job").GetString(), Is.Not.Empty);
        Assert.That(details.GetProperty("Simulated ping").GetString(), Is.EqualTo("off"));
        Assert.That(File.Exists(Path.Combine(Directory.GetDirectories(folder).Single(), "logs.tar.br")), Is.True, "logs go along unless the box is cleared");

        screen.Click(Text("Write another"));
        screen.Click(Text("I have an idea or a comment"));
        screen.Click(Text("Send my logs from"));
        (Plugin.Config.SimulatePing, Plugin.Config.SimulatedPingSource, Plugin.Config.CustomPingMs) = (true, PingSetting.Custom, 120);
        screen.WriteFeedback("More fights please.");
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");
        var second = Reports().Single(r => r.GetProperty("kind").GetString() == "feedback");
        Assert.That(second.GetProperty("description").GetString(), Is.EqualTo("More fights please."));
        Assert.That(second.GetProperty("details").GetProperty("Simulated ping").GetString(), Is.EqualTo("120 ms"));
        Assert.That(Directory.GetDirectories(folder).Count(report => File.Exists(Path.Combine(report, "logs.tar.br"))), Is.EqualTo(1));
    }

    [Test]
    public void ReportNamesTheReleaseThePlayerHas()
    {
        Environment.SetEnvironmentVariable("ANOMECH_OFFLINE_APP_VERSION", "12.3.4");
        try
        {
            Open();
            screen.WriteFeedback("The boss fell over.");
            screen.Click(Text("Send"));
            WaitFor("Sent. Thank you!");
            Assert.That(Reports().Single().GetProperty("version").GetString(), Is.EqualTo("12.3.4"));
        }
        finally
        {
            Environment.SetEnvironmentVariable("ANOMECH_OFFLINE_APP_VERSION", null);
        }
    }

    [Test]
    public void LinuxPlayersReportSaysLinux()
    {
        Environment.SetEnvironmentVariable("XL_WINEONLINUX", "true");
        Environment.SetEnvironmentVariable("ANOMECH_OFFLINE_APP_SYSTEM", "Debian GNU/Linux 13 (trixie)");
        try
        {
            Open();
            screen.WriteFeedback("The boss fell over.");
            screen.Click(Text("Send"));
            WaitFor("Sent. Thank you!");
            Assert.That(Reports().Single().GetProperty("details").GetProperty("System").GetString(), Does.StartWith("Debian GNU/Linux 13 (trixie), "));
        }
        finally
        {
            Environment.SetEnvironmentVariable("XL_WINEONLINUX", null);
            Environment.SetEnvironmentVariable("ANOMECH_OFFLINE_APP_SYSTEM", null);
        }
    }

    [Test]
    public void GuestsReportNamesTheHostsStrat()
    {
        Open();
        var scenario = screen.Game.Catalog.Scenarios.Single(s => s is FruP3UltimateRelativityScenario);
        screen.PlayAsGuestOf(scenario, strat: 1);
        screen.WriteFeedback("The boss fell over.");
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");
        var details = Reports().Single().GetProperty("details");
        Assert.That(details.GetProperty("Strat").GetString(), Does.StartWith(scenario.AiStrats[1].Name));
        Assert.That(details.GetProperty("Scenario").GetString(), Does.EndWith("(over)"));
        Assert.That(details.GetProperty("Outcome").GetString(), Is.EqualTo("over"));
    }

    private static TimeSpan TimeCovered(JsonElement report)
    {
        var times = report.GetProperty("details").GetProperty("Logs").GetString()!.Split(", ")[0].Split(" to ").Select(at => DateTime.Parse(at, CultureInfo.InvariantCulture)).ToArray();
        return times[1] - times[0];
    }

    [Test]
    public void LogsOfALongerTimeCanBePicked()
    {
        Open();
        screen.WriteFeedback("It broke this morning.");
        screen.Click(Text("the past hour"));
        Assert.That(screen.Dropdown.Select(t => t.Text), Is.EqualTo(new[]
        {
            "the past hour", "the past 3 hours", "the past 6 hours", "the past 12 hours", "the past day", "the past 3 days", "the past week",
        }));
        screen.Click(screen.Dropdown.Single(t => t.Text == "the past day"));
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");
        Assert.That(TimeCovered(Reports().Single()), Is.EqualTo(TimeSpan.FromDays(1)));

        screen.Click(Text("Write another"));
        screen.WriteFeedback("It broke now.");
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");
        Assert.That(Reports().Select(TimeCovered), Has.One.EqualTo(TimeSpan.FromHours(1)), "back at the past hour for the next one");
    }

    [Test]
    public void MenusRedBarOpensIt()
    {
        Open(typed: false);
        screen.ArriveInInn();
        Assert.That(screen.Feedback, Is.Empty);
        var button = screen.Contents.Single(t => t.Text == "Send feedback");
        Assert.That(screen.InTitleBar(button), Is.True);
        Assert.That(screen.FeedbackIcon, Is.False);
        screen.Click(button);
        Assert.That(Text("Something went wrong"), Is.Not.Null);
        screen.DoubleClickTitle();
        Assert.That(screen.MenuMinimized, Is.True);
        Assert.That(screen.FeedbackIcon, Is.True, "minimized, an icon stands in for the words");
    }

    private const string Email = "danielsuarez369@protonmail.com";

    // The button right of a text. One this small cuts off the p and y in the test's font.
    private void ClickCopyBeside(string text)
    {
        var beside = Text(text);
        screen.Click(screen.Feedback.Single(t => t.Text.StartsWith("Co") && Math.Abs(t.Min.Y - beside.Min.Y) < 4f));
    }

    [Test]
    public void SentReportsNumberIsTheOneItsStoredUnder()
    {
        Open();
        for (var i = 0; i < 2; i++)
        {
            var before = Directory.GetDirectories(folder);
            screen.WriteFeedback("The boss fell over.");
            screen.Click(Text("Send"));
            WaitFor("Sent. Thank you!");
            var number = Path.GetFileName(Directory.GetDirectories(folder).Except(before).Single()).Split('-')[^1];
            ClickCopyBeside($"Your report number is {number}");
            Assert.That(screen.Copied, Is.EqualTo(number));
            screen.Click(Text("Write another"));
        }
    }

    [Test]
    public void AfterSendingItSaysWhereToAddMore()
    {
        Open();
        screen.WriteFeedback("The boss fell over.");
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");
        Assert.That(string.Join(" ", screen.Feedback.Select(t => t.Text)), Does.Contain("share additional info"));
        foreach (var contact in (string[])[Email, "Evernow"])
        {
            ClickCopyBeside(contact);
            Assert.That(screen.Copied, Is.EqualTo(contact));
        }
        Assert.That(Text("Open an issue").Min.Y, Is.EqualTo(Text("GitHub").Min.Y).Within(4f));
        Assert.That(screen.Feedback.Select(t => t.Text), Has.Some.Contains("everyone can read"));
    }

    [Test]
    public void OtherWaysToReachUsAreNamed()
    {
        Open(relayTakesFeedback: false);
        Assert.That(screen.Feedback.Select(t => t.Text), Has.Some.Contains("Evernow on Discord").And.Some.EqualTo(Email));
        Assert.That(screen.Feedback.Select(t => t.Text), Has.None.Contains("GitHub"));
        screen.WriteFeedback("The boss fell over.");
        screen.Click(Text("Send"));
        WaitFor("The server isn't taking feedback");
        Assert.That(screen.Feedback.Select(t => t.Text), Has.Some.Contains("GitHub").And.Some.EqualTo(Email));
        screen.Click(Text("Open the folder with the file"));
        Assert.That(File.Exists(screen.ShownFile), Is.True);
        Assert.That(Text(Path.GetFileName(screen.ShownFile)!), Is.Not.Null, "named, so it's recognized there");
    }

    [Test]
    public void NothingIsSentWithoutWords()
    {
        Open();
        screen.Click(Text("Send"));
        Assert.That(Text("Send").Strength, Is.LessThan(1f));
        Assert.That(Directory.GetDirectories(folder), Is.Empty);
    }

    [Test]
    public void TextStaysWhenItCouldntBeSent()
    {
        Open(relayTakesFeedback: false);
        screen.WriteFeedback("The boss fell over.");
        screen.Click(Text("Send"));
        WaitFor("The server isn't taking feedback");
        Assert.That(Text("Send").Strength, Is.EqualTo(1f), "what they wrote can be sent again");
    }

    [Test]
    public void LongLinesAreBrokenBetweenWords()
    {
        Open();
        var words = string.Join(" ", Enumerable.Range(0, 60).Select(i => $"word{i}"));
        screen.WriteFeedback(words);
        screen.Click(Text("Send"));
        WaitFor("Sent. Thank you!");
        var sent = Reports().Single().GetProperty("description").GetString()!;
        Assert.That(sent.Replace('\n', ' '), Is.EqualTo(words), "nothing added, lost or moved");
        Assert.That(sent.Split('\n').Max(line => line.Length), Is.LessThanOrEqualTo(62));
        Assert.That(sent.Split('\n'), Has.Length.InRange(6, 12));
    }
}

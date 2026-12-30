using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using AnoMech.Core;
using AnoMech.Feedback;

namespace AnoMech.Tests;

public class RecentLogsTests
{
    private LogFolder folder = null!;

    [SetUp]
    public void NewFolder() => folder = new LogFolder();

    [TearDown]
    public void DeleteFolder() => folder.Dispose();

    private Dictionary<string, string> PackedSince(DateTime since, LogSources? sources = null)
    {
        DiagnosticLog.Flush();
        using var packed = new MemoryStream();
        RecentLogs.Pack(packed, sources ?? folder.Sources, since, "the report", CancellationToken.None);
        packed.Position = 0;
        return LogFolder.Unpack(packed);
    }

    private static string[] Said(string log) => [.. Regex.Matches(log, @"^\d\d:\d\d:\d\d\.\d{3} (.*)$", RegexOptions.Multiline).Select(line => line.Groups[1].Value)];

    [TestCase(false, TestName = "PastHourAcrossMidnight")]
    [TestCase(true, TestName = "PastHourAcrossMidnightInSeveralSegments")]
    public void PastHourAcrossMidnight(bool rotated)
    {
        var midnight = new DateTime(2026, 3, 2);
        void Next() { if (rotated) DiagnosticLog.RotateNow(); }
        folder.LogAt(midnight.AddDays(-1).AddMinutes(10), "a day earlier, at a time that would fit");
        folder.LogAt(midnight.AddMinutes(-50), "more than an hour ago");
        Next();
        folder.LogAt(midnight.AddMinutes(-20), "before midnight");
        folder.LogAt(midnight.AddMinutes(-1), "just before midnight");
        folder.LogAt(midnight.AddMinutes(5), "after midnight");
        Next();
        folder.LogAt(midnight.AddMinutes(20), "just now\nwith a second line");

        var log = LogFolder.Sessions(PackedSince(midnight.AddMinutes(25).AddHours(-1)));
        Assert.That(Said(log), Is.EqualTo(new[] { "before midnight", "just before midnight", "after midnight", "just now" }));
        Assert.That(log, Does.Contain("just now\nwith a second line"));
        Assert.That(log.IndexOf("# 2026-03-02", StringComparison.Ordinal), Is.InRange(log.IndexOf("just before", StringComparison.Ordinal), log.IndexOf("after midnight", StringComparison.Ordinal)), "it says where the day changed");
    }

    [Test]
    public void EachSessionIsAFileNamedAsInTheLogFolder()
    {
        var noon = new DateTime(2026, 3, 1, 12, 0, 0);
        void EndAt(DateTime time)
        {
            folder.Now = time;
            DiagnosticLog.RotateNow();
            DiagnosticLog.Flush();
        }
        folder.LogAt(noon.AddHours(-2), "before the hour, in a session that ended within it");
        EndAt(noon.AddMinutes(5));
        folder.LogAt(noon.AddMinutes(10), "the first session");
        EndAt(noon.AddMinutes(15));
        folder.LogAt(noon.AddMinutes(20), "the second session");
        EndAt(noon.AddMinutes(25));
        folder.LogAt(noon.AddMinutes(30), "still going");

        var sessions = PackedSince(noon).Where(file => file.Key.StartsWith("anomech-logs/")).ToList();
        Assert.That(sessions.Select(file => Said(file.Value).Single()), Is.EqualTo(new[] { "the first session", "the second session", "still going" }));
        Assert.That(sessions.Select(file => file.Value), Has.All.StartsWith("# AnoMech build="));
        var names = sessions.Select(file => file.Key["anomech-logs/".Length..]).ToList();
        Assert.That(names[2], Is.EqualTo("AnoMech-active.log"));
        foreach (var (name, line) in names.Zip(new[] { "the first session", "the second session" }))
        {
            using var kept = new StreamReader(new GZipStream(File.OpenRead(Path.Combine(DiagnosticLog.LogDirectory!, name + ".gz")), CompressionMode.Decompress));
            Assert.That(kept.ReadToEnd(), Does.Contain(line));
        }
    }

    // The log is cut into a new file, moved and compressed all the while somebody is packing it.
    [Test]
    public void LogBeingWrittenAndRotatedIsPackedWhole()
    {
        var written = 0;
        var done = false;
        var writer = new Thread(() =>
        {
            while (!Volatile.Read(ref done))
            {
                DiagnosticLog.Info($"line {written}");
                Interlocked.Increment(ref written);
                if (written % 40 == 0) DiagnosticLog.RotateNow();
                if (written % 10 == 0) Thread.Sleep(1);
            }
        });
        writer.Start();
        try
        {
            for (var i = 0; i < 25; i++)
            {
                var before = Volatile.Read(ref written);
                DiagnosticLog.Flush();
                var numbers = Said(LogFolder.Sessions(PackedSince(DateTime.Now.AddHours(-1)))).Where(line => line.StartsWith("line ")).Select(line => int.Parse(line[5..])).ToList();
                Assert.That(numbers, Has.Count.GreaterThanOrEqualTo(before), "everything written before the click");
                // The last one can be half written.
                Assert.That(numbers.SkipLast(1), Is.EqualTo(Enumerable.Range(0, numbers.Count - 1)), "each line once, in order");
            }
        }
        finally
        {
            done = true;
            writer.Join();
        }
    }

    [TestCase(false)]
    [TestCase(true)]
    public void DalamudsLogIsCutToTheHour(bool ownLinesOnly)
    {
        var now = new DateTime(2026, 3, 2, 0, 30, 0);
        var path = Path.Combine(folder.Logs, "dalamud.log");
        var lines = new StringBuilder();
        for (var time = now.AddHours(-3); time < now; time = time.AddSeconds(1))
        {
            lines.Append($"{time:yyyy-MM-dd HH:mm:ss.fff} -05:00 [INF] [AnoMech] ours {time:HH:mm:ss}\r\n");
            lines.Append($"{time:yyyy-MM-dd HH:mm:ss.fff} -05:00 [ERR] [OtherPlugin] theirs {time:HH:mm:ss} says [INF] [AnoMech] {new string('x', 300)}\r\n   at Their.Code()\r\n");
        }
        File.WriteAllText(path, lines.ToString());
        Assert.That(new FileInfo(path).Length, Is.GreaterThan(3 << 20), "more than the first look back");

        var log = PackedSince(now.AddHours(-1), folder.Sources with { DalamudLogs = [Path.Combine(folder.Logs, "missing.log"), path], OwnLinesOnly = ownLinesOnly })["dalamud.log"];
        Assert.That(log, Does.StartWith("2026-03-01 23:30:00.000 "));
        Assert.That(Regex.Matches(log, "ours").Count, Is.EqualTo(3600));
        Assert.That(Regex.Matches(log, "theirs").Count, Is.EqualTo(ownLinesOnly ? 0 : 3600));
        Assert.That(Regex.Matches(log, @"at Their\.Code").Count, Is.EqualTo(ownLinesOnly ? 0 : 3600));
    }

    [Test]
    public void StandaloneAppsOwnLogsComeAlong()
    {
        void Write(string name, string text, double hoursAgo)
        {
            File.WriteAllText(Path.Combine(folder.Logs, name), text);
            File.SetLastWriteTime(Path.Combine(folder.Logs, name), DateTime.Now.AddHours(-hoursAgo));
        }
        Write("launcher.log", "18:24:08.264 how the game was started", 5);
        Write("launcher.old.log", "the start before", 30);
        Write("dalamud.crashhandler.log", "[12:00:00 CRASHHANDLER/INF] " + new string('x', 600_000) + "\nthe end of it", 0.1);
        Write("dalamud_appcrash_20260301_120000_1.log", "a crash just now", 0.1);
        Write("dalamud_appcrash_20250301_120000_1.log", "an old crash", 9000);
        Write("dalamud.injector.log", "every start argument", 0.1);
        DiagnosticLog.Fatal("the guard ended the game");

        var packed = PackedSince(DateTime.Now.AddHours(-1), folder.Sources with { DiagnosticFolder = Path.Combine(folder.Root, "plugin", "anomech-logs"), AppFolder = folder.Logs });
        Assert.That(packed.Keys, Is.SupersetOf(new[] { "report.txt", "anomech-logs/AnoMech-active.log", "launcher.log", "dalamud.crashhandler.log", "dalamud_appcrash_20260301_120000_1.log" }));
        Assert.That(packed.Keys, Has.None.EqualTo("launcher.old.log").And.None.EqualTo("dalamud_appcrash_20250301_120000_1.log").And.None.EqualTo("dalamud.injector.log"));
        Assert.That(packed["report.txt"], Is.EqualTo("the report"));
        Assert.That(packed["dalamud.crashhandler.log"], Is.EqualTo("the end of it\n"), "only the end of a long one");
        Assert.That(packed.Single(file => file.Key.StartsWith("AnoMech-FATAL-")).Value, Does.Contain("the guard ended the game"));
    }

    [Test]
    public void ReportStillGoesWhenNoLogCanBeRead()
    {
        var nowhere = Path.Combine(folder.Root, "nowhere");
        var packed = PackedSince(DateTime.Now.AddHours(-1), new LogSources(nowhere, [Path.Combine(nowhere, "dalamud.log")], true, nowhere, new LogMask([])));
        Assert.That(packed["report.txt"], Is.EqualTo("the report"));
    }

    [TestCase(@"loaded C:\Users\Jane Doe\AppData\Local\x.dll", @"loaded C:\Users\(hidden)\AppData\Local\x.dll")]
    [TestCase(@"C:\\Users\\somebody\\AppData", @"C:\\Users\\(hidden)\\AppData")]
    [TestCase("Z:/home/deck/.local/share, then /home/jdoe", "Z:/home/(hidden)/.local/share, then /home/(hidden)")]
    [TestCase(@"reads Z:\media\jane\Games\sqpack", @"reads Z:\media\(hidden)\Games\sqpack")]
    [TestCase("from /run/media/jane/Games and /media/jane", "from /run/media/(hidden)/Games and /media/(hidden)")]
    [TestCase(@"played C:\Windows\Media\ding.wav", @"played C:\Windows\Media\ding.wav")]
    [TestCase("[Pad] Counts: window not active (foreground: 60904 class 'MozillaWindowClass' title 'Jane's mail | jane@example.test' pid 46136); enum 2",
        "[Pad] Counts: window not active (foreground: 60904 class 'MozillaWindowClass' title '(hidden)' pid 46136); enum 2")]
    [TestCase("character FFXIV_CHR0040002E12345678, seven players", "character FFXIV_CHR(hidden), seven players")]
    [TestCase("[Offline] Starting: character 0040002E12345678, Paladin level 100", "[Offline] Starting: character (hidden), Paladin level 100")]
    [TestCase("# AnoMech build=0040002E12345678 started", "# AnoMech build=0040002E12345678 started")]
    [TestCase("refused (203.0.113.9:7890)", "refused ((hidden))")]
    [TestCase("refused [2001:db8::1]:443 twice", "refused (hidden) twice")]
    [TestCase("Connected to wss://my-relay.example.test/join/ABC", "Connected to wss://(hidden)/join/ABC")]
    [TestCase("version 0.0.12.0 of build 1.2.3.4, at 12:30:05.123", "version 0.0.12.0 of build 1.2.3.4, at 12:30:05.123")]
    [TestCase("Jane Doe took 123 from Hello World", "Jane Doe took 123 from Hello World")]
    public void LinesSayNothingAboutThePc(string line, string expected)
        => Assert.That(new LogMask(["Jane Doe", "jdoe"], "my-relay.example.test", "", null, "abc").Of(line), Is.EqualTo(expected));
}

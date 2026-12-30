using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using AnoMech.Network;

namespace AnoMech.Relay;

internal sealed record StoredFeedback(string Id, DateTime ReceivedUtc, long LogBytes, FeedbackReport Report);

// The reports on disk: a folder each, named so the oldest sorts first, with the logs exactly as
// they came. Only what these names match is ever deleted.
internal sealed class FeedbackStore
{
    private const string ReportFile = "report.json";
    private const string LogsFile = "logs.tar.br";
    private const string UnsentFile = "mail-unsent";
    private const string ReceivingPrefix = ".receiving-";
    private const string StampFormat = "yyyyMMdd-HHmmss";
    private const int IdLength = 6;

    private static readonly JsonSerializerOptions Json = new(FeedbackWire.Json) { WriteIndented = true };

    private readonly RelayFeedbackOptions options;
    private readonly IRelayLog log;
    private readonly Func<long> freeBytes;
    private readonly object gate = new();
    private readonly SortedDictionary<string, long> reports = new(StringComparer.Ordinal);
    private long storedBytes;

    // freeBytes: null asks the disk the folder is on.
    public FeedbackStore(RelayFeedbackOptions options, IRelayLog log, Func<long>? freeBytes = null)
    {
        this.options = options;
        this.log = log;
        Root = Path.GetFullPath(options.Folder);
        this.freeBytes = freeBytes ?? (() => new DriveInfo(Root).AvailableFreeSpace);
        CreatePrivate(Root);
        foreach (var folder in new DirectoryInfo(Root).GetDirectories())
        {
            if (folder.Name.StartsWith(ReceivingPrefix, StringComparison.Ordinal)) Delete(folder.FullName);
            else if (IsReport(folder.Name)) Count(folder.Name, folder.GetFiles().Sum(file => file.Length));
        }
        Trim();
    }

    public string Root { get; }
    public int Reports { get { lock (gate) return reports.Count; } }
    public long StoredBytes { get { lock (gate) return storedBytes; } }

    // False when not even deleting every report would leave the disk its free space.
    public bool HasRoomFor(long bytes)
    {
        lock (gate) return bytes <= options.MaxStoredBytes && freeBytes() + storedBytes - bytes >= options.KeepFreeBytes;
    }

    // Where a report's logs are written while they arrive. Whoever asked passes it to Keep or Drop.
    public string Receive() => CreatePrivate(Path.Combine(Root, ReceivingPrefix + Guid.NewGuid().ToString("N")));

    public string LogsIn(string receiving) => Path.Combine(receiving, LogsFile);

    public void Drop(string receiving) => Delete(receiving);

    // Returns the stored report's folder name. unsent: a mail about it is still to go out.
    public (string Name, StoredFeedback Feedback) Keep(string receiving, FeedbackReport report, long logBytes, DateTime nowUtc, bool unsent)
    {
        var id = RandomNumberGenerator.GetString(RelayWire.CodeAlphabet, IdLength);
        var feedback = new StoredFeedback(id, nowUtc, logBytes, report);
        File.WriteAllText(Path.Combine(receiving, ReportFile), JsonSerializer.Serialize(feedback, Json));
        if (unsent) File.WriteAllBytes(Path.Combine(receiving, UnsentFile), []);
        var name = $"{nowUtc.ToString(StampFormat, CultureInfo.InvariantCulture)}-{id}";
        Directory.Move(receiving, FolderOf(name));
        Count(name, new DirectoryInfo(FolderOf(name)).GetFiles().Sum(file => file.Length));
        Trim();
        return (name, feedback);
    }

    // Null when the report was deleted for room, or can't be read.
    public StoredFeedback? Read(string name)
    {
        try
        {
            return JsonSerializer.Deserialize<StoredFeedback>(File.ReadAllText(Path.Combine(FolderOf(name), ReportFile)), Json);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return null;
        }
    }

    // Null when the report came without logs.
    public string? LogsOf(string name) => LogsIn(FolderOf(name)) is var path && File.Exists(path) ? path : null;

    public IReadOnlyList<string> Unsent()
    {
        lock (gate) return [.. reports.Keys.Where(name => File.Exists(Path.Combine(FolderOf(name), UnsentFile)))];
    }

    public void MarkSent(string name)
    {
        try { File.Delete(Path.Combine(FolderOf(name), UnsentFile)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.Warn($"[feedback] {name}: its mail went out, but that couldn't be noted: {e.Message}"); }
    }

    private string FolderOf(string name) => Path.Combine(Root, name);

    private void Count(string name, long bytes)
    {
        lock (gate)
        {
            reports[name] = bytes;
            storedBytes += bytes;
        }
    }

    // The newest always stays: it was only taken because there is room for it.
    private void Trim()
    {
        lock (gate)
        {
            while (reports.Count > 1 && (storedBytes > options.MaxStoredBytes || freeBytes() < options.KeepFreeBytes))
            {
                var (oldest, bytes) = reports.First();
                var unsent = File.Exists(Path.Combine(FolderOf(oldest), UnsentFile));
                Delete(FolderOf(oldest));
                reports.Remove(oldest);
                storedBytes -= bytes;
                log.Info($"[feedback] deleted {oldest} ({bytes / 1024} KB) to make room{(unsent ? ", before its mail could be sent" : "")}: "
                         + $"{reports.Count} reports, {storedBytes / (1024 * 1024)} MB kept.");
            }
        }
    }

    private void Delete(string folder)
    {
        try { Directory.Delete(folder, true); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { log.Warn($"[feedback] couldn't delete {folder}: {e.Message}"); }
    }

    private static bool IsReport(string name)
        => name.Length == StampFormat.Length + 1 + IdLength && name[StampFormat.Length] == '-'
           && DateTime.TryParseExact(name[..StampFormat.Length], StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    // Players' logs: nobody else on the machine gets to read them.
    private static string CreatePrivate(string folder)
    {
        if (OperatingSystem.IsWindows()) Directory.CreateDirectory(folder);
        else Directory.CreateDirectory(folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return folder;
    }
}

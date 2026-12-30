using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using AnoMech.Core;

namespace AnoMech.Feedback;

// Where the logs are. DalamudLogs: oldest first; only this plugin's lines of them when OwnLinesOnly.
// AppFolder: what the standalone app itself logs; null in the normal game.
internal sealed record LogSources(string? DiagnosticFolder, string[] DalamudLogs, bool OwnLinesOnly, string? AppFolder, LogMask Mask);

// The logs since a moment, in one file. Reads files other code is writing, moving and compressing
// meanwhile, and leaves out what it can't read rather than fail.
internal static class RecentLogs
{
    private const string OwnTag = "] [AnoMech] ";
    private const int TailBytes = 512 * 1024;
    public const string SessionsFolder = "anomech-logs/";

    // As a .tar.br, a third of a ZIP's size.
    public static void Pack(Stream packed, LogSources from, DateTime since, string report, CancellationToken token)
    {
        // 10 saves a fifth more than 9 and is several times slower: minutes, for days of logs.
        var quality = DateTime.Now - since < TimeSpan.FromHours(13) ? 10 : 9;
        using var brotli = new BrotliStream(packed, new BrotliCompressionOptions { Quality = quality }, leaveOpen: true);
        using var tar = new TarWriter(brotli);
        void Add(string name, Action<TextWriter> write)
        {
            // An entry starts with its length, so its text is written out first.
            using var text = TempFile();
            using (var writer = new StreamWriter(text, new UTF8Encoding(false), 64 * 1024, leaveOpen: true)) write(writer);
            text.Position = 0;
            // Only the async one can be cancelled.
            tar.WriteEntryAsync(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = text }, token).GetAwaiter().GetResult();
        }
        Collect(Add, from, since, report, token);
    }

    // As a ZIP, which every PC opens and GitHub takes. from: null for the report alone.
    public static void Zip(Stream zip, LogSources? from, DateTime since, string report, CancellationToken token)
    {
        using var archive = new ZipArchive(zip, ZipArchiveMode.Create, leaveOpen: true);
        void Add(string name, Action<TextWriter> write)
        {
            using var writer = new StreamWriter(archive.CreateEntry(name, CompressionLevel.SmallestSize).Open(), new UTF8Encoding(false), 64 * 1024);
            write(writer);
        }
        Collect(Add, from, since, report, token);
    }

    private static void Collect(Action<string, Action<TextWriter>> add, LogSources? from, DateTime since, string report, CancellationToken token)
    {
        add("report.txt", to => to.Write(report));
        if (from is null) return;
        if (from.DiagnosticFolder is { } folder)
        {
            AddSessions(add, folder, since, from.Mask, token);
            foreach (var note in Written(folder, "AnoMech-FATAL-*.txt", since)) add(note.Name, to => CopyTail(note, from.Mask, to));
        }
        add("dalamud.log", to =>
        {
            foreach (var log in from.DalamudLogs) CopyDalamud(log, since, from.OwnLinesOnly, from.Mask, to, token);
        });
        if (from.AppFolder is not { } app) return;
        // How this game was started, however long ago that was.
        foreach (var log in Written(app, "launcher.log", DateTime.MinValue)
                     .Concat(new[] { "launcher.old.log", "steam-input.log", "dalamud.crashhandler.log", "dalamud_appcrash_*.log" }.SelectMany(name => Written(app, name, since))))
            add(log.Name, to => CopyTail(log, from.Mask, to));
    }

    // Deletes itself once closed.
    public static FileStream TempFile() => new(Path.Combine(Path.GetTempPath(), $"anomech-feedback-{Guid.NewGuid():N}.tmp"), FileMode.CreateNew,
        FileAccess.ReadWrite, FileShare.None, 64 * 1024, FileOptions.DeleteOnClose);

    private static FileInfo[] Written(string folder, string pattern, DateTime since)
    {
        try { return [.. new DirectoryInfo(folder).GetFiles(pattern).Where(file => file.LastWriteTime >= since)]; }
        catch (Exception e) when (Unreadable(e)) { return []; }
    }

    // ---- This plugin's own log ----

    // One piece of the log, up to its first line. The log is cut into these by size and by stay
    // (DiagnosticLog), and each says when it was begun.
    private sealed record Segment(string File, StreamReader Reader, string Header, DateTime Started, string? FirstLine);

    // Each segment with a line since then, oldest first, under its own name in the log folder.
    private static void AddSessions(Action<string, Action<TextWriter>> add, string folder, DateTime since, LogMask mask, CancellationToken token)
    {
        var segments = OpenSegments(folder, since);
        try
        {
            // Within one second by their first lines, which begin with a finer time.
            foreach (var segment in segments.OrderBy(segment => segment.Started).ThenBy(segment => segment.FirstLine, StringComparer.Ordinal))
            {
                using var lines = LinesSince(segment, since, mask, token).GetEnumerator();
                if (!lines.MoveNext()) continue;
                add(SessionsFolder + NameOf(segment.File), to =>
                {
                    do to.WriteLine(lines.Current);
                    while (lines.MoveNext());
                });
            }
        }
        finally
        {
            foreach (var segment in segments) segment.Reader.Dispose();
        }
    }

    private static string NameOf(string file)
        => file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(file) : Path.GetFileName(file);

    private static List<Segment> OpenSegments(string folder, DateTime since)
    {
        var opened = new List<Segment>();
        var done = new HashSet<string>();
        // Listed until nothing new turns up: one being moved or compressed meanwhile is back under
        // another name, its own possibly on the next one already.
        for (var attempt = 0; attempt < 20; attempt++)
        {
            var busy = false;
            var files = Files().Where(file => !done.Contains(file)).ToList();
            if (files.Count == 0) break;
            foreach (var file in files)
            {
                try
                {
                    var segment = Open(file);
                    done.Add(file);
                    if (segment is null) continue;
                    if (opened.Any(other => other.Header == segment.Header && other.FirstLine == segment.FirstLine)) segment.Reader.Dispose();
                    else opened.Add(segment);
                }
                catch (InvalidDataException) { done.Add(file); }
                catch (Exception e) when (Unreadable(e)) { busy = true; }
            }
            if (busy) Thread.Sleep(100);
        }
        return opened;

        string[] Files()
        {
            try { return [.. DiagnosticLog.SegmentsSince(folder, since)]; }
            catch (Exception e) when (Unreadable(e)) { return []; }
        }
    }

    private static Segment? Open(string file)
    {
        Stream stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (file.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) stream = new GZipStream(stream, CompressionMode.Decompress);
        var reader = new StreamReader(stream);
        try
        {
            if (reader.ReadLine() is { } header && DiagnosticLog.StartOf(header) is { } started) return new Segment(file, reader, header, started, reader.ReadLine());
        }
        catch
        {
            reader.Dispose();
            throw;
        }
        reader.Dispose();
        return null;
    }

    private static IEnumerable<string> LinesSince(Segment segment, DateTime since, LogMask mask, CancellationToken token)
    {
        var date = segment.Started.Date;
        // What has no time of its own belongs to the line above it.
        var wanted = false;
        var begun = false;
        string? unreadable = null;
        for (var line = segment.FirstLine; line != null; line = Next())
        {
            token.ThrowIfCancellationRequested();
            if (DateOf(line) is { } day) date = day;
            else if (TimeOf(line) is { } time) wanted = date + time >= since;
            if (!wanted) continue;
            if (!begun)
            {
                begun = true;
                yield return segment.Header;
                if (DateOf(line) is null) yield return DiagnosticLog.DateLine(date);
            }
            yield return mask.Of(line);
        }
        if (unreadable != null) yield return $"(the rest of this part couldn't be read: {unreadable})";

        string? Next()
        {
            try { return segment.Reader.ReadLine(); }
            catch (Exception e) when (e is InvalidDataException || Unreadable(e))
            {
                unreadable = e.GetType().Name;
                return null;
            }
        }
    }

    private static DateTime? DateOf(string line)
        => line.StartsWith(DiagnosticLog.DateMark, StringComparison.Ordinal) && DateTime.TryParseExact(line.AsSpan(DiagnosticLog.DateMark.Length), DiagnosticLog.DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    private static TimeSpan? TimeOf(string line)
        => line.Length > 12 && line[12] == ' ' && TimeSpan.TryParseExact(line.AsSpan(0, 12), @"hh\:mm\:ss\.fff", CultureInfo.InvariantCulture, out var time) ? time : null;

    // ---- The others ----

    // Dalamud's lines carry their date, and its log can be a hundred megabytes: read from as far
    // back as it takes to meet a line that's too old.
    private static void CopyDalamud(string path, DateTime since, bool ownLinesOnly, LogMask mask, TextWriter to, CancellationToken token)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var (length, start) = (stream.Length, 0L);
            for (var back = 1L << 20; back < length && start == 0; back *= 4)
                if (FirstTimeAt(stream, length - back) < since) start = length - back;
            stream.Position = start;
            using var reader = new StreamReader(stream);
            var wanted = false;
            while (reader.ReadLine() is { } line)
            {
                token.ThrowIfCancellationRequested();
                if (DalamudTimeOf(line) is { } at) wanted = at >= since && (!ownLinesOnly || line.IndexOf(OwnTag, StringComparison.Ordinal) is > 0 and < 48);
                if (wanted) to.WriteLine(mask.Of(line));
            }
        }
        catch (Exception e) when (Unreadable(e)) { }
    }

    private static DateTime? FirstTimeAt(Stream stream, long position)
    {
        stream.Position = position;
        using var reader = new StreamReader(stream, leaveOpen: true);
        while (reader.ReadLine() is { } line)
            if (DalamudTimeOf(line) is { } at) return at;
        return null;
    }

    private static DateTime? DalamudTimeOf(string line)
        => line.Length > 24 && DateTime.TryParseExact(line.AsSpan(0, 23), "yyyy-MM-dd HH:mm:ss.fff", CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) ? at : null;

    private static void CopyTail(FileInfo file, LogMask mask, TextWriter to)
    {
        try
        {
            using var stream = new FileStream(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);
            if (stream.Length > TailBytes)
            {
                stream.Position = stream.Length - TailBytes;
                reader.ReadLine();
            }
            while (reader.ReadLine() is { } line) to.WriteLine(mask.Of(line));
        }
        catch (Exception e) when (Unreadable(e)) { }
    }

    private static bool Unreadable(Exception e) => e is IOException or UnauthorizedAccessException;
}

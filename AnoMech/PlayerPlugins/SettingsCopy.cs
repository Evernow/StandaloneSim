using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace AnoMech.PlayerPlugins;

// Why newer settings in the player's normal game weren't taken over.
internal enum SettingsLeft
{
    None,
    ChangedHereToo,
    TooLarge,
}

// The app's copy of a folder `name`, and of `name`.json beside it, in the player's normal game. It
// follows what changes there and keeps what changed in the app. Plugins rewrite their files without
// changing them, so only the contents count. The launcher compiles this file too.
internal sealed class SettingsCopy(string from, string to, string name, string recordFile, Func<string, string>? adapt = null)
{
    private const string Folder = "player-plugins-copied";
    // Each start waits for it.
    private const long LargestUpdate = 200L << 20;
    private const long LargestMerge = 20L << 20;
    // Records a plugin keeps beside its settings; BossMod's replays run to gigabytes.
    private static readonly string[] Records = ["replays", "backups", "logs"];

    // A file as it was on both sides when they last matched.
    private sealed record Copied(long Length, DateTime Written, string Theirs, string Ours);

    private sealed class Record
    {
        public bool Told { get; set; }
        public Dictionary<string, Copied> Files { get; set; } = [];
    }

    private readonly string unfinished = Path.Combine(to, name + ".new");
    // The .json files as they last matched: what each side changed since shows only against those.
    private readonly string matched = Path.ChangeExtension(recordFile, null);

    public static string RecordFile(string own, string name) => Path.Combine(own, Folder, name + ".json");

    public long Size => Theirs().Sum(f => f.File.Length);

    // Everything anew. The app's own stays until the whole copy is there.
    public void Take()
    {
        var record = new Record();
        ClearUnfinished();
        foreach (var (file, relative) in Theirs())
        {
            var (now, json) = Read(file);
            Stage(file, relative, json);
            record.Files[relative] = now;
        }
        var folder = Path.Combine(to, name);
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        if (Directory.Exists(Path.Combine(unfinished, name))) Directory.Move(Path.Combine(unfinished, name), folder);
        Remove(folder + ".json");
        if (File.Exists(Path.Combine(unfinished, name + ".json"))) File.Move(Path.Combine(unfinished, name + ".json"), folder + ".json");
        ClearUnfinished();
        if (Directory.Exists(matched)) Directory.Delete(matched, recursive: true);
        foreach (var relative in record.Files.Keys) KeepMatched(relative, null);
        Write(record);
    }

    // What changed in the normal game since. copiedAt: when this copy was made, for one from before
    // there were records. IsNew: the player hasn't been told of it.
    public (SettingsLeft Left, bool IsNew) Follow(DateTime copiedAt)
    {
        var theirs = Theirs().ToList();
        if (theirs.Count == 0) return default;
        var known = ReadRecord();
        var record = known ?? new Record();
        // The small ones first: presets are, and a large one that has to wait doesn't hold them up.
        var changed = theirs.Where(f => record.Files.GetValueOrDefault(f.Relative) is not { } k || k.Length != f.File.Length || k.Written != f.File.LastWriteTimeUtc)
            .OrderBy(f => f.File.Length).ToList();
        var left = SettingsLeft.None;
        var budget = LargestUpdate;
        var take = new List<(FileInfo File, string Relative, byte[]? Json, byte[]? Merged, Copied Now)>();
        foreach (var (file, relative) in changed)
        {
            if (known is not null && (budget -= file.Length) < 0)
            {
                if (left == SettingsLeft.None) left = SettingsLeft.TooLarge;
                continue;
            }
            var before = record.Files.GetValueOrDefault(relative);
            Copied now;
            byte[]? json;
            // Held by the normal game: next time.
            try { (now, json) = Read(file); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            if (before?.Theirs == now.Theirs)
            {
                record.Files[relative] = before with { Length = now.Length, Written = now.Written };
                continue;
            }
            var own = new FileInfo(Path.Combine(to, relative));
            var ours = own.Exists ? Hash(own) : "";
            var since = file.CreationTimeUtc > file.LastWriteTimeUtc ? file.CreationTimeUtc : file.LastWriteTimeUtc;
            var asCopied = before is not null ? before.Ours == ours
                : known is not null ? !own.Exists
                : own.Exists ? own.LastWriteTimeUtc <= copiedAt : since > copiedAt;
            if (ours == now.Ours)
            {
                record.Files[relative] = now;
                KeepMatched(relative, json);
            }
            else if (asCopied && (known is not null || (budget -= file.Length) >= 0)) take.Add((file, relative, json, null, now));
            else if (own.Exists && json?.Length <= LargestMerge && SettingsMerge.Of(Matched(relative), File.ReadAllBytes(own.FullName), json) is { } merged)
                take.Add((file, relative, json, merged, now));
            else if (known is null && since <= copiedAt)
            {
                record.Files[relative] = now;
                KeepMatched(relative, json);
            }
            else
            {
                if (!asCopied) left = SettingsLeft.ChangedHereToo;
                else if (left == SettingsLeft.None) left = SettingsLeft.TooLarge;
                // Looked at again next time.
                record.Files[relative] = before ?? new Copied(-1, default, "", asCopied ? ours : "");
            }
        }
        ClearUnfinished();
        foreach (var (file, relative, json, merged, _) in take) Stage(file, relative, merged ?? json);
        foreach (var (_, relative, json, _, now) in take)
        {
            var target = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Move(Path.Combine(unfinished, relative), target, overwrite: true);
            KeepMatched(relative, json);
            record.Files[relative] = now;
        }
        ClearUnfinished();
        var there = theirs.Select(f => f.Relative).ToHashSet();
        var gone = record.Files.Where(f => !there.Contains(f.Key)).ToList();
        foreach (var (relative, before) in gone)
        {
            // The normal game may be replacing it right now.
            if (File.Exists(Path.Combine(from, relative))) continue;
            var ours = new FileInfo(Path.Combine(to, relative));
            if (ours.Exists && Hash(ours) == before.Ours) ours.Delete();
            Remove(Path.Combine(matched, relative));
            record.Files.Remove(relative);
        }
        var told = record.Told;
        record.Told = left != SettingsLeft.None;
        if (known is null || changed.Count > 0 || gone.Count > 0 || told != record.Told) Write(record);
        return (left, record.Told && !told);
    }

    private IEnumerable<(FileInfo File, string Relative)> Theirs()
    {
        var single = new FileInfo(Path.Combine(from, name + ".json"));
        if (single.Exists) yield return (single, single.Name);
        var folder = new DirectoryInfo(Path.Combine(from, name));
        if (!folder.Exists) yield break;
        foreach (var file in Files(folder, name)) yield return file;
    }

    private static IEnumerable<(FileInfo File, string Relative)> Files(DirectoryInfo folder, string relative)
    {
        foreach (var file in folder.EnumerateFiles()) yield return (file, Path.Combine(relative, file.Name));
        foreach (var inner in folder.EnumerateDirectories())
        {
            if (Records.Contains(inner.Name, StringComparer.OrdinalIgnoreCase)) continue;
            foreach (var file in Files(inner, Path.Combine(relative, inner.Name))) yield return file;
        }
    }

    // Json: such a file's contents, as the app gets them.
    private (Copied Now, byte[]? Json) Read(FileInfo file)
    {
        if (!IsJson(file.Name)) return (Now(Hash(file)), null);
        using var bytes = new MemoryStream();
        using (var input = Open(file)) input.CopyTo(bytes);
        var theirs = bytes.ToArray();
        if (adapt is null) return (Now(Hash(theirs)), theirs);
        bytes.Position = 0;
        var text = new StreamReader(bytes).ReadToEnd();
        var adapted = adapt(text);
        return adapted == text ? (Now(Hash(theirs)), theirs) : (Now(Hash(theirs)) with { Ours = Hash(Encoding.UTF8.GetBytes(adapted)) }, Encoding.UTF8.GetBytes(adapted));

        Copied Now(string hash) => new(file.Length, file.LastWriteTimeUtc, hash, hash);
    }

    private static bool IsJson(string name) => name.EndsWith(".json", StringComparison.OrdinalIgnoreCase);

    private byte[]? Matched(string relative) => new FileInfo(Path.Combine(matched, relative)) is { Exists: true } file ? File.ReadAllBytes(file.FullName) : null;

    // json null: as the app's now is.
    private void KeepMatched(string relative, byte[]? json)
    {
        if (!IsJson(relative)) return;
        var file = Path.Combine(matched, relative);
        json ??= File.ReadAllBytes(Path.Combine(to, relative));
        if (json.Length > LargestMerge)
        {
            Remove(file);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file + ".new", json);
        File.Move(file + ".new", file, overwrite: true);
    }

    private void Stage(FileInfo file, string relative, byte[]? contents)
    {
        var target = Path.Combine(unfinished, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (contents is not null) File.WriteAllBytes(target, contents);
        else
            using (var input = Open(file))
            using (var output = File.Create(target))
                input.CopyTo(output);
        var written = file.LastWriteTimeUtc;
        var length = file.Length;
        file.Refresh();
        if (!file.Exists || file.LastWriteTimeUtc != written || file.Length != length) throw new IOException("your normal game was just writing its settings");
        File.SetLastWriteTimeUtc(target, written);
    }

    private static void Remove(string file)
    {
        if (File.Exists(file)) File.Delete(file);
    }

    private void ClearUnfinished()
    {
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
    }

    // The normal game may be running and writing these.
    private static FileStream Open(FileInfo file) => new(file.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);

    private static string Hash(FileInfo file)
    {
        using var input = Open(file);
        return Convert.ToHexString(SHA256.HashData(input));
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private Record? ReadRecord()
    {
        try { return JsonSerializer.Deserialize<Record>(File.ReadAllText(recordFile)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return null; }
    }

    private void Write(Record record)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(recordFile)!);
        File.WriteAllText(recordFile + ".new", JsonSerializer.Serialize(record));
        File.Move(recordFile + ".new", recordFile, overwrite: true);
    }
}

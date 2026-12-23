using System.Text.Json;
using AnoMech.PlayerPlugins;

namespace AnoMech.OfflineApp;

internal sealed record BroughtPlugin(string InternalName, Guid WorkingId, string? Repository);

// Brings the plugins the player picked from their normal game into the app's own plugin folder, as
// copies: XIVLauncher's folder is only ever read.
// `forGame` is a path as the game sees it, Wine's on Linux.
internal sealed class PlayerPluginCopies(string xivLauncher, string appDalamud, int apiLevel, Func<string, string> forGame)
{
    private const string OwnConfigFolder = "AnoMech";
    private const string OfficialRepository = "OFFICIAL";
    private const long LargestSettings = 1L << 30;
    // The app itself, in the player's normal game.
    private static readonly string[] Ours = ["AnoMech", "AnoMechOfflineBoot"];
    // Records a plugin keeps beside its settings; BossMod's replays run to gigabytes.
    private static readonly string[] Records = ["replays", "backups", "logs"];

    private readonly string plugins = Path.Combine(appDalamud, "installedPlugins");
    private readonly string settings = Path.Combine(appDalamud, "pluginConfigs");
    private readonly string realSettings = Path.Combine(xivLauncher, "pluginConfigs");

    private sealed record Installed(string Folder, FoundPlugin Plugin, Guid WorkingId, string? Repository);

    // Whatever goes wrong here costs the player's plugins, never the start.
    public IReadOnlyList<BroughtPlugin> Bring()
    {
        var own = Path.Combine(settings, OwnConfigFolder);
        var found = new FoundPlugins();
        var brought = new List<BroughtPlugin>();
        try
        {
            var picked = PlayerPluginFiles.Read<PickedPlugins>(own, PlayerPluginFiles.Picked);
            var before = PlayerPluginFiles.Read<FoundPlugins>(own, PlayerPluginFiles.Found).Plugins.ToDictionary(p => p.InternalName, p => p.SettingsCopied);
            var installed = Find();
            found.Plugins = [.. installed.Select(i => i.Plugin)];
            foreach (var one in installed)
            {
                var name = one.Plugin.InternalName;
                one.Plugin.SettingsCopied = before.GetValueOrDefault(name);
                if (!picked.On || one.Plugin.Problem != null || picked.Names?.Contains(name) != true) continue;
                try
                {
                    Mirror(one.Folder, Path.Combine(plugins, name, one.Plugin.Version));
                    if (one.Plugin.SettingsCopied == null || picked.CopySettings.Contains(name))
                    {
                        CopySettings(name);
                        one.Plugin.SettingsCopied = DateTime.Now;
                    }
                    one.Plugin.Brought = true;
                    brought.Add(new BroughtPlugin(name, one.WorkingId, one.Repository));
                }
                catch (Exception e)
                {
                    one.Plugin.Problem = $"couldn't be copied ({e.Message})";
                }
            }
            RemoveOthers(brought.ToDictionary(b => b.InternalName, b => found.Plugins.Single(p => p.InternalName == b.InternalName).Version, StringComparer.OrdinalIgnoreCase));
            if (picked.CopySettings.Count > 0)
            {
                picked.CopySettings = [];
                PlayerPluginFiles.Write(own, PlayerPluginFiles.Picked, picked);
            }
        }
        catch (Exception e)
        {
            found = new FoundPlugins { Problem = e.Message };
            brought.Clear();
            // One left here without an entry in the profile could load on its own.
            try { RemoveOthers([]); }
            catch (Exception) { }
        }
        try { PlayerPluginFiles.Write(own, PlayerPluginFiles.Found, found); }
        catch (Exception) { }
        return brought;
    }

    private List<Installed> Find()
    {
        var root = Path.Combine(xivLauncher, "installedPlugins");
        if (!Directory.Exists(root)) return [];
        var on = OnInNormalGame();
        var all = new List<Installed>();
        foreach (var folder in Directory.GetDirectories(root))
        {
            if (Ours.Contains(Path.GetFileName(folder), StringComparer.OrdinalIgnoreCase)) continue;
            // As Dalamud picks between an update and what it replaced.
            foreach (var version in Directory.GetDirectories(folder)
                         .Select(f => (Folder: f, Version: Version.TryParse(Path.GetFileName(f), out var v) ? v : null))
                         .Where(f => f.Version != null).OrderByDescending(f => f.Version))
            {
                if (Read(version.Folder, Path.GetFileName(folder), on) is not { } plugin) continue;
                all.Add(plugin);
                break;
            }
        }
        return [.. all.OrderBy(p => p.Plugin.Name, StringComparer.OrdinalIgnoreCase)];
    }

    private Installed? Read(string folder, string internalName, HashSet<Guid> on)
    {
        try
        {
            if (!File.Exists(Path.Combine(folder, internalName + ".dll"))) return null;
            using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, internalName + ".json")));
            var json = manifest.RootElement;
            string? Text(string name) => json.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
            if (json.TryGetProperty("ScheduledForDeletion", out var deleted) && deleted.ValueKind == JsonValueKind.True) return null;
            var id = Guid.TryParse(Text("WorkingPluginId"), out var parsed) ? parsed : Guid.Empty;
            var level = json.TryGetProperty("DalamudApiLevel", out var api) && api.TryGetInt32(out var number) ? number : 0;
            var from = Text("InstalledFromUrl");
            var plugin = new FoundPlugin
            {
                InternalName = internalName,
                Name = Text("Name") is { Length: > 0 } name ? name : internalName,
                Version = Path.GetFileName(folder),
                OnInNormalGame = on.Contains(id),
                Problem = PlayerPluginFiles.OnlineOnly.Contains(internalName, StringComparer.OrdinalIgnoreCase) ? "needs the game's servers"
                    : level < apiLevel ? "hasn't been updated for this version of the game"
                    : id == Guid.Empty ? "has to be started once in your normal game" : null,
            };
            return new Installed(folder, plugin, id, from is null or "" or OfficialRepository ? null : from);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private HashSet<Guid> OnInNormalGame()
    {
        var on = new HashSet<Guid>();
        try
        {
            using var config = JsonDocument.Parse(File.ReadAllText(Path.Combine(xivLauncher, "dalamudConfig.json")));
            if (config.RootElement.TryGetProperty("DefaultProfile", out var profile)) Add(profile);
            if (config.RootElement.TryGetProperty("SavedProfiles", out var saved))
                foreach (var one in Items(saved))
                    if (one.TryGetProperty("e", out var enabled) && enabled.ValueKind == JsonValueKind.True) Add(one);
        }
        // Only the first suggestion depends on it.
        catch (Exception) { }
        return on;

        void Add(JsonElement profile)
        {
            if (profile.ValueKind != JsonValueKind.Object || !profile.TryGetProperty("Plugins", out var list)) return;
            foreach (var plugin in Items(list))
                if (plugin.TryGetProperty("IsEnabled", out var enabled) && enabled.ValueKind == JsonValueKind.True
                    && plugin.TryGetProperty("WorkingPluginId", out var id) && id.TryGetGuid(out var guid)) on.Add(guid);
        }
    }

    // Dalamud writes a list as { "$type": ..., "$values": [...] }.
    private static IEnumerable<JsonElement> Items(JsonElement list)
        => list.ValueKind == JsonValueKind.Object && list.TryGetProperty("$values", out var values) ? Items(values)
            : list.ValueKind == JsonValueKind.Array ? list.EnumerateArray() : [];

    private void CopySettings(string name)
    {
        var from = new DirectoryInfo(Path.Combine(realSettings, name));
        if (from.Exists && Files(from).Sum(f => f.File.Length) > LargestSettings) throw new IOException("its settings are larger than 1 GB");
        var single = new FileInfo(Path.Combine(realSettings, name + ".json"));
        var to = Path.Combine(settings, name);
        // The app's own stay until the whole copy is there.
        var unfinished = to + ".new";
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
        if (from.Exists)
            foreach (var (file, relative) in Files(from)) CopySetting(file, Path.Combine(unfinished, relative));
        if (single.Exists) CopySetting(single, unfinished + ".json");
        if (Directory.Exists(to)) Directory.Delete(to, recursive: true);
        if (Directory.Exists(unfinished)) Directory.Move(unfinished, to);
        File.Delete(to + ".json");
        if (single.Exists) File.Move(unfinished + ".json", to + ".json");
    }

    // Some settings name a folder beside them, e.g. for records; here that is one of the app's.
    private void CopySetting(FileInfo from, string to)
    {
        Copy(from, to);
        if (!from.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase)) return;
        var text = File.ReadAllText(to);
        var ours = text.Replace(InJson(realSettings), InJson(settings), StringComparison.OrdinalIgnoreCase);
        if (ours == text) return;
        File.WriteAllText(to, ours);
        File.SetLastWriteTimeUtc(to, from.LastWriteTimeUtc);

        string InJson(string folder) => forGame(folder).Replace(@"\", @"\\");
    }

    private static IEnumerable<(FileInfo File, string Relative)> Files(DirectoryInfo folder, string relative = "")
    {
        foreach (var file in folder.EnumerateFiles()) yield return (file, Path.Combine(relative, file.Name));
        foreach (var inner in folder.EnumerateDirectories())
        {
            if (Records.Contains(inner.Name, StringComparer.OrdinalIgnoreCase)) continue;
            foreach (var file in Files(inner, Path.Combine(relative, inner.Name))) yield return file;
        }
    }

    private static void Mirror(string from, string to)
    {
        var wanted = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in new DirectoryInfo(from).EnumerateFiles("*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(to, Path.GetRelativePath(from, file.FullName));
            wanted.Add(target);
            var existing = new FileInfo(target);
            if (!existing.Exists || existing.Length != file.Length || existing.LastWriteTimeUtc != file.LastWriteTimeUtc) Copy(file, target);
        }
        foreach (var stale in Directory.GetFiles(to, "*", SearchOption.AllDirectories))
            if (!wanted.Contains(stale)) File.Delete(stale);
    }

    private static void Copy(FileInfo from, string to)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        // The normal game may be running and writing these.
        using (var input = new FileStream(from.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
        using (var output = File.Create(to))
            input.CopyTo(output);
        File.SetLastWriteTimeUtc(to, from.LastWriteTimeUtc);
    }

    private void RemoveOthers(Dictionary<string, string> kept)
    {
        if (!Directory.Exists(plugins)) return;
        foreach (var folder in Directory.GetDirectories(plugins))
        {
            if (!kept.TryGetValue(Path.GetFileName(folder), out var version))
            {
                Directory.Delete(folder, recursive: true);
                continue;
            }
            foreach (var old in Directory.GetDirectories(folder))
                if (!Path.GetFileName(old).Equals(version, StringComparison.OrdinalIgnoreCase)) Directory.Delete(old, recursive: true);
        }
    }
}

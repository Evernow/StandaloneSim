using System.Text.Json;
using System.Text.RegularExpressions;

namespace AnoMech.OfflineApp;

// What the launcher borrows from an XIVLauncher install: the game's location and Dalamud itself.
internal sealed record XivLauncherInstall(
    string GameExe, string Dalamud, string DalamudVersion, string Assets, string Runtime, int Language, string UserFolder)
{
    public static XivLauncherInstall Find()
    {
        var root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher");
        var configPath = Path.Combine(root, "launcherConfigV3.json");
        if (!File.Exists(configPath)) throw new LaunchException("XIVLauncher isn't installed. Install it and start the game with it once.");

        using var config = Read(configPath);
        var gamePath = Setting(config, "GamePath")
                       ?? throw new LaunchException("XIVLauncher doesn't know where the game is. Start the game with it once.");
        var game = Path.Combine(gamePath, "game");
        var gameExe = Path.Combine(game, "ffxiv_dx11.exe");
        if (!File.Exists(gameExe)) throw new LaunchException($"The game isn't at {game}.");
        var gameVersion = File.ReadAllText(Path.Combine(game, "ffxivgame.ver")).Trim();

        var (dalamud, dalamudVersion) = DalamudFor(Path.Combine(root, "addon", "Hooks"), gameVersion);

        var assetsRoot = Path.Combine(root, "dalamudAssets");
        var versionFile = Path.Combine(assetsRoot, "asset.ver");
        var assets = File.Exists(versionFile) ? Path.Combine(assetsRoot, File.ReadAllText(versionFile).Trim()) : "";
        var runtime = Path.Combine(root, "runtime");
        if (!Directory.Exists(assets) || !Directory.Exists(runtime))
            throw new LaunchException("Dalamud's files are incomplete. Start the game once through XIVLauncher.");

        var language = Setting(config, "Language") switch { "Japanese" => 0, "German" => 2, "French" => 3, _ => 1 };
        return new XivLauncherInstall(gameExe, dalamud, dalamudVersion, assets, runtime, language,
                                      UserFolderOf(Setting(config, "AdditionalLaunchArgs")));
    }

    // XIVLauncher keeps each release Dalamud beside a note of the game version it was built for.
    private static (string Folder, string Version) DalamudFor(string hooks, string gameVersion)
    {
        var matches = new List<(string Folder, Version Version)>();
        foreach (var folder in Directory.Exists(hooks) ? Directory.GetDirectories(hooks) : [])
        {
            var note = Path.Combine(folder, "version.json");
            if (!File.Exists(note) || !File.Exists(Path.Combine(folder, "Dalamud.Injector.exe"))) continue;
            using var json = Read(note);
            if (Setting(json, "SupportedGameVer") == gameVersion
                && Setting(json, "Track") == "release"
                && Version.TryParse(Setting(json, "AssemblyVersion"), out var version))
                matches.Add((folder, version));
        }
        if (matches.Count == 0)
            throw new LaunchException($"Dalamud isn't ready for game version {gameVersion}. Start the game once through XIVLauncher.");
        var newest = matches.MaxBy(m => m.Version);
        return (newest.Folder, newest.Version.ToString());
    }

    private static JsonDocument Read(string path) => JsonDocument.Parse(File.ReadAllText(path));

    private static string? Setting(JsonDocument json, string name)
        => json.RootElement.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
           && value.GetString() is { Length: > 0 } text
            ? text
            : null;

    private static string UserFolderOf(string? launchArguments)
    {
        var moved = Regex.Match(launchArguments ?? "", "UserPath=(?:\"([^\"]+)\"|(\\S+))");
        if (moved.Success) return moved.Groups[1].Success ? moved.Groups[1].Value : moved.Groups[2].Value;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "FINAL FANTASY XIV - A Realm Reborn");
    }
}

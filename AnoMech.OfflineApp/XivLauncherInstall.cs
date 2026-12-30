using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace AnoMech.OfflineApp;

// What the launcher borrows from an XIVLauncher install: the game's location and Dalamud itself. On
// Linux, XIVLauncher.Core's, with the Wine that runs its game.
internal sealed record XivLauncherInstall(
    string GameExe, string Dalamud, string DalamudVersion, string Assets, string Runtime, int Language, string UserFolder,
    string PluginConfigs, Wine? Wine = null, string? SandboxedData = null, string? DpiAwareness = null)
{
    public const string CompatibilityVariable = "__COMPAT_LAYER";

    // As XIVLauncher starts the game. Unless it's set to "Aware", Windows shows the game a smaller screen
    // and enlarges the picture by its own display scaling, and the game picks its interface's size by the
    // screen it's shown.
    public string Compatibility => "RunAsInvoker " + (DpiAwareness == "Aware" ? "HighDPIAware" : "DPIUnaware");

    // Where the files the game reads live: the app's own folder, unless the game's container can't
    // see it.
    public string GameData => SandboxedData ?? AppFolder.Root;

    public string XivLauncher => Path.GetDirectoryName(PluginConfigs)!;

    // The plugins and plugin settings of the player's normal game.
    public IEnumerable<string> PlayerFiles
        => new[] { "installedPlugins", "devPlugins", "pluginConfigs", "dalamudConfig.json" }.Select(name => Path.Combine(XivLauncher, name));

    // A path as the game sees it.
    public string ForGame(string path) => Wine != null ? Wine.WindowsPath(path) : path;

    public string Injector => Path.Combine(Dalamud, "Dalamud.Injector.exe");

    // How the injector, and the game it opens, start on Windows.
    public ProcessStartInfo Start(IEnumerable<string> arguments, IReadOnlyDictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(Injector)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            WorkingDirectory = Dalamud,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (key, value) in environment) start.Environment[key] = value;
        start.Environment[CompatibilityVariable] = Compatibility;
        return start;
    }

    public static XivLauncherInstall Find()
        => OperatingSystem.IsWindows()
            ? FindWindows(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher"))
            : XlCore.Find();

    internal static XivLauncherInstall FindWindows(string root)
    {
        var configPath = Path.Combine(root, "launcherConfigV3.json");
        if (!File.Exists(configPath)) throw new LaunchException("XIVLauncher isn't installed. Install it and start the game with it once.");

        using var config = Read(configPath);
        var gamePath = Setting(config, "GamePath")
                       ?? throw new LaunchException("XIVLauncher doesn't know where the game is. Start the game with it once.");
        var game = Path.Combine(gamePath, "game");
        var gameExe = Path.Combine(game, "ffxiv_dx11.exe");
        if (!File.Exists(gameExe)) throw new LaunchException($"The game isn't at {game}.");
        var gameVersion = File.ReadAllText(Path.Combine(game, "ffxivgame.ver")).Trim();

        var betaKind = Setting(config, "DalamudBetaKind");
        var track = betaKind != null && Setting(config, "DalamudBetaKey") != null ? betaKind : "release";
        var (dalamud, dalamudVersion) = DalamudFor(Path.Combine(root, "addon", "Hooks"), gameVersion, track);

        var assets = AssetsIn(Path.Combine(root, "dalamudAssets"));
        var runtime = Path.Combine(root, "runtime");
        if (!Directory.Exists(assets) || !Directory.Exists(runtime))
            throw new LaunchException("Dalamud's files are incomplete. Start the game once through XIVLauncher.");

        var language = Setting(config, "Language") switch { "Japanese" => 0, "German" => 2, "French" => 3, _ => 1 };
        return new XivLauncherInstall(gameExe, dalamud, dalamudVersion, assets, runtime, language,
                                      UserFolderOf(Setting(config, "AdditionalLaunchArgs")), Path.Combine(root, "pluginConfigs"),
                                      DpiAwareness: Setting(config, "DpiAwareness"));
    }

    // XIVLauncher keeps each Dalamud it downloads beside a note of its track and the game version it
    // was built for, and only loads one whose game version matches. A beta tester's is on their beta
    // track, so the player's own track is preferred but any track will do.
    public static (string Folder, string Version) DalamudFor(string hooks, string gameVersion, string track)
    {
        var matches = new List<(string Folder, Version Version, bool OwnTrack)>();
        var otherGames = new SortedSet<string>();
        foreach (var folder in Directory.Exists(hooks) ? Directory.GetDirectories(hooks) : [])
        {
            var note = Path.Combine(folder, "version.json");
            if (!File.Exists(note) || !File.Exists(Path.Combine(folder, "Dalamud.Injector.exe"))) continue;
            using var json = Read(note);
            // Beta builds carry a git suffix: "15.0.4.2-6-g2f9bd3396".
            var assembly = Setting(json, "AssemblyVersion")?.Split('-', '+')[0];
            if (!Version.TryParse(assembly, out var version)) continue;
            var supported = Setting(json, "SupportedGameVer");
            if (supported == gameVersion)
                matches.Add((folder, version, string.Equals(Setting(json, "Track"), track, StringComparison.OrdinalIgnoreCase)));
            else if (supported != null)
                otherGames.Add(supported);
        }
        if (matches.Count == 0)
            throw new LaunchException(otherGames.Count == 0
                ? "XIVLauncher hasn't downloaded Dalamud yet. Start the game once through XIVLauncher with Dalamud turned on."
                : $"XIVLauncher's Dalamud is for game version {string.Join(", ", otherGames)}, but the game is {gameVersion}. " +
                  "Start the game once through XIVLauncher so it updates Dalamud; right after a game patch that can take a few hours.");
        var chosen = matches.OrderByDescending(m => m.OwnTrack).ThenByDescending(m => m.Version).First();
        return (chosen.Folder, chosen.Version.ToString());
    }

    // Dalamud's assets sit in a folder named by the version note beside them.
    public static string AssetsIn(string assetsRoot)
    {
        var versionFile = Path.Combine(assetsRoot, "asset.ver");
        return File.Exists(versionFile) ? Path.Combine(assetsRoot, File.ReadAllText(versionFile).Trim()) : "";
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

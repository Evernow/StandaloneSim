using System.Text.RegularExpressions;

namespace AnoMech.OfflineApp;

// XIVLauncher.Core, however it was installed: from a distribution's package, an AppImage, Nix, its
// Flatpak, or Steam's compatibility tool, natively or inside Steam's own Flatpak. Every one of them
// keeps its files in an .xlcore folder of the home it sees.
internal static class XlCore
{
    private const string FlatpakId = "dev.goats.xivlauncher";
    private const string SteamFlatpakId = "com.valvesoftware.Steam";
    private const string DefaultDllOverrides = "msquic=,mscoree=n,b;d3d9,d3d11,d3d10core,dxgi=";
    // Names XIVLauncher.Core's executable has in the packages that put it on the PATH.
    private static readonly string[] NativeLaunchers = ["xivlauncher", "XIVLauncher.Core", "xivlauncher-core", "xivlauncher-rb"];

    public static XivLauncherInstall Find()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var steamFlatpakHome = Path.Combine(home, ".var", "app", SteamFlatpakId);
        // The one used last, if more than one exists.
        var root = new[] { Path.Combine(home, ".xlcore"), Path.Combine(steamFlatpakHome, ".xlcore") }
                       .Where(r => File.Exists(Path.Combine(r, "launcher.ini")))
                       .OrderByDescending(r => File.GetLastWriteTimeUtc(Path.Combine(r, "launcher.ini")))
                       .FirstOrDefault()
                   ?? throw new LaunchException("XIVLauncher isn't installed. Install XIVLauncher.Core and start the game with it once.");
        var settings = ReadIni(Path.Combine(root, "launcher.ini"));
        string? Setting(string name) => settings.TryGetValue(name, out var value) && value.Length > 0 ? value : null;
        bool On(string name) => bool.TryParse(Setting(name), out var on) && on;

        var gamePath = Setting("GamePath") ?? Path.Combine(root, "ffxiv");
        var game = Path.Combine(gamePath, "game");
        var gameExe = Path.Combine(game, "ffxiv_dx11.exe");
        if (!File.Exists(gameExe)) throw new LaunchException($"The game isn't at {game}.");
        var gameVersion = File.ReadAllText(Path.Combine(game, "ffxivgame.ver")).Trim();

        string dalamud, dalamudVersion;
        if (On("DalamudManualInjectionEnabled") && Setting("DalamudManualInjectPath") is { } manual)
        {
            if (!File.Exists(Path.Combine(manual, "Dalamud.Injector.exe"))) throw new LaunchException($"There's no Dalamud at {manual}, where XIVLauncher is set to load it from.");
            (dalamud, dalamudVersion) = (manual, ManualVersion(manual));
        }
        else
        {
            var betaKind = Setting("DalamudBetaKind");
            var track = betaKind != null && Setting("DalamudBetaKey") != null ? betaKind : "release";
            (dalamud, dalamudVersion) = XivLauncherInstall.DalamudFor(Path.Combine(root, "dalamud", "Hooks"), gameVersion, track);
        }

        var assets = XivLauncherInstall.AssetsIn(Path.Combine(root, "dalamudAssets"));
        var runtime = Path.Combine(root, "runtime");
        if (!Directory.Exists(assets) || !Directory.Exists(runtime))
            throw new LaunchException("Dalamud's files are incomplete. Start the game once through XIVLauncher.");

        var language = Setting("ClientLanguage") switch { "Japanese" => 0, "German" => 2, "French" => 3, _ => 1 };
        var userFolder = Setting("GameConfigPath") ?? Path.Combine(root, "ffxivConfig");
        var inSteamFlatpak = root.StartsWith(steamFlatpakHome + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        var wine = WineOf(root, settings, inSteamFlatpak ? SteamFlatpakId : ManagedByFlatpak() ? FlatpakId : null);
        return new XivLauncherInstall(gameExe, dalamud, dalamudVersion, assets, runtime, language, userFolder,
                                      Path.Combine(root, "pluginConfigs"), wine,
                                      inSteamFlatpak ? Path.Combine(steamFlatpakHome, ".local", "share", AppFolder.Name) : null);
    }

    private static Wine WineOf(string root, IReadOnlyDictionary<string, string> settings, string? flatpak)
    {
        string? Setting(string name) => settings.TryGetValue(name, out var value) && value.Length > 0 ? value : null;
        bool On(string name) => bool.TryParse(Setting(name), out var on) && on;

        string binary;
        if (Setting("WineStartupType") == "Custom")
        {
            var folder = Setting("WineBinaryPath") ?? "/usr/bin";
            binary = WineIn(folder) ?? throw new LaunchException($"There's no Wine at {folder}, where XIVLauncher is set to find it.");
        }
        else
        {
            // Each Wine XIVLauncher has downloaded; the newest is the one it runs.
            var tools = Path.Combine(root, "compatibilitytool");
            binary = (Directory.Exists(tools) ? Directory.EnumerateDirectories(tools, "bin", new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3 }) : [])
                         .Select(WineIn).OfType<string>()
                         .OrderByDescending(File.GetLastWriteTimeUtc)
                         .FirstOrDefault()
                     ?? throw new LaunchException("XIVLauncher hasn't downloaded its Wine yet. Start the game with it once.");
        }

        var prefix = Path.Combine(root, "wineprefix");
        // Every other path reaches the game through this drive.
        var drive = new FileInfo(Path.Combine(prefix, "dosdevices", "z:"));
        if (drive.LinkTarget?.TrimEnd('/') is not "")
            throw new LaunchException($"XIVLauncher's Wine prefix at {prefix} has no Z: drive for the rest of the computer.");

        var sync = Setting("WineSyncType") ?? "";
        var fsync = sync.Length == 0 || sync.Contains("fsync", StringComparison.OrdinalIgnoreCase);
        var esync = fsync || sync.Contains("esync", StringComparison.OrdinalIgnoreCase);
        var wined3d = Setting("DxvkVersion") is { } dxvk && dxvk.Contains("disabled", StringComparison.OrdinalIgnoreCase);
        var environment = new Dictionary<string, string>
        {
            ["WINEPREFIX"] = prefix,
            ["WINEDLLOVERRIDES"] = DefaultDllOverrides + (wined3d ? "b" : "n,b"),
            ["XL_WINEONLINUX"] = "true",
            ["DXVK_HUD"] = Setting("DxvkHudType") switch { "Fps" => "fps", "Full" => "full", _ => "0" },
            ["DXVK_ASYNC"] = Setting("DxvkAsyncEnabled") is "False" or "false" ? "0" : "1",
        };
        if (fsync) environment["WINEFSYNC"] = "1";
        else if (esync) environment["WINEESYNC"] = "1";
        if ((Setting("WineDebugVars") ?? "-all") is { Length: > 0 } debug) environment["WINEDEBUG"] = debug;

        var preload = Environment.GetEnvironmentVariable("LD_PRELOAD") ?? "";
        if (On("FixLDP")) preload = string.Join(':', preload.Split(':').Where(l => !l.Contains("gameoverlayrenderer", StringComparison.Ordinal)));
        if (On("GameModeEnabled")) preload = string.Join(':', new[] { preload, "libgamemodeauto.so.0" }.Where(l => l.Length > 0));
        if (preload.Length > 0) environment["LD_PRELOAD"] = preload;
        if (On("FixIM")) environment["XMODIFIERS"] = "@im=null";
        if (On("FixError127")) environment["DOTNET_SYSTEM_GLOBALIZATION_USENLS"] = "true";
        AddLaunchVariables(Setting("AdditionalArgs"), environment);

        return new Wine(binary, prefix, environment, flatpak, SteamRun: flatpak == null && File.Exists("/etc/NIXOS"));
    }

    private static string? WineIn(string folder)
        => new[] { "wine64", "wine" }.Select(n => Path.Combine(folder, n)).FirstOrDefault(File.Exists);

    // Run from its Flatpak only when that's the one installed, as the Wine it downloaded was made to
    // run there.
    private static bool ManagedByFlatpak()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var installed = new[] { Path.Combine(home, ".local", "share", "flatpak", "app", FlatpakId), Path.Combine("/var", "lib", "flatpak", "app", FlatpakId) }
            .Any(Directory.Exists);
        if (!installed) return false;
        var path = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(':', StringSplitOptions.RemoveEmptyEntries);
        return !path.Any(folder => NativeLaunchers.Any(name => File.Exists(Path.Combine(folder, name))));
    }

    // The variables before %command% in XIVLauncher's extra launch arguments, as Steam's launch
    // options take them: KEY=value sets one, KEY+=value adds to it.
    private static void AddLaunchVariables(string? arguments, Dictionary<string, string> environment)
    {
        if (arguments == null || !arguments.Contains("%command%", StringComparison.Ordinal)) return;
        foreach (Match match in Regex.Matches(arguments[..arguments.IndexOf("%command%", StringComparison.Ordinal)], @"(\w+)(\+?)=(?:""([^""]*)""|(\S*))"))
        {
            var key = match.Groups[1].Value;
            var value = match.Groups[3].Success ? match.Groups[3].Value : match.Groups[4].Value;
            environment[key] = match.Groups[2].Length > 0
                ? (environment.TryGetValue(key, out var existing) ? existing : Environment.GetEnvironmentVariable(key) ?? "") + value
                : value;
        }
    }

    private static string ManualVersion(string folder)
    {
        var note = Path.Combine(folder, "version.json");
        var version = File.Exists(note)
            ? Regex.Match(File.ReadAllText(note), "\"AssemblyVersion\"\\s*:\\s*\"([0-9.]+)").Groups[1].Value
            : "";
        return Version.TryParse(version, out var parsed) ? parsed.ToString() : "1.0.0.0";
    }

    // Key=Value lines; sections and comments are skipped.
    private static Dictionary<string, string> ReadIni(string path)
    {
        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadLines(path))
        {
            var text = line.Trim();
            if (text.Length == 0 || text[0] is '[' or ';' or '#') continue;
            var equals = text.IndexOf('=');
            if (equals <= 0) continue;
            settings[text[..equals].Trim()] = text[(equals + 1)..].Trim().Trim('"');
        }
        return settings;
    }
}

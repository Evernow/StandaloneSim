namespace AnoMech.OfflineApp;

// A running sandbox of a Flatpak whose Wine server already holds the prefix, as when the game is open.
// Sandboxes of one Flatpak share /tmp, where the server's socket is, but each has its own /dev/shm,
// where the server keeps its sync state: Wine in a new sandbox finds the server and fails to join it.
// So the game starts inside that sandbox instead, with the environment the game there has.
internal sealed record FlatpakInstance(string Id, IReadOnlyDictionary<string, string> Environment)
{
    // What the game needs from that environment; the rest is the session it was started from, agents
    // and service plumbing included.
    private static readonly string[] Kept =
    [
        "HOME", "USER", "LOGNAME", "PATH", "LANG", "DISPLAY", "WAYLAND_DISPLAY", "XAUTHORITY", "PULSE_SERVER",
        "PULSE_CLIENTCONFIG", "XDG_RUNTIME_DIR", "XDG_DATA_DIRS", "XDG_CONFIG_DIRS", "XDG_CONFIG_HOME", "XDG_DATA_HOME",
        "XDG_CACHE_HOME", "XDG_STATE_HOME", "DBUS_SESSION_BUS_ADDRESS", "DBUS_SYSTEM_BUS_ADDRESS", "FLATPAK_ID",
        "container", "LD_LIBRARY_PATH", "LD_PRELOAD", "SteamAppId", "SteamGameId", "DOTNET_ROOT",
        "GST_PLUGIN_SYSTEM_PATH", "GI_TYPELIB_PATH", "GNUTLS_SYSTEM_PRIORITY_FILE", "__EGL_EXTERNAL_PLATFORM_CONFIG_DIRS",
    ];
    private static readonly string[] KeptPrefixes = ["LC_", "WINE", "DXVK_", "VKD3D_", "VK_", "MESA_", "__GL_", "XL_", "DALAMUD_", "ALSA_"];
    // Set by Wine for its own process alone.
    private static readonly string[] ProcessOnly = ["WINESERVERSOCKET", "WINEPRELOADRESERVE", "WINELOADERNOEXEC"];

    public static FlatpakInstance? Serving(string flatpak, string prefix)
    {
        prefix = Path.TrimEndingDirectorySeparator(Path.GetFullPath(prefix));
        string? server = null;
        var environments = new Dictionary<string, Dictionary<string, string>>();
        foreach (var process in Directory.EnumerateDirectories("/proc"))
        {
            if (!int.TryParse(Path.GetFileName(process), out _)) continue;
            var environment = Read(Path.Combine(process, "environ"), '\0');
            if (!environment.TryGetValue("WINEPREFIX", out var used)
                || Path.TrimEndingDirectorySeparator(used) != prefix) continue;
            // A process outside any sandbox has no such file.
            var info = Read(Path.Combine(process, "root", ".flatpak-info"), '\n');
            if (!info.TryGetValue("name", out var name) || name != flatpak
                || !info.TryGetValue("instance-id", out var id)) continue;

            var command = ReadText(Path.Combine(process, "comm"))?.Trim() ?? "";
            if (command.StartsWith("wineserver", StringComparison.Ordinal)) server ??= id;
            // The game's own environment has the display; the server's may not.
            if (!environments.ContainsKey(id) || environment.ContainsKey("DISPLAY") || environment.ContainsKey("WAYLAND_DISPLAY"))
                environments[id] = environment;
        }
        if (server == null) return null;
        var found = environments[server]
            .Where(e => (Kept.Contains(e.Key) || KeptPrefixes.Any(p => e.Key.StartsWith(p, StringComparison.Ordinal)))
                        && !ProcessOnly.Contains(e.Key))
            .ToDictionary();
        return new FlatpakInstance(server, found);
    }

    private static Dictionary<string, string> Read(string path, char separator)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in (ReadText(path) ?? "").Split(separator))
        {
            var equals = line.IndexOf('=');
            if (equals > 0) values.TryAdd(line[..equals], line[(equals + 1)..]);
        }
        return values;
    }

    private static string? ReadText(string path)
    {
        try { return File.ReadAllText(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}

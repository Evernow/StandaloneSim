namespace AnoMech.OfflineApp;

// The offline game runs in a Wine prefix of its own. In the player's it would share one Wine server
// with a game they have open, and that server, busy with both, stalls the offline game's start.
internal static class OwnWinePrefix
{
    private const string Marker = "baka-wine.txt";
    // What XIVLauncher puts in its prefix for the game's graphics: DXVK, or Wine's own when that's off.
    private static readonly string[] Graphics = ["d3d9.dll", "d3d10core.dll", "d3d11.dll", "dxgi.dll"];
    // A new prefix takes a while to set up on a slow PC.
    private static readonly TimeSpan SetupTimeout = TimeSpan.FromMinutes(5);
    // Wine's .NET and web-page stand-ins would each ask to be downloaded.
    private static readonly Dictionary<string, string> NoDownloads = new() { ["WINEDLLOVERRIDES"] = "mscoree,mshtml=" };

    public static Wine For(Wine player, string folder)
    {
        var environment = new Dictionary<string, string>(player.Environment) { ["WINEPREFIX"] = folder };
        var wine = player with { Prefix = folder, Environment = environment };

        // Done here rather than by Wine on the game's start, which would ask for the downloads.
        var build = $"{player.Binary}\n{File.GetLastWriteTimeUtc(player.Binary):O}";
        var marker = Path.Combine(folder, Marker);
        if (!File.Exists(Path.Combine(folder, "system.reg")) || !File.Exists(marker) || File.ReadAllText(marker) != build)
        {
            wine.Run("wineboot", NoDownloads, SetupTimeout, "-u");
            File.WriteAllText(marker, build);
        }

        var from = Path.Combine(player.Prefix, "drive_c", "windows", "system32");
        var to = Path.Combine(folder, "drive_c", "windows", "system32");
        foreach (var name in Graphics)
        {
            var source = Path.Combine(from, name);
            var target = Path.Combine(to, name);
            if (!File.Exists(source)) continue;
            var bytes = File.ReadAllBytes(source);
            if (File.Exists(target) && File.ReadAllBytes(target).AsSpan().SequenceEqual(bytes)) continue;
            // Removed first, so a link Wine left here is replaced rather than written through.
            File.Delete(target);
            File.WriteAllBytes(target, bytes);
        }
        return wine;
    }
}

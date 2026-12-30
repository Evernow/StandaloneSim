using System.Runtime.Versioning;
using System.Security;
using Microsoft.Win32;

namespace AnoMech.OfflineApp;

// Everything outside the game that decides how big its interface looks, for reports of it differing
// from the normal game.
internal static class DisplayLog
{
    private const string CompatibilityKey = @"Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers";
    private static readonly string[] Programs = ["ffxiv_dx11.exe", "XIVLauncher.exe", AppFolder.Name + ".exe"];
    private static readonly string[] Settings =
    [
        "ScreenMode", "ScreenWidth", "ScreenHeight", "FullScreenWidth", "FullScreenHeight", "UiHighScale", "UiBaseScale",
        "UiSystemEnlarge", "UiAssetType", "GraphicsRezoScale",
    ];

    public static void Write(XivLauncherInstall install)
    {
        LauncherLog.Write($"The normal game's settings: {string.Join(", ", NormalGame(install.UserFolder))}");
        if (!OperatingSystem.IsWindows()) return;
        LauncherLog.Write($"Windows scaling: XIVLauncher's setting {install.DpiAwareness ?? "none"}, starting the game with \"{install.Compatibility}\"; "
            + $"this app was started with \"{Environment.GetEnvironmentVariable(XivLauncherInstall.CompatibilityVariable)}\"; "
            + $"compatibility settings: {Compatibility()}");
    }

    private static IEnumerable<string> NormalGame(string userFolder)
    {
        try
        {
            return File.ReadLines(Path.Combine(userFolder, "FFXIV.cfg")).Select(line => line.Split('\t'))
                .Where(parts => parts.Length == 2 && Settings.Contains(parts[0])).Select(parts => $"{parts[0]} {parts[1].Trim()}").ToList();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [$"not read ({e.GetType().Name})"];
        }
    }

    // What's ticked on the Compatibility tab of the programs' properties, for this user and for all.
    [SupportedOSPlatform("windows")]
    private static string Compatibility()
    {
        try
        {
            var found = new List<string>();
            foreach (var root in new[] { Registry.CurrentUser, Registry.LocalMachine })
            {
                using var key = root.OpenSubKey(CompatibilityKey);
                foreach (var path in key?.GetValueNames() ?? [])
                    if (Programs.Contains(Path.GetFileName(path), StringComparer.OrdinalIgnoreCase))
                        found.Add($"{Path.GetFileName(path)} \"{key!.GetValue(path)}\"");
            }
            return found.Count > 0 ? string.Join(", ", found) : "none";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or SecurityException)
        {
            return $"not read ({e.GetType().Name})";
        }
    }
}

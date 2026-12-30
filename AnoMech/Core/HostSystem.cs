using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AnoMech.Offline;
using Dalamud.Bindings.ImGui;
using Microsoft.Win32;

namespace AnoMech.Core;

internal static class HostSystem
{
    private static string Name => !OnWine ? Environment.OSVersion.VersionString
        : $"{OfflineApp.OsName ?? "Linux or Mac"}, where Wine{(WineVersion() is { } version ? $" {version}" : "")} passes for {Environment.OSVersion.VersionString}";

    // What the game runs on.
    public static string Describe()
    {
        var window = ImGui.GetIO().DisplaySize;
        return $"{Name}, {Environment.ProcessorCount} threads, {GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024.0 * 1024 * 1024):F0} GB, graphics {GraphicsCards()}, "
               + $"{window.X:F0}x{window.Y:F0}, game in {Plugin.ClientState.ClientLanguage}, Dalamud in {Plugin.PluginInterface.UiLanguage}, PC in {CultureInfo.InstalledUICulture.Name}";
    }

    // As the player's own programs know it: Wine's Z: is the whole Linux or Mac disk.
    public static string PathOnPc(string path)
        => OnWine && path.StartsWith("Z:", StringComparison.OrdinalIgnoreCase) ? path[2..].Replace('\\', '/') : path;

    // In the PC's file manager, with the file picked out where that can be asked for.
    public static void ShowFile(string path)
    {
        try
        {
            // Wine's own explorer can't hand the file to a Linux program; this asks the desktop's.
            Process.Start(!OnWine ? new ProcessStartInfo("explorer.exe", $"/select,\"{path}\"") : new ProcessStartInfo("winebrowser.exe", [Path.GetDirectoryName(path)!]));
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"Couldn't open the folder of {Path.GetFileName(path)}: {e.Message}");
        }
    }

    private const string DisplayAdapters = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";

    private static string GraphicsCards()
    {
        using var adapters = Registry.LocalMachine.OpenSubKey(DisplayAdapters);
        var names = (adapters?.GetSubKeyNames() ?? []).Where(name => name.All(char.IsAsciiDigit)).Select(name =>
        {
            using var adapter = adapters!.OpenSubKey(name);
            return adapter?.GetValue("DriverDesc") as string;
        }).OfType<string>().Distinct().ToList();
        return names.Count > 0 ? string.Join(" + ", names) : "unknown";
    }

    // XIVLauncher.Core's Wine hides its version unless told not to, and marks the game instead.
    private static bool OnWine => Environment.GetEnvironmentVariable("XL_WINEONLINUX") == "true" || WineVersion() is not null;

    // Null on Windows itself.
    private static unsafe string? WineVersion()
        => NativeLibrary.TryLoad("ntdll.dll", out var ntdll) && NativeLibrary.TryGetExport(ntdll, "wine_get_version", out var version)
            ? Marshal.PtrToStringUTF8(((delegate* unmanaged[Cdecl]<nint>)version)()) : null;
}

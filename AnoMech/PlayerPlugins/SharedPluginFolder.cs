using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using AnoMech.Core;
using Dalamud.Hooking;

namespace AnoMech.PlayerPlugins;

// BossMod keeps its presets, its plans and the fight modules it loads in %APPDATA%\vbm, outside its
// settings and shared by every game on the PC. In the app it gets a copy beside its settings: when
// it asks Windows for the player's AppData, it is told that folder.
internal sealed unsafe class SharedPluginFolder : IDisposable
{
    private const string Owner = "BossMod";
    private const string Shared = "vbm";
    private static readonly Guid RoamingAppData = new("3EB685DB-65F9-4CF6-A03A-E3EF65729F3D");

    private delegate int GetKnownFolderPath(Guid* folder, uint flags, nint token, nint* path);

    private readonly string pluginConfigs;
    private Hook<GetKnownFolderPath>? hook;

    public SharedPluginFolder(string pluginConfigs) => this.pluginConfigs = pluginConfigs;

    // The real one, which nothing in the app may change.
    public static string Real => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Shared);

    // Before `internalName` loads.
    public void Prepare(string internalName)
    {
        if (internalName != Owner || hook != null) return;
        try
        {
            CopyOnce(Real, Path.Combine(pluginConfigs, Owner, Shared));
            hook = Plugin.GameInterop.HookFromSymbol<GetKnownFolderPath>("shell32.dll", "SHGetKnownFolderPath", Detour);
            hook.Enable();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[PlayerPlugins] {Owner} couldn't get its own {Shared} folder: {e}");
        }
    }

    // Gone again whenever its settings are copied anew.
    internal static void CopyOnce(string from, string to)
    {
        if (Directory.Exists(to)) return;
        var unfinished = to + ".new";
        if (Directory.Exists(unfinished)) Directory.Delete(unfinished, recursive: true);
        Directory.CreateDirectory(unfinished);
        if (Directory.Exists(from))
            foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
            {
                var target = Path.Combine(unfinished, Path.GetRelativePath(from, file));
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                File.Copy(file, target);
            }
        Directory.Move(unfinished, to);
    }

    internal static bool AskedBy(StackTrace trace, string assemblyName)
        => trace.GetFrames().Any(f => f.GetMethod()?.Module.Assembly.GetName().Name == assemblyName);

    private int Detour(Guid* folder, uint flags, nint token, nint* path)
    {
        var result = hook!.Original(folder, flags, token, path);
        try
        {
            if (result != 0 || *folder != RoamingAppData || !AskedBy(new StackTrace(), Owner)) return result;
            Marshal.FreeCoTaskMem(*path);
            *path = Marshal.StringToCoTaskMemUni(Path.Combine(pluginConfigs, Owner));
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[PlayerPlugins] finding out who asked for AppData threw: {e.Message}");
        }
        return result;
    }

    public void Dispose() => hook?.Dispose();
}

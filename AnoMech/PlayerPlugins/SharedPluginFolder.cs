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

    private readonly string own;
    private readonly string pluginConfigs;
    private Hook<GetKnownFolderPath>? hook;

    // own: AnoMech's config folder, beside those of the other plugins.
    public SharedPluginFolder(string own)
    {
        this.own = own;
        pluginConfigs = Path.GetDirectoryName(own)!;
    }

    // The real one, which nothing in the app may change.
    public static string Real => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Shared);

    // Before `plugin` loads.
    public (SettingsLeft Left, bool IsNew) Prepare(FoundPlugin plugin)
    {
        if (plugin.InternalName != Owner || hook != null) return default;
        var left = default((SettingsLeft, bool));
        try
        {
            left = Copy(Real, Path.Combine(pluginConfigs, Owner), own, plugin.SettingsCopied ?? DateTime.Now);
            hook = Plugin.GameInterop.HookFromSymbol<GetKnownFolderPath>("shell32.dll", "SHGetKnownFolderPath", Detour);
            hook.Enable();
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[PlayerPlugins] {Owner} couldn't get its own {Shared} folder: {e}");
        }
        return left;
    }

    // Into `to`, whose copy is gone again whenever its settings are copied anew: at settingsCopied.
    internal static (SettingsLeft Left, bool IsNew) Copy(string real, string to, string own, DateTime settingsCopied)
    {
        var name = Path.GetFileName(real);
        var copy = new SettingsCopy(Path.GetDirectoryName(real)!, to, name, SettingsCopy.RecordFile(own, $"{Owner}-{name}"));
        var folder = Path.Combine(to, name);
        if (Directory.Exists(folder))
        {
            // What's there still works.
            try { return copy.Follow(settingsCopied.ToUniversalTime()); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                DiagnosticLog.Warn($"[PlayerPlugins] {Owner}'s {name} folder stays as it was: {e.Message}");
                return default;
            }
        }
        copy.Take();
        Directory.CreateDirectory(folder);
        return default;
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

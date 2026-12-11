using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

// The game starts NVIDIA's DLSS runtime as it opens whether or not its settings use DLSS, and that
// start takes seconds: it verifies its own files and reads the driver's settings. With FSR chosen,
// the runtime is kept from loading, as on a PC without it, and the game goes on without DLSS.
internal sealed unsafe class DlssSkip : IDisposable
{
    private const string Runtime = "_nvngx.dll";
    private const string UpscalerSetting = "GraphicsRezoUpscaleType";
    private const string DlssUpscaler = "1";
    private const int ModuleNotFound = 126;

    private delegate nint LoadLibraryExDelegate(char* name, nint file, uint flags);

    private readonly IPluginLog log;
    private readonly Hook<LoadLibraryExDelegate>? hook;
    private bool reported;

    public DlssSkip(IGameInteropProvider interop, IPluginLog log, string gameUserFolder)
    {
        this.log = log;
        if (UsesDlss(gameUserFolder)) return;
        hook = interop.HookFromSymbol<LoadLibraryExDelegate>("kernelbase.dll", "LoadLibraryExW", Detour);
        hook.Enable();
    }

    public void Dispose() => hook?.Dispose();

    // Unreadable settings count as DLSS, which leaves the game as it is.
    private static bool UsesDlss(string folder)
    {
        try
        {
            var line = File.ReadLines(Path.Combine(folder, "FFXIV.cfg"))
                .FirstOrDefault(l => l.StartsWith(UpscalerSetting + "\t", StringComparison.Ordinal));
            return line == null || line[(UpscalerSetting.Length + 1)..].Trim() == DlssUpscaler;
        }
        catch (IOException)
        {
            return true;
        }
    }

    private nint Detour(char* name, nint file, uint flags)
    {
        if (name != null && Path.GetFileName(new string(name)).Equals(Runtime, StringComparison.OrdinalIgnoreCase))
        {
            if (!reported)
            {
                reported = true;
                log.Info("[Offline] FSR is chosen, so NVIDIA's DLSS runtime isn't started.");
            }
            Marshal.SetLastPInvokeError(ModuleNotFound);
            Marshal.SetLastSystemError(ModuleNotFound);
            return 0;
        }
        return hook!.Original(name, file, flags);
    }
}

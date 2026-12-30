using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using FFXIVClientStructs.FFXIV.Client.System.Framework;
using FFXIVClientStructs.FFXIV.Client.UI;
using FFXIVClientStructs.FFXIV.Client.UI.Misc;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace AnoMech.Offline;

// Logs the player's size settings, what the game made of them and where the interface ended up, for
// reports of it looking different from the normal game: on every arrival and whenever a size changes.
internal static unsafe class OfflineInterfaceLog
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);
    private static readonly string[] Options = ["ScreenMode", "UiAssetType", "UiSystemEnlarge", "GraphicsRezoScale"];
    private static readonly string[] Elements = ["_ActionBar", "_ActionBar01", "_PartyList", "_NaviMap", "_Status", "_StatusCustom0", "_StatusCustom1", "_TargetInfo"];

    private static string written = "";
    private static long lastLook;

    // `shown`: the player is in the world and sees the interface.
    public static void Tick(bool shown)
    {
        if (!shown)
        {
            written = "";
            return;
        }
        if (written.Length > 0 && Stopwatch.GetElapsedTime(lastLook) < Interval) return;
        lastLook = Stopwatch.GetTimestamp();
        var size = Read(Size);
        if (size == written) return;
        written = size;
        OfflineTrace.Write($"[Offline] Interface size: {size}.");
        OfflineTrace.Write($"[Offline] Interface places: {Read(Places)}.");
    }

    private static string Read(Func<string> what)
    {
        try
        {
            return what();
        }
        catch (Exception e)
        {
            return $"not read ({e.GetType().Name}: {e.Message})";
        }
    }

    // When Windows enlarges the game, the screen it sizes its interface by is smaller than its window
    // on the monitor.
    private static string Size()
    {
        var units = RaptureAtkUnitManager.Instance();
        var screen = AtkStage.Instance()->ScreenSize;
        var window = Framework.Instance()->GameWindow->WindowHandle;
        var before = SetThreadDpiAwarenessContext(PerMonitorAware);
        GetClientRect(window, out var shown);
        SetThreadDpiAwarenessContext(before);
        return $"High Resolution UI {Option("UiHighScale")} chosen, {units->EffectiveUiHighScale} used; "
               + $"default size {Option("UiBaseScale")} chosen, {units->UiBaseScale:0.##} used; "
               + $"game's screen {screen.Width}x{screen.Height}, on the monitor {shown.Right}x{shown.Bottom}; "
               + $"scaling awareness {GetAwarenessFromDpiAwarenessContext(GetWindowDpiAwarenessContext(window))}, window dpi {GetDpiForWindow(window)}, "
               + $"started with \"{Environment.GetEnvironmentVariable("__COMPAT_LAYER")}\"; "
               + $"HUD layout {AddonConfig.Instance()->ActiveDataSet->CurrentHudLayout + 1}; "
               + string.Join(", ", Options.Select(name => $"{name} {Option(name)}"));
    }

    // In the pixels of the game's screen.
    private static string Places()
        => string.Join("; ", Elements.Select(name =>
        {
            var element = RaptureAtkUnitManager.Instance()->GetAddonByName(name);
            return element == null
                ? $"{name} none"
                : $"{name} {element->X},{element->Y} {element->GetScaledWidth(true):0}x{element->GetScaledHeight(true):0} scale {element->Scale:0.###}{(element->IsVisible ? "" : " hidden")}";
        }));

    private static string Option(string name) => Plugin.GameConfig.System.TryGetUInt(name, out var value) ? $"{value}" : "?";

    private const nint PerMonitorAware = -4;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern nint SetThreadDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    private static extern nint GetWindowDpiAwarenessContext(nint window);

    [DllImport("user32.dll")]
    private static extern int GetAwarenessFromDpiAwarenessContext(nint context);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint window, out NativeRect rect);
}

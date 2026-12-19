using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

// Dalamud shows a progress dialog while a slow start holds the game, over the app's own loading
// screen, and under Wine it stays over the game for good once it's up. Through the start it's hidden
// as soon as it appears, from a timer, since the game's frames haven't begun. Wine's task dialog ignores
// the WM_CLOSE Dalamud ends it with (it has no cancel button), and the hidden dialog keeps taking the
// active window back from the game, which then ignores the gamepad as if in the background; so under
// Wine the dialog's own Hide button is pressed, ending it as a player's click would.
internal sealed unsafe partial class StartupDialogHide : IDisposable
{
    private const string DialogClass = "#32770";
    private const string DialogTitle = "Dalamud";
    private const int Hidden = 0;
    private const uint ClickButton = 0x0400 + 102; // TDM_CLICK_BUTTON
    private const nint HideButton = 1; // IDOK, Dalamud's only button
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);
    // Longer than the slowest start, a new Wine prefix's first use included.
    private static readonly TimeSpan Watch = TimeSpan.FromMinutes(3);

    private readonly IPluginLog log;
    private readonly Stopwatch running = Stopwatch.StartNew();
    private readonly Timer timer;
    private int reported;
    private readonly bool wine = WineCheck.Running;
    private int handedBack;
    private int ended;
    private bool wasActive;

    public StartupDialogHide(IPluginLog log)
    {
        this.log = log;
        log.Info($"[Offline] Under Wine: {(wine ? "yes" : "no")}.");
        timer = new Timer(_ => Tick(), null, TimeSpan.Zero, Interval);
    }

    public void Dispose() => timer.Dispose();

    private void Tick()
    {
        if (running.Elapsed > Watch)
        {
            timer.Change(Timeout.Infinite, Timeout.Infinite);
            return;
        }
        found = 0;
        EnumWindows(&Visit, 0);
        if (found == 0)
        {
            HandBackActive();
            return;
        }
        if (IsWindowVisible(found) != 0)
        {
            ShowWindowAsync(found, Hidden);
            if (Interlocked.Exchange(ref reported, 1) == 0) log.Info("[Offline] Hid Dalamud's startup dialog.");
        }
        if (!wine) return;
        wasActive |= GetForegroundWindow() == found;
        PostMessageW(found, ClickButton, HideButton, 0);
        if (Interlocked.Exchange(ref ended, 1) == 0) log.Info("[Offline] Pressed Hide on Dalamud's startup dialog, which Wine never closes.");
    }

    // The dialog was the active window when it ended: the game takes over, as Windows does by itself.
    private void HandBackActive()
    {
        if (!wasActive) return;
        var active = GetForegroundWindow();
        var game = VirtualGamepad.GameWindow();
        if (game == 0) return;
        wasActive = false;
        if (active == game) return;
        if (active != 0 && active != GetDesktopWindow()) return;
        if (SetForegroundWindow(game)) log.Info($"[Offline] Made the game the active window after Dalamud's startup dialog ended ({++handedBack}).");
    }

    [ThreadStatic]
    private static nint found;

    [UnmanagedCallersOnly]
    private static int Visit(nint window, nint _)
    {
        if (!IsDialog(window)) return 1;
        found = window;
        return 0;
    }

    private static bool IsDialog(nint window)
    {
        GetWindowThreadProcessId(window, out var owner);
        if (owner != (uint)Environment.ProcessId) return false;
        Span<char> text = stackalloc char[64];
        fixed (char* buffer = text)
        {
            var length = GetClassNameW(window, buffer, text.Length);
            if (!text[..length].SequenceEqual(DialogClass)) return false;
            length = GetWindowTextW(window, buffer, text.Length);
            return text[..length].SequenceEqual(DialogTitle);
        }
    }

    [LibraryImport("user32.dll")]
    private static partial nint GetForegroundWindow();

    [LibraryImport("user32.dll")]
    private static partial nint GetDesktopWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetForegroundWindow(nint window);

    [LibraryImport("user32.dll")]
    private static partial int EnumWindows(delegate* unmanaged<nint, nint, int> callback, nint parameter);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out uint process);

    [LibraryImport("user32.dll")]
    private static partial int IsWindowVisible(nint window);

    [LibraryImport("user32.dll")]
    private static partial int GetClassNameW(nint window, char* name, int length);

    [LibraryImport("user32.dll")]
    private static partial int GetWindowTextW(nint window, char* text, int length);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ShowWindowAsync(nint window, int command);
}

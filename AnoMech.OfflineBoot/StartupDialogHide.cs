using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Dalamud.Plugin.Services;

namespace AnoMech.OfflineBoot;

// Dalamud shows a progress dialog while a slow start holds the game, over the app's own loading
// screen, and under Wine it stays over the game for good once it's up. Through the start it's hidden
// as soon as it appears, from a timer, since the game's frames haven't begun.
internal sealed unsafe partial class StartupDialogHide : IDisposable
{
    private const string DialogClass = "#32770";
    private const string DialogTitle = "Dalamud";
    private const int Hidden = 0;
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);
    // Longer than the slowest start, a new Wine prefix's first use included.
    private static readonly TimeSpan Watch = TimeSpan.FromMinutes(3);

    private readonly IPluginLog log;
    private readonly Stopwatch running = Stopwatch.StartNew();
    private readonly Timer timer;
    private int reported;

    public StartupDialogHide(IPluginLog log)
    {
        this.log = log;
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
        if (found == 0) return;
        ShowWindowAsync(found, Hidden);
        if (Interlocked.Exchange(ref reported, 1) == 0) log.Info("[Offline] Hid Dalamud's startup dialog.");
    }

    [ThreadStatic]
    private static nint found;

    [UnmanagedCallersOnly]
    private static int Visit(nint window, nint _)
    {
        GetWindowThreadProcessId(window, out var owner);
        if (owner != (uint)Environment.ProcessId || IsWindowVisible(window) == 0) return 1;
        Span<char> text = stackalloc char[64];
        fixed (char* buffer = text)
        {
            var length = GetClassNameW(window, buffer, text.Length);
            if (!text[..length].SequenceEqual(DialogClass)) return 1;
            length = GetWindowTextW(window, buffer, text.Length);
            if (!text[..length].SequenceEqual(DialogTitle)) return 1;
        }
        found = window;
        return 0;
    }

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

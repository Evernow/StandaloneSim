using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AnoMech.OfflineApp;

// Runs in the launcher rather than the game: on Linux the game may sit in a Flatpak's sandbox, which sees
// neither the player's Steam nor their desktop's link handler, and the launcher also outlives a game that
// crashes, so Steam always gets its own choice back.
internal sealed class SteamInputWatch : IDisposable
{
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan SteamLook = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan OpenerTimeout = TimeSpan.FromSeconds(10);
    // An opener can end before Steam has the link, and links that overtake each other leave the wrong one.
    private static readonly TimeSpan LinkSpacing = TimeSpan.FromSeconds(1.5);

    private readonly int game;
    private readonly string logFile;
    private readonly Thread thread;
    private volatile bool stopping;
    private DateTime lastLink = DateTime.MinValue;

    private SteamInputWatch(int game, string logFile)
    {
        this.game = game;
        this.logFile = logFile;
        thread = new Thread(Run) { IsBackground = true, Name = "Steam Input layout" };
        thread.Start();
    }

    // Null when Steam isn't running or started this app, so already knows the game, or when the game has
    // administrator rights, whose windows Steam can't send input to.
    public static SteamInputWatch? Start(int game, string logFolder)
    {
        var logFile = Path.Combine(logFolder, "steam-input.log");
        if (SteamInputLayout.StartedBySteam(Environment.GetEnvironmentVariable))
        {
            Write(logFile, "Steam started this app, so its own controller layout follows the game.", false);
            return null;
        }
        if (SteamInputLayout.RunningSteam() is not { } steam)
        {
            Write(logFile, "Steam isn't running.", false);
            return null;
        }
        // The game has this app's rights.
        if (OperatingSystem.IsWindows() && Environment.IsPrivilegedProcess)
        {
            Write(logFile, $"Steam is running (process {steam}), but this app runs as administrator, and so does the game: Steam can't send input to its window and puts a Steam Controller back in the controller's own mouse and keyboard mode, so no layout is asked for.", false);
            return null;
        }
        Write(logFile, $"Steam is running (process {steam}); while the game's window is in front it gets FFXIV's controller layout.", false);
        return new SteamInputWatch(game, logFile);
    }

    public void WaitForGame() => thread.Join();

    public void Dispose()
    {
        stopping = true;
        thread.Join();
    }

    private void Run()
    {
        Process process;
        try
        {
            process = Process.GetProcessById(game);
        }
        catch (ArgumentException)
        {
            Log("The game had already closed.");
            return;
        }
        var layout = new SteamInputLayout();
        int? steam = null;
        try
        {
            using var x11 = OperatingSystem.IsWindows() ? null : X11Game.For(game);
            if (!OperatingSystem.IsWindows() && x11 == null)
                Log("No X11 display to tell whether the game's window is in front; it counts as in front throughout.");
            var nextSteamLook = DateTime.MinValue;
            var inFront = false;
            while (!stopping && !process.HasExited)
            {
                var now = InFront(x11);
                if (now != inFront)
                {
                    inFront = now;
                    // A Steam closed since the last look would be started by the link.
                    nextSteamLook = DateTime.MinValue;
                }
                if (DateTime.UtcNow >= nextSteamLook)
                {
                    steam = SteamInputLayout.RunningSteam();
                    nextSteamLook = DateTime.UtcNow + SteamLook;
                }
                Open(layout.Next(steam, inFront), inFront ? "The game's window is in front" : "The game's window isn't in front");
                Thread.Sleep(Look);
            }
        }
        catch (Exception e)
        {
            Log($"Stopped watching the game's window: {e.GetType().Name}: {e.Message}");
        }
        finally
        {
            process.Dispose();
        }
        if (layout.Asked) Open(layout.Finish(SteamInputLayout.RunningSteam()), stopping ? "The game didn't start" : "The game has closed");
    }

    private bool InFront(X11Game? x11)
    {
        if (OperatingSystem.IsWindows())
        {
            var window = GetForegroundWindow();
            return window != 0 && GetWindowThreadProcessId(window, out var owner) != 0 && owner == (uint)game;
        }
        // A game with no X11 window of its own, under Wine's Wayland driver, can't be followed.
        return x11 == null || !x11.Find() || x11.InFront;
    }

    private void Open(IReadOnlyList<string> links, string reason)
    {
        foreach (var link in links)
        {
            var wait = lastLink + LinkSpacing - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) Thread.Sleep(wait);
            if (SteamInputLayout.RunningSteam() == null)
            {
                Log($"{reason}, but Steam has closed; {link} isn't opened, as it would start Steam.");
                return;
            }
            Log($"{reason}: opening {link}");
            try
            {
                var start = Opener(link);
                using var opener = Process.Start(start);
                if (opener != null && !opener.WaitForExit(OpenerTimeout))
                    Log($"{start.FileName} didn't finish within {OpenerTimeout.TotalSeconds:0} s.");
                else if (opener is { ExitCode: not 0 })
                    Log($"{start.FileName} exited with code {opener.ExitCode}.");
            }
            catch (Exception e)
            {
                Log($"Couldn't open {link}: {e.Message}");
            }
            lastLink = DateTime.UtcNow;
        }
    }

    // The way Windows opens a steam:// link, Steam's own exe with the link, minus the shell's ways of
    // holding the caller up; on Linux the desktop's handler, which reaches a Flatpak Steam too.
    private static ProcessStartInfo Opener(string link)
    {
        if (!OperatingSystem.IsWindows()) return new ProcessStartInfo("xdg-open", [link]) { UseShellExecute = false };
        if (Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamExe", null) is string exe && File.Exists(exe))
            return new ProcessStartInfo(Path.GetFullPath(exe), ["--", link]) { UseShellExecute = false };
        return new ProcessStartInfo(link) { UseShellExecute = true };
    }

    private void Log(string line) => Write(logFile, line, true);

    private static void Write(string file, string line, bool append)
    {
        var text = $"{DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)} {line}{Environment.NewLine}";
        try
        {
            if (append) File.AppendAllText(file, text);
            else File.WriteAllText(file, text);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
    }

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
}

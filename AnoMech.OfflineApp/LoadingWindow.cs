using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using AnoMech.Offline;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;

namespace AnoMech.OfflineApp;

// The app's only loading screen: once the game's window is up it covers the game's picture until the
// character stands in the inn with the player's plugins loaded, so the game's logos and title are never
// seen. A click on it hands the keyboard and mouse back to the game. Over exclusive fullscreen it's
// never shown: a window over the game knocks it out of fullscreen, so the game draws the loading screen
// itself once AnoMech is in. On Linux the game's window opens late, so a small window shows from the
// start and moves over the game's once it opens.
internal sealed class LoadingWindow : Window, IDisposable
{
    // FFXIV.cfg ScreenMode: 0 windowed, 1 fullscreen, 2 borderless windowed.
    private const string ExclusiveFullscreen = "1";
    private const int OwnerIndex = -8;
    private const double PixelsPerPoint = 96.0 / 72;
    private static readonly IBrush Back = new SolidColorBrush(Color.FromRgb(14, 14, 16));
    private static readonly IBrush Track = new SolidColorBrush(Color.FromRgb(48, 48, 54));
    private static readonly IBrush Fill = new SolidColorBrush(Color.FromRgb(214, 178, 94));
    private static readonly IBrush Dim = new SolidColorBrush(Color.FromRgb(150, 150, 158));
    private static readonly TimeSpan GiveUp = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan CloseGrace = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan CloseLimit = TimeSpan.FromSeconds(5);

    private readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly CancellationTokenSource finished = new();
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly LoadingProgress progress;
    private readonly LoadingDisplay display = new();
    private readonly Screen screen;
    private readonly string gameConfig;
    private readonly Func<int?> start;
    private readonly bool overExclusive;
    private Task<int?> launch = Task.FromResult<int?>(null);
    private Process? game;
    private nint gameWindow;
    private X11Game? x11;
    private PixelRect placed;
    private double placedScaling;
    private CoverWatch? watch;
    private LoadingStep? logged;
    private volatile string? ended;
    private long lastCheck = Stopwatch.GetTimestamp();

    public Exception? Failure { get; private set; }

    public LoadingWindow(LoadingProgress progress, string gameUserFolder, Func<int?> start)
    {
        this.progress = progress;
        this.start = start;
        gameConfig = Path.Combine(gameUserFolder, "FFXIV.cfg");
        overExclusive = Setting("ScreenMode") == ExclusiveFullscreen;
        Title = AppFolder.Name;
        WindowDecorations = WindowDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        // On Linux it opens before the game, in the start-up window's place, and like it takes focus so
        // it isn't left under the window the app was started from; the game takes focus once it's up.
        ShowActivated = !OperatingSystem.IsWindows();
        Background = Back;
        if (!OperatingSystem.IsWindows())
        {
            Width = 480;
            Height = 160;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        screen = new Screen(display);
        Content = screen;
        PointerReleased += (_, _) => GiveGameInput();
        Closed += (_, _) =>
        {
            ended ??= "it was closed";
            finished.Cancel();
        };
        // Hidden or not, this keeps running until the launch has finished, so a failure is reported.
        timer.Tick += (_, _) => Check();
    }

    // On Windows nothing shows until the game's window is up.
    public void Run()
    {
        LauncherLog.Write($"Monitors: {string.Join("; ", Screens.All.Select(m => $"{m.Bounds.Width}x{m.Bounds.Height} at {m.Bounds.X},{m.Bounds.Y}, scale {m.Scaling:0.##}{(m.IsPrimary ? ", main" : "")}"))}");
        launch = Task.Run(start);
        timer.Start();
        if (!OperatingSystem.IsWindows())
        {
            Show();
            Splash.Close();
            Watch();
        }
        Dispatcher.UIThread.MainLoop(finished.Token);
        timer.Stop();
        if (OperatingSystem.IsWindows()) return;
        // The loop just left may not have sent the window's closing to the display, and none runs after this.
        Gui.Settle();
        if (watch?.WaitUntilGone(CloseLimit) == false) LauncherLog.Write("The loading screen couldn't be taken off the screen.");
    }

    private void Watch()
    {
        if (TryGetPlatformHandle() is { HandleDescriptor: "XID" } handle && X11Cover.For(handle.Handle) is { } cover)
            watch = new CoverWatch(cover, Over, CloseGrace, line =>
                LauncherLog.Write($"{line} (window's last check {Stopwatch.GetElapsedTime(Interlocked.Read(ref lastCheck)).TotalSeconds:0.0} s ago)"));
        else LauncherLog.Write("The loading screen has no X11 window to watch.");
    }

    // Read by the watch's thread too, so a window that's stuck still gets taken down.
    private string? Over()
    {
        if (ended != null) return ended;
        if (progress.Read().Step >= LoadingStep.Done) return "the game has loaded";
        if (game is { HasExited: true }) return "the game has closed";
        return elapsed.Elapsed > GiveUp ? $"it took over {GiveUp.TotalMinutes:0} minutes" : null;
    }

    private void Finish(string reason)
    {
        ended = reason;
        LauncherLog.Write($"Closing the loading screen: {reason}.");
        finished.Cancel();
        // Over exclusive fullscreen it's only hidden, and the watch waits for it to be gone.
        if (IsVisible || !OperatingSystem.IsWindows()) Close();
    }

    private void Check()
    {
        Interlocked.Exchange(ref lastCheck, Stopwatch.GetTimestamp());
        if (launch.IsFaulted)
        {
            Failure = launch.Exception!.InnerException;
            Finish("the game didn't start");
            return;
        }
        if (launch.IsCompleted && game == null && launch.Result is { } pid)
        {
            try
            {
                game = Process.GetProcessById(pid);
            }
            catch (ArgumentException)
            {
                Finish("the game had already closed");
                return;
            }
        }
        if (game != null && gameWindow == 0)
        {
            if (OperatingSystem.IsWindows()) PlaceOnGame();
            else PlaceOnLinuxGame();
        }
        if (gameWindow != 0) FollowGame();
        var state = progress.Read();
        if (state.Step != logged)
        {
            logged = state.Step;
            LauncherLog.Write($"Step: {state.Step}");
        }
        if (Over() is { } reason)
        {
            // A click on this screen made it the active window; the game takes its keyboard and mouse back.
            if (game is { HasExited: false }) GiveGameInput();
            Finish(reason);
            return;
        }
        screen.Fraction = display.Update(state);
        screen.InvalidateVisual();
    }

    private void PlaceOnGame()
    {
        game!.Refresh();
        if (game.MainWindowHandle == 0) return;
        gameWindow = game.MainWindowHandle;
        LauncherLog.Write($"Found the game's window{(overExclusive ? ", in exclusive fullscreen" : "")}.");
        progress.Reach(LoadingStep.LoadingGraphics);
        // A game that isn't the active window loads its title screen a step at a time, minutes long.
        SetForegroundWindow(gameWindow);
        if (overExclusive)
        {
            Splash.Close();
            return;
        }
        FollowGame();
        Show();
        Splash.Close();
        // Owned by the game: just above it, under every other window, and minimized with it. Avalonia
        // sets its own owner when showing, so this comes after, and an owner set on a window already
        // showing doesn't move it above the game by itself.
        if (TryGetPlatformHandle()?.Handle is not { } handle) return;
        SetWindowLongPtr(handle, OwnerIndex, gameWindow);
        var above = GetWindow(gameWindow, PreviousWindow);
        SetWindowPos(handle, above == handle ? 0 : above, 0, 0, 0, 0, NoMove | NoSize | NoActivate);
    }

    private void GiveGameInput()
    {
        if (OperatingSystem.IsWindows())
        {
            var window = gameWindow != 0 ? gameWindow : game?.MainWindowHandle ?? 0;
            if (window != 0) SetForegroundWindow(window);
        }
        else if (gameWindow != 0) x11?.Activate();
    }

    // Without an X11 window to find, under a Wayland-only Wine, the small window stays where it is.
    private void PlaceOnLinuxGame()
    {
        x11 ??= X11Game.For(game!.Id);
        if (x11 == null || !x11.Find()) return;
        gameWindow = (nint)x11.Window;
        LauncherLog.Write($"Found the game's window (0x{x11.Window:x}){(overExclusive ? ", in exclusive fullscreen" : "")}.");
        progress.Reach(LoadingStep.LoadingGraphics);
        x11.Activate();
        if (overExclusive)
        {
            Hide();
            return;
        }
        FollowGame();
        if (TryGetPlatformHandle()?.Handle is { } handle) x11.Cover(handle);
    }

    // Over the game's picture, wherever its window is moved or sized while it loads.
    private void FollowGame()
    {
        if (!OperatingSystem.IsWindows())
        {
            if (!overExclusive && !x11!.Minimized && x11.Area() is { Width: > 0, Height: > 0 } area) Place(area);
            return;
        }
        if (IsIconic(gameWindow) || !GetClientRect(gameWindow, out var client) || client.Right <= 0 || client.Bottom <= 0) return;
        var corner = new NativePoint();
        if (!ClientToScreen(gameWindow, ref corner)) return;
        Place(new PixelRect(corner.X, corner.Y, client.Right, client.Bottom));
    }

    private void Place(PixelRect area)
    {
        // Sized in the units of the monitor this window is on, which change as it moves onto the game's.
        if (area == placed && DesktopScaling == placedScaling) return;
        LauncherLog.Write($"Covering {area.Width}x{area.Height} at {area.X},{area.Y}, scale {DesktopScaling:0.##}");
        placed = area;
        placedScaling = DesktopScaling;
        Position = area.Position;
        Width = area.Width / DesktopScaling;
        Height = area.Height / DesktopScaling;
    }

    private string? Setting(string name)
    {
        try
        {
            foreach (var line in File.ReadLines(gameConfig))
            {
                var parts = line.Split('\t');
                if (parts.Length == 2 && parts[0] == name) return parts[1].Trim();
            }
        }
        catch (IOException)
        {
        }
        return null;
    }

    public void Dispose()
    {
        timer.Stop();
        watch?.Dispose();
        finished.Dispose();
        game?.Dispose();
        x11?.Dispose();
    }

    private sealed class Screen(LoadingDisplay display) : Control
    {
        public float Fraction { get; set; }

        public override void Render(DrawingContext context)
        {
            var size = Bounds.Size;
            context.FillRectangle(Back, new Rect(size));
            var barWidth = Math.Min(size.Width * 0.6, 460);
            const double barHeight = 6;
            var centre = new Point(size.Width / 2, size.Height / 2);

            var heading = Text("Loading AnoMech", 20, FontWeight.SemiBold, Brushes.White);
            context.DrawText(heading, new Point(centre.X - heading.Width / 2, centre.Y - heading.Height - 14));

            var bar = new Rect(centre.X - barWidth / 2, centre.Y, barWidth, barHeight);
            context.DrawRectangle(Track, null, new RoundedRect(bar, barHeight / 2));
            context.DrawRectangle(Fill, null, new RoundedRect(bar.WithWidth(Math.Max(barHeight, barWidth * Fraction)), barHeight / 2));

            var line = Text(display.Line, 11, FontWeight.Normal, Dim);
            context.DrawText(line, new Point(centre.X - line.Width / 2, bar.Bottom + 12));
        }

        private static FormattedText Text(string text, double points, FontWeight weight, IBrush brush)
            => new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                   new Typeface(FontFamily.Default, FontStyle.Normal, weight), points * PixelsPerPoint, brush);
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    private const uint PreviousWindow = 3;
    private const uint NoSize = 0x0001;
    private const uint NoMove = 0x0002;
    private const uint NoActivate = 0x0010;

    [DllImport("user32.dll")]
    private static extern nint GetWindow(nint window, uint relation);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X, Y;
    }

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint window, out NativeRect rect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint window, ref NativePoint point);
}

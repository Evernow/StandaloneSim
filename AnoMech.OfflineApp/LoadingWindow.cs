using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using AnoMech.Offline;

namespace AnoMech.OfflineApp;

// The app's only loading screen: once the game's window is up it covers the game's picture until
// the character stands in the inn, so the game's logos and title are never seen. A click closes it
// early. Over exclusive fullscreen it's never shown: a window over the game knocks it out of
// fullscreen, so the game draws the loading screen itself once AnoMech is in.
internal sealed class LoadingWindow : Form
{
    // FFXIV.cfg ScreenMode: 0 windowed, 1 fullscreen, 2 borderless windowed.
    private const string ExclusiveFullscreen = "1";
    private const int OwnerIndex = -8;
    private static readonly Color Background = Color.FromArgb(14, 14, 16);
    private static readonly Color Track = Color.FromArgb(48, 48, 54);
    private static readonly Color Fill = Color.FromArgb(214, 178, 94);
    private static readonly Color Dim = Color.FromArgb(150, 150, 158);
    private static readonly TimeSpan GiveUp = TimeSpan.FromMinutes(3);

    private readonly System.Windows.Forms.Timer timer = new() { Interval = 33 };
    private readonly Stopwatch elapsed = Stopwatch.StartNew();
    private readonly LoadingProgress progress;
    private readonly LoadingDisplay display = new();
    private readonly string gameConfig;
    private readonly Func<int?> start;
    private readonly bool overExclusive;
    private readonly Font title = new("Segoe UI Semibold", 20);
    private readonly Font detail = new("Segoe UI", 11);
    private Task<int?> launch = Task.FromResult<int?>(null);
    private Process? game;
    private nint gameWindow;
    private bool overGame;
    private float fraction;

    public Exception? Failure { get; private set; }

    public LoadingWindow(LoadingProgress progress, string gameUserFolder, Func<int?> start)
    {
        this.progress = progress;
        this.start = start;
        gameConfig = Path.Combine(gameUserFolder, "FFXIV.cfg");
        overExclusive = Setting("ScreenMode") == ExclusiveFullscreen;
        Text = AppFolder.Name;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Background;
        DoubleBuffered = true;
        Click += (_, _) => Hide();

        // Hidden or not, this keeps running until the launch has finished, so a failure is reported.
        timer.Tick += (_, _) => Check();
    }

    protected override bool ShowWithoutActivation => true;

    // Nothing shows until the game's window is up.
    protected override void SetVisibleCore(bool value)
    {
        if (value && !IsHandleCreated)
        {
            CreateHandle();
            launch = Task.Run(start);
            timer.Start();
        }
        base.SetVisibleCore(value && overGame);
    }

    private void Check()
    {
        if (launch.IsFaulted)
        {
            Failure = launch.Exception!.InnerException;
            Close();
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
                Close();
                return;
            }
        }
        if (game != null && gameWindow == 0) PlaceOnGame();
        if (gameWindow != 0) FollowGame();
        var step = progress.Step;
        if (step >= LoadingStep.Done || game is { HasExited: true } || elapsed.Elapsed > GiveUp)
        {
            // A click on this screen made it the active window; the game takes its keyboard and mouse back.
            if (game is { HasExited: false } && game.MainWindowHandle != 0) SetForegroundWindow(game.MainWindowHandle);
            Close();
            return;
        }
        fraction = display.Update(step);
        Invalidate();
    }

    private void PlaceOnGame()
    {
        game!.Refresh();
        if (game.MainWindowHandle == 0) return;
        gameWindow = game.MainWindowHandle;
        progress.Reach(LoadingStep.LoadingGraphics);
        // A game that isn't the active window loads its title screen a step at a time, minutes long.
        SetForegroundWindow(gameWindow);
        if (overExclusive) return;
        // Owned by the game: just above it, under every other window, and minimized with it.
        SetWindowLongPtr(Handle, OwnerIndex, gameWindow);
        FollowGame();
        overGame = true;
        Show();
    }

    // Over the game's picture, wherever its window is moved or sized while it loads.
    private void FollowGame()
    {
        if (IsIconic(gameWindow) || !GetClientRect(gameWindow, out var client) || client.Right <= 0 || client.Bottom <= 0) return;
        var corner = new Point();
        if (!ClientToScreen(gameWindow, ref corner)) return;
        var area = new Rectangle(corner.X, corner.Y, client.Right, client.Bottom);
        if (Bounds != area) Bounds = area;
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

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
        var scale = DeviceDpi / 96f;
        var barWidth = Math.Min(ClientSize.Width * 0.6f, 460 * scale);
        var barHeight = 6 * scale;
        var centre = new PointF(ClientSize.Width / 2f, ClientSize.Height / 2f);

        var heading = "Loading AnoMech";
        var size = g.MeasureString(heading, title);
        using (var white = new SolidBrush(Color.White))
            g.DrawString(heading, title, white, centre.X - size.Width / 2, centre.Y - size.Height - 14 * scale);

        var bar = new RectangleF(centre.X - barWidth / 2, centre.Y, barWidth, barHeight);
        using (var track = new SolidBrush(Track)) FillRounded(g, track, bar);
        using (var fill = new SolidBrush(Fill)) FillRounded(g, fill, bar with { Width = Math.Max(barHeight, barWidth * fraction) });

        var step = display.Step;
        var line = $"{LoadingProgress.Label(step)}…  {LoadingProgress.Number(step)} of {LoadingProgress.Steps}";
        var lineSize = g.MeasureString(line, detail);
        using var dim = new SolidBrush(Dim);
        g.DrawString(line, detail, dim, centre.X - lineSize.Width / 2, bar.Bottom + 12 * scale);
    }

    private static void FillRounded(Graphics g, Brush brush, RectangleF r)
    {
        var d = r.Height;
        using var path = new GraphicsPath();
        path.AddArc(r.Left, r.Top, d, d, 90, 180);
        path.AddArc(r.Right - d, r.Top, d, d, 270, 180);
        path.CloseFigure();
        g.FillPath(brush, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            title.Dispose();
            detail.Dispose();
            game?.Dispose();
        }
        base.Dispose(disposing);
    }

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint window);

    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint window);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint window, int index, nint value);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")]
    private static extern bool GetClientRect(nint window, out Rect rect);

    [DllImport("user32.dll")]
    private static extern bool ClientToScreen(nint window, ref Point point);
}

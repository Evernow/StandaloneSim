using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace AnoMech.OfflineApp;

// Avalonia without an application lifetime: the launcher opens its windows one after another, each
// running the dispatcher until it closes.
internal static class Gui
{
    private static bool started;
    // Avalonia sets up once: a second try only says it was already called.
    private static ExceptionDispatchInfo? failed;

    public static void Start()
    {
        if (started) return;
        failed?.Throw();
        try
        {
            AppBuilder.Configure<GuiApp>().UsePlatformDetect().SetupWithoutStarting();
        }
        catch (Exception e)
        {
            failed = ExceptionDispatchInfo.Capture(e);
            throw;
        }
        started = true;
    }

    // Until the window has drawn once, so it's on screen before whatever comes next.
    public static void ShowNow(Window window)
    {
        // Not disposed: whichever of the frame and the time limit comes second still cancels it.
        var drawn = new CancellationTokenSource();
        void Done() => Dispatcher.UIThread.Post(drawn.Cancel, DispatcherPriority.Background);
        window.Opened += (_, _) => window.RequestAnimationFrame(_ => Done());
        using var limit = DispatcherTimer.RunOnce(Done, TimeSpan.FromSeconds(1));
        window.Show();
        Dispatcher.UIThread.MainLoop(drawn.Token);
    }

    // Work off the UI thread, with windows already up kept drawing until it's done.
    public static T Wait<T>(Func<T> work)
    {
        var task = Task.Run(work);
        if (!started) return task.GetAwaiter().GetResult();
        using var done = new CancellationTokenSource();
        task.ContinueWith(_ => Dispatcher.UIThread.Post(done.Cancel), TaskScheduler.Default);
        Dispatcher.UIThread.MainLoop(done.Token);
        return task.GetAwaiter().GetResult();
    }

    // Lets the dispatcher go round once more, so what its windows last asked of the display is sent.
    public static void Settle()
    {
        using var settled = new CancellationTokenSource();
        using var limit = DispatcherTimer.RunOnce(settled.Cancel, TimeSpan.FromMilliseconds(50));
        Dispatcher.UIThread.MainLoop(settled.Token);
    }

    public static void Run(Window window)
    {
        using var closed = new CancellationTokenSource();
        window.Closed += (_, _) => closed.Cancel();
        window.Show();
        Dispatcher.UIThread.MainLoop(closed.Token);
    }

    private sealed class GuiApp : Application
    {
        public override void Initialize() => Styles.Add(new FluentTheme());
    }
}

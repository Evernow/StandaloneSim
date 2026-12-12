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

    public static void Start()
    {
        if (started) return;
        AppBuilder.Configure<GuiApp>().UsePlatformDetect().SetupWithoutStarting();
        started = true;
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

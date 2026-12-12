using System.Runtime.ExceptionServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;

namespace AnoMech.OfflineApp;

// A download's progress; closing it cancels the download.
internal sealed class UpdateWindow : Window
{
    private readonly ProgressBar bar = new() { Height = 22, MinHeight = 22, Minimum = 0, Maximum = 1 };
    private readonly CancellationTokenSource cancel = new();
    private readonly Func<IProgress<double>, CancellationToken, Task> work;
    private Exception? failure;
    private bool finished;
    private bool stopped;

    private UpdateWindow(string title, string text, Func<IProgress<double>, CancellationToken, Task> work)
    {
        this.work = work;
        Title = title;
        CanResize = false;
        Width = 420;
        SizeToContent = SizeToContent.Height;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = new StackPanel
        {
            Margin = new Thickness(14),
            Spacing = 8,
            Children = { new TextBlock { Text = text }, bar },
        };
        Opened += (_, _) => Start();
        // The download lets go of its file before the window goes.
        Closing += (_, e) =>
        {
            if (stopped) return;
            e.Cancel = true;
            cancel.Cancel();
        };
    }

    // False when the player closed the window before the download finished.
    public static bool Run(string title, string text, Func<IProgress<double>, CancellationToken, Task> work)
    {
        Gui.Start();
        var window = new UpdateWindow(title, text, work);
        try
        {
            Gui.Run(window);
        }
        finally
        {
            window.cancel.Dispose();
        }
        if (window.failure != null) ExceptionDispatchInfo.Capture(window.failure).Throw();
        return window.finished;
    }

    private void Start()
    {
        var progress = new Progress(f => Dispatcher.UIThread.Post(() => bar.Value = Math.Clamp(f, 0, 1)));
        Task.Run(() => work(progress, cancel.Token)).ContinueWith(done =>
        {
            if (done.IsCompletedSuccessfully) finished = true;
            else if (!(cancel.IsCancellationRequested && (done.IsCanceled || done.Exception?.InnerException is OperationCanceledException)))
                failure = done.Exception?.InnerException ?? done.Exception;
            Dispatcher.UIThread.Post(() =>
            {
                stopped = true;
                Close();
            });
        }, TaskScheduler.Default);
    }

    private sealed class Progress(Action<double> report) : IProgress<double>
    {
        public void Report(double value) => report(value);
    }
}

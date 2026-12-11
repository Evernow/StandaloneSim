using System.Runtime.ExceptionServices;

namespace AnoMech.OfflineApp;

// A download's progress; closing it cancels the download.
internal sealed class UpdateWindow : Form
{
    private readonly ProgressBar bar = new() { Dock = DockStyle.Top, Height = 22, Maximum = 1000 };
    private readonly CancellationTokenSource cancel = new();
    private readonly Func<IProgress<double>, CancellationToken, Task> work;
    private Exception? failure;
    private bool finished;
    private bool stopped;

    private UpdateWindow(string title, string text, Func<IProgress<double>, CancellationToken, Task> work)
    {
        this.work = work;
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(420, 76);
        Padding = new Padding(14);
        Controls.Add(bar);
        Controls.Add(new Label { Text = text, Dock = DockStyle.Top, Height = 26 });
        Shown += async (_, _) => await Start();
        // The download lets go of its file before the window goes.
        FormClosing += (_, e) =>
        {
            if (stopped) return;
            e.Cancel = true;
            cancel.Cancel();
        };
    }

    // False when the player closed the window before the download finished.
    public static bool Run(string title, string text, Func<IProgress<double>, CancellationToken, Task> work)
    {
        using var window = new UpdateWindow(title, text, work);
        window.ShowDialog();
        if (window.failure != null) ExceptionDispatchInfo.Capture(window.failure).Throw();
        return window.finished;
    }

    private async Task Start()
    {
        var progress = new Progress<double>(f => bar.Value = (int)(Math.Clamp(f, 0, 1) * bar.Maximum));
        try
        {
            await work(progress, cancel.Token);
            finished = true;
        }
        catch (OperationCanceledException) when (cancel.IsCancellationRequested)
        {
        }
        catch (Exception e)
        {
            failure = e;
        }
        stopped = true;
        if (!IsDisposed) Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) cancel.Dispose();
        base.Dispose(disposing);
    }
}

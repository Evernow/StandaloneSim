using System.Diagnostics;

namespace AnoMech.OfflineApp;

internal interface ICover : IDisposable
{
    bool Exists { get; }
    void Remove();
}

// Sees to it that the loading screen is off the screen once loading is over, even when the window's own
// thread is stuck or its request to close never reaches the display.
internal sealed class CoverWatch : IDisposable
{
    private static readonly TimeSpan Look = TimeSpan.FromMilliseconds(100);

    private readonly ICover cover;
    private readonly Func<string?> over;
    private readonly TimeSpan grace;
    private readonly Action<string> log;
    private readonly Thread thread;
    private volatile bool stopping;

    // `over`: why loading is over, or null while it isn't. `grace`: how long the window has to close by itself.
    public CoverWatch(ICover cover, Func<string?> over, TimeSpan grace, Action<string> log)
    {
        this.cover = cover;
        this.over = over;
        this.grace = grace;
        this.log = log;
        thread = new Thread(Run) { IsBackground = true, Name = "Loading screen watch" };
        thread.Start();
    }

    public bool WaitUntilGone(TimeSpan limit) => thread.Join(limit);

    private void Run()
    {
        try
        {
            while (!stopping && over() == null) Thread.Sleep(Look);
            var since = Stopwatch.StartNew();
            var removals = 0;
            while (cover.Exists)
            {
                if (stopping) return;
                if (since.Elapsed > grace)
                {
                    // Once is enough to say; the tries go on.
                    if (removals++ == 0) log($"The loading screen was still up {since.Elapsed.TotalSeconds:0.0} s after loading ended; removing it.");
                    cover.Remove();
                }
                Thread.Sleep(Look);
            }
            log("The loading screen is off the screen.");
        }
        catch (Exception e)
        {
            log($"Stopped watching the loading screen: {e.GetType().Name}: {e.Message}");
        }
    }

    public void Dispose()
    {
        stopping = true;
        thread.Join();
        cover.Dispose();
    }
}

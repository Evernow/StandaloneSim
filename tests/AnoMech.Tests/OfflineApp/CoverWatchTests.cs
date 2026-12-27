using System.Collections.Concurrent;
using System.Diagnostics;
using AnoMech.OfflineApp;

namespace AnoMech.Tests;

// Whether the launcher's loading screen is still over the game, whatever its own window does.
public class CoverWatchTests
{
    private static readonly TimeSpan Grace = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(10);

    [TestCase("the game has loaded")]
    [TestCase("the game has closed")]
    [TestCase("it took over 3 minutes")]
    public void ALoadingScreenThatNeverClosesIsTakenDown(string reason)
    {
        var cover = new FakeCover();
        var log = new ConcurrentQueue<string>();
        using var watch = new CoverWatch(cover, () => reason, Grace, log.Enqueue);
        Assert.That(watch.WaitUntilGone(Limit), Is.True);
        Assert.That(cover.Exists, Is.False);
        Assert.That(log, Has.Some.Contains("still up"));
    }

    [Test]
    public void ItStaysUpWhileTheGameLoads()
    {
        var cover = new FakeCover();
        string? over = null;
        using var watch = new CoverWatch(cover, () => Volatile.Read(ref over), TimeSpan.Zero, _ => { });
        Assert.That(watch.WaitUntilGone(TimeSpan.FromMilliseconds(600)), Is.False);
        Assert.That(cover.Exists, Is.True);
        Volatile.Write(ref over, "the game has loaded");
        Assert.That(watch.WaitUntilGone(Limit), Is.True);
        Assert.That(cover.Exists, Is.False);
    }

    [Test]
    public void OneThatClosesByItselfIsLeftToIt()
    {
        var cover = new FakeCover();
        using var watch = new CoverWatch(cover, () => "the game has loaded", Limit, _ => { });
        cover.Close();
        Assert.That(watch.WaitUntilGone(Limit), Is.True);
        Assert.That(cover.Removals, Is.Zero);
    }

    [Test]
    public void ARemovalTheDisplayMissesIsTriedAgain()
    {
        var cover = new FakeCover { Missed = 2 };
        using var watch = new CoverWatch(cover, () => "the game has loaded", TimeSpan.Zero, _ => { });
        Assert.That(watch.WaitUntilGone(Limit), Is.True);
        Assert.That(cover.Removals, Is.EqualTo(3));
    }

    [Test]
    public void ClosingTheLauncherStopsTheWatchWhileTheGameLoads()
    {
        var watch = new CoverWatch(new FakeCover(), () => null, Grace, _ => { });
        var waited = Stopwatch.StartNew();
        watch.Dispose();
        Assert.That(waited.Elapsed, Is.LessThan(Limit));
    }

    private sealed class FakeCover : ICover
    {
        private volatile bool exists = true;
        private int removals;

        public int Missed { get; init; }
        public int Removals => Volatile.Read(ref removals);
        public bool Exists => exists;

        public void Close() => exists = false;

        public void Remove()
        {
            if (Interlocked.Increment(ref removals) > Missed) exists = false;
        }

        public void Dispose() { }
    }
}

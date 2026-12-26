using AnoMech.Core.Game;

namespace AnoMech.Tests;

// Our own music output, on a synthetic track: 2 s each of 300, 600 and 1200 Hz.
public class MusicPlayerTests
{
    private const int SampleRate = 8000;

    [Test]
    public void ATrackWithoutALoopStartsOverFromItsTop()
        => Assert.That(Tones("three-tones.ogg", 0d, 14), Is.EqualTo(new[] { 300, 300, 600, 600, 1200, 1200, 300, 300, 600, 600, 1200, 1200, 300, 300 }));

    [Test]
    public void ALoopedTrackGoesBackToItsLoopStart()
        => Assert.That(Tones("three-tones-looped.ogg", 0d, 14), Is.EqualTo(new[] { 300, 300, 600, 600, 1200, 1200, 600, 600, 1200, 1200, 600, 600, 1200, 1200 }));

    [TestCase("three-tones.ogg", 3d, 600)]
    [TestCase("three-tones.ogg", 7d, 300)]
    [TestCase("three-tones-looped.ogg", 3d, 600)]
    [TestCase("three-tones-looped.ogg", 7d, 600)]
    public void AStartPastTheEndIsWhereTheLoopWouldBe(string track, double secondsIn, int tone)
        => Assert.That(Tones(track, secondsIn, 1), Is.EqualTo(new[] { tone }));

    [TestCase("three-tones.ogg", new[] { 600, 1200, 1200, 0, 0 })]
    [TestCase("three-tones-looped.ogg", new[] { 600, 1200, 1200, 600, 600 })]
    public void ATrackPlayedOnceEndsUnlessItLoopsItself(string track, int[] tones)
    {
        using var player = Open(track, 3d, once: true);
        Assert.That(Tones(player, 2), Is.EqualTo(tones[..2]));
        Assert.That(player.Sounding, "before its end");
        Assert.That(Tones(player, 3), Is.EqualTo(tones[2..]));
        Assert.That(player.Sounding, Is.EqualTo(tones[^1] != 0), "past its end");
    }

    // 600 Hz, with a louder 300 Hz in its second stereo pair.
    [Test]
    public void OnlyATracksFirstStereoPairPlays()
    {
        using var player = Open("two-layers.ogg", 0d);
        Assert.That(player.Channels, Is.EqualTo(2));
        var both = Read(player, 2f);
        for (var side = 0; side < 2; side++)
        {
            var heard = both.Where((_, i) => i % 2 == side).ToList();
            Assert.That(heard.Zip(heard.Skip(1)).Count(pair => pair.First < 0 != pair.Second < 0), Is.EqualTo(1200).Within(20), "a second of 600 Hz");
        }
    }

    [Test]
    public void ATrackStillToStartIsSilentUntilThen()
    {
        using var player = Open("three-tones.ogg", -2d);
        Assert.That(player.Sounding, Is.False);
        Assert.That(Tones(player, 2), Is.EqualTo(new[] { 0, 0 }));
        Assert.That(Tones(player, 4), Is.EqualTo(new[] { 300, 300, 600, 600 }));
        Assert.That(player.Sounding);
    }

    // Cut in mid-way it fades in; its own first notes are at full volume.
    [TestCase(-1d, true)]
    [TestCase(0d, true)]
    [TestCase(1d, false)]
    public void ATracksOwnBeginningIsNotFadedIn(double secondsIn, bool full)
    {
        using var player = Open("three-tones.ogg", secondsIn);
        if (secondsIn < 0) Read(player, 1f);
        var (first, later) = (Read(player, 0.1f).Max(), Read(player, 1.8f)[^800..].Max());
        Assert.That(first > 0.8f * later, Is.EqualTo(full), $"peaks {first} then {later}");
    }

    [Test]
    public void ATrackOpenedInTheBackgroundComesInWhereItWouldBeByThen()
    {
        double? from = null;
        using var ready = new ManualResetEventSlim();
        using var player = new BackgroundMusicPlayer(10f, 1f, ask =>
        {
            ready.Wait();
            from = ask();
            return Open("three-tones.ogg", 0d);
        });
        Assert.That(player.Sounding, Is.False, "still opening");
        Thread.Sleep(200);
        ready.Set();
        WaitFor(() => player.Sounding);
        Assert.That(from, Is.InRange(10.19d, 60d));
    }

    [TestCase(0f, 0d)]
    [TestCase(-0.05f, 0d)]
    [TestCase(-60f, -59.9d)]
    public void OpeningATrackNeverCostsItsFirstNotes(float secondsIn, double latest)
    {
        double? from = null;
        using var player = new BackgroundMusicPlayer(secondsIn, 1f, ask =>
        {
            Thread.Sleep(100);
            from = ask();
            return Open("three-tones.ogg", 0d);
        });
        WaitFor(() => player.Sounding);
        Assert.That(from, latest == 0d ? Is.Zero : Is.InRange(latest, 0d));
    }

    [Test]
    public void ATrackLeftBeforeItOpenedNeverPlays()
    {
        using var ready = new ManualResetEventSlim();
        var opened = Open("three-tones.ogg", 0d);
        var player = new BackgroundMusicPlayer(0f, 1f, _ => { ready.Wait(); return opened; });
        player.Dispose();
        ready.Set();
        WaitFor(() => !opened.Sounding);
        Assert.That(player.Sounding, Is.False);
    }

    [Test]
    public void ATrackThatCannotOpenSaysSo([Values] bool throws)
    {
        using var player = new BackgroundMusicPlayer(0f, 1f, _ => throws ? throw new FileNotFoundException("NAudio") : null);
        WaitFor(() => player.Failed);
        Assert.That(player.Sounding, Is.False);
    }

    private static void WaitFor(Func<bool> done) => Assert.That(SpinWait.SpinUntil(done, TimeSpan.FromSeconds(30)), "in time");

    private static MusicPlayer Open(string track, double secondsIn, bool once = false)
    {
        using var resource = typeof(MusicPlayerTests).Assembly.GetManifestResourceStream(track)!;
        using var ogg = new MemoryStream();
        resource.CopyTo(ogg);
        var player = MusicPlayer.Open(ogg.ToArray(), () => secondsIn, once, 1f, 1f, out var error);
        Assert.That(player, Is.Not.Null, error);
        return player!;
    }

    private static List<int> Tones(string track, double secondsIn, int seconds)
    {
        using var player = Open(track, secondsIn);
        return Tones(player, seconds);
    }

    private static int[] Read(MusicPlayer player, float seconds)
    {
        var pcm = new byte[(int)(SampleRate * seconds) * 2];
        Assert.That(player.ReadPcm(pcm, 0, pcm.Length), Is.EqualTo(pcm.Length));
        return Enumerable.Range(0, pcm.Length / 2).Select(i => (int)BitConverter.ToInt16(pcm, i * 2)).ToArray();
    }

    // The pitch heard in the middle of each second; 0 is silence.
    private static List<int> Tones(MusicPlayer player, int seconds)
    {
        var tones = new List<int>();
        for (var second = 0; second < seconds; second++)
        {
            var middle = Read(player, 1f)[(SampleRate / 4)..(SampleRate * 3 / 4)];
            // Half a second of a tone crosses zero as often as it has hertz.
            var crossings = middle.Zip(middle.Skip(1)).Count(pair => pair.First < 0 != pair.Second < 0);
            tones.Add(new[] { 0, 300, 600, 1200 }.MinBy(tone => Math.Abs(tone - crossings)));
        }
        return tones;
    }
}

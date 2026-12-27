using System;
using System.IO;
using AnoMech.Core.Native.Interfaces;
using NAudio.Wave;

namespace AnoMech.Core.Game;

// Volume scales the samples: the output device's own volume would change the game's.
internal sealed class MusicPlayer : IMusicPlayer
{
    private readonly OggTrack track;
    private readonly float trackVolume;
    private WaveOutEvent? output;
    // A track without LoopStart/LoopEnd tags has no loop in its SCD either: retail moves on before it
    // ends, practice may not, so it starts over from its top unless `once`.
    private readonly bool loops;
    private readonly long loopStart;
    private readonly long loopEnd;
    // For a start mid-way; a track's own beginning needs none.
    private const float FadeInSeconds = 1f;
    private long fadeInFrames;
    private long leadInFrames;
    private long position;
    private bool ranOut;
    private long framesPlayed;
    private long fadeOutStart = -1;
    private long fadeOutFrames;
    private long latencyFrames;
    private float[] samples = [];
    // Never held while decoding: the game's thread takes it, and a decoder that hangs froze the game.
    private readonly object gate = new();
    private volatile float volume;
    private volatile bool disposed;

    public float Volume
    {
        get => volume;
        set => volume = value;
    }

    // True once the fade's last frame has left the output buffer.
    public bool FadedOut
    {
        get { lock (gate) return disposed || (fadeOutStart >= 0 && framesPlayed >= fadeOutStart + fadeOutFrames + latencyFrames); }
    }

    public bool Failed => false;

    public bool Sounding
    {
        get { lock (gate) return !disposed && leadInFrames == 0 && !ranOut; }
    }

    public double PositionSeconds
    {
        get { lock (gate) return disposed ? 0d : (double)(position - leadInFrames) / track.SampleRate; }
    }

    private MusicPlayer(OggTrack track, bool once, float trackVolume, float initialVolume)
    {
        this.track = track;
        this.trackVolume = trackVolume;
        var hasStart = long.TryParse(track.Tag("LoopStart"), out var start);
        var hasEnd = long.TryParse(track.Tag("LoopEnd"), out var end);
        var tagged = hasStart && hasEnd && start >= 0 && end > start;
        loops = tagged || !once;
        loopStart = tagged ? start : 0;
        loopEnd = tagged ? Math.Min(end, track.TotalFrames) : track.TotalFrames;
        Volume = initialVolume;
    }

    public static MusicPlayer? Start(byte[] ogg, Func<double> secondsIn, bool once, float trackVolume, float initialVolume, out string error)
    {
        var player = Open(new MemoryStream(ogg, writable: false), secondsIn, once, trackVolume, initialVolume, out error);
        if (player == null) return null;
        try
        {
            player.Play();
            return player;
        }
        catch (Exception e)
        {
            error = $"{e.GetType().Name}: {e.Message}";
            player.Dispose();
            return null;
        }
    }

    private void Play()
    {
        output = new WaveOutEvent { DesiredLatency = 200 };
        latencyFrames = (long)output.DesiredLatency * track.SampleRate / 1000;
        output.Init(new RawSourceWaveStream(new PcmStream(this), new WaveFormat(track.SampleRate, 16, Channels)));
        output.Play();
    }

    // Ready to be read, on no audio device yet. secondsIn is asked last: finding the track's end takes
    // up to 150 ms.
    internal static MusicPlayer? Open(Stream ogg, Func<double> secondsIn, bool once, float trackVolume, float initialVolume, out string error)
    {
        error = "";
        try
        {
            var player = new MusicPlayer(new OggTrack(ogg), once, trackVolume, initialVolume);
            if (player.loopEnd <= player.loopStart)
            {
                error = "the track is empty";
                return null;
            }
            player.StartAt((long)(secondsIn() * player.track.SampleRate));
            return player;
        }
        catch (Exception e)
        {
            error = $"{e.GetType().Name}: {e.Message}";
            return null;
        }
    }

    private void StartAt(long frame)
    {
        leadInFrames = Math.Max(0L, -frame);
        fadeInFrames = frame > 0 ? (long)(FadeInSeconds * track.SampleRate) : 0L;
        if (frame >= loopEnd) frame = loops ? loopStart + (frame - loopStart) % (loopEnd - loopStart) : loopEnd;
        ranOut = frame == loopEnd;
        track.Seek(Math.Max(0L, frame));
        position = track.Position;
    }

    public void FadeOut(float seconds)
    {
        lock (gate)
        {
            if (disposed || fadeOutStart >= 0) return;
            fadeOutStart = framesPlayed;
            fadeOutFrames = Math.Max(1L, (long)(seconds * track.SampleRate));
        }
    }

    // Alexander Prime's track (725) has a second stereo pair, another arrangement retail never plays.
    internal int Channels => Math.Min(track.Channels, 2);

    internal int ReadPcm(byte[] buffer, int offset, int count)
    {
        var channels = Channels;
        var frames = count / (2 * channels);
        var sampleCount = frames * track.Channels;
        if (samples.Length < sampleCount) samples = new float[sampleCount];
        Fill(samples, sampleCount);
        for (var i = 0; i < frames * channels; i++)
        {
            var value = (short)Math.Clamp(samples[i / channels * track.Channels + i % channels] * 32767f, -32768f, 32767f);
            buffer[offset + 2 * i] = (byte)value;
            buffer[offset + 2 * i + 1] = (byte)(value >> 8);
        }
        return frames * channels * 2;
    }

    private void Fill(float[] buffer, int count)
    {
        if (disposed)
        {
            Array.Clear(buffer, 0, count);
            return;
        }
        var channels = track.Channels;
        var leadIn = (int)Math.Min(count / channels, leadInFrames);
        Array.Clear(buffer, 0, leadIn * channels);
        var ended = !Decode(buffer, leadIn * channels, count);
        lock (gate)
        {
            leadInFrames -= leadIn;
            position = track.Position;
            ranOut = ended;
            var v = Math.Clamp(trackVolume * volume, 0f, 1f);
            for (var i = 0; i < count; i++)
            {
                var frame = framesPlayed + i / channels;
                var gain = frame < fadeInFrames ? v * frame / fadeInFrames : v;
                if (fadeOutStart >= 0) gain *= Math.Clamp(1f - (float)(frame - fadeOutStart) / fadeOutFrames, 0f, 1f);
                buffer[i] *= gain;
            }
            framesPlayed += count / channels;
        }
    }

    // False once a track without a loop has run out; the rest is silence.
    private bool Decode(float[] buffer, int written, int count)
    {
        var emptyReads = 0;
        while (written < count)
        {
            var wanted = (int)Math.Min(count - written, Math.Max(loopEnd - track.Position, 0) * track.Channels);
            var got = wanted > 0 ? track.Read(buffer, written, wanted) : 0;
            written += got;
            if (got > 0 && track.Position < loopEnd) { emptyReads = 0; continue; }
            // A stream that yields nothing at its own loop start would spin here.
            if (!loops || (got == 0 && ++emptyReads > 1))
            {
                Array.Clear(buffer, written, count - written);
                return loops;
            }
            track.Seek(loopStart);
        }
        return true;
    }

    public void Dispose()
    {
        disposed = true;
        output?.Stop();
        output?.Dispose();
    }

    private sealed class PcmStream(MusicPlayer player) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => long.MaxValue;
        public override long Position { get => 0; set { } }
        public override int Read(byte[] buffer, int offset, int count) => player.ReadPcm(buffer, offset, count);
        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

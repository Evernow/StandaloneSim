using System;
using System.Diagnostics;
using System.Threading.Tasks;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Game;

// Opens a track off the game's thread: a long one takes 150 ms. It comes in where it would be by then.
internal sealed class BackgroundMusicPlayer : IMusicPlayer
{
    private readonly object gate = new();
    private IMusicPlayer? player;
    private float volume;
    private bool failed;
    private bool disposed;

    // `start` runs on a worker and asks where to start from once the track is open; null: it can't play.
    public BackgroundMusicPlayer(float secondsIn, float volume, Func<Func<double>, IMusicPlayer?> start)
    {
        this.volume = volume;
        var asked = Stopwatch.GetTimestamp();
        double From()
        {
            var now = secondsIn + Stopwatch.GetElapsedTime(asked).TotalSeconds;
            return secondsIn > 0f ? now : Math.Min(now, 0d); // late rather than without its first notes
        }
        Task.Run(() =>
        {
            IMusicPlayer? started = null;
            try { started = start(From); }
            // The NAudio/NVorbis dlls missing from the plugin folder end up here too.
            catch (Exception e) { DiagnosticLog.Warn($"[Bgm] Our output threw: {e}"); }
            Take(started);
        });
    }

    private void Take(IMusicPlayer? started)
    {
        lock (gate)
        {
            failed = started == null;
            if (disposed) started?.Dispose();
            else if (started != null) (player = started).Volume = volume;
        }
    }

    public bool Failed { get { lock (gate) return failed; } }
    public bool Sounding { get { lock (gate) return player is { Sounding: true }; } }
    public double PositionSeconds { get { lock (gate) return player?.PositionSeconds ?? 0d; } }
    public bool FadedOut { get { lock (gate) return player is { FadedOut: true }; } }

    public float Volume
    {
        get { lock (gate) return volume; }
        set
        {
            lock (gate)
            {
                volume = value;
                if (player != null) player.Volume = value;
            }
        }
    }

    public void FadeOut(float seconds)
    {
        lock (gate) player?.FadeOut(seconds);
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            player?.Dispose();
        }
    }
}

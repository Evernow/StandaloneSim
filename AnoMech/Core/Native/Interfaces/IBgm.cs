using System;

namespace AnoMech.Core.Native.Interfaces;

// Scenario music.
public interface IBgm : IDisposable
{
    // From secondsIn, again on every call. Negative: the track's first note is that far off.
    void Play(ushort bgmId, float secondsIn = 0f);
    void Sync(float secondsIn);

    // The fight's own change of track, from the new one's top, not a hand-back: Reset would let
    // the territory's music in. As in retail, the old one fades out, the new one starts 1.5 s after
    // the change, or at once if nothing is sounding, and one without a loop plays once. Nothing to do
    // while no scenario track plays.
    void Switch(ushort bgmId);

    // The director's null track.
    void Silence();

    // Hands the scene back so the territory's own BGM resumes.
    void Reset();

    void Tick(float deltaSeconds);
    void LogPosition(string label);
}

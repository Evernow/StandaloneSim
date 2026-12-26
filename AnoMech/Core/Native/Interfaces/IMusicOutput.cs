using System;

namespace AnoMech.Core.Native.Interfaces;

// What scenario music sounds through: our own player, or the game's own Content scene when that can't.
internal interface IMusicOutput
{
    bool SceneExists { get; }
    // Always from the track's top. One that ran out still counts as set: setting it again does nothing.
    void SetScene(ushort bgmId);
    void ResetScene();

    // How the game changes from a track that is still sounding: it fades out this long, and the next
    // one starts this long after the change.
    float ChangeFadeOutSeconds { get; }
    float ChangeStartsAfterSeconds { get; }

    // The player's volume settings.
    float Volume { get; }
    // Negative secondsIn: its first note is that far off. A track without a loop of its own starts
    // over at its end unless `once`.
    IMusicPlayer StartPlayer(ushort bgmId, float secondsIn, bool once);
}

internal interface IMusicPlayer : IDisposable
{
    // It can't play the track.
    bool Failed { get; }
    // False before the first note, and once a track played `once` has run out.
    bool Sounding { get; }
    // On top of the track's own mix level.
    float Volume { get; set; }
    double PositionSeconds { get; }
    void FadeOut(float seconds);
    // True once the fade's last frame has left the output buffer.
    bool FadedOut { get; }
}

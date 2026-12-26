using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Native.Implementations;

// Scenario music, on our own output (IMusicOutput) while the game's scene holds its silent track.
//
// BGMSystem can't start a track mid-way. Tried and inert: the scene's "disable restart" resume
// entry (a timer, not a position) and ISoundData.SetSpeed on the music sound (reads back, still
// plays at 1x). Nor can it be told to play a track without a loop again once that has run out.
internal sealed class Bgm(IMusicOutput output) : IBgm
{
    private const ushort SilentBgmId = 1;

    // 0 once the scene has been handed back to the territory/director.
    private ushort current;
    private IMusicPlayer? player;
    // The track before the fight's last change of track.
    private IMusicPlayer? fading;

    public void Play(ushort bgmId, float secondsIn = 0f)
    {
        if (bgmId == 0) return; // 0 = use Reset
        if (!output.SceneExists) return;
        StopPlayer();
        StopFading();
        Start(bgmId, secondsIn, once: false);
    }

    public void Sync(float secondsIn)
    {
        if (current == 0) { DiagnosticLog.Info("[Bgm] Sync: no scenario track is playing."); return; }
        Play(current, secondsIn);
    }

    public void Switch(ushort bgmId)
    {
        if (current == 0 || bgmId == current) return;
        var sounding = player?.Sounding ?? current != SilentBgmId;
        FadeOutPlayer();
        Start(bgmId, sounding || fading is { FadedOut: false } ? -output.ChangeStartsAfterSeconds : 0f, once: true);
    }

    public void Silence()
    {
        if (current == 0) return;
        FadeOutPlayer();
        SetScene(SilentBgmId, SilentBgmId);
    }

    public void Reset()
    {
        StopPlayer();
        StopFading();
        if (current == 0) return;
        output.ResetScene();
        current = 0;
    }

    public void Tick(float deltaSeconds)
    {
        if (player is { Failed: true })
        {
            StopPlayer();
            SetScene(current, current);
        }
        if (player != null) player.Volume = output.Volume;
        if (fading == null) return;
        if (fading.FadedOut) StopFading();
        else fading.Volume = output.Volume;
    }

    public void LogPosition(string label)
        => DiagnosticLog.Info($"[Bgm] {label}: track {current} {(player != null ? $"on our output at {player.PositionSeconds:F2}s, volume {player.Volume:F2}" : "on the game's own output")}.");

    private void Start(ushort bgmId, float secondsIn, bool once)
    {
        player = output.StartPlayer(bgmId, secondsIn, once);
        SetScene(SilentBgmId, bgmId);
    }

    private void SetScene(ushort sceneBgmId, ushort bgmId)
    {
        output.SetScene(sceneBgmId);
        current = bgmId;
    }

    private void StopPlayer()
    {
        player?.Dispose();
        player = null;
    }

    private void FadeOutPlayer()
    {
        if (player is not { Sounding: true })
        {
            StopPlayer();
            return;
        }
        StopFading();
        fading = player;
        player = null;
        fading.FadeOut(output.ChangeFadeOutSeconds);
    }

    private void StopFading()
    {
        fading?.Dispose();
        fading = null;
    }

    public void Dispose() => Reset();
}

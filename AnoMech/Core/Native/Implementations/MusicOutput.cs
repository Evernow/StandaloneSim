using System;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Sound;
using Lumina.Excel.Sheets;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Native.Implementations;

// SetScene writes into the Content scene (sceneId 3 = instance music) and starts the SCD from the
// beginning. ResetScene hands the slot back so the territory/director BGM can resume.
internal sealed unsafe class MusicOutput : IMusicOutput
{
    private const uint ContentSceneId = 3;

    // What the client's scene player picks for a change of track while the last one still sounds. With
    // nothing sounding it picks row 3, which starts the next one at once.
    private const uint SoundingFadeType = 0;

    public bool SceneExists => BGMSystem.Instance() != null;

    public void SetScene(ushort bgmId) => BGMSystem.SetBGM(bgmId, ContentSceneId);

    public void ResetScene()
    {
        var system = BGMSystem.Instance();
        if (system != null) system->ResetBGM(ContentSceneId);
    }

    public float ChangeFadeOutSeconds => ChangeFade?.FadeOutTime ?? 3.5f;
    public float ChangeStartsAfterSeconds => ChangeFade?.FadeInStartTime ?? 1.5f;
    private static BGMFadeType? ChangeFade => Plugin.DataManager.GetExcelSheet<BGMFadeType>()?.GetRowOrDefault(SoundingFadeType);

    public IMusicPlayer StartPlayer(ushort bgmId, float secondsIn, bool once)
    {
        var path = Plugin.DataManager.GetExcelSheet<BGM>()?.GetRowOrDefault(bgmId)?.File.ExtractText();
        var volume = Volume;
        return new BackgroundMusicPlayer(secondsIn, volume, from => Open(bgmId, path, from, once, volume));
    }

    private static MusicPlayer? Open(ushort bgmId, string? path, Func<double> from, bool once, float volume)
    {
        var scd = string.IsNullOrEmpty(path) ? null : Plugin.DataManager.GetFile(path)?.Data;
        if (scd == null) { DiagnosticLog.Warn($"[Bgm] Track {bgmId} ({path}) has no readable file; the game plays it from the top instead."); return null; }
        var ogg = ScdOgg.Extract(scd, out var error);
        if (ogg == null) { DiagnosticLog.Warn($"[Bgm] Track {bgmId} ({path}): {error}; the game plays it from the top instead."); return null; }
        var trackVolume = ScdOgg.SoundVolume(scd);
        var player = MusicPlayer.Start(ogg, from, once, trackVolume, volume, out error);
        if (player == null) { DiagnosticLog.Warn($"[Bgm] Track {bgmId} ({path}) failed to start on our output ({error}); the game plays it from the top instead."); return null; }
        DiagnosticLog.Info($"[Bgm] Track {bgmId} ({path}) started on our output at {player.PositionSeconds:F2}s, track mix {trackVolume:F2}, music volume {volume:F2}; the content scene holds the silent track.");
        return player;
    }

    // GetEffectiveVolume throws if its signature didn't resolve.
    private static bool volumeFallbackLogged;

    // The Music bus carries the BGM slider, the BGM mute and the background-window rule; the game
    // applies the master volume and mute at its output instead, so they're multiplied in here.
    public float Volume
    {
        get
        {
            var manager = SoundManager.Instance();
            if (manager == null || manager->Disabled || manager->IsSndMaster) return 0f;
            var master = manager->MasterVolume * manager->ActiveVolume;
            try
            {
                return manager->GetEffectiveVolume(SoundBus.Music) * master;
            }
            catch (InvalidOperationException e)
            {
                if (!volumeFallbackLogged) DiagnosticLog.Warn($"[Bgm] Music volume unreadable ({e.Message}); our output follows the master volume only.");
                volumeFallbackLogged = true;
                return master;
            }
        }
    }
}

using System;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.Sound;
using InteropGenerator.Runtime;

namespace AnoMech.OfflineBoot;

// The offline app covers the title screen and walks straight past it, so its theme plays only as a
// blip under the loading screen. It still starts, silent, so the title goes on as it would.
internal sealed unsafe class TitleMusicMute : IDisposable
{
    private delegate SoundData* PlayTitleSoundDelegate(SoundManager* manager, CStringPointer path, float volume, uint fadeIn);

    private readonly Hook<PlayTitleSoundDelegate> hook;

    public TitleMusicMute(IGameInteropProvider interop)
    {
        hook = interop.HookFromAddress<PlayTitleSoundDelegate>(SoundManager.Addresses.PlayGAYATitleSound.Value, Detour);
        hook.Enable();
    }

    public void Dispose() => hook.Dispose();

    private SoundData* Detour(SoundManager* manager, CStringPointer path, float volume, uint fadeIn)
        => hook.Original(manager, path, 0f, fadeIn);
}

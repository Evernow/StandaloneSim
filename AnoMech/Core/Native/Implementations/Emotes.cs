using System;
using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Hooking;
using FFXIVClientStructs.FFXIV.Client.Game.Character;
using FFXIVClientStructs.FFXIV.Client.Game.Control;
using FFXIVClientStructs.FFXIV.Client.Game.Object;
using FFXIVClientStructs.FFXIV.Client.Network;

namespace AnoMech.Core.Native.Implementations;

// EmoteManager.ExecuteEmote plays the player's emote on their own character, then asks the server
// to show it to everyone else; offline that ask goes nowhere.
internal sealed unsafe class Emotes : IEmotes, IDisposable
{
    // The client's ActorControlTarget handler plays it through EmoteController.PlayEmote: p1 the
    // emote, p3 its flags.
    private const uint EmoteCategory = 0x122;
    private const uint SetModeCategory = 0x02;
    // p3 bit 0: PlayEmoteOption.DisableLogMessage.
    private const uint SilentFlag = 1;
    private const uint NoTarget = 0xE0000000;

    private readonly Hook<EmoteManager.Delegates.ExecuteEmote> executeHook;
    private readonly List<OwnEmote> own = [];

    public Emotes()
    {
        executeHook = Plugin.GameInterop.HookFromAddress<EmoteManager.Delegates.ExecuteEmote>(EmoteManager.Addresses.ExecuteEmote.Value, ExecuteDetour);
        executeHook.Enable();
    }

    private bool ExecuteDetour(EmoteManager* manager, ushort emoteId, EmoteController.PlayEmoteOption* option)
    {
        if (Natives.PlayerInput.InputHeld || Natives.PlayerInput.BotPlays) return false;
        var played = executeHook.Original(manager, emoteId, option);
        try
        {
            // The local play leaves the emote's target on the player's own controller.
            var player = BattleCharaProxy.PtrAt(-1);
            if (played && player != null)
                own.Add(new OwnEmote(emoteId, player->EmoteController.Target.ObjectId, option != null && option->DisableLogMessage));
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Emotes] Reading emote {emoteId} threw: {e.Message}");
        }
        return played;
    }

    public IReadOnlyList<OwnEmote> TakeOwnEmotes()
    {
        if (own.Count == 0) return [];
        var taken = own.ToArray();
        own.Clear();
        return taken;
    }

    public (byte Mode, byte Param) OwnLoop
    {
        get
        {
            var player = BattleCharaProxy.PtrAt(-1);
            if (player == null) return ((byte)CharacterModes.Normal, (byte)0);
            return player->Mode is CharacterModes.EmoteLoop or CharacterModes.InPositionLoop
                ? ((byte)player->Mode, player->ModeParam)
                : ((byte)CharacterModes.Normal, (byte)0);
        }
    }

    public void Play(uint entityId, ushort emoteId, uint targetEntityId, bool silent)
        => PacketDispatcher.HandleActorControlPacket(entityId, EmoteCategory, emoteId, 0, silent ? SilentFlag : 0, 0, 0, 0, 0, 0,
            new GameObjectId { ObjectId = targetEntityId is 0 ? NoTarget : targetEntityId, Type = 0 }, false);

    public void Hold(uint entityId, byte mode, byte param)
        => PacketDispatcher.HandleActorControlPacket(entityId, SetModeCategory, mode, param, 0, 0, 0, 0, 0, 0, NoTarget, false);

    public void Dispose() => executeHook.Dispose();
}

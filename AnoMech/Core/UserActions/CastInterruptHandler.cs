using System;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace AnoMech.Core.UserActions;

// The server interrupts a player's cast on move/jump/cancel by echoing an
// ActorControl(15) back, which the client handles to clear the bar. The sim firewall
// eats that packet, so we synthesize it. No interrupt inside the last
// CastInterruptThreshold seconds (~0.5s = when the server resolves the action): that's
// the slidecast window, where the cast is committed. The server also cuts a cast whose target has
// died or can't be targeted any more, within a second of it.
internal sealed class CastInterruptHandler : IUserActionHandler
{
    private readonly ActorControl localPlayer = new(() => Natives.PlayerActionState.Self);

    // A limit break's cast breaks on movement with the module off too.
    public bool RunsWhenDisabledFor(ActionType actionType, uint actionId)
        => actionType == ActionType.Action && LimitBreakHandler.IsLimitBreak(actionId);

    // Off, the cancel latch goes undrained between such casts: a cancel pressed before this one
    // isn't meant for it.
    public void OnCastStart(ActionType actionType, uint actionId, ulong targetId)
    {
        Natives.PlayerInput.PollCancelCast();
        castTarget = actionType == ActionType.Action && Natives.Data.Action(actionId) is { CanTargetHostile: true } or { CanTargetParty: true } ? CharacterOf(targetId) : null;
        targetCheckIn = rng.NextSingle() * TargetCheckSeconds;
    }

    private const float TargetCheckSeconds = 1f;
    private readonly Random rng = new();
    private SimCharacter? castTarget;
    private float targetCheckIn;

    private static SimCharacter? CharacterOf(ulong targetId)
        => Plugin.Game is not { } game ? null
            : (SimCharacter?)game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.IsActive && (ulong)e.GameObjectId == targetId)
              ?? game.World.Party.ActiveMembers().FirstOrDefault(m => !ReferenceEquals(m, game.Player) && (ulong)m.GameObjectId == targetId);

    private bool TargetLost(float deltaSeconds)
    {
        if (castTarget is not { } target || (targetCheckIn -= deltaSeconds) > 0f) return false;
        targetCheckIn += TargetCheckSeconds;
        return target.Dead || !ActionTargets.Hittable(target);
    }

    public void OnTick(float deltaSeconds)
    {
        var hooks = Natives.PlayerInput;
        var cancelRequested = hooks.PollCancelCast(); // drain every frame so a stale latch can't carry over

        var player = Natives.PlayerActionState.Self;
        if (!player.Exists || !player.IsCasting) return;

        var remaining = player.TotalCastTime - player.CurrentCastTime;
        if (remaining <= Plugin.Config.CastInterruptThreshold) return;

        if (hooks.MovementInputActive || hooks.IsJumping || cancelRequested)
            localPlayer.CancelCast(player.CastActionId, CastCancelReason.SelfCancelled);
        else if (TargetLost(deltaSeconds))
            localPlayer.CancelCast(player.CastActionId, CastCancelReason.Cancelled);
    }
}

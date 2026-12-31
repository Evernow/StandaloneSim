using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// Nobody at the keyboard, unless a test holds a movement key or presses an action. A press goes as
// the client and UserActions take it: refused while the player is casting, and a limit break
// unless the gauge holds its bars; then the player's own cast bar, which its client shows without
// a packet, and what UserActions does with the action as it starts and as it ends, which needs the
// module on for anything but a limit break. The job gauge cost (JobActions.ApplyCost) writes the
// game's own memory and isn't taken.
internal sealed class FakeLocalPlayerInput(FakeBattleCharas charas, FakeUserActions userActions) : ILocalPlayerInput
{
    private readonly FakeCharacter player = charas.Player;

    // What the real UserActions module hears, for a test that installs one: the client's execution of
    // an instant press, with the sequence it starts.
    public event Action<ActionType, uint, ulong, Vector3?>? ActionExecuted;

    // With nobody targeted, an attack makes the client target the nearest enemy itself; the press it
    // tells of still names nobody.
    private void TargetTheNearest(uint actionId, ulong targetId)
    {
        if (targetId != NoTarget || Natives.Data.Action(actionId) is not { CanTargetHostile: true, CanTargetSelf: false, TargetArea: false }) return;
        if (charas.LiveNpcs.Where(n => n.SubKind == Combatant && (n.TargetableStatus & Targetable) == Targetable)
                .MinBy(n => Vector2.Distance(new(n.Position.X, n.Position.Z), new(player.Position.X, player.Position.Z))) is { } nearest)
            player.TargetId = nearest.GameObjectId;
    }

    private const byte Combatant = 5, Targetable = 3;

    public void Execute(uint actionId, ulong targetId, Vector3? location = null)
    {
        TargetTheNearest(actionId, targetId);
        if (Natives.PlayerActionState is FakePlayerActionState client) client.LastActionSequence++;
        ActionExecuted?.Invoke(ActionType.Action, actionId, location is null ? targetId : NoTarget, location);
    }

    // The same of a press with a cast bar, which the client is showing as the module hears of it. False
    // while the player is casting already.
    public bool ExecuteCast(uint actionId, ulong targetId, Vector3? location = null)
    {
        if (player.IsCasting || charas.StuckCasting) return false;
        TargetTheNearest(actionId, targetId);
        if (Natives.PlayerActionState is FakePlayerActionState client) client.LastActionSequence++;
        player.IsCasting = true;
        player.CastActionId = actionId;
        player.CurrentCastTime = 0f;
        player.TotalCastTime = Natives.Data.Action(actionId)!.CastSeconds;
        ActionExecuted?.Invoke(ActionType.Action, actionId, location is null ? targetId : NoTarget, location);
        return true;
    }

    public bool MovementInputActive { get; set; }
    public bool IsJumping { get; set; }
    public bool IsAutoAttacking => false;
    // A test's press: the player's next frame sees it once.
    private bool pressed;
    // Each action press the client takes. A jump is none, and leaves nothing to settle.
    public Action? Pressed { get; set; }

    public void PressAction()
    {
        if (InputHeld || BotPlays) return;
        pressed = true;
        Pressed?.Invoke();
    }

    public bool PollActionUsed()
    {
        var used = pressed;
        pressed = false;
        return used;
    }
    public bool PollCancelCast() => false;
    public IReadOnlyCollection<(uint ActionId, ActionType Type)> RecentActions => [];

    public Vector2? SteerDirection { get; private set; }
    public float SteerSpeed { get; private set; }

    // A held key or a steer still says where it's going; the client walks none of it (FakeGame), and
    // a press doesn't go through.
    public bool InputHeld { get; set; }
    public bool MovementHeld { get; set; }
    public bool BotPlays { get; set; }

    public void Steer(Vector2? direction, float speed)
    {
        SteerDirection = direction is { } d && d.LengthSquared() > 0f ? Vector2.Normalize(d) : null;
        SteerSpeed = speed;
    }

    // A jump as the client flies one, after retail's: JumpHeight up at its top, JumpSeconds in the
    // air. The client's own update takes the press, so the plugin first sees a jump already under
    // way, and its landing already on the ground.
    public const float JumpSeconds = 0.8f;
    public const float JumpHeight = 1.8f;
    private bool jumpPressed;
    private float? takeOff;
    private float airborne;

    // As the client leaves the ground: it ends the player's emote there, and counts the player as
    // jumping only CountedAfter seconds later.
    public Action? TookOff { get; set; }
    public float CountedAfter { get; set; }

    public bool Jump()
    {
        if (IsJumping || takeOff != null || InputHeld || MovementHeld) return false;
        jumpPressed = true;
        return true;
    }

    // Where the client walks the player. Held, they go on only in a jump that has left the ground, the way it left.
    public const float LeavesTheGroundAfter = 0.1f;
    private (Vector2 Towards, float Speed)? leftWith;
    public (Vector2 Towards, float Speed)? Walk
        => InputHeld ? null : MovementHeld ? takeOff != null && airborne >= LeavesTheGroundAfter ? leftWith : null : SteerDirection is { } towards ? (towards, SteerSpeed) : null;

    // FakeGame's part of the frame, after the plugin's update.
    public void Fly(float deltaSeconds)
    {
        if (jumpPressed)
        {
            jumpPressed = false;
            TookOff?.Invoke();
            takeOff = player.Position.Y;
            airborne = 0f;
        }
        if (takeOff is not { } ground) return;
        if (airborne >= CountedAfter) IsJumping = true;
        if (!MovementHeld || airborne < LeavesTheGroundAfter) leftWith = Walk;
        airborne = MathF.Min(airborne + deltaSeconds, JumpSeconds);
        var s = airborne / JumpSeconds;
        player.Position = player.Position with { Y = ground + JumpHeight * 4f * s * (1f - s) };
        if (airborne < JumpSeconds) return;
        IsJumping = false;
        takeOff = null;
    }

    // What the client's UseActionLocation names as the target of an area-targeted press.
    private const ulong NoTarget = 0xE0000000;

    private readonly LimitBreakHandler limitBreak = new();
    private readonly EnemyHitHandler enemyHits = new();
    private readonly Random rng = new(0);
    private PlayerAction? pending;
    private float pendingMax;

    public bool PressLimitBreakThree(ulong targetId, Vector3? worldLocation)
        => Press(LimitBreakHandler.ActionId(player.ClassJob, 3), worldLocation is null ? targetId : NoTarget, worldLocation);

    public bool Press(uint actionId, ulong targetId, Vector3? location = null)
    {
        var gauge = player.LimitBreak;
        var bars = LimitBreakBarsFor(actionId);
        if (InputHeld || bars < 0 || actionId == 0 || player.IsCasting || charas.StuckCasting || gauge.BarCount < bars || gauge.CurrentUnits < bars * gauge.BarUnits) return false;
        if (((IUserActionHandler)limitBreak).AdjustActionStatus(ActionType.Action, actionId, checkRecast: true, native: 0) is > 0) return false;
        Pressed?.Invoke();
        var castSeconds = Natives.Data.Action(actionId)?.CastSeconds ?? 0f;
        if (castSeconds <= 0f)
        {
            Resolve(actionId, targetId, location);
            return true;
        }
        player.IsCasting = true;
        player.CastActionId = actionId;
        player.CurrentCastTime = 0f;
        player.TotalCastTime = castSeconds;
        pending = new PlayerAction(PlayerActionStep.CastStarted, ActionType.Action, actionId, targetId, castSeconds, location);
        pendingMax = 0f;
        userActions.Act(pending);
        limitBreak.OnCastStart(ActionType.Action, actionId);
        return true;
    }

    // A limit break's level, 0 for any other action, -1 for another job's limit break, which the
    // client won't take.
    private int LimitBreakBarsFor(uint actionId)
    {
        if (!LimitBreakHandler.IsLimitBreak(actionId)) return 0;
        var level = LimitBreakHandler.LevelOf(player.ClassJob, actionId);
        return level == 0 ? -1 : level;
    }

    // UserActions' per-frame check: the cast resolves once its bar ended in the slidecast window.
    public void Tick()
    {
        if (pending is not { } cast) return;
        if (player.IsCasting && player.CastActionId == cast.ActionId)
        {
            pendingMax = MathF.Max(pendingMax, player.CurrentCastTime);
            return;
        }
        pending = null;
        if (pendingMax >= cast.CastSeconds - Plugin.Config.CastInterruptThreshold) Resolve(cast.ActionId, cast.TargetId, cast.Location);
        else userActions.Act(new PlayerAction(PlayerActionStep.Interrupted, ActionType.Action, cast.ActionId, cast.TargetId, Location: cast.Location));
    }

    private void Resolve(uint actionId, ulong targetId, Vector3? location)
    {
        userActions.Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, actionId, targetId, Location: location));
        if ((userActions.Enabled || LimitBreakHandler.IsLimitBreak(actionId)) && Plugin.Game?.World.Party.Player is { } self)
        {
            JobActions.ClearStatuses(self, actionId);
            JobActions.ApplyEffects(self, actionId, targetId, rng);
        }
        if (userActions.Enabled) enemyHits.OnAction(ActionType.Action, actionId, targetId);
        limitBreak.OnAction(ActionType.Action, actionId, targetId, location);
    }

    public Func<uint, uint?>? AdjustActionId { get; set; }
    public Func<ActionType, uint, int?>? AdjustCastTime { get; set; }
    public Func<ActionType, uint, bool, uint, uint?>? AdjustActionStatus { get; set; }
    public event Action<uint, uint>? StatusOffRequested;
    public event Action<Sign>? SignPlacedAgain;

    public void PlaceSignAgain(Sign sign) => SignPlacedAgain?.Invoke(sign);

    // As the client's ExecuteStatusOff: only a status it shows on the player goes to the server, naming
    // the applier it shows.
    public bool StatusOff(ushort statusId)
    {
        if (player.Statuses.Keys.FirstOrDefault(k => k.StatusId == statusId) is not { StatusId: not 0 } shown) return false;
        StatusOffRequested?.Invoke(statusId, shown.Source == 0 ? 0xE0000000 : shown.Source);
        return true;
    }

    public void Dispose() { }
}

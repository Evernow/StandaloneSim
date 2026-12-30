using System;
using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.Native.Interfaces;

// The real player's input: what they're doing, and the locks a mechanic puts on it.
public interface ILocalPlayerInput : IDisposable
{
    // Raised after the player successfully executes an action: type, action id, target id, and for
    // an area-targeted action the world-space ground point it was placed on.
    event Action<ActionType, uint, ulong, Vector3?>? ActionExecuted;

    bool MovementInputActive { get; }
    bool IsJumping { get; }
    bool IsAutoAttacking { get; }

    // True once per action used since the last poll.
    bool PollActionUsed();

    // True once per cast-cancel request (cancel keybind) since the last poll.
    bool PollCancelCast();

    // Actions the player pressed, oldest first; a bounded debug history.
    IReadOnlyCollection<(uint ActionId, ActionType Type)> RecentActions { get; }

    // Walks the player along a world XZ direction as if the stick were held, over the keyboard;
    // null lets go. The game moves them at its own speed; `speed` is the run
    // or sprint speed the sim expects, which a headless client moves them at.
    void Steer(System.Numerics.Vector2? direction, float speed);

    // While set, the player's movement input reads as none and their jumps, action presses and emotes
    // are refused; a move or cast already under way runs on. Nothing moves the character: it only stops
    // taking input. Steering is held too.
    bool InputHeld { get; set; }

    // While set, the player goes nowhere by themselves: their movement input reads as none, and a jump or
    // an action that moves its user is refused. The rest of their actions, and a jump under way, go on.
    bool MovementHeld { get; set; }

    // While set, a bot plays the character: the player's own input is refused as under InputHeld, but
    // Steer, Jump and PressLimitBreakThree still go through. The camera stays theirs.
    bool BotPlays { get; set; }

    // The player's own Jump action, which ends any emote or pose they're in. False when the client
    // refuses it.
    bool Jump();

    // Asked whenever the client settles which action a button is, how long a spell casts and whether
    // an action can be used, to stand in for state the firewall keeps from it; null keeps the game's
    // own answer. AdjustActionStatus gets the game's code (0 usable, else the refusal's LogMessage
    // row); 0 lifts a refusal and any other code refuses. Its flag says whether a running recast
    // counts (a press) or not (the hotbar, which shows it as a sweep).
    Func<uint, uint?>? AdjustActionId { get; set; }
    Func<ActionType, uint, int?>? AdjustCastTime { get; set; }
    Func<ActionType, uint, bool, uint, uint?>? AdjustActionStatus { get; set; }

    // The player asked the server to end a status of theirs (/statusoff, a right-click, a plugin's
    // ExecuteStatusOff) and the client let it go out: status id, and its source (0xE0000000 any).
    event Action<uint, uint>? StatusOffRequested;

    // The player put a sign on whoever holds it already and the client let it go out. The client
    // only asks: the server takes the sign off.
    event Action<Sign>? SignPlacedAgain;

    // The job's LB3, pressed through the client as its player would: an area-targeted one placed at
    // worldLocation, the rest used on targetId. False when the client refuses it.
    bool PressLimitBreakThree(ulong targetId, Vector3? worldLocation);
}

using System.Numerics;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions;

// One feature of the UserActions module — resolves some player behaviour the sim
// firewall would otherwise leave unhandled (combo, cast interruption, resource
// generation, ...). Every hook is optional (default no-op); a handler implements only
// what it needs. Handlers are stored and dispatched as a list by UserActions.
internal interface IUserActionHandler
{
    // Off, the handler is skipped while the module is disabled.
    bool RunsWhenDisabled => false;

    // The same for one action, and for the frames its cast is up.
    bool RunsWhenDisabledFor(ActionType actionType, uint actionId) => RunsWhenDisabled;

    // A player action resolved: at once for an instant action, once the cast is committed
    // for a hard cast. UserActions dedupes this to once per actual execution (a
    // queued/spammed press or our own re-entrant fire won't call it again).
    void OnAction(ActionType actionType, uint actionId) { }

    // Same, for a handler that needs who the action was aimed at.
    void OnAction(ActionType actionType, uint actionId, ulong targetId) => OnAction(actionType, actionId);

    // Same, with the world-space ground point an area-targeted action was placed on.
    void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location) => OnAction(actionType, actionId, targetId);

    // A player action began a cast bar; OnAction follows if it completes, OnCastInterrupted if not.
    void OnCastStart(ActionType actionType, uint actionId) { }

    // Same, for a handler that needs who it is aimed at.
    void OnCastStart(ActionType actionType, uint actionId, ulong targetId) => OnCastStart(actionType, actionId);

    void OnCastInterrupted(ActionType actionType, uint actionId) { }

    // An enemy's damage landed on a party member.
    void OnPartyHit(SimCharacter member) { }

    // A scenario started — reset cooldowns/gauges the server would otherwise track.
    void OnScenarioStart() { }

    // The run started the player mid-rotation: their gauge, statuses and recasts stand, and each clock the
    // handler keeps itself is read off them. After every OnScenarioStart.
    void OnRotationStart() { }

    // The player leaves for the inn, where the module may run on: what waits in the arena is dropped.
    void OnSessionEnd() { }

    // Its clocks stand still while the player's time does (TimeStop).
    bool StopsWithTime => true;

    // Per-frame, for continuous behaviour (e.g. cast interruption).
    void OnTick(float deltaSeconds) { }

    // Answers for state the client never receives (ILocalPlayerInput): what a button is (Ninjutsu
    // after mudras), a cast time in ms (a spell Dualcast makes instant), and 0 to lift a refusal.
    // null leaves it to the game.
    uint? AdjustActionId(uint actionId) => null;
    int? AdjustCastTime(ActionType actionType, uint actionId) => null;
    uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast) => null;

    // The same with the game's own code, asked whatever it is: 0 when it allows the action, so a
    // handler may refuse one the game can't know is spent, or a refusal code, so it may lift only
    // the refusal its state answers. By default only refusals go to the form above.
    uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast, uint native)
        => native == 0 ? null : AdjustActionStatus(actionType, actionId, checkRecast);
}

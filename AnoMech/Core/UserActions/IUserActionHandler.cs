using System.Numerics;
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

    // A player action resolved: at once for an instant action, when the cast bar completes
    // for a hard cast. UserActions dedupes this to once per actual execution (a
    // queued/spammed press or our own re-entrant fire won't call it again).
    void OnAction(ActionType actionType, uint actionId) { }

    // Same, for a handler that needs who the action was aimed at.
    void OnAction(ActionType actionType, uint actionId, ulong targetId) => OnAction(actionType, actionId);

    // Same, with the world-space ground point an area-targeted action was placed on.
    void OnAction(ActionType actionType, uint actionId, ulong targetId, Vector3? location) => OnAction(actionType, actionId, targetId);

    // A player action began a cast bar; OnAction follows if it completes, OnCastInterrupted if not.
    void OnCastStart(ActionType actionType, uint actionId) { }

    void OnCastInterrupted(ActionType actionType, uint actionId) { }

    // A scenario started — reset cooldowns/gauges the server would otherwise track.
    void OnScenarioStart() { }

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

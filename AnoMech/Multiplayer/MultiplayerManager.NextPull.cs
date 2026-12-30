using AnoMech.Core;
using AnoMech.Core.Game.Party;

namespace AnoMech.Multiplayer;

// A start over a run that still stands (the replay window's buttons): the host's Stop and then its Start.
// Everyone is asked while the run still stands, so one that can't start leaves it alone, and again by the
// Start: a client answers that one behind the run's end, so nobody enters the pull with the old run still up.
public sealed partial class MultiplayerManager
{
    private ScenarioSelection? nextPull;

    // From being asked for until the host's run is up.
    public bool IsStarting => nextPull != null || IsStartCheckPending || StartWaitingOn != null || IsHost && running && !hostScenarioStarted;

    // Past what the lobby shows (MultiplayerUi.StartBlockedReason), what would refuse this client's start.
    internal string? StartRefusal(ScenarioSelection selection)
    {
        var zone = selection.Scenario.Phase.Zone;
        if (Plugin.Game.Zone is { } loaded && loaded != zone) return $"That one is in {zone.Name}. Return to the inn first.";
        return CheckOwnStartReadiness(out var settling) is { } reason && settling == null ? $"You cannot start: {reason}." : null;
    }

    public void StopAndStart(ScenarioSelection selection)
    {
        if (!IsHost) return;
        if (!IsConnected || IsStarting)
        {
            DiagnosticLog.Info($"[Multiplayer] Restart ignored: {(IsConnected ? "a start is under way" : "not connected to the relay")}.");
            return;
        }
        if (StartRefusal(selection) is { } refusal)
        {
            DiagnosticLog.Info($"[Multiplayer] Cannot start: {refusal}");
            return;
        }
        if (!running)
        {
            StartScenario(selection);
            return;
        }
        nextPull = selection;
        AskEveryone(withOwn: false);
    }

    // The player's own Stop, or the party going back to the inn.
    public void DropNextPull()
    {
        if (nextPull == null) return;
        DiagnosticLog.Info("[Multiplayer] The pull waiting for this run to end is off.");
        nextPull = null;
        pendingStartResponses = null;
    }

    private void StopForNextPull()
    {
        if (!IsConnected)
        {
            nextPull = null;
            StartCheckFailureReason = "Lost the connection to the server before the pull could start.";
            LobbyChanged?.Invoke();
        }
        // A seated peer's own Stop can have ended it already.
        else if (!running) StartNextPull();
        else Plugin.Game.Reset();
    }

    private void StartNextPull()
    {
        if (IsStartCheckPending || nextPull is not { } next) return;
        nextPull = null;
        StartScenario(next);
    }
}

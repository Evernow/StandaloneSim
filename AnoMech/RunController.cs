using System.Linq;
using AnoMech.Core;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Multiplayer;

namespace AnoMech;

// The user's Start / Reset / Leave (main window, /ano), routed to the local Game or, for a
// multiplayer peer, to the host.
internal sealed class RunController
{
    private readonly Game game;
    private readonly MultiplayerManager multiplayer;

    // Solo Start only: a restart inside a loaded zone never settles, and the multiplayer host
    // holds its own.
    private readonly SettleWait startWait = new();

    public RunController(Game game, MultiplayerManager multiplayer)
    {
        this.game = game;
        this.multiplayer = multiplayer;
    }

    // Another zone's scenario: started once the leave is back in the inn.
    private (ScenarioSelection Selection, bool Solo, long GiveUpAt)? pendingSwitch;
    private const long SwitchTimeoutMs = 30_000;

    public string? StartWaitingOn => pendingSwitch != null ? "the inn" : startWait.WaitingOn;

    public void Tick()
    {
        TickSwitch();
        startWait.Tick();
    }

    private void TickSwitch()
    {
        if (pendingSwitch is not { } pending) return;
        if (!game.World.Map.IsInInstance
            && (ZoneControl.StartBlockedReason(out var settling) == null || settling != null))
        {
            pendingSwitch = null;
            Start(pending.Selection, pending.Solo);
        }
        else if (System.Environment.TickCount64 > pending.GiveUpAt)
        {
            pendingSwitch = null;
            DiagnosticLog.Warn($"Switch to {pending.Selection.Scenario.Name} dropped: {ZoneControl.StartBlockedReason() ?? "still in the instance"}.");
        }
    }

    public string? StartRefusal(ScenarioSelection? selection, bool solo)
    {
        if (selection is not { Scenario: var scenario }) return "No scenario selected.";
        if (solo && !scenario.SupportsSolo) return $"{scenario.Name} does not support Solo mode.";
        // Starting here bypasses MultiplayerManager: a host would run the fight without a
        // StartMessage, a peer would start a second independent simulation.
        if (scenario.SupportsMultiplayer && multiplayer.IsConnected)
            return "In a multiplayer session -- only the host's Start button runs it.";
        if (startWait.WaitingOn is { } waiting) return $"Waiting for {waiting} to settle before starting...";
        // A settle only delays the start; Start waits it out.
        if (ZoneControl.StartBlockedReason(out var settling) is { } blocked && settling == null)
            return $"Cannot start: {blocked}.";
        if (!solo && selection.Strat is null) return "No strat available for this region yet.";
        return null;
    }

    public void Start(ScenarioSelection? selection, bool solo)
    {
        DiagnosticLog.Info($"[RunController] Start: {selection?.Scenario.FullName() ?? "no scenario"}, {(solo ? "alone" : "with bots")}.");
        if (StartRefusal(selection, solo) is { } refusal)
        {
            DiagnosticLog.Warn(refusal);
            return;
        }
        // A start can't enter another zone from inside one.
        if (game.Zone is { } loaded && loaded != selection!.Scenario.Phase.Zone)
        {
            Switch(selection, solo);
            return;
        }
        var p = Params(selection!, solo)!;
        ZoneControl.EndSpeedBuffs();
        if (ZoneControl.StartBlockedReason(out var settling) != null && settling != null)
        {
            DiagnosticLog.Info($"[RunController] Start waiting for {settling} to settle.");
            startWait.Hold(settling, () => game.EnterAndStart(p, SessionMode.Local));
            return;
        }
        game.EnterAndStart(p, SessionMode.Local);
    }

    // Null when the picks can't start a run.
    internal static RunScenarioParams? Params(ScenarioSelection selection, bool solo)
        => (solo ? !selection.Scenario.SupportsSolo : selection.Strat is null) ? null
            : new RunScenarioParams(selection.Scenario, new LocalPartyProvider { RoleOverride = selection.RoleOverride, Solo = solo,
                    ThirdHealer = solo || selection.Strat is not int strat ? null : selection.Scenario.AiStrats.ElementAtOrDefault(strat)?.ThirdHealerSeat },
                solo ? null : selection.Strat, selection.Waymark, selection.Seed, CanSpectate(selection.Scenario, solo) && selection.Spectate, selection.Start,
                RotationPicks.For);

    // Solo has no strat to watch.
    internal static bool CanSpectate(IScenario scenario, bool solo) => !solo && scenario.Phase.Zone.CanSpectate;

    private void Switch(ScenarioSelection selection, bool solo)
    {
        Leave();
        pendingSwitch = (selection, solo, System.Environment.TickCount64 + SwitchTimeoutMs);
    }

    public void Reset()
    {
        DiagnosticLog.Info("[RunController] Reset.");
        pendingSwitch = null;
        startWait.Cancel();
        multiplayer.DropNextPull();
        if (!multiplayer.RequestReset())
            game.Reset();
    }

    public void Leave()
    {
        DiagnosticLog.Info("[RunController] Leave.");
        pendingSwitch = null;
        startWait.Cancel();
        if (!game.World.Map.IsInInstance) return;
        if (!multiplayer.RequestLeaveInstance())
            game.Leave();
    }
}

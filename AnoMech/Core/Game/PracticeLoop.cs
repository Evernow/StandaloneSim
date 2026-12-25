using System;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Core.Game;

// Solo practice affordances that span runs: the clean-run streak and auto-restart.
public sealed class PracticeLoop
{
    private readonly Game game;
    private RunScenarioParams? lastRun;
    private IScenario? lastScenario;
    private RunScenarioParams? picksAtStart;

    public bool AutoRestart { get; set; }
    // Off: a failed run restarts like a clean one instead of turning AutoRestart off.
    public bool AutoDisableAutoRestart { get; set; } = true;
    public int Streak { get; private set; }
    // The main window's picks as a start, null when they can't start one.
    public Func<RunScenarioParams?>? Picks { get; set; }

    public PracticeLoop(Game game)
    {
        this.game = game;
        game.RunStarted += OnRunStarted;
        game.RunFinished += OnRunFinished;
        game.RunFailed += RestartIfStillOn;
        game.PartyMemberKilled += OnPartyMemberKilled;
        game.MechanicFailed += _ => EndStreak();
    }

    private void OnRunStarted(RunScenarioParams p, bool local)
    {
        // Restarting the same scenario is the normal way to extend a streak.
        if (p.Scenario != lastScenario)
            Streak = 0;
        lastScenario = p.Scenario;
        // A host rerunning on its own would desync the session.
        lastRun = local ? p : null;
        picksAtStart = Picks?.Invoke();
    }

    private void OnRunFinished(bool clean)
    {
        if (clean && !Spectated) Streak++;
        RestartIfStillOn();
    }

    private void RestartIfStillOn()
    {
        if (!AutoRestart || lastRun is not { } p) return;
        // Only picks changed since the run started apply, so a loop started by command (/ano start solo) keeps its own.
        if (Picks?.Invoke() is { } picks && picks.Scenario == p.Scenario)
            p = picks != picksAtStart ? picks : p with { Seed = picks.Seed };
        game.StartScenario(p);
    }

    private void OnPartyMemberKilled(PartyRole role, string cause, uint? actionId, ushort? statusId) => EndStreak();

    // The streak counts what the player did themselves.
    private bool Spectated => game.LastRun is { WasSpectated: true };

    private void EndStreak()
    {
        if (!Spectated) Streak = 0;
        if (AutoDisableAutoRestart) AutoRestart = false;
    }
}

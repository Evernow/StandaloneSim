using System;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;

namespace AnoMech.Core.Game;

// Solo practice affordances that span runs: the clean-run streak, auto-restart and repeating one part of a phase.
public sealed class PracticeLoop
{
    private readonly Game game;
    private RunScenarioParams? lastRun;
    private IScenario? lastScenario;
    private (int Picked, bool PlaysOnePart) lastStart;
    // Repeat stays picked after a failed run, but the player starts the next one.
    private bool waitsForStart;
    private RunScenarioParams? picksAtStart;

    public bool AutoRestart { get; set; }
    // Off: a failed run restarts like a clean one instead of turning AutoRestart off or holding Repeat.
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
        // Restarting the same scenario from the same start is the normal way to extend a streak.
        var start = p.Scenario.StartPoints is { } starts ? (starts.Picked, starts.PlaysOnePart) : default;
        if (p.Scenario != lastScenario || start != lastStart)
            Streak = 0;
        lastScenario = p.Scenario;
        lastStart = start;
        waitsForStart = false;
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
        if (lastRun is not { } p || !Restarts(p.Scenario)) return;
        // Only picks changed since the run started apply, so a loop started by command (/ano start solo) keeps its own.
        if (Picks?.Invoke() is { } picks && picks.Scenario == p.Scenario)
            p = picks != picksAtStart ? picks : p with { Seed = picks.Seed, Start = null };
        game.StartScenario(p);
    }

    private bool Restarts(IScenario scenario)
        => scenario.StartPoints is { PlaysOnePart: true } starts ? starts.Then == AfterStart.Repeat && !waitsForStart : AutoRestart;

    private void OnPartyMemberKilled(PartyRole role, string cause, uint? actionId, ushort? statusId) => EndStreak();

    // The streak counts what the player did themselves.
    private bool Spectated => game.LastRun is { WasSpectated: true };

    private void EndStreak()
    {
        if (!Spectated) Streak = 0;
        if (!AutoDisableAutoRestart) return;
        if (lastRun?.Scenario.StartPoints is { PlaysOnePart: true }) waitsForStart = true;
        else AutoRestart = false;
    }
}

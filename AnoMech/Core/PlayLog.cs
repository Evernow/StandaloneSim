using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Runtime;
using System.Threading;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core;

// Follows what the player played for the main log: each run from start to end, where everyone stood as
// something went wrong, the player's own actions and status bar, their settings and their frames.
// Changes only, so a report's log can be read without the player.
internal sealed class PlayLog : IDisposable
{
    private const double LongFrameSeconds = 0.25;
    private const double HangSeconds = 2;
    private const float TimerSlack = 0.5f;
    private const float EndedEarlySeconds = 1f;
    private const int StatusSlots = 60;

    private readonly Game.Game game;
    private readonly IUserActions actions;
    private readonly TimeProvider time;

    public PlayLog(Game.Game game, TimeProvider? time = null)
    {
        this.game = game;
        this.time = time ?? TimeProvider.System;
        actions = Natives.UserActions;
        game.RunStarted += OnRunStarted;
        game.RunEnded += OnRunEnded;
        actions.Acted += OnActed;
    }

    public void Dispose()
    {
        hangCheck?.Dispose();
        game.RunStarted -= OnRunStarted;
        game.RunEnded -= OnRunEnded;
        actions.Acted -= OnActed;
    }

    // Before the frame's own ticks.
    public void FrameBegins() => frameBegan = time.GetTimestamp();

    // After them.
    public void Tick()
    {
        WatchFrames();
        WatchRun();
        WatchStatusBar();
        Follow("God mode", game.GodMode);
        Follow("Resolve your own actions", Natives.UserActions.Enabled);
    }

    // ── The run ──────────────────────────────────────────────────────────────

    // The run's clock is cleared before RunEnded.
    private float runSeconds;
    private readonly List<(PartyRole Role, uint Action)> casting = [];
    private int issues;
    private int fallen;
    private bool frozen;

    // Something went wrong in the run this frame.
    public event Action? WentWrong;

    private void OnRunStarted(RunScenarioParams p, bool local)
    {
        if (game.LastRun is not { } run) return;
        (runSeconds, issues, fallen, frozen) = (0f, 0, 0, false);
        casting.Clear();
        (runFrames, runFrameSeconds, longestRunFrame, runOwnSeconds) = (0, 0, 0, 0);
        (compiledBeforeRun, collectedBeforeRun) = (JitInfo.GetCompilationTime(currentThread: true), GC.GetTotalPauseDuration());
        var strat = (Plugin.Multiplayer?.StratOf(run) ?? run.Strat) is { } ai ? $"strat {ai.Name}{(ai.Group is { } group ? $" ({group})" : "")}" : run.Mode == SessionMode.Peer ? "the host's strat" : "no strat, alone";
        var party = run.Mode switch
        {
            SessionMode.Host => "multiplayer host",
            SessionMode.Peer => "multiplayer guest",
            _ => "single player",
        };
        DiagnosticLog.Info($"[Run] Started: {run.Scenario.Phase.Zone.Name}: {run.Name}; {party}, {game.World.Party.PlayerRole}, {PlayerJob.Current}; {strat}; {run.InWords}; "
                           + $"god mode {OnOff(game.GodMode)}, own actions resolved {OnOff(Natives.UserActions.Enabled)}, simulated ping {(Plugin.Ping?.Timing is { Ms: var ms } ? $"{ms} ms" : "off")}.");
    }

    private void OnRunEnded()
    {
        if (game.LastRun is not { } run) return;
        var frames = runFrames > 0 ? $"; {runFrames} frames, {runFrameSeconds / runFrames * 1000:F1} ms on average ({runOwnSeconds / runFrames * 1000:F1} ms the sim's), {longestRunFrame * 1000:F0} ms the longest, "
                                     + $"{(JitInfo.GetCompilationTime(currentThread: true) - compiledBeforeRun).TotalSeconds:F2} s of them compiling code and {(GC.GetTotalPauseDuration() - collectedBeforeRun).TotalSeconds:F2} s freeing memory" : "";
        DiagnosticLog.Info($"[Run] Ended at {runSeconds:F1} s: {run.StatusInWords}, {run.Issues.Count} mistake(s){(casting.Count > 0 ? $"; still casting: {string.Join(", ", casting.Select(c => $"{c.Role} {Natives.Data.ActionName(c.Action)}"))}" : "")}{frames}.");
        casting.Clear();
    }

    private void WatchRun()
    {
        if (game.ActiveScenario == null || game.LastRun is not { } run) return;
        runSeconds = game.Events.Elapsed;
        var down = 0;
        casting.Clear();
        foreach (var (role, member) in game.World.Party.FilledSlots())
        {
            if (member.Dead) down++;
            if (member.Casting.IsCasting) casting.Add((role, member.Casting.ActionId));
        }
        var wrong = run.Issues.Count > issues || down > fallen;
        (issues, fallen) = (run.Issues.Count, down);
        if (run.Paused && !frozen) DiagnosticLog.Info($"[Run] Frozen at {runSeconds:F1} s.");
        if (wrong || run.Paused && !frozen) LogPlaces();
        frozen = run.Paused;
        if (wrong) WentWrong?.Invoke();
    }

    private void LogPlaces()
    {
        var party = game.World.Party.FilledSlots().Select(s => $"{s.role} {Place(s.member.Position)}{(s.member.Dead ? " down" : "")}");
        var enemies = game.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Targetable: true })
            .Select(e => $"{e.DisplayName} {Place(e.Position)}{((e.Target ?? e.ShownTarget) is ISimPartyMember target ? $" on {target.Role}" : "")}");
        DiagnosticLog.Info($"[Run] {runSeconds:F1} s, everyone at: {string.Join(", ", party)}; {string.Join(", ", enemies)}.");
    }

    private static string Place(Vector3 at) => $"({at.X:F1},{at.Z:F1})";

    // ── The player's own actions ─────────────────────────────────────────────

    private void OnActed(PlayerAction action)
    {
        if (action.ActionType != ActionType.Action || AutoAttackHandler.IsAutoAttack(action.ActionId)) return;
        var step = action.Step switch
        {
            PlayerActionStep.CastStarted => $"cast started ({action.CastSeconds:F2} s)",
            PlayerActionStep.Interrupted => "cast interrupted",
            _ => "used",
        };
        var target = (uint)action.TargetId is 0 or NoTarget ? "" : $" on {NameOf((uint)action.TargetId)}";
        var gave = (action.Gave ?? []).SelectMany(t => (t.Effects ?? []).Where(e => e.GivesStatus)
            .Select(e => $"{Natives.Data.StatusName(e.Value)} to {(e.AtSource ? "themselves" : NameOf(t.Id.ObjectId))}")).ToList();
        DiagnosticLog.Info($"[Run] {game.Events.Elapsed:F2} s, own action {Natives.Data.ActionName(action.ActionId)} ({action.ActionId}) {step}{target}"
                           + $"{(gave.Count > 0 ? $"; gave {string.Join(", ", gave)}" : "")}.");
    }

    private const uint NoTarget = 0xE0000000;

    private string NameOf(uint entityId)
    {
        if (entityId is 0 or NoTarget) return "nobody";
        foreach (var (role, member) in game.World.Party.FilledSlots())
            if (member.EntityId == entityId) return $"{role}";
        if (entityId == Natives.BattleCharas.LocalPlayer.EntityId) return "themselves";
        return game.World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.EntityId == entityId)?.DisplayName ?? $"0x{entityId:X}";
    }

    // ── The player's own status bar, as their client shows it ────────────────

    private readonly Dictionary<(ushort Id, uint Source), (float Left, ushort Param, int Seen)> bar = [];
    private int barFrame;

    private void WatchStatusBar()
    {
        var player = Natives.BattleCharas.LocalPlayer;
        if (!player.Exists) return;
        barFrame++;
        for (var slot = 0; slot < StatusSlots; slot++)
        {
            if (player.StatusAt(slot) is not { StatusId: not 0 } status) continue;
            var key = (status.StatusId, status.SourceEntityId);
            if (!bar.TryGetValue(key, out var was))
                DiagnosticLog.Info($"[Own status] Gained {Shown(status.StatusId)}, {TimeLeft(status.RemainingTime)}, param {status.Param}, from {NameOf(status.SourceEntityId)}.");
            else if (status.RemainingTime > was.Left + TimerSlack)
                DiagnosticLog.Info($"[Own status] {Shown(status.StatusId)} went up from {TimeLeft(was.Left)} to {TimeLeft(status.RemainingTime)}, param {status.Param}.");
            else if (status.Param != was.Param)
                DiagnosticLog.Info($"[Own status] {Shown(status.StatusId)} param {was.Param} -> {status.Param}, {TimeLeft(status.RemainingTime)}.");
            bar[key] = (status.RemainingTime, status.Param, barFrame);
        }
        foreach (var (key, (left, _, seen)) in bar)
        {
            if (seen == barFrame) continue;
            bar.Remove(key);
            DiagnosticLog.Info($"[Own status] Lost {Shown(key.Id)}{(left > EndedEarlySeconds ? $" with {TimeLeft(left)} still showing" : "")}.");
        }
    }

    private static string Shown(ushort statusId) => $"{Natives.Data.StatusName(statusId)} ({statusId})";

    private static string TimeLeft(float seconds) => seconds > 0f ? $"{seconds:F1} s" : "no timer";

    // ── Settings and windows ─────────────────────────────────────────────────

    private readonly Dictionary<string, bool> followed = [];

    // Changes only: the run's start line has what the settings were.
    public void Follow(string what, bool now, string yes = "on", string no = "off")
    {
        if (followed.TryGetValue(what, out var was) && was != now) DiagnosticLog.Info($"[Player] {what}: {(now ? yes : no)}.");
        followed[what] = now;
    }

    private static string OnOff(bool on) => on ? "on" : "off";

    // ── Frames ───────────────────────────────────────────────────────────────

    private long lastFrame;
    private TimeSpan compiled;
    private int runFrames;
    private double runFrameSeconds;
    private double longestRunFrame;
    private long frameBegan;
    private double runOwnSeconds;
    private TimeSpan compiledBeforeRun;
    private TimeSpan collectedBeforeRun;
    private ITimer? hangCheck;
    private long hangLogged;

    private void WatchFrames()
    {
        var now = time.GetTimestamp();
        var last = Interlocked.Exchange(ref lastFrame, now);
        if (last == 0) return;
        var seconds = time.GetElapsedTime(last, now).TotalSeconds;
        var compiling = JitInfo.GetCompilationTime(currentThread: true);
        var compilingFor = (compiling - compiled).TotalSeconds;
        compiled = compiling;
        if (game.ActiveScenario != null)
        {
            runFrames++;
            runFrameSeconds += seconds;
            longestRunFrame = Math.Max(longestRunFrame, seconds);
            runOwnSeconds += time.GetElapsedTime(frameBegan, now).TotalSeconds;
        }
        if (seconds >= LongFrameSeconds) DiagnosticLog.Info($"[Frames] One frame took {seconds:F2} s, {compilingFor:F2} s of it compiling code.");
    }

    // On a timer of its own: a game that hangs for good writes nothing more itself.
    public void WatchForHangs()
        => hangCheck ??= time.CreateTimer(_ =>
        {
            var last = Interlocked.Read(ref lastFrame);
            if (last == 0 || last == hangLogged || time.GetElapsedTime(last).TotalSeconds < HangSeconds) return;
            hangLogged = last;
            DiagnosticLog.Info($"[Frames] No frame for {HangSeconds:F0} s: the game is busy or stuck.");
        }, null, TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(0.5));
}

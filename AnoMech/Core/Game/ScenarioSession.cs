using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Scenarios;
using Dalamud.Game.Text;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game;

public enum SessionMode
{
    // Single player.
    Local,
    // Runs the scenario for a multiplayer lobby.
    Host,
    // Sets the same stage but never runs or ticks the scenario's own logic; the host's packets
    // drive the run.
    Peer,
}

// One scenario run inside an InstanceSession, from Start to the reset, restart or leave that Ends
// it. Owns everything a restart has to redo: seating the party, the scenario's spawns and
// timeline, the run's death/mistake bookkeeping and its music.
public sealed class ScenarioSession
{
    // How long Events has to stay empty before it counts as "reached the end cleanly". Covers a
    // death whose failure check trails a few frames behind the scenario's own last scheduled
    // action.
    private const float MechanicResultSettleSeconds = 1f;
    private const float MistakeMarkCooldownSeconds = 1f;

    // Bardam's Mettle's Success/Failure marks (Checkmark/X): unnamed actions whose AnimationEnd
    // gimmick timeline plays the mark on the target. Every player in the party gets the run's.
    public const uint MechanicSuccessActionId = 9450;
    public const uint MechanicFailureActionId = 9451;

    // The dungeon's invisible helper, which casts both marks at each player.
    public const uint MarkHelperBNpcBase = 0x18D6;
    private const float FreezeDelaySeconds = 5f;
    // From a mistake to its review: long enough for everyone the same hit kills.
    private const float ReviewDelaySeconds = 0.5f;
    private static readonly EnemySpawnConfig MarkHelper = new(BNpcBaseId: MarkHelperBNpcBase, Level: 1,
        EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.InvisibleHelper);

    private readonly SimWorld world;
    private readonly InstanceSession instance;
    private readonly RunScenarioParams run;
    private readonly IReadOnlyList<PartySlot?> roster;

    private float elapsed;
    private float? finishedElapsed;
    private bool resultReported;
    private bool firstDeathShown;
    private bool freezeScheduled;
    // Godmode deaths never set deathOccurred, so this is the only mistake signal spanning both modes.
    private float? lastMistakeElapsed;
    // With mechanicFailed, the source of truth for "did this run fail": a queue running dry says
    // nothing about either.
    private bool deathOccurred;
    private bool mechanicFailed;
    private readonly List<RunIssue> issues = [];
    private SimEnemy? markHelper;
    private PullRecorder? recorder;
    private BotPartyBuffs? partyBuffs;
    private BotSupport? support;
    private MitPlan? plan;
    private bool startsPrepared;
    private MitPlanCheck? planCheck;
    private MitWatch? mitWatch;
    private float? reviewAt;
    private string? lastSaid;
    // What it takes to roll it again, as it was when the run started.
    private string runInWords = "";
    internal string InWords => runInWords;
    private readonly Func<bool> godMode;

    // The run as it was asked for, with the seed it rolled and the start it plays from.
    public RunScenarioParams Run => run with { Seed = Seed };
    public int Seed { get; private set; }
    public IScenario Scenario => run.Scenario;
    // With the start it was picked to play from, which can change while it runs.
    public string Name { get; }
    public IScenarioAi? Strat => run.SelectedAi is { } picked ? run.Scenario.AiStrats.ElementAtOrDefault(picked) : null;
    public SessionMode Mode { get; }

    // Set once the post-first-death freeze timer fires; Game stops ticking the sim while true.
    public bool Paused { get; private set; }

    // The strat plays the player's seat and their controls are off, until they take over or the run is over.
    public bool Spectating { get; private set; }
    public bool WasSpectated { get; private set; }

    // Deaths (godmode's too) and failed mechanics, in the order they happened.
    public IReadOnlyList<RunIssue> Issues => issues;
    public bool Ended { get; private set; }

    private bool HasFailed => deathOccurred || mechanicFailed;

    public SessionStatus Status =>
        Paused ? SessionStatus.Frozen
        : HasFailed ? (resultReported ? SessionStatus.CompletedFailed : SessionStatus.Failed)
        : resultReported ? (lastMistakeElapsed is null ? SessionStatus.Succeeded : SessionStatus.CompletedWithMistake)
        : lastMistakeElapsed is null ? SessionStatus.Running
        : SessionStatus.RunningWithMistake;

    // A guest isn't told how the host's run ended.
    internal string StatusInWords => !Ended || Status is not (SessionStatus.Running or SessionStatus.RunningWithMistake) ? $"{Status}"
        : (Mode == SessionMode.Peer ? "over" : "stopped before its end") + (Status == SessionStatus.RunningWithMistake ? ", with a mistake" : "");

    // Raised once, when the timeline ran dry and stayed so with the run not failed. clean: no
    // mistake marked either.
    public event Action<bool>? Finished;
    // Raised once, when a failed run is over: frozen after a death, or its timeline ran dry.
    public event Action? FailureSettled;
    public event Action<string>? MechanicFailed;
    // Raised soon after each death or failed mechanic, and once more, with all of it, as such a run is over.
    public event Action<PullReview>? Reviewed;

    private ScenarioSession(SimWorld world, InstanceSession instance, RunScenarioParams run, IReadOnlyList<PartySlot?> roster, Func<bool> godMode)
    {
        this.godMode = godMode;
        this.world = world;
        this.instance = instance;
        if (run.Start is { } start && run.Scenario.StartPoints is { } starts) starts.Pick = start;
        this.run = run with { Start = run.Scenario.StartPoints?.Pick };
        this.roster = roster;
        Name = Scenario.NameWithStart(Scenario.DisplayName());
        Mode = instance.Mode;
    }

    // Null, with why, when the run can't start in `instance`. Touches nothing, so a refused restart
    // leaves the current run playing.
    public static ScenarioSession? Create(SimWorld world, InstanceSession instance, RunScenarioParams run, Func<bool> godMode, out string? refusal)
    {
        refusal = Refusal(instance, run, out var roster);
        if (refusal is null) return new ScenarioSession(world, instance, run, roster!, godMode);
        DiagnosticLog.Warn($"ScenarioSession: refusing to start {run.Scenario.Name} -- {refusal}.");
        return null;
    }

    private static string? Refusal(InstanceSession instance, RunScenarioParams run, out IReadOnlyList<PartySlot?>? roster)
    {
        roster = null;
        var scenario = run.Scenario;
        if (!instance.IsLoaded || instance.Zone != scenario.Phase.Zone) return $"not in {scenario.Phase.Zone.Name}";
        // A deferred start may land in a state the click didn't see.
        if (Natives.Zone.StartBlockedReason(out _) is { } blocked) return blocked;

        // Per-player settings the fight can't produce together. Empty for a peer and for solo,
        // so only a host's own setup is refused here; this is the funnel every entry point
        // (both windows, /ano start) passes through.
        if (scenario.SettingsConflicts is { Count: > 0 } conflicts)
        {
            foreach (var conflict in conflicts)
                DiagnosticLog.Warn($"ScenarioSession: {scenario.Name} settings conflict -- {conflict}");
            return "impossible scenario settings";
        }

        var player = Natives.BattleCharas.LocalPlayer;
        if (!player.Exists) return "no local player";

        var seats = scenario.Phase.Zone.SeatOrder;
        var claimed = run.Party.Roster(player.ClassJob);
        // The host's roster alone tells a claimed seat from a free one: a peer mirrors the host's bots as puppets.
        if (instance.Mode == SessionMode.Host && LightParty.ClaimOutside(claimed, seats) is { } outside)
            return $"someone sits in the {outside} seat, which this four-player fight leaves empty";
        roster = LightParty.Fit(claimed, seats);
        var filled = roster;
        if (instance.Mode != SessionMode.Peer && seats.Any(seat => filled[(int)seat] is null))
        {
            if (!scenario.SupportsSolo) return $"{scenario.Name} does not support Solo mode";
            if (run.SelectedAi is not null) return "a strat needs a full party";
        }
        return null;
    }

    public void Start()
    {
#if DEBUG
        // Here rather than in scenario.Run (which peers skip).
        DiagnosticLog.Clear();
#endif
        // The run's clock starts at 0, as EventScheduler.FromRunStart's offsets assume: a stay's
        // first run follows no End to have cleared it.
        world.Events.Clear();
        world.PressEvents.Clear();
        var phase = Scenario.Phase;
        var zone = phase.Zone;
        world.PlaceWaymarks(ResolveWaymarks(zone, run.SelectedWaymark));
        Seed = run.Seed ?? Random.Shared.Next();
        world.Reseed(Seed);
        world.Failed += OnMechanicFailed;
        DiagnosticLog.Info($"Game: {Scenario.Name} seed {Seed}");
        runInWords = $"seed {Seed}, strat {run.SelectedAi?.ToString() ?? (Mode == SessionMode.Peer ? "the host's" : "none")}, waymarks {run.SelectedWaymark}, tanks {(Mitigation.Required ? "need mitigation" : "need none")}, "
            + $"pinned {(Scenario.SettingsSummary.Concat(Scenario.Pins?.InWords(Scenario.PartOf) ?? []).ToList() is { Count: > 0 } pinned ? string.Join("; ", pinned) : "nothing")}"
            + (run.Spectate ? ", spectated" : "");
        world.ApplyParty(roster);
        StartHealth(zone);
        // A cast begun while waiting would play on into the run.
        world.Party.Player?.Casting.CallOff();
        SimulatePing();
        instance.ApplyPhase(Scenario);
        Natives.Director.Commence();
        // zone.Run also creates the arena boundary PlacePlayer's out-of-arena check reads, so that
        // check no-ops for a peer.
        if (Mode != SessionMode.Peer)
        {
            // Log-and-rethrow, so the exception reaches our own log too.
            world.SimEvents.Listener = Scenario;
            if (Scenario.UsesZoneHelperPool) world.SpawnHelperPool(zone.DutyInitData.HelperPool);
            recorder = new PullRecorder(world);
            recorder.Start();
            try
            {
                if (run.Spectate) Spectate(true);
                zone.Run(world);
                phase.Run(world);
                Scenario.Run(world, run.SelectedAi);
            }
            catch (Exception e)
            {
                DiagnosticLog.Warn($"[ScenarioSession.Start] zone/phase/scenario.Run threw -- scenario load aborted here: {e}");
                Spectate(false);
                throw;
            }
            if (Plugin.Config.EnableMechanicResultMarks) markHelper = world.SpawnEnemy(MarkHelper);
            // Behind the spawns the scenario itself schedules for its start.
            world.Events.Add(0f, () => world.SpawnStandingActors(zone.StandingActors));
        }
        // Both host and peer: RunInstanceEvents carries no RNG/AI/damage-check dependency.
        Scenario.RunInstanceEvents(world);
        instance.PlacePlayer();
        world.Party.Player?.StratPath?.PlaceOnSeat();
        var rotation = Natives.UserActions.Enabled ? run.Rotation?.Invoke(Scenario, Natives.BattleCharas.LocalPlayer.ClassJob) : null;
        Natives.UserActions.OnScenarioStart(rotation?.Start);
        if (Mode != SessionMode.Peer && rotation?.PartyTimes is { } times) partyBuffs = new BotPartyBuffs(world, times);
        if (world.Numbers is { } numbers)
        {
            plan = MitPlans.Chosen(zone, MitPlans.RegionOf(run.SelectedAi is { } strat ? Scenario.AiStrats.ElementAtOrDefault(strat) : null));
            DiagnosticLog.Info($"[Health] Mit sheet {plan?.Name ?? "none"}.");
            if (Mode != SessionMode.Peer && MitPlanModes.Current == MitPlanMode.Strict && plan is not null) planCheck = new MitPlanCheck(world, Scenario, plan);
            if (recorder is not null) mitWatch = new MitWatch(world, Scenario, plan, recorder.Pull);
            if (planCheck is not null && mitWatch is not null) planCheck.Failed += mitWatch.Failed;
            startsPrepared = rotation?.Start is not null;
            GoByThePlan(numbers);
        }
        StartMusic();
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[AnoMech] Starting: {Scenario.NameWithStart(Scenario.FullName())}{(Mode != SessionMode.Peer && zone.SeatOrder.Any(seat => roster[(int)seat] is null) ? " (Solo)" : "")}" });
    }

    private void GoByThePlan(FightNumbers numbers)
    {
        if (startsPrepared && plan is not null) PlannedStart.Ready(world, Scenario, plan);
        support = new BotSupport(world, Scenario, numbers, plan, m => m is SimPlayer || Mode != SessionMode.Peer && m is SimPartyNpc);
    }

    // A peer knows only now which tank takes what.
    internal void HeardOfIt()
    {
        if (Mode == SessionMode.Peer && support is not null && Scenario.RolledTankHits.Count > 0 && world.Numbers is { } numbers) GoByThePlan(numbers);
    }

    // Hits take real HP only from a whole party.
    private void StartHealth(IZone zone)
    {
        var whole = zone.SeatOrder.All(seat => roster[(int)seat] is not null);
        world.Numbers = MitPlanModes.Current != MitPlanMode.Off && whole ? Scenario.Phase.Numbers : null;
        world.FightLevel = CommonStarts.LevelOf(Scenario);
        if (Mode != SessionMode.Peer && world.Numbers is { } numbers) world.Party.StartHealth(numbers);
        DiagnosticLog.Info($"[Health] Mit plan {MitPlanModes.Current}, HP {(world.Numbers is null ? "stays" : "is real")}.");
    }

    public void Tick(float deltaSeconds)
    {
        support?.Tick(world.Events.Elapsed);
        planCheck?.Tick();
        mitWatch?.Tick();
        if (Mode == SessionMode.Peer) return;
        elapsed += deltaSeconds;
        recorder?.Tick(godMode());
        partyBuffs?.Tick(deltaSeconds);
        Scenario.Tick(deltaSeconds, elapsed);
        UpdateMechanicResult(deltaSeconds);
        if (elapsed >= reviewAt) RaiseReview();
    }

    // Infers a clean run from Events running dry and staying empty, rather than needing each
    // scenario to report its own completion.
    private void UpdateMechanicResult(float deltaSeconds)
    {
        if (resultReported) return;
        if (!world.Events.IsEmpty)
        {
            finishedElapsed = null;
            return;
        }
        finishedElapsed = (finishedElapsed ?? 0f) + deltaSeconds;
        if (finishedElapsed < MechanicResultSettleSeconds) return;
        resultReported = true;
        Spectate(false);
        if (HasFailed)
        {
            SettleFailure();
            return;
        }
        var clean = lastMistakeElapsed is null;
        if (clean) PlayMark(MechanicSuccessActionId);
        FinishReview();
        Finished?.Invoke(clean);
    }

    // A death reported in this run, godmode or not: the first one's overlay, and the mistake mark.
    public void OnDeathReported(PartyRole role, string describedTarget, string cause, uint? actionId, ushort? statusId)
    {
        if (recorder?.Died(role, cause, actionId, statusId) == true) reviewAt ??= elapsed + ReviewDelaySeconds;
        issues.Add(new RunIssue(elapsed, $"{describedTarget} died: {cause}"));
        if (!firstDeathShown)
        {
            firstDeathShown = true;
            Plugin.ToastGui.ShowError($"{describedTarget} died: {cause}");
        }
        MarkMistake();
    }

    private void OnMechanicFailed(string reason, bool freeze)
    {
        mechanicFailed = true;
        recorder?.Failed(reason);
        reviewAt ??= elapsed + ReviewDelaySeconds;
        issues.Add(new RunIssue(elapsed, reason));
        DiagnosticLog.Warn($"[ScenarioSession] Mechanic failed at t={elapsed:F2}: {reason}");
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[AnoMech] Mechanic failed: {reason}" });
        MarkMistake();
        MechanicFailed?.Invoke(reason);
        if (freeze) ScheduleFreeze();
    }

    private void MarkMistake()
    {
        if (lastMistakeElapsed is { } last && elapsed - last <= MistakeMarkCooldownSeconds) return;
        lastMistakeElapsed = elapsed;
        PlayMark(MechanicFailureActionId);
    }

    private void SettleFailure()
    {
        var lines = string.Join("; ", issues.Select(i => $"{i.Description} ({i.Time:F1}s)"));
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[AnoMech] Run failed: {lines}" });
        FinishReview();
        FailureSettled?.Invoke();
    }

    private void FinishReview()
    {
        if (recorder is null) return;
        recorder.Stop();
        RaiseReview(over: true);
        recorder = null;
    }

    private void RaiseReview(bool over = false)
    {
        reviewAt = null;
        MechanicReview? analysis = null;
        try
        {
            if (BuildReview(out analysis) is not { } review) return;
            LogReview(review, analysis!, over);
            Reviewed?.Invoke(review);
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[ScenarioSession] No review of this run ({runInWords}): {e}{Environment.NewLine}{string.Join(Environment.NewLine, analysis?.Trail ?? [])}");
        }
    }

    private string PingsInWords()
        => string.Join(", ", world.Party.FilledSlots().Where(s => s.member.Ping is not null).Select(s => $"{Voice.ShortName(s.role)} {s.member.Ping!.Value.Ms} ms")) is { Length: > 0 } pings
            ? $", simulated ping {pings}" : "";

    // As the window first shows it, whenever what it says first changes, and with the players' walks once the run is over.
    private void LogReview(PullReview review, MechanicReview analysis, bool over)
    {
        var said = review.Mistakes is [var first, ..] ? string.Join('|', first.Fixes.Select(f => f.Instead).Prepend(first.What)) : null;
        if (!over && said == lastSaid) return;
        lastSaid = said;
        var players = world.Party.Players().OfType<ISimPartyMember>().ToDictionary(m => m.Role, m => (JobId)m.ClassJob);
        ReviewLog.Write(review, world.Party.PlayerRole, new ReviewLog.Run(runInWords + PingsInWords(), analysis.Trail, recorder!.Pull, players, over));
    }

    // Null for a run nothing went wrong in, one without a strat, or a mechanic nobody has written the
    // analysis of.
    internal PullReview? BuildReview(out MechanicReview? analysis)
    {
        analysis = null;
        if (recorder?.Pull is not { } pull || pull.Deaths.Count + pull.Failures.Count == 0 || Strat is not { } strat) return null;
        var zone = Scenario.Phase.Zone;
        analysis = Scenario.Review(pull);
        return analysis?.Build(Name, strat.Name,
            ResolveWaymarks(zone, run.SelectedWaymark).Select(w => new ReviewWaymark(w.Slot, w.Offset.X, w.Offset.Z)).ToList());
    }

    private void PlayMark(uint actionId)
    {
        if (Plugin.Config.EnableMechanicResultMarks && markHelper is { IsActive: true } helper)
            foreach (var player in world.Party.Players()) helper.Cast(actionId, player, animationLock: 0f);
    }

    // A death that took a member down; the first one freezes the run 5s later.
    public void OnKilled()
    {
        deathOccurred = true;
        ScheduleFreeze();
    }

    private void ScheduleFreeze()
    {
        if (freezeScheduled) return;
        freezeScheduled = true;
#if DEBUG
        AnoMech.Windows.DamageDebugWindow.Instance?.Freeze();
#endif
        world.Events.Add(FreezeDelaySeconds, () =>
        {
            Paused = true;
            Spectate(false);
            // Nothing ticks a debug driver's walk any more, so its input would stay held.
            if (DebugBotControl.Enabled) world.Party.Player?.HandToPlayer();
            SettleFailure();
        });
    }

    // Not while the strat plays the seat: its walks are where the server should have it already.
    private void SimulatePing() => world.Party.Player?.SimulatePing(Spectating ? null : Plugin.Ping?.Timing, here: Mode != SessionMode.Peer);

    // At any moment of the run: whoever gets the seat goes on from where the character stands.
    public void Spectate(bool on)
    {
        if (on == Spectating || on && (Mode != SessionMode.Local || Strat is null || !Scenario.Phase.Zone.CanSpectate || resultReported || Paused || Ended)) return;
        Spectating = on;
        WasSpectated |= on;
        DebugBotControl.Enabled = on;
        Natives.PlayerInput.BotPlays = on;
        if (on) world.Party.Player?.HandToBot();
        else world.Party.Player?.HandToPlayer();
        SimulatePing();
        DiagnosticLog.Info($"[ScenarioSession] {(on ? "The bot" : "The player")} plays {world.Party.PlayerRole} from t={elapsed:F2}.");
    }

    public void End()
    {
        Ended = true;
        Spectate(false);
        FinishReview();
        world.Failed -= OnMechanicFailed;
        Natives.UserActions.OnScenarioEnd();
        world.Party.Player?.SimulatePing(null);
        world.Events.Clear();
        world.Despawn();
#if DEBUG
        AnoMech.Windows.DamageDebugWindow.Instance?.ResetFreeze();
#endif
    }

    private void StartMusic()
    {
        var phase = Scenario.Phase;
        DiagnosticLog.Info($"[Bgm] Suppress scenario BGM: {(Plugin.Config.SuppressBgm ? "on" : "off")}.");
        if (!Plugin.Config.SuppressBgm && phase.Bgm != 0)
            world.PlayBgm(phase.Bgm, Scenario.BgmSecondsAtStart);
    }

    // The selected preset, or [0] as the default.
    private static IReadOnlyList<Waymark> ResolveWaymarks(IZone zone, int selectedWaymark)
    {
        var presets = zone.WaymarkPresets;
        if (selectedWaymark >= 0 && selectedWaymark < presets.Count)
            return presets[selectedWaymark].Markers;
        return presets[0].Markers;
    }
}

public sealed record RunIssue(float Time, string Description);

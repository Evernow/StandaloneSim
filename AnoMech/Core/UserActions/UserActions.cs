using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions.Jobs;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Character;

namespace AnoMech.Core.UserActions;

// Optional, self-contained module: resolves the local player's own actions
// client-side, filling in the server responses the sim firewall blocks. Handlers run only
// while Enabled, unless they declare RunsWhenDisabled, or RunsWhenDisabledFor the action at hand.
// Nothing in the engine depends on it.
public sealed class UserActions : IUserActions
{
    private readonly ILocalPlayerInput hooks;

    // OnAction is the action's RESOLUTION — immediately for an instant cast, as it is committed for a hard
    // cast (ResolvePendingCast), and not at all if the cast is interrupted. In order: ResetHandler first so every other handler's OnScenarioStart lands on
    // the reset; CastTimeHandler before JobActionHandler, which clears the statuses it checks; and
    // JobActionHandler and the state handlers before ActionEffectHandler so their combo-gated logic reads the
    // pre-advance combo state; its Reader before them all, for the combo role they may spend.
    private readonly List<IUserActionHandler> handlers = Handlers();

    internal PeriodicTicks Periodic { get; }
    PeriodicTicks? IUserActions.Periodic => Periodic;

    private readonly TimeStop timeStop = new();

    private readonly HeldPresses held = new();

    private readonly RotationStartHandler rotationStart;

    private static List<IUserActionHandler> Handlers()
    {
        var actionEffects = new ActionEffectHandler();
        return
        [
            new ResetHandler(),
            new RotationStartHandler(),
            actionEffects.Reader,
            new CastTimeHandler(),
            new ManaHandler(),
            new WhiteMageStateHandler(),
            new ScholarStateHandler(),
            new JobActionHandler(),
            new EnemyHitHandler(),
            new LimitBreakHandler(),
            new SamuraiStateHandler(),
            new BlackMageStateHandler(),
            new SummonerStateHandler(),
            new AstrologianStateHandler(),
            new SageStateHandler(),
            new MonkStateHandler(),
            new DragoonStateHandler(),
            new PictomancerStateHandler(),
            new DancerStateHandler(),
            new ViperStateHandler(),
            new ReaperStateHandler(),
            new NinjaStateHandler(),
            new BardStateHandler(),
            new MachinistStateHandler(),
            new PaladinStateHandler(),
            new DarkKnightStateHandler(),
            new GunbreakerStateHandler(),
            new RedMageStateHandler(),
            new AetherflowStatusHandler(),
            new GroundDamageHandler(),
            actionEffects,
            new PeriodicTicks(),
            new TimedGaugeHandler(),
            new CastInterruptHandler(),
            new AutoAttackHandler(),
            new PetHandler(),
            new HasteHandler(),
        ];
    }

    // A hard cast whose effects are deferred until it completes.
    private bool pendingResolve;
    private ActionType pendingType;
    private uint pendingAction;
    private ulong pendingTarget;
    private Vector3? pendingLocation;
    private float pendingTotal, pendingMax;

    // Dedup gate: LastUsedActionSequence advances only at an action's actual execution,
    // so this skips both a queued (spammed) press carrying the PRIOR action's sequence
    // and a handler's own re-entrant fire (ActionEffect Receive re-enters the hook).
    private ushort processedSeq;

    // Unlike statuses (cleared on the SimPlayer's Despawn), the job gauge survives a scenario
    // teardown and would leave the player's real gauge in the simulated state after they leave,
    // so the one the sim zone loaded with is sent back when the session ends.
    private ActorGaugePacket? gaugeSnapshot;
    // The same for the speed stat (HasteHandler).
    private int? hasteSnapshot;

    public bool Enabled { get; private set; }

    public event Action<PlayerAction>? Acted;

    // The module only acts while the sim zone is loaded — never in a real duty / open
    // world, where the client is server-connected and our synthetic packets/writes
    // would be harmful.
    private bool SimActive => OutsideSim || (Plugin.Game?.World.Map.IsInInstance ?? false);

    public bool OutsideSim { get; set; }

    public UserActions(ILocalPlayerInput hooks)
    {
        this.hooks = hooks;
        Periodic = handlers.OfType<PeriodicTicks>().Single();
        rotationStart = handlers.OfType<RotationStartHandler>().Single();
        rotationStart.PutOnBoss += handlers.OfType<MachinistStateHandler>().Single().BurnOn;
        hooks.ActionExecuted += OnActionExecuted;
        hooks.AdjustActionId = AdjustActionId;
        hooks.AdjustCastTime = AdjustCastTime;
        hooks.AdjustActionStatus = AdjustActionStatus;
        hooks.StatusOffRequested += OnStatusOff;
        hooks.SignPlacedAgain += OnSignPlacedAgain;
        // The server shows a swing to the party as it would any action.
        foreach (var autoAttacks in handlers.OfType<AutoAttackHandler>())
            autoAttacks.Swung += (actionId, targetId) => Acted?.Invoke(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, actionId, targetId));
    }

    private bool Runs(IUserActionHandler handler) => Enabled || handler.RunsWhenDisabled;

    private bool Runs(IUserActionHandler handler, ActionType actionType, uint actionId) => Enabled || handler.RunsWhenDisabledFor(actionType, actionId);

    public void Enable() => Enabled = true;
    public void Disable()
    {
        Enabled = false;
        RestoreHaste();
    }

    private void RestoreHaste()
    {
        if (hasteSnapshot is { } haste && Natives.PlayerActionState.Haste != haste) Natives.PlayerActionState.SendHaste(haste);
    }

    // Called by Game at scenario start. rotation: null for a fresh pull.
    public void OnScenarioStart(RotationStart? rotation = null)
    {
        DropPendingCast();
        if (!SimActive) return;
        foreach (var handler in handlers) if (Runs(handler)) handler.OnScenarioStart();
        if (rotation is null || !Enabled || Plugin.Game?.Player is not { } player) return;
        rotationStart.Begin(rotation, player);
        foreach (var handler in handlers) handler.OnRotationStart();
    }

    // Called by Game when the sim zone first loads (a true session start, not a restart within
    // an already-loaded zone). Snapshots unconditionally, so the restore stays correct even if the
    // module is enabled/disabled part-way through the session.
    public void OnSessionStart()
    {
        // The lift rewinds the sequence to here, so a number the last session processed comes again.
        processedSeq = Natives.PlayerActionState.LastActionSequence;
        gaugeSnapshot = JobGaugeEdit.Capture();
        hasteSnapshot = Natives.PlayerActionState.Haste;
    }

    public void OnPartyHit(SimCharacter member)
    {
        if (!SimActive) return;
        foreach (var handler in handlers) if (Runs(handler)) handler.OnPartyHit(member);
    }

    // Called by Game when the player leaves the sim zone.
    public void OnSessionEnd()
    {
        DropPendingCast();
        foreach (var handler in handlers) handler.OnSessionEnd();
        if (gaugeSnapshot is { } snapshot) JobGaugeEdit.Restore(snapshot);
        gaugeSnapshot = null;
        RestoreHaste();
        hasteSnapshot = null;
    }

    // Called by Game as a run ends.
    public void OnScenarioEnd() => DropPendingCast();

    // Its bar goes with the run (SimCharacter.ClearRunState), but one cut inside the slidecast window
    // would still land.
    private void DropPendingCast()
    {
        held.Clear();
        if (!pendingResolve) return;
        pendingResolve = false;
        pendingMax = 0;
        foreach (var handler in handlers) if (Runs(handler, pendingType, pendingAction)) handler.OnCastInterrupted(pendingType, pendingAction);
    }

    // Called each frame by Plugin.OnFrameworkUpdate.
    public void Tick(float deltaSeconds)
    {
        if (!SimActive) return;
        var stopped = Enabled && timeStop.HoldRecasts();
        foreach (var handler in handlers)
            if (Runs(handler) || pendingResolve && Runs(handler, pendingType, pendingAction))
                handler.OnTick(stopped && handler.StopsWithTime ? 0f : deltaSeconds);
        if (stopped) timeStop.HoldGauge();
        ResolvePendingCast();
        held.Tick(deltaSeconds);
    }

    private void OnActionExecuted(ActionType actionType, uint actionId, ulong targetId, Vector3? location)
    {
        if (!SimActive) return;
        // A pet command is no action of the player's: no sequence, cast or effect of its own.
        if (actionType == ActionType.PetAction)
        {
            // A multiplayer peer's pets are the host's: it relays the command there.
            WhenAnswered(PingDelay, () =>
            {
                Acted?.Invoke(new PlayerAction(PlayerActionStep.Resolved, actionType, actionId, 0xE0000000, Location: location));
                foreach (var handler in handlers.OfType<PetHandler>()) if (Runs(handler, actionType, actionId)) handler.OnAction(actionType, actionId, 0, location);
            });
            return;
        }
        var seq = Natives.PlayerActionState.LastActionSequence;
        if (seq == processedSeq) return; // queued press / re-entrant fire — already handled
        processedSeq = seq;
        if (location is null) targetId = Aimed(actionType, actionId, targetId);
        Plugin.Game?.Player?.TellServerOfPress();

        // Instant (or made instant) → now; a real cast bar this action started → deferred until the cast
        // is committed (see ResolvePendingCast). The ActionId match
        // keeps oGCDs woven during another cast from being mistaken for a hard cast.
        var self = Natives.PlayerActionState.Self;
        bool hardCast = self.Exists && self.IsCasting && self.TotalCastTime > 0.1f && self.CastActionId == actionId;
        if (hardCast)
        {
            pendingResolve = true;
            pendingType = actionType;
            pendingAction = actionId;
            pendingTarget = targetId;
            pendingLocation = location;
            pendingTotal = self.TotalCastTime;
            pendingMax = self.CurrentCastTime;
            Acted?.Invoke(new PlayerAction(PlayerActionStep.CastStarted, actionType, actionId, targetId, pendingTotal, location));
            foreach (var handler in handlers) if (Runs(handler, actionType, actionId)) handler.OnCastStart(actionType, actionId, targetId);
        }
        else
        {
            Answer(PingDelay, actionType, actionId, targetId, location, hardCast: false);
        }
    }

    // Pressed with nobody targeted, the client targets the nearest enemy itself as it runs the action, and
    // the press still names nobody.
    private static ulong Aimed(ActionType actionType, uint actionId, ulong targetId)
        => targetId == InvalidEntityId && actionType == ActionType.Action && Natives.Data.Action(actionId) is { CanTargetHostile: true, CanTargetSelf: false }
            ? Natives.BattleCharas.LocalPlayer.TargetId
            : targetId;

    private static float PingDelay => Plugin.Game?.Player?.AnswerDelay ?? 0f;

    // The server settles a cast a little before the sim takes it off the bar.
    private const float CastSettlesEarlier = 0.03f;

    // At once without a simulated ping. The dead get no answer: the server had refused the press.
    private void WhenAnswered(float delay, Action answer)
    {
        if (delay <= 0f) answer();
        else held.Hold(delay, () =>
        {
            if (Plugin.Game?.Player is { Dead: false }) answer();
        });
    }

    // The effect of a press, by where the player stood at the press.
    private void Answer(float delay, ActionType actionType, uint actionId, ulong targetId, Vector3? location, bool hardCast)
    {
        if (delay <= 0f)
        {
            Resolve(actionType, actionId, targetId, location);
            return;
        }
        var pressedAt = Plugin.Game?.Player?.Live;
        var press = new HeldPress(Natives.PlayerActionState.LastActionSequence, hardCast);
        WhenAnswered(delay, () =>
        {
            if (Plugin.Game?.Player is not { } player) return;
            var judged = player.ReadAs;
            player.ReadAs = pressedAt;
            try
            {
                Resolve(actionType, actionId, targetId, location, press);
            }
            finally
            {
                player.ReadAs = judged;
            }
        });
    }

    private void Resolve(ActionType actionType, uint actionId, ulong targetId, Vector3? location, HeldPress? press = null)
    {
        using var result = BeginResult(actionType, actionId, targetId);
        if (result is not null) result.Press = press;
        foreach (var handler in handlers)
        {
            if (Runs(handler, actionType, actionId)) handler.OnAction(actionType, actionId, targetId, location);
            // The party is shown the action when its player's own client is, with what it gave.
            if (handler is ActionEffectHandler)
                Acted?.Invoke(new PlayerAction(PlayerActionStep.Resolved, actionType, actionId, targetId, Location: location, Gave: result?.Gave));
        }
    }

    // Fires the deferred hard-cast effects as the server does: SettlesBefore the bar ends the cast is settled,
    // and lands while the bar runs out. A bar cut short counts from CastInterruptThreshold before its end, and
    // drops them before that.
    private const float SettlesBefore = 0.5f;

    private void ResolvePendingCast()
    {
        if (!pendingResolve) return;
        var self = Natives.PlayerActionState.Self;
        if (!self.Exists) { pendingResolve = false; return; }

        if (self.IsCasting && self.CastActionId == pendingAction)
        {
            if (self.CurrentCastTime > pendingMax) pendingMax = self.CurrentCastTime;
            if (pendingMax >= pendingTotal || pendingMax < pendingTotal - SettlesBefore || !Committed()) return;
        }

        if (Committed())
        {
            processedSeq = Natives.PlayerActionState.LastActionSequence; // dedup any re-entrant combo fire during dispatch
            Answer(MathF.Max(0f, PingDelay - CastSettlesEarlier), pendingType, pendingAction, pendingTarget, pendingLocation, hardCast: true);
        }
        else
        {
            Acted?.Invoke(new PlayerAction(PlayerActionStep.Interrupted, pendingType, pendingAction, pendingTarget, Location: pendingLocation));
            foreach (var handler in handlers) if (Runs(handler, pendingType, pendingAction)) handler.OnCastInterrupted(pendingType, pendingAction);
        }
        pendingResolve = false;
        pendingMax = 0;
    }

    private bool Committed() => pendingMax >= pendingTotal - Plugin.Config.CastInterruptThreshold;

    // The press's result collects what its handlers do, for the ActionEffect ActionEffectHandler sends;
    // none when that handler won't run, so the gains are announced as before.
    private ActionResult? BeginResult(ActionType actionType, uint actionId, ulong targetId)
        => actionType == ActionType.Action && Plugin.Game?.Player is { } player && handlers.OfType<ActionEffectHandler>().Any(h => Runs(h, actionType, actionId))
            ? ActionResult.Begin(player, actionId, targetId)
            : null;

    public void Dispose()
    {
        hooks.ActionExecuted -= OnActionExecuted;
        hooks.StatusOffRequested -= OnStatusOff;
        hooks.SignPlacedAgain -= OnSignPlacedAgain;
        hooks.AdjustActionId = null;
        hooks.AdjustCastTime = null;
        hooks.AdjustActionStatus = null;
    }

    // Each takes the first handler's answer, and none outside the sim.
    private uint? AdjustActionId(uint actionId)
    {
        if (!SimActive) return null;
        foreach (var handler in handlers)
            if (Runs(handler) && handler.AdjustActionId(actionId) is { } adjusted) return adjusted;
        return null;
    }

    private int? AdjustCastTime(ActionType actionType, uint actionId)
    {
        if (!SimActive) return null;
        foreach (var handler in handlers)
            if (Runs(handler) && handler.AdjustCastTime(actionType, actionId) is { } adjusted) return adjusted;
        return null;
    }

    private uint? AdjustActionStatus(ActionType actionType, uint actionId, bool checkRecast, uint native)
    {
        if (!SimActive) return null;
        foreach (var handler in handlers)
            if (Runs(handler) && handler.AdjustActionStatus(actionType, actionId, checkRecast, native) is { } adjusted) return adjusted;
        return null;
    }

    // The server ends a status the player may click off once the client asks; the client checked it
    // is theirs to end (the Status sheet's CanStatusOff) before asking.
    private void OnStatusOff(uint statusId, uint sourceId)
    {
        if (!SimActive || Plugin.Game?.Player is not { } player) return;
        WhenAnswered(PingDelay, () => EndStatus(player, statusId, sourceId));
    }

    // As the server answers a sign put on whoever holds it.
    private void OnSignPlacedAgain(Sign sign)
    {
        if (SimActive) WhenAnswered(PingDelay, () => Natives.Markings.SetSign(sign, 0));
    }

    // The one the client named: by id, and by the applier it shows unless that is none.
    internal static void EndStatus(SimCharacter holder, uint statusId, uint sourceId)
    {
        var status = holder.ActiveStatuses.FirstOrDefault(s => s.StatusId == statusId && !s.Hidden
            && (sourceId == InvalidEntityId || (s.ShownSource ?? s.SourceObject).ObjectId == sourceId));
        if (status != null) holder.RemoveStatus(status.StatusId, sourceObject: status.SourceObject);
    }

    internal const uint InvalidEntityId = 0xE0000000;
}

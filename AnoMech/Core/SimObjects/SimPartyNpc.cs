using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.SimObjects;

public sealed class SimPartyNpc : SimNpc, ISimPartyMember
{
    public PartyRole Role { get; set; }
    public byte ClassJob { get; }
    public string DisplayName { get; }

    internal SimPartyNpc(IBattleCharaProxy proxy, Coordinates coordinates, PartyRole role, byte classJob, string name, ObstacleField obstacles)
        : base(proxy, coordinates,
            self => new SimulatedMotion(() => self.Proxy, coordinates, self.ActorControl, obstacles, turnSpeed: null, npc: false))
    {
        Role = role;
        ClassJob = classJob;
        DisplayName = name;
        kit = new BotKit(this);
    }

    public bool UseAction(uint actionId, SimCharacter? target = null)
    {
        if (Dead || ActionsLocked || target is not null && !target.IsAlive()) return false;
        Press(actionId, target);
        if (target is SimEnemy enemy) enemy.NoteAttack(this);
        return true;
    }

    private readonly BotKit kit;

    private sealed record LimitBreakCast(uint ActionId, int Level, SimCharacter? At, Vector3? Location);

    // A bot's button press: the same JobActions effects a player's press applies, then its ActionEffect
    // with what they did (ActionResult; representative stats), as retail shows a party member's.
    private void Press(uint actionId, SimCharacter? target = null)
    {
        var at = (target ?? this).GameObjectId;
        using var result = ActionResult.Begin(this, actionId, (ulong)at);
        JobActions.ApplyEffects(this, actionId, (ulong)at, PartyHealth.Dice);
        if (Vitals is not null) kit.Pressed(actionId, new ActionContext(actionId, (ulong)at, this, PartyHealth.Dice));
        var targets = result.Build(at, comboMarker: null);
        var sequence = Casting.NativeActionEffect(actionId, 0.6f, (ushort)actionId, 0, ActionType.Action, 0,
            animationTargetId: at, targets: targets.Count > 0 ? targets : [new ActionEffectTarget(at)]);
        result.Confirm(sequence, direct: false);
        Plugin.Game?.World.Party.Pets.OwnerAction(this, actionId, (ulong)at);
    }

    private LimitBreakCast? pendingLimitBreak;
    private float limitBreakRoot;

    // A limit break roots its user from the press through the lock its effect starts.
    public override bool AnimationLock => limitBreakRoot > 0f;

    // level 1-3. A player's limit break as a bot plays it: the sheet's bar, then the effect
    // LimitBreakHandler.EffectLead before the bar ends, at the target or on the ground. The action id
    // used; 0 if KO'd, action-locked, or the job has none at that level.
    internal uint CastLimitBreak(SimWorld world, int level, CastTarget target)
    {
        if (!this.IsAlive() || ActionsLocked) return 0;
        var actionId = LimitBreakHandler.ActionId(ClassJob, level);
        if (actionId == 0) return 0;
        var (at, location) = LimitBreakHandler.Target(this, actionId, target);
        Face(location ?? at?.Position);
        var bar = Natives.Data.Action(actionId)?.CastSeconds ?? 0f;
        var effectIn = MathF.Max(0f, bar - LimitBreakHandler.EffectLead);
        limitBreakRoot = effectIn + LimitBreakHandler.FinisherLock(actionId);
        var cast = pendingLimitBreak = new LimitBreakCast(actionId, level, at, location);
        if (bar > 0f)
        {
            LimitBreakHandler.StartCast(world.Party, this, actionId);
            Casting.NativeCast(actionId, ActionType.Action, 0f, bar, interruptible: true, position: location, targetId: at?.GameObjectId);
        }
        DiagnosticLog.Info($"[SimPartyNpc] {Role} (job {ClassJob}) uses LB{level} {Natives.Data.ActionName(actionId)}.");
        void Land()
        {
            if (!ReferenceEquals(pendingLimitBreak, cast)) return;
            pendingLimitBreak = null;
            LandLimitBreak(world, cast);
        }
        if (effectIn <= 0f) Land();
        else world.Events.Add(effectIn, Land);
        return actionId;
    }

    private void LandLimitBreak(SimWorld world, LimitBreakCast cast)
    {
        var (actionId, level, at, location) = cast;
        var on = at is { IsActive: true } && Natives.BattleCharas.IsInCharacterManager(at.EntityId) ? at : this;
        Casting.NativeActionEffect(actionId, LimitBreakHandler.FinisherLock(actionId), (ushort)actionId, 0, ActionType.Action, 0,
            position: location ?? on.Position, animationTargetId: location is null ? on.GameObjectId : null,
            targets: location is null ? [new ActionEffectTarget(on.GameObjectId)] : null);
        JobActions.ApplyEffects(this, actionId, (ulong)on.GameObjectId, new Random(world.Stream("limit-break").Next(int.MaxValue)));
        LimitBreakHandler.Resolve(world, this, actionId, level, LimitBreakHandler.Aim(this, at, location));
    }

    // Death takes the cast with it, bar and all.
    private void CancelLimitBreak()
    {
        limitBreakRoot = 0f;
        if (pendingLimitBreak is null) return;
        pendingLimitBreak = null;
        if (Casting.IsCasting) Casting.Cancel(CastCancelReason.Interrupted);
    }

    public void UseSprint(float duration)
    {
        if (!ActionsLocked) { AddStatus(JobActions.SprintStatus, duration, JobActions.SprintSpeed); HostReport.RoleStatus([Role], JobActions.SprintStatus, duration, JobActions.SprintSpeed); }
    }

    public override void Tick(float deltaSeconds)
    {
        base.Tick(deltaSeconds);
        limitBreakRoot = MathF.Max(0f, limitBreakRoot - deltaSeconds);
        if (Vitals is not null && this.IsAlive()) kit.Tick(deltaSeconds);
    }

    internal override void ClearRunState()
    {
        pendingLimitBreak = null;
        limitBreakRoot = 0f;
        base.ClearRunState();
    }

    public override void Despawn()
    {
        base.Despawn();
    }

    protected override void OnPacketSpawned(IBattleCharaProxy chara) => ActorControl.ZoneIn();

    public void OnKilled(bool byEnvironment)
    {
        CancelLimitBreak();
        GoDown(byEnvironment);
    }
}

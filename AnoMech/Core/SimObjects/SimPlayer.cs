using System;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects;

public sealed class SimPlayer : SimCharacter, ISimPartyMember
{
    private readonly PlayerMotion motion;

    public SimPlayer(Coordinates coordinates, ObstacleField obstacles)
        : base(coordinates, self => new PlayerMotion(coordinates, self.ActorControl, obstacles))
        => motion = (PlayerMotion)Motion;

    public PartyRole Role { get; set; }
    public byte ClassJob => Proxy.ClassJob;

    // For stillness/movement mechanics: IsMoving = movement input, a jump, any action, or an
    // in-flight debug-bot MoveTo; IsActing also counts auto-attacks. Forced false while KO'd.
    public bool IsMoving { get; private set; }
    public bool IsActing { get; private set; }

    // How many auto-attacks it has swung, for a mechanic that a swing breaks.
    public int AutoAttackSwings { get; private set; }

    internal void CountAutoAttackSwing() => AutoAttackSwings++;

    internal override IBattleCharaProxy Proxy => Natives.BattleCharas.LocalPlayer;

    // Unlike StopMoving, the strat's own walk for this seat goes on.
    internal void HandToPlayer() => motion.HandToPlayer();
    internal void HandToBot() => motion.HandToBot(StratPath);

    public void UseSprint(float duration)
    {
        if (DebugBotControl.Enabled && !Dead && !ActionsLocked) { AddStatus(JobActions.SprintStatus, duration, JobActions.SprintSpeed); HostReport.RoleStatus([Role], JobActions.SprintStatus, duration, JobActions.SprintSpeed); }
    }

    // A press the strat has the debug bot make, which a human in its seat makes themselves: the
    // action, its target and an LB3's ground spot.
    internal static event Action<SimPlayer, uint, ulong, Vector3?>? DebugBotPressed;

    // The debug bot's press: what JobActions gives a real one, applied straight away as its Sprint
    // is.
    public bool UseAction(uint actionId, SimCharacter? target = null)
    {
        if (!DebugBotControl.Enabled || Dead || ActionsLocked || target is not null && !target.IsAlive()) return false;
        var targetId = (ulong)(target ?? this).GameObjectId;
        JobActions.ApplyEffects(this, actionId, targetId, Random.Shared);
        if (target is SimEnemy enemy) EnemyHitHandler.Report(enemy, this);
        DebugBotPressed?.Invoke(this, actionId, targetId, null);
        return true;
    }

    private float limitBreakRoot;

    // The debug bot stands through its own limit break as a player does: from the press through the
    // lock its effect starts.
    public override bool AnimationLock => limitBreakRoot > 0f;

    // The debug bot's LB3, pressed through the client; false when the client refuses it. Mechanic:
    // one the fight itself asks for, not mitigation.
    internal bool PressLimitBreakThree(CastTarget target, bool mechanic)
    {
        var actionId = LimitBreakHandler.ActionId(Proxy.ClassJob, 3);
        if (Dead || ActionsLocked || actionId == 0) return false;
        var (at, location) = LimitBreakHandler.Target(this, actionId, target);
        Vector3? worldLocation = location is { } local ? Coordinates.ToGlobal(local) : null;
        var targetId = (ulong)(at ?? this).GameObjectId;
        if (!Natives.PlayerInput.PressLimitBreakThree(targetId, worldLocation)) return false;
        if (mechanic) DebugBotPressed?.Invoke(this, actionId, targetId, worldLocation);
        var bar = Natives.Data.Action(actionId)?.CastSeconds ?? 0f;
        limitBreakRoot = MathF.Max(0f, bar - LimitBreakHandler.EffectLead) + LimitBreakHandler.FinisherLock(actionId);
        return true;
    }

    public override void Tick(float deltaSeconds)
    {
        base.Tick(deltaSeconds);
        limitBreakRoot = MathF.Max(0f, limitBreakRoot - deltaSeconds);
        SyncStatusAffliction();
        SampleActivity();
    }

    // Compared against the client every tick, so a PlayerStateFlags from the real server that
    // clears it is undone on the next one.
    private void SyncStatusAffliction()
    {
        var (status, control, walk) = PlayerAfflictions;
        var conditions = Natives.PlayerConditions;
        if (conditions.StatusAffliction != status || conditions.ControlAffliction != control || conditions.WalkAffliction != walk)
            conditions.SetAfflictions(status, control, walk);
    }

    private void SampleActivity()
    {
        var hooks = Natives.PlayerInput;
        // Drained every frame, even while dead, so a stale press can't carry over.
        var actedThisFrame = hooks.PollActionUsed();
        if (Dead)
        {
            IsMoving = false;
            IsActing = false;
            return;
        }
        IsMoving = hooks.MovementInputActive || actedThisFrame || hooks.IsJumping || motion.IsMoving || motion.IsHeld;
        // The press is one frame, but the whole cast bar counts: an Acceleration Bomb landing
        // mid-cast catches the player acting, exactly as it would in the fight.
        IsActing = IsMoving || hooks.IsAutoAttacking || Proxy.IsCasting;
    }

    // Dying interrupts the cast, so a limit break cast into death lands only if its bar had reached
    // the slidecast window (UserActions).
    public void OnKilled(bool byEnvironment)
    {
        if (Proxy.IsCasting) ActorControl.CancelCast(Proxy.CastActionId, CastCancelReason.Interrupted);
        limitBreakRoot = 0f;
        GoDown(byEnvironment);
    }

    internal override void ClearRunState()
    {
        limitBreakRoot = 0f;
        base.ClearRunState();
    }

    public override void Despawn()
    {
        Casting.Despawn();
        base.Despawn();
        limitBreakRoot = 0f;
        Revive();
        if (Natives.PlayerConditions is { StatusAffliction: true } or { ControlAffliction: true } or { WalkAffliction: true })
            Natives.PlayerConditions.SetAfflictions(false, false, false);
    }
}

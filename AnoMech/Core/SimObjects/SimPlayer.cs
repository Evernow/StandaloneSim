using System;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Ping;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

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

    private PingTiming? ping;
    private bool judgedHere;
    private readonly SendHistory sends = new();
    private double toldAt;
    // A move the server makes counts from its order, while the client still flies them there.
    private float carriedFor;

    internal override PingTiming? Ping => ping;

    // For the length of a run; null: judged where they stand, as they stand there. here: false on a
    // guest's client, whose host judges them.
    internal void SimulatePing(PingTiming? timing, bool here = true)
    {
        ping = timing;
        judgedHere = here;
        sends.Clear();
        carriedFor = 0f;
        ReadAsSet(null);
    }

    // Before anything is judged in a frame, by the wall clock.
    internal void TellServer(float deltaSeconds)
    {
        if (ping is not { } timing || !judgedHere) return;
        toldAt += deltaSeconds;
        if (carriedFor > 0f && (carriedFor -= deltaSeconds) > 0f) return;
        // The server walks a confused player: it has them where they are.
        if (ActorControl.Confused) sends.Clear();
        sends.Sample(Live, toldAt);
        ReadAsSent(sends, toldAt - timing.LookBack);
    }

    internal void TellServerOfPress()
    {
        if (ping is null) return;
        Presses++;
        if (sends.Any) sends.Send(Live);
    }

    // How many actions the client has run, for a guest's next pose.
    internal int Presses { get; private set; }

    // From a press to its effect. A guest's takes the way to the host and back out of it: what the
    // host has to know of an effect gets there as it is due.
    internal float AnswerDelay => ping is { } timing ? MathF.Max(0f, timing.PressToEffect - LinkSeconds) : 0f;

    // How much later than that the host hears of it, over a link slower than the simulated ping.
    internal float AnswerOverdue => ping is { } timing ? MathF.Max(0f, LinkSeconds - timing.PressToEffect) : 0f;

    private static float LinkSeconds => Plugin.Multiplayer?.HostLinkSeconds ?? 0f;

    internal override Vector3 RecordedSpot
        => ping is { } timing && sends.Any ? sends.At(toldAt - MathF.Max(0f, timing.LookBack - PingTiming.Recorded.LookBack)).Position : base.RecordedSpot;

    internal override bool Stirred(float seconds)
        => ping is { } timing && (sends.SentBetween(toldAt - timing.LookBack - seconds, toldAt - timing.LookBack) || Proxy.IsCasting);

    private protected override void OnForced(ForcedMove move)
    {
        if (move is ForcedMove.Launch || Dead && move is ForcedMove.Teleport) Plugin.Multiplayer?.ShowOwnForcedMove(Role, move);
        if (ping is null || move is not ForcedMove.Carry { CountsAtOnce: true } carry) return;
        ReadAsSet(new Placement(carry.To, Rotation));
        carriedFor = PlayerMotion.CarryHoldSeconds;
        sends.Clear();
    }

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
        if (Plugin.Game?.World.Numbers is not null) PressForHealth(actionId, targetId);
        else JobActions.ApplyEffects(this, actionId, targetId, PartyHealth.Dice);
        if (target is SimEnemy enemy) EnemyHitHandler.Report(enemy, this);
        DebugBotPressed?.Invoke(this, actionId, targetId, null);
        return true;
    }

    // The debug bot's press where hits take real HP: what it heals and shields comes with it, as a bot's does.
    private void PressForHealth(uint actionId, ulong targetId)
    {
        kit ??= new BotKit(this);
        using var result = ActionResult.Begin(this, actionId, targetId);
        JobActions.ApplyEffects(this, actionId, targetId, PartyHealth.Dice);
        kit.Pressed(actionId, new ActionContext(actionId, targetId, this, PartyHealth.Dice));
        result.Build((GameObjectId)targetId, comboMarker: null);
        result.Confirm(UnsentSequence, direct: true);
        Plugin.Game?.World.Party.Pets.OwnerAction(this, actionId, targetId);
    }

    private const uint UnsentSequence = 1;
    private BotKit? kit;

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
        if (!DebugBotControl.Enabled) kit = null;
        if (Vitals is not null && kit is not null && !Dead) kit.Tick(deltaSeconds);
        base.Tick(deltaSeconds);
        limitBreakRoot = MathF.Max(0f, limitBreakRoot - deltaSeconds);
        SyncStatusAffliction();
        SampleActivity();
    }

    // Compared against the client every tick, so a PlayerStateFlags from the real server that
    // clears it is undone on the next one.
    private void SyncStatusAffliction()
    {
        var (status, control, walk, movement) = PlayerAfflictions;
        var conditions = Natives.PlayerConditions;
        if (conditions.StatusAffliction != status || conditions.ControlAffliction != control || conditions.WalkAffliction != walk || conditions.MovementAffliction != movement)
            conditions.SetAfflictions(status, control, walk, movement);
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
        kit = null;
        base.ClearRunState();
    }

    public override void Despawn()
    {
        Casting.Despawn();
        base.Despawn();
        limitBreakRoot = 0f;
        Revive();
        if (Natives.PlayerConditions is { StatusAffliction: true } or { ControlAffliction: true } or { WalkAffliction: true } or { MovementAffliction: true })
            Natives.PlayerConditions.SetAfflictions(false, false, false, false);
    }
}

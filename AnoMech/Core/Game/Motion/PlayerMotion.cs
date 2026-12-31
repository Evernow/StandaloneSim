using System;
using System.Numerics;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game.Motion;

// The local player, whom the client moves, as in the real game: the model is the position.
// Orders reach the character only under DebugBotControl, as movement input; a strat walking its
// bots must never take the wheel from someone practising. Forced moves, Confusion's follow
// included, go out as the packets retail sends the player.
internal sealed class PlayerMotion : CharacterMotion, INavigated
{
    // Retail's carry has settled ~0.9s after the ActorControl.
    internal const float CarryHoldSeconds = 1f;

    // Retail re-sends the forced follow this often, retargeting on each.
    private const float ForcedFollowResendSeconds = 0.1f;

    // Arrival as a bot's follow counts it, against the target's sim position: the client's own
    // approach checks the target's model, which trails a walking bot and lets two chasers meet on
    // top of each other. Stopped, the chase resumes once the gap opens past the margin.
    private const float ForcedFollowArrivalSlack = 0.05f;
    private const float ForcedFollowResumeMargin = 0.5f;

    // Long enough for the client to take it, and over before the slide is: input still held as a
    // slide ends starts the next one.
    private const float IceSlideTapSeconds = 0.2f;

    private readonly Coordinates coordinates;
    private readonly ActorControl actorControl;
    private readonly ObstacleField obstacles;
    private readonly Navigator navigator;

    // The last transform read off the model, for while there is none (a zone change).
    private Vector3 lastPosition;
    private float lastRotation;

    // The client is sliding the character; a debug driver's walk waits it out.
    private float holdRemaining;
    private bool inTheAir;

    // A debug driver's tap of the stick, which outlasts the walk's own let-go.
    private float iceSlideTap;

    private SimCharacter? forcedFollowTarget;
    private float forcedFollowResend;
    private bool forcedFollowArrived;

    // A forced run under a debug driver, steered from where it started along its heading.
    private (Vector3 From, Vector2 Direction, float Distance, float Speed)? run;

    public PlayerMotion(Coordinates coordinates, ActorControl actorControl, ObstacleField obstacles)
    {
        this.coordinates = coordinates;
        this.actorControl = actorControl;
        this.obstacles = obstacles;
        navigator = new Navigator(this);
    }

    private static IBattleCharaProxy Proxy => Natives.BattleCharas.LocalPlayer;

    public override Vector3 Position
        => Proxy is { Exists: true } native ? lastPosition = coordinates.ToLocal(native.Position) : lastPosition;

    public override float Rotation
        => Proxy is { Exists: true } native ? lastRotation = native.Rotation : lastRotation;

    // Only a bot steers around geometry; a human walks a forced follow (Confusion) straight.
    public ObstacleField Obstacles => DebugBotControl.Enabled ? obstacles : ObstacleField.Empty;
    public float HitboxRadius => Proxy.HitboxRadius;
    public bool TurnsAlongPath => false;

    public override bool IsMoving => navigator.IsMoving || forcedFollowTarget != null || run != null;
    public override Vector3? Destination => navigator.Destination;
    public override bool IsIntercepting => navigator.IsIntercepting;
    public bool IsHeld => holdRemaining > 0f;
    public override bool IsForcedMoving => IsHeld || run != null;

    public override void SetPosition(Vector3 position)
        => Proxy.SetPos(coordinates.ToGlobal(position), Rotation);

    public override void SetPlacement(Placement placement)
        => Proxy.SetPos(coordinates.ToGlobal(placement.Position), placement.Rotation);

    // The client drops an ActorMove for its own player, so the turn goes as a SetPos on the spot.
    public override void TurnTo(float rotation)
    {
        if (DebugBotControl.Enabled && !inTheAir) Proxy.SetPos(Proxy.Position, rotation);
    }

    void INavigated.Turn(float rotation) => TurnTo(rotation);

    public override void Face(Vector3 target) => navigator.Face(target);

    public override void MoveTo(Vector3 target, float speed, float? finalRotation)
    {
        if (DebugBotControl.Enabled) navigator.MoveTo(target, speed, finalRotation);
    }

    // Releasing always applies: it only ever hands control back.
    public override void Follow(SimCharacter? target, float speed)
    {
        if (target is null || DebugBotControl.Enabled) navigator.Follow(target, speed, forced: false);
    }

    // The client walks the follow itself at its own speed; the next resend carries a new target.
    private void ForceFollow(SimCharacter? target)
    {
        if (!target.IsAlive()) target = null;
        if (ReferenceEquals(target, forcedFollowTarget)) return;
        var released = target is null;
        forcedFollowTarget = target;
        forcedFollowResend = 0f;
        forcedFollowArrived = false;
        DiagnosticLog.Info(released
            ? "[ForcedFollow] sent: release"
            : $"[ForcedFollow] sent: follow {target!.GameObjectId.ObjectId:X8} at {Vector3.Distance(Position, target.Position):F1}y");
        if (released) Proxy.ForcedFollow(null);
    }

    private void TickForcedFollow(float deltaSeconds)
    {
        if (forcedFollowTarget is null) return;
        if (!forcedFollowTarget.IsAlive())
        {
            ForceFollow(null);
            return;
        }

        var target = forcedFollowTarget.Position;
        var position = Position;
        var gap = new Vector2(target.X - position.X, target.Z - position.Z).Length();
        var reach = HitboxRadius + forcedFollowTarget.HitboxRadius + ForcedFollowArrivalSlack;
        if (gap <= reach)
        {
            if (!forcedFollowArrived) Proxy.StopForcedMove();
            forcedFollowArrived = true;
            return;
        }
        if (forcedFollowArrived)
        {
            if (gap <= reach + ForcedFollowResumeMargin) return;
            forcedFollowArrived = false;
            forcedFollowResend = 0f;
        }

        forcedFollowResend -= deltaSeconds;
        if (forcedFollowResend > 0f) return;
        forcedFollowResend = ForcedFollowResendSeconds;
        Proxy.ForcedFollow(forcedFollowTarget.GameObjectId.ObjectId);
    }

    public override void Intercept(SimTether? tether, float margin)
    {
        if (DebugBotControl.Enabled) navigator.Intercept(tether, margin);
    }

    public override void Stop() => navigator.Stop();

    // The bot goes on with what the strat has the seat do, once nothing holds the character.
    private StratPath? resumes;
    public void HandToBot(StratPath? path) => resumes = path;

    // The player has the stick back, in a run that may never tick again.
    public void HandToPlayer()
    {
        resumes = null;
        iceSlideTap = 0f;
        EndRun();
        navigator.Stop();
    }

    public override void Clear()
    {
        iceSlideTap = 0f;
        resumes = null;
        navigator.Clear();
        ForceFollow(null);
        holdRemaining = 0f;
        inTheAir = false;
        EndMarch();
        run = null;
    }

    public override void Force(ForcedMove move)
    {
        // The chase logs itself, as its target changes.
        if (move is not ForcedMove.Follow) DiagnosticLog.Info($"[ForcedMove] The player, from ({Position.X:F1},{Position.Z:F1}): {move}.");
        switch (move)
        {
            case ForcedMove.Knockback kb:
            {
                if (kb.Row.Speed <= 0f) return;
                var duration = kb.Row.Distance / kb.Row.Speed;
                // The ActionEffect that carried the row already made the client slide its player.
                if (kb.Row.ClientApplies) Hold(duration);
                else PushAway(kb.From, kb.Row.Distance, duration);
                break;
            }
            case ForcedMove.PushAway away:
                PushAway(away.From, away.Distance, away.DurationSeconds);
                break;
            case ForcedMove.Push push:
                actorControl.Push(push.Heading, push.Distance, push.DurationSeconds);
                Hold(push.DurationSeconds);
                break;
            case ForcedMove.Carry carry:
                actorControl.CarryTo(coordinates.ToGlobal(carry.To), Rotation, carry.Timeline);
                Hold(CarryHoldSeconds);
                break;
            // Retail flags a missing floor here too. The client drops its own player there anyway, and
            // InstanceSession.CatchFall puts them back. UNVERIFIED whether that ends a flagged fall.
            case ForcedMove.Launch launch:
                actorControl.GimmickJump(coordinates.ToGlobal(launch.To), launch.GimmickJump);
                Hold(Trajectory.LaunchSeconds);
                inTheAir = true;
                break;
            case ForcedMove.IceSlide slide:
                if (DebugBotControl.Enabled) TapIceSlide(slide);
                break;
            case ForcedMove.Teleport teleport:
                SetPlacement(teleport.To);
                break;
            case ForcedMove.Follow follow:
                ForceFollow(follow.Target);
                break;
            case ForcedMove.March march:
                StartMarch(march.To, march.Speed);
                break;
            // The client runs its player itself, under the condition the status brings
            // (SimPlayer); only a debug driver is run here.
            case ForcedMove.Walk walk when DebugBotControl.Enabled:
                run = (Position, new Vector2(MathF.Sin(walk.Heading), MathF.Cos(walk.Heading)), walk.Distance, walk.Speed);
                break;
        }
    }

    // Retail streams the next point of the march every ~0.25s, ~0.37s ahead of where the player is,
    // then the end point with speed 0. The client walks its player to the last point it was given.
    private const float MarchStepSeconds = 0.25f;
    private const float MarchLeadSeconds = 0.37f;

    private Trajectory? march;
    private float marchHeading;
    private float marchSpeed;
    private float marchStepIn;

    private void StartMarch(Vector3 to, float speed)
    {
        var start = Position;
        var direction = to - start;
        var distance = new Vector2(direction.X, direction.Z).Length();
        if (distance < 1e-3f || speed <= 0f) return;
        var duration = distance / speed;
        march = Trajectory.Walk(start, to, duration);
        marchHeading = MathF.Atan2(direction.X, direction.Z);
        marchSpeed = speed;
        marchStepIn = 0f;
        Hold(duration);
    }

    private void TickMarch(float deltaSeconds)
    {
        if (march is not { } walk) return;
        walk.Advance(deltaSeconds);
        if (walk.Done)
        {
            march = null;
            actorControl.ForcedMarchEnd(coordinates.ToGlobal(walk.End), marchHeading);
            return;
        }
        marchStepIn -= deltaSeconds;
        if (marchStepIn > 0f) return;
        marchStepIn = MarchStepSeconds;
        actorControl.ForcedMarchStep(coordinates.ToGlobal(walk.Ahead(MarchLeadSeconds)), marchHeading, marchSpeed);
    }

    // Cut short. A zone change alone leaves the client walking to a point it can no longer reach.
    private void EndMarch()
    {
        if (march is null) return;
        DiagnosticLog.Info($"[ForcedMove] The player's march is cut short at ({Position.X:F1},{Position.Z:F1}).");
        march = null;
        actorControl.ForcedMarchEnd(coordinates.ToGlobal(Position), marchHeading);
    }

    // True while the run holds the character, so an order waits it out.
    private bool TickRun(float deltaSeconds)
    {
        if (run is not { } r) return false;
        var position = Position;
        var travelled = Vector2.Dot(new Vector2(position.X - r.From.X, position.Z - r.From.Z), r.Direction);
        if (DebugBotControl.Enabled && r.Distance - travelled > r.Speed * deltaSeconds)
        {
            Natives.PlayerInput.Steer(r.Direction, r.Speed);
            return true;
        }
        EndRun();
        return false;
    }

    private void EndRun()
    {
        if (run is null) return;
        run = null;
        Natives.PlayerInput.Steer(null, 0f);
    }

    // A player standing on `from` has no direction to be pushed in.
    private void PushAway(Vector3 from, float distance, float duration)
    {
        var position = Position;
        var dx = position.X - from.X;
        var dz = position.Z - from.Z;
        if (dx * dx + dz * dz < 1e-6f) return;
        actorControl.Push(MathF.Atan2(dx, dz), distance, duration);
        Hold(duration);
    }

    // The client ignores 0xDF on its own player: on Thin Ice it slides them along their movement
    // input by itself, as far as the status says.
    private void TapIceSlide(ForcedMove.IceSlide slide)
    {
        var direction = slide.To - Position;
        TurnTo(MathF.Atan2(direction.X, direction.Z));
        Natives.PlayerInput.Steer(new Vector2(direction.X, direction.Z), 0f);
        iceSlideTap = IceSlideTapSeconds;
        Hold(slide.DurationSeconds);
    }

    private void Hold(float seconds) => holdRemaining = MathF.Max(holdRemaining, seconds);

    public override void Tick(float deltaSeconds, MotionGates gates)
    {
        holdRemaining = MathF.Max(0f, holdRemaining - deltaSeconds);
        inTheAir &= IsHeld;
        if (iceSlideTap > 0f && (iceSlideTap -= deltaSeconds) <= 0f) Natives.PlayerInput.Steer(null, 0f);
        if (!gates.Alive)
        {
            if (navigator.HasOrders) navigator.Clear();
            ForceFollow(null);
            EndMarch();
            EndRun();
            return;
        }
        TickMarch(deltaSeconds);
        TickForcedFollow(deltaSeconds);
        if (!DebugBotControl.Enabled || gates.MovementLocked) navigator.DropUnforced();
        if (TickRun(deltaSeconds)) return;
        if (resumes is { } path && !gates.MovementLocked && !IsHeld)
        {
            resumes = null;
            path.HandTo(navigator);
        }
        navigator.Tick(deltaSeconds, held: IsHeld || gates.AnimationLocked, gates.SpeedFactor);
    }

    // The client owns its player's position, so the walk goes in as movement input and the game
    // moves the character at its own run (or sprint) speed.
    void INavigated.Step(Vector3 next, Vector3 glide, float speed, bool arrived)
    {
        if (arrived)
        {
            Natives.PlayerInput.Steer(null, 0f);
            return;
        }
        var d = next - Position;
        Natives.PlayerInput.Steer(new Vector2(d.X, d.Z), speed);
    }

    void INavigated.Halt()
    {
        if (iceSlideTap <= 0f) Natives.PlayerInput.Steer(null, 0f);
    }
}

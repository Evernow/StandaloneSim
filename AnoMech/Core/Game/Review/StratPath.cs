using System;
using System.Numerics;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.Game.Review;

// Where the strat has a seat. A person's motion drops the strat's orders; this walks them and takes
// the forced moves from its own spot, so a review can say where that person should have been.
internal sealed class StratPath(SimCharacter seat, ObstacleField obstacles) : INavigated
{
    private readonly ObstacleField obstacles = obstacles;
    private Navigator? navigator;
    private Trajectory? forced;
    private Vector3? savedReturn;
    private float knockbackImmuneFor;

    private Navigator Walk => navigator ??= new Navigator(this);

    public Vector3 Position { get; private set; } = seat.Position;
    public float Rotation { get; private set; } = seat.Rotation;
    public float HitboxRadius => seat.HitboxRadius;
    public Vector3? Destination => navigator?.Destination ?? forced?.End;
    ObstacleField INavigated.Obstacles => obstacles;
    bool INavigated.TurnsAlongPath => true;

    void INavigated.Step(Vector3 next, Vector3 glide, float speed, bool arrived) => Position = next;
    void INavigated.Halt() { }
    void INavigated.Turn(float rotation) => Rotation = rotation;

    // Whoever takes the seat over goes on from their own spot.
    public void HandTo(Navigator walker) => walker.TakeOver(Walk, Position);

    public void PlaceOnSeat()
    {
        Position = seat.Position;
        Rotation = seat.Rotation;
    }

    public void MoveTo(Vector3 target, float speed, float? finalRotation) => Walk.MoveTo(target, speed, finalRotation);
    public void Follow(SimCharacter? target, float speed) => Walk.Follow(target, speed, forced: false);
    public void Intercept(SimTether? tether, float margin) => Walk.Intercept(tether, margin);
    public void Stop() => Walk.Stop();
    public void Face(Vector3 target) => Walk.Face(target);
    public void TurnTo(float rotation) => Rotation = rotation;

    // A fight's Return takes this back to where it stood then, not to where the person did.
    public void SaveReturn() => savedReturn = Position;

    // The strat has this seat's knockback immunity up, whether or not the person pressed theirs.
    public bool KnockbackImmune => knockbackImmuneFor > 0f;

    // Everything the strat has this seat press, whether or not the person did.
    public event Action<uint>? Pressed;

    public void Press(uint actionId)
    {
        Pressed?.Invoke(actionId);
        if (KnockbackImmunity.IsImmunityAction(actionId)) knockbackImmuneFor = KnockbackImmunity.Seconds;
    }

    public void Force(ForcedMove move)
    {
        switch (move)
        {
            case ForcedMove.Knockback kb:
                SlideAway(kb.From, kb.Row.Distance, kb.Row.Speed > 0f ? kb.Row.Distance / kb.Row.Speed : 0f);
                break;
            case ForcedMove.PushAway away:
                SlideAway(away.From, away.Distance, away.DurationSeconds);
                break;
            case ForcedMove.Push push:
                Take(Trajectory.Slide(Position, new Placement(Position, push.Heading).MoveForward(push.Distance).Position, push.DurationSeconds));
                break;
            case ForcedMove.Carry carry:
                Take(Trajectory.Carry(Position, savedReturn ?? carry.To));
                savedReturn = null;
                break;
            case ForcedMove.Launch launch:
                // Out from the middle through where the strat has them, not through where the person stood.
                var through = Position - launch.From;
                Take(Trajectory.Launch(Position, through.LengthSquared() < 1e-6f ? launch.To
                    : launch.From + Vector3.Normalize(through) * Vector3.Distance(launch.From, launch.To)));
                break;
            case ForcedMove.IceSlide slide:
                // At an even speed, as a player's own client slides them.
                Walk.Face(slide.To);
                Take(Trajectory.Walk(Position, slide.To, slide.DurationSeconds));
                break;
            case ForcedMove.Teleport teleport:
                Position = teleport.To.Position;
                Rotation = teleport.To.Rotation;
                break;
            case ForcedMove.Follow follow:
                Walk.Follow(follow.Target, follow.Speed, forced: true);
                break;
            case ForcedMove.March march:
                Run(march.To, march.Speed);
                break;
            case ForcedMove.Walk walk:
                Run(new Placement(Position, walk.Heading).MoveForward(walk.Distance).Position, walk.Speed);
                break;
        }
    }

    private void SlideAway(Vector3 from, float distance, float duration)
        => Take(Trajectory.Slide(Position, new Placement(Position, Rotation).Face(from).MoveForward(-distance).Position, duration));

    private void Run(Vector3 to, float speed)
    {
        if (speed <= 0f) return;
        Walk.Face(to);
        Take(Trajectory.Walk(Position, to, Vector3.Distance(Position, to) / speed));
    }

    private void Take(Trajectory move)
    {
        Walk.Clear();
        forced = move;
    }

    public void Tick(float deltaSeconds, MotionGates gates)
    {
        if (!gates.Alive) return;
        knockbackImmuneFor -= deltaSeconds;
        if (forced is { } move)
        {
            move.Advance(deltaSeconds);
            Position = move.Position;
            if (move.Done) forced = null;
            return;
        }
        if (gates.MovementLocked) Walk.DropUnforced();
        Walk.Tick(deltaSeconds, held: false, gates.SpeedFactor);
    }
}

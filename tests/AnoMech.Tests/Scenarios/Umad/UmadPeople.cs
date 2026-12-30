using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// For the hit at that moment: how late people set off, how far beside the spot they stop, and how long before the hit they're there all the same.
internal readonly record struct Sloppiness(float Until, float Late, float Off, float InPlace);

// People who do the strat among bots: late by something else on every walk, and off by something else at every place,
// but like anyone who gets through it never so far that a hit would catch somebody else than it does in the strat.
internal static class UmadPeople
{
    private const float RunSpeed = 6f, EdgeKept = 19.3f, Standing = 0.02f, FromTheStart = 0.6f, Pause = 0.3f, LooksEvery = 0.1f, SameSpot = 3f, Settled = 0.5f, There = 1.2f;
    private const int Tries = 30;

    public static ScenarioRun Play(Type scenario, int strat, int seed, IReadOnlyCollection<PartyRole> people, IReadOnlyList<Sloppiness> sloppy, Action<object>? overrides = null, float? stopAt = null, Action<ScenarioProbe>? watch = null)
    {
        var player = people.First();
        var usual = UsualPull.Of(scenario, strat, seed, overrides);
        var walks = new List<Person>();
        walks.AddRange(people.Select(seat => new Person(seat, seat == player, new Random(seed * 8 + (int)seat), sloppy, usual, walks)));
        return ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
        {
            PlayerRole = player, WriteArtifactsOnFailure = false, Overrides = overrides, StopAt = stopAt,
            Takeovers = [.. people.Select(seat => new Takeover(0.5f, null, Bot: seat == player ? null : seat))],
            Probe = p =>
            {
                walks.ForEach(walk => walk.Step(p));
                watch?.Invoke(p);
            },
        });
    }

    private static Vector2 Flat(Vector3 at) => new(at.X, at.Z);

    private static Vector2 Somewhere(Random dice, float within)
    {
        var angle = dice.NextSingle() * MathF.Tau;
        return new Vector2(MathF.Sin(angle), MathF.Cos(angle)) * within * MathF.Sqrt(dice.NextSingle());
    }

    private sealed class Person(PartyRole seat, bool plays, Random dice, IReadOnlyList<Sloppiness> sloppy, UsualPull usual, IReadOnlyList<Person> people)
    {
        private readonly List<(float Time, Vector2 At)> seen = [];
        private readonly Action<ScenarioProbe> press = Astray.PressesWithTheStrat(seat);
        private int next, goesTo;
        private float behind, stratStoodSince, looksAt;
        private bool walking, hurries;
        private Vector2 home, offset;
        private Vector2? last;
        private Legs? legs;

        public void Step(ScenarioProbe p)
        {
            if (p.Time < FromTheStart || p.Member(seat) is not { StratPath: { } strat } me || !me.IsAlive()) return;
            p.World.Party.WalkedByPeople.Add(me);
            press(p);
            if (people[0] == this) WatchEverybody(p);
            Watch(p.Time, Flat(strat.Position));
            if (me.MovementLocked)
            {
                (next, last, home) = (seen.Count, null, seen[^1].At);
                offset = Flat(me.Position) - home;
                return;
            }
            var was = home;
            while (next < seen.Count && seen[next].Time <= p.Time - behind) (_, home) = seen[next++];
            var walks = Vector2.Distance(was, home) > Standing;
            var stands = usual.StandsAt(seat, sloppy[NextHit(p.Time)].Until) with { From = p.Time };
            if (walks && !walking) offset = BesideTheSpot(p, stands);
            else if (p.Time >= looksAt && !IsFine(p, stands, offset)) offset = BesideTheSpot(p, stands);
            if (p.Time >= looksAt) looksAt = p.Time + LooksEvery;
            walking = walks;
            var to = home + offset;
            hurries = Hurries(p.Time, Vector2.Distance(Flat(me.Position), Flat(strat.Position)));
            if (hurries) to = AsFarAhead(p, Flat(me.Position));
            var moves = Walk(p, me, to);
            if (plays) ((FakeLocalPlayerInput)Natives.PlayerInput).MovementInputActive = moves;
        }

        private void Watch(float time, Vector2 at)
        {
            var goes = seen.Count > 0 && Vector2.Distance(seen[^1].At, at) > Standing;
            if (goes && time - stratStoodSince > Pause)
            {
                goesTo = NextHit(time);
                behind = MathF.Min(dice.NextSingle() * sloppy[goesTo].Late, MathF.Max(0f, sloppy[goesTo].Until - sloppy[goesTo].InPlace - usual.StandsAt(seat, sloppy[goesTo].Until).From));
            }
            if (goes) stratStoodSince = time;
            seen.Add((time, at));
        }

        private bool Walk(ScenarioProbe p, SimCharacter me, Vector2 to)
        {
            if (to.Length() > EdgeKept) to = Vector2.Normalize(to) * EdgeKept;
            // The strat still walks a seat that isn't the player's, so it's put back where the person had got to.
            var at = Flat(me.Position);
            if (last is { } before && Vector2.Distance(before, at) < 0.5f) at = before;
            legs ??= new Legs(p.World.Obstacles);
            var now = Vector2.Distance(at, to) < Standing ? at : legs.Step(at, to, Speed);
            me.SetPosition(new Vector3(now.X, 0f, now.Y));
            var moves = Vector2.Distance(at, now) > Standing;
            me.SetRotation(moves ? MathF.Atan2(now.X - at.X, now.Y - at.Y) : usual.Facing(seat, p.Time));
            last = now;
            return moves;
        }

        // Cuts the corner to the farthest point of the strat's way that has nothing in between.
        private Vector2 AsFarAhead(ScenarioProbe p, Vector2 from)
        {
            for (var i = seen.Count - 1; i > next; i -= 3)
                if (Enumerable.Range(1, 12).Select(step => Vector2.Lerp(from, seen[i].At + offset, step / 12f)).All(at => p.World.Obstacles.ClampOutside(at) == at)) return seen[i].At + offset;
            return home + offset;
        }

        // They sprint when the strat does, and when they'd be late.
        private float Speed
        {
            get
            {
                if (hurries) return AiManager.SprintSpeed;
                for (var i = seen.Count - 1; i > 0 && seen[^1].Time - seen[i].Time < 1.5f; i--)
                    if (Vector2.Distance(seen[i].At, seen[i - 1].At) / ScenarioRun.FrameSeconds is > 7.5f and < AiManager.SprintSpeed + 0.2f) return AiManager.SprintSpeed;
                return RunSpeed;
            }
        }

        private int NextHit(float time)
        {
            for (var hit = 0; hit < sloppy.Count; hit++)
                if (time < sloppy[hit].Until) return hit;
            return sloppy.Count - 1;
        }

        // On its way, but not there in time any more if it does everything as late as it does.
        private bool Hurries(float time, float left)
            => goesTo == NextHit(time) && left > There && time + left / RunSpeed >= sloppy[goesTo].Until - sloppy[goesTo].InPlace;

        private Vector2 BesideTheSpot(ScenarioProbe p, (float From, float To) during)
        {
            for (var i = 0; i < Tries; i++)
                if (Somewhere(dice, sloppy[goesTo].Off) is var off && IsFine(p, during, off)) return off;
            return Vector2.Zero;
        }

        private bool IsFine(ScenarioProbe p, (float From, float To) during, Vector2 off)
        {
            var moved = PerRole.All.Select(role => DriftOf(p, role) + (role == seat ? off : people.FirstOrDefault(other => other.Seat == role)?.offset ?? Vector2.Zero)).ToArray();
            return usual.CatchesTheSame(during, (role, time) => usual.At(role, time) + moved[(int)role], from => usual.Moved(p, from))
                   && usual.Spares(seat, usual.At(seat, sloppy[goesTo].Until) + moved[(int)seat], (during.To, during.To + sloppy[Math.Min(goesTo + 1, sloppy.Count - 1)].Late), from => usual.Moved(p, from));
        }

        // How far from its usual spot the strat has a seat in this pull, once it stands there.
        private Vector2 DriftOf(ScenarioProbe p, PartyRole role)
        {
            if (p.Member(role) is not { } member) return Vector2.Zero;
            var drift = Flat(p.World.Party.StratPosition(member)) - usual.At(role, p.Time);
            var settled = usual.StoodFor(role, p.Time) > Settled && p.Time - people[0].stoodSince[(int)role] > Settled;
            return !usual.Walks(role, p.Time) && (settled || drift.Length() < SameSpot) ? drift : Vector2.Zero;
        }

        // Since when the strat has every seat standing in this pull.
        private readonly float[] stoodSince = new float[8];
        private readonly Vector2[] stratAt = new Vector2[8];

        private void WatchEverybody(ScenarioProbe p)
        {
            foreach (var role in PerRole.All)
            {
                if (p.Member(role) is not { } member || Flat(p.World.Party.StratPosition(member)) is var at && Vector2.Distance(at, stratAt[(int)role]) <= Standing) continue;
                (stoodSince[(int)role], stratAt[(int)role]) = (p.Time, at);
            }
        }

        public PartyRole Seat => seat;
    }

    // Walks around whatever the bots walk around, and straight out of what came up under them.
    private sealed class Legs(ObstacleField obstacles) : INavigated
    {
        private Navigator? walk;
        private Vector2 heading = new(float.MaxValue);
        private float pace;

        public Vector3 Position { get; private set; }
        public float Rotation { get; private set; }
        public float HitboxRadius => 0.5f;
        public ObstacleField Obstacles => obstacles;
        public bool TurnsAlongPath => true;

        void INavigated.Step(Vector3 next, Vector3 glide, float speed, bool arrived) => Position = next;
        void INavigated.Halt() { }
        void INavigated.Turn(float rotation) => Rotation = rotation;

        public Vector2 Step(Vector2 at, Vector2 to, float speed)
        {
            if (Vector2.Distance(obstacles.ClampOutside(at), at) > Standing)
            {
                var step = speed * ScenarioRun.FrameSeconds;
                return Vector2.Distance(at, to) <= step ? to : at + Vector2.Normalize(to - at) * step;
            }
            Position = new Vector3(at.X, 0f, at.Y);
            walk ??= new Navigator(this);
            if (walk.Destination is null || Vector2.Distance(to, heading) > Standing || speed != pace) walk.MoveTo(new Vector3(to.X, 0f, to.Y), pace = speed, null);
            heading = to;
            walk.Tick(ScenarioRun.FrameSeconds, held: false);
            return Flat(Position);
        }
    }

    // The same pull with nobody but bots in it.
    private sealed class UsualPull
    {
        private const float OnThem = 0.6f, SameWay = 0.05f;

        private static readonly Dictionary<(Type, int, int, Action<object>?), UsualPull> known = [];

        private readonly List<(float Time, Vector2 At, float Facing)>[] paths = [.. PerRole.All.Select(_ => new List<(float, Vector2, float)>())];
        private readonly Dictionary<(uint, int), List<(float Time, Placement At)>> enemies = [];
        private IReadOnlyList<PullHit> hits = [];

        public static UsualPull Of(Type scenario, int strat, int seed, Action<object>? overrides)
        {
            if (known.TryGetValue((scenario, strat, seed, overrides), out var before)) return before;
            var usual = new UsualPull();
            Pull? pull = null;
            ScenarioRun.Execute(scenario, strat, seed, new ScenarioRunOptions
            {
                WriteArtifactsOnFailure = false, Overrides = overrides,
                Probe = p =>
                {
                    pull ??= p.World.SimEvents.Recorder?.Pull;
                    foreach (var seat in PerRole.All)
                        if (p.Member(seat) is { } member) usual.paths[(int)seat].Add((p.Time, Flat(member.Position), member.Rotation));
                    foreach (var (id, enemy) in Bosses(p))
                    {
                        if (!usual.enemies.TryGetValue(id, out var trail)) usual.enemies[id] = trail = [];
                        trail.Add((p.Time, enemy.Placement()));
                    }
                },
            });
            usual.hits = [.. pull!.Hits.Where(h => h.Area is not null)];
            return known[(scenario, strat, seed, overrides)] = usual;
        }

        public Vector2 At(PartyRole seat, float time) => Frame(seat, time).At;

        public float Facing(PartyRole seat, float time) => Frame(seat, time).Facing;

        public bool Walks(PartyRole seat, float time) => Vector2.Distance(At(seat, time), At(seat, time - LooksEvery)) > Standing;

        // Since when a seat is where it takes the hit at that moment, and until when.
        public (float From, float To) StandsAt(PartyRole seat, float hits)
        {
            var spot = At(seat, hits);
            var leaves = paths[(int)seat].FindIndex(s => s.Time > hits && Vector2.Distance(s.At, spot) > There);
            return (paths[(int)seat].LastOrDefault(s => s.Time < hits && Vector2.Distance(s.At, spot) > There).Time, leaves < 0 ? float.MaxValue : paths[(int)seat][leaves].Time);
        }

        private static IEnumerable<((uint, int) Id, SimEnemy Enemy)> Bosses(ScenarioProbe p)
            => p.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Targetable: true }).GroupBy(e => e.BNpcBaseId).SelectMany(g => g.Select((e, i) => ((g.Key, i), e)));

        // A boss a person holds doesn't stand and face quite as in the usual pull, and its hits come from there.
        public Placement Moved(ScenarioProbe p, PullHit hit)
        {
            var source = hit.Area!.Value.Source;
            foreach (var (id, enemy) in Bosses(p))
            {
                if (!enemies.TryGetValue(id, out var trail) || AtTime(trail, hit.Time) is not { } then || Vector2.Distance(then.Position2, source.Position2) > OnThem || AtTime(trail, p.Time) is not { } before) continue;
                var turned = FollowsHisFacing(source.Rotation - then.Rotation) ? enemy.Rotation - before.Rotation : 0f;
                return new Placement(source.Position + enemy.Position - before.Position, source.Rotation + turned);
            }
            return source;
        }

        // One that goes to his front, back or a side turns with him; any other goes the way it goes wherever he looks.
        private static bool FollowsHisFacing(float apart) => MathF.Abs(MathF.IEEERemainder(apart, MathF.PI / 2f)) < 0.02f;

        private static Placement? AtTime(List<(float Time, Placement At)> trail, float time)
            => trail.LastOrDefault(t => t.Time <= time) is { Time: > 0f } found && time - found.Time < Settled ? found.At : null;

        public float StoodFor(PartyRole seat, float time)
        {
            var at = At(seat, time);
            for (var back = LooksEvery; back <= Settled + LooksEvery; back += LooksEvery)
                if (Vector2.Distance(At(seat, time - back), at) > Standing) return back - LooksEvery;
            return Settled + LooksEvery;
        }

        public bool CatchesTheSame((float From, float To) during, Func<PartyRole, float, Vector2> place, Func<PullHit, Placement>? from = null)
            => hits.Where(h => h.Time > during.From && h.Time < during.To).All(h => Caught(h, r => place(r, h.Time), from?.Invoke(h)) == Caught(h, r => At(r, h.Time)));

        // Whoever leaves late isn't hit where they stood.
        public bool Spares(PartyRole seat, Vector2 spot, (float From, float To) during, Func<PullHit, Placement> from)
            => hits.Where(h => h.Time > during.From && h.Time < during.To).All(h => ((Caught(h, r => r == seat ? spot : At(r, h.Time), from(h)) & ~Caught(h, r => At(r, h.Time))) >> (int)seat & 1) == 0);

        private int Caught(PullHit hit, Func<PartyRole, Vector2> place, Placement? from = null)
        {
            var area = hit.Area!.Value;
            var source = from ?? area.Source;
            if (hit.Aimed is { } aimed)
            {
                var type = area.CastTypeOverride ?? Natives.Data.Action(hit.ActionId)?.CastType;
                var aims = type is CastType.Cone or CastType.Cone2 or CastType.Rectangle or CastType.Rectangle2 or CastType.Charge;
                var before = At(aimed, hit.Time);
                if (Vector2.Distance(source.Position2, before) < OnThem)
                {
                    var turned = aims && Faces(source, Nearest(aimed, r => At(r, hit.Time)));
                    source = source with { Position = On(place(aimed)) };
                    if (turned) source = source.Face(On(Nearest(aimed, place)));
                }
                else if (aims && Faces(source, before)) source = source.Face(On(place(aimed)));
            }
            var moved = area.From(source);
            return PerRole.All.Where(r => moved.SignedDistance(On(place(r))) <= 0f).Sum(r => 1 << (int)r);
        }

        private static Vector2 Nearest(PartyRole to, Func<PartyRole, Vector2> place) => place(NearestSeat(to, place));

        private static PartyRole NearestSeat(PartyRole to, Func<PartyRole, Vector2> place)
            => PerRole.All.Where(r => r != to).MinBy(r => Vector2.Distance(place(r), place(to)));

        private static bool Faces(Placement from, Vector2 at)
            => MathF.Abs(MathF.IEEERemainder(from.Face(On(at)).Rotation - from.Rotation, MathF.Tau)) < SameWay;

        private static Vector3 On(Vector2 at) => new(at.X, 0f, at.Y);

        private (float Time, Vector2 At, float Facing) Frame(PartyRole seat, float time)
        {
            var path = paths[(int)seat];
            var (low, high) = (0, path.Count - 1);
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                if (path[middle].Time <= time) low = middle;
                else high = middle - 1;
            }
            return path[low];
        }
    }
}

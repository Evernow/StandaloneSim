using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ucob;

internal readonly record struct Hazard(Func<Vector2, bool> Covers, PartyRole? Exempt = null, float? Strikes = null, PartyRole? For = null, float? Until = null, Func<Vector2, float>? Depth = null, float Margin = 1.2f, float? Lingers = null, Func<Vector2, bool>? Barely = null)
{
    public static Hazard Circle(Vector2 centre, float radius, PartyRole? exempt = null, float? strikes = null, PartyRole? only = null, float? until = null, float margin = 1.2f)
        => new(p => Vector2.Distance(p, centre) < radius, exempt, strikes, only, until, p => -Vector2.Distance(p, centre), margin);

    public bool Concerns(PartyRole role) => Exempt != role && (For is null || For == role);

    public Hazard Squeezed => this with { Covers = Barely ?? Covers, Margin = MathF.Min(Margin, Barely is null ? InANarrowSpot : JustInTime) };

    private const float InANarrowSpot = 0.4f;
    private const float JustInTime = 0.1f;

    public float Over => Strikes is { } strikes ? (Until ?? strikes) + (Lingers ?? Margin) : float.PositiveInfinity;

    public bool LiveAt(float time) => Strikes is not { } strikes || (time >= strikes - Margin && time <= Over);
}

internal static class TankLimitBreak
{
    public static void Press(SimWorld world, PartyRole first, PartyRole second)
        => world.Party.UseLimitBreak(world.Party.Get(first)?.IsAlive() == true ? first : second, mechanic: true);
}

internal sealed class UcobPace(int seed)
{
    public const int Seeds = 1024;

    private readonly Dictionary<(PartyRole Role, float Moment), float> rolled = [];

    public float Within(PartyRole role, float moment, float soonest, float latest)
    {
        if (!rolled.TryGetValue((role, moment), out var share)) rolled[(role, moment)] = share = (float)new Rng(seed).Fork(FormattableString.Invariant($"{role} {moment}")).NextDouble();
        return soonest + share * (latest - soonest);
    }
}

internal sealed class UcobSteering(SimWorld world, float origin, float arenaReach, Func<PartyRole, float, Vector2?> desired, Func<float, IEnumerable<Hazard>> hazards)
{
    private const float PulseEvery = 0.2f;
    private const float Resend = 0.75f;
    private const float ExactResend = 0.1f;
    private const float Straggle = 1.5f;
    private const float StraggleWait = 1.5f;
    private const float EscapeReached = 1f;
    private const float DeeperSlack = 0.25f;
    private const float StepSearch = 24f;
    private const float LeaveMargin = 0.3f;
    private const float ClearStep = 0.05f;
    private const float RunningSpeed = 1f;
    private const float LongStop = 2f;
    private const float GridStep = 1f;
    private const float LongWayRound = 1f;
    private const float KeepsWithin = 2f;
    private const float SidestepsWithin = 4f;
    private static readonly float[] DetourRadii = [4f, 8f, 12f];
    private static readonly float[] OtherDetourRadii = [2f, 6f, 10f, 14f, 18f];

    public Func<PartyRole, float, Vector2, float?> LeavesBy { get; init; } = (_, _, _) => null;
    public Func<PartyRole, Vector2, float, bool> Forbidden { get; init; } = (_, _, _) => false;
    public Func<PartyRole, float, bool> Exact { get; init; } = (_, _) => false;
    public Func<float, bool> Frozen { get; init; } = _ => false;
    public Func<PartyRole, float, bool> StopsToCast { get; init; } = (_, _) => false;
    public float Until { get; init; } = float.MaxValue;

    private readonly AiManager ai = new(world);
    private readonly Vector2?[] sent = new Vector2?[8];
    private readonly float[] sentAt = new float[8];
    private readonly Vector2?[] seen = new Vector2?[8];
    private readonly Vector2?[] seenBefore = new Vector2?[8];
    private float seenAt;
    private float seenBeforeAt;
    private readonly Dictionary<PartyRole, Vector2> escapes = [];

    public void Start(bool inPlace = false)
    {
        if (inPlace) PutBotsOn(world, role => desired(role, world.Events.Elapsed + origin));
        world.Events.Add(MathF.Max(0f, 0.05f - world.Events.Elapsed), Pulse);
    }

    public static void PutBotsOn(SimWorld world, Func<PartyRole, Vector2?> spot)
    {
        if (world.Events.Elapsed > 0f) return;
        world.Events.Add(0f, () => world.Events.Add(0f, () =>
        {
            foreach (var role in Enum.GetValues<PartyRole>())
                if (world.Party.Get(role) is { } bot && world.Party.IsBotDriven(bot) && spot(role) is { } at)
                    bot.SetPosition(new Placement(new Vector3(at.X, 0f, at.Y), bot.Rotation));
        }));
    }

    private void Pulse()
    {
        var t = world.Events.Elapsed + origin;
        if (t >= Until) return;
        Array.Copy(seen, seenBefore, seen.Length);
        seenBeforeAt = seenAt;
        seenAt = t;
        foreach (var role in Enum.GetValues<PartyRole>())
            seen[(int)role] = Seat(role) is { } watched ? Flat(watched.Position) : null;
        if (!Frozen(t))
        {
            var moves = new Vector2?[8];
            foreach (var role in Enum.GetValues<PartyRole>())
            {
                if (Seat(role) is not { } member || desired(role, t) is not { } want) continue;
                var go = Route(role, t, want);
                var i = (int)role;
                if (StandsStill(role, member, t))
                {
                    sent[i] = null;
                    continue;
                }
                var stray = Vector2.Distance(Flat(world.Party.StratPosition(member)), go) > Straggle && t - sentAt[i] > StraggleWait;
                if (sent[i] is { } last && Vector2.Distance(last, go) <= (Exact(role, t) || escapes.ContainsKey(role) ? ExactResend : Resend) && !stray) continue;
                moves[i] = go;
                sent[i] = go;
                sentAt[i] = t;
            }
            if (moves.Any(m => m is not null)) ai.Move(0f, () => AiMove.Create(moves).NaturalOrder());
        }
        world.Events.Add(PulseEvery, Pulse);
    }

    private bool StandsStill(PartyRole role, SimCharacter member, float t)
    {
        if (world.Numbers is null) return false;
        var mayStop = StopsToCast(role, t) && Clear(role, Flat(world.Party.StratPosition(member)), t, [.. hazards(t)]);
        member.TimeToSpare = mayStop ? LongStop : 0f;
        return mayStop && member.StandsToCast;
    }

    public Vector2? Running(PartyRole role)
    {
        if (seen[(int)role] is not { } now || seenBefore[(int)role] is not { } before || seenAt <= seenBeforeAt) return null;
        var run = (now - before) / (seenAt - seenBeforeAt);
        return run.Length() >= RunningSpeed ? run : null;
    }

    public static float SegmentDistance(Vector2 a, Vector2 b, Vector2 p)
    {
        var ab = b - a;
        var length = ab.LengthSquared();
        if (length < 0.0001f) return Vector2.Distance(a, p);
        var along = Math.Clamp(Vector2.Dot(p - a, ab) / length, 0f, 1f);
        return Vector2.Distance(a + ab * along, p);
    }

    private bool Clear(PartyRole role, Vector2 p, float t, IReadOnlyList<Hazard> around)
        => p.Length() <= arenaReach && !around.Any(h => h.Concerns(role) && h.Covers(p)) && !Forbidden(role, p, t);

    private Vector2 Route(PartyRole role, float t, Vector2 want)
    {
        var around = hazards(t).ToList();
        if (LeavesBy(role, t, want) is { } done) around = [.. around.Where(h => h.Strikes is not { } strikes || strikes <= done)];
        if (world.Party.Get(role) is not { } member) return want;
        var from = Flat(world.Party.StratPosition(member));
        var to = Clear(role, want, t, around) ? want : Beside(role, t, from, want, around) ?? want;
        if (escapes.TryGetValue(role, out var kept) && (Vector2.Distance(from, kept) <= EscapeReached || !Clear(role, kept, t, around) || PathBlocked(role, t, from, kept, around))) escapes.Remove(role);
        if (!PathBlocked(role, t, from, to, around))
        {
            if (escapes.ContainsKey(role) && around.Any(h => h.Concerns(role) && h.Covers(from))) return kept;
            escapes.Remove(role);
            return to;
        }
        if (escapes.ContainsKey(role)) return kept;
        var escape = WayRound(role, t, from, to, around) ?? (Clear(role, from, t, around) ? from : Nearest(role, t, from, around, from) ?? Outwait(role, t, from, around) ?? WayRound(role, t, from, to, [.. around.Select(h => h.Squeezed)]) ?? Sooner(role, t, from, Nearest(role, t, from, around) ?? to, around));
        escapes[role] = escape;
        return escape;
    }

    private static Vector2 Sooner(PartyRole role, float t, Vector2 from, Vector2 to, IReadOnlyList<Hazard> around)
    {
        var mine = around.Where(h => h.Concerns(role)).ToList();
        var here = mine.Where(h => h.Covers(from)).Select(h => h.Strikes ?? t).DefaultIfEmpty(float.PositiveInfinity).Min();
        var length = Vector2.Distance(from, to);
        for (var d = 1f; d < length; d += 1f)
        {
            var (p, at) = (from + (to - from) * (d / length), t + d / AiManager.RunSpeed);
            if (mine.Any(h => h.Strikes is { } strikes && strikes < here && at >= strikes - LeaveMargin && at <= h.Over && h.Covers(p))) return from;
        }
        return to;
    }

    private Vector2? Beside(PartyRole role, float t, Vector2 from, Vector2 want, IReadOnlyList<Hazard> around)
    {
        if (Nearest(role, t, want, around) is not { } nearest) return null;
        var off = Vector2.Distance(nearest, want);
        if (sent[(int)role] is { } last && Vector2.Distance(last, want) <= off + KeepsWithin && Clear(role, last, t, around) && !PathBlocked(role, t, from, last, around)) return last;
        if (!PathBlocked(role, t, from, nearest, around)) return nearest;
        return Nearest(role, t, want, around, from) is { } open && Vector2.Distance(open, want) <= off + SidestepsWithin ? open : nearest;
    }

    private Vector2? WayRound(PartyRole role, float t, Vector2 from, Vector2 to, IReadOnlyList<Hazard> around)
    {
        var detour = Detour(role, t, from, to, around, DetourRadii) ?? Detour(role, t, from, to, around, OtherDetourRadii);
        var straight = t + Vector2.Distance(from, to) / AiManager.RunSpeed;
        if (detour is { } quick && quick.Arrives <= straight + LongWayRound) return quick.Spot;
        if (Winding(role, t, from, to, around) is { } winding && (detour is not { } slow || winding.Arrives < slow.Arrives)) return winding.Spot;
        return detour?.Spot;
    }

    private (Vector2 Spot, float Arrives)? Detour(PartyRole role, float t, Vector2 from, Vector2 to, IReadOnlyList<Hazard> around, IReadOnlyList<float> radii)
    {
        var mid = (from + to) / 2f;
        var clears = around.Where(h => h.Concerns(role) && h.Strikes is not null).Select(h => h.Over + ClearStep).ToList();
        float? Arrival(Vector2 w)
        {
            var reach = t + Vector2.Distance(from, w) / AiManager.RunSpeed;
            foreach (var leave in clears.Where(c => c > reach).Prepend(reach).Order())
                if (!PathBlocked(role, leave, w, to, around)) return leave + Vector2.Distance(w, to) / AiManager.RunSpeed;
            return null;
        }
        return radii.SelectMany(r => Enumerable.Range(0, 24).Select(i => mid + UcobSpots.Bearing(i * MathF.Tau / 24f) * r)).Prepend(from)
            .Where(w => (w == from || Vector2.Distance(from, w) > EscapeReached) && Clear(role, w, t, around) && !PathBlocked(role, t, from, w, around))
            .Select(w => (Spot: w, At: Arrival(w))).Where(c => c.At is not null)
            .OrderBy(c => c.At!.Value).ThenBy(c => Vector2.Distance(from, c.Spot) + Vector2.Distance(c.Spot, to))
            .Select(c => ((Vector2, float)?)(c.Spot, c.At!.Value)).FirstOrDefault();
    }

    private (Vector2 Spot, float Arrives)? Winding(PartyRole role, float t, Vector2 from, Vector2 to, IReadOnlyList<Hazard> around)
    {
        var mine = around.Where(h => h.Concerns(role)).ToList();
        var clears = mine.Where(h => h.Strikes is not null).Select(h => h.Over + ClearStep).Where(c => c > t).Order().ToList();
        bool Safe(Vector2 p, float since, float until)
            => !mine.Any(h => h.Covers(p) && (h.Strikes is not { } strikes || (strikes - h.Margin - PulseEvery < until && h.Over > since)));
        var across = (int)MathF.Ceiling(arenaReach / GridStep);
        var arrives = new Dictionary<(int X, int Y), float>();
        var cameFrom = new Dictionary<(int X, int Y), (int X, int Y)>();
        var queue = new PriorityQueue<(int X, int Y), float>();
        var start = (int.MaxValue, 0);
        Vector2 At((int X, int Y) cell) => cell == start ? from : new Vector2(cell.X, cell.Y) * GridStep;
        void Reach((int X, int Y) cell, (int X, int Y) via, float at)
        {
            if (arrives.TryGetValue(cell, out var known) && known <= at) return;
            arrives[cell] = at;
            cameFrom[cell] = via;
            queue.Enqueue(cell, at + Vector2.Distance(At(cell), to) / AiManager.RunSpeed);
        }
        arrives[start] = t;
        queue.Enqueue(start, t);
        var done = new HashSet<(int X, int Y)>();
        while (queue.TryDequeue(out var cell, out _))
        {
            if (!done.Add(cell)) continue;
            var here = At(cell);
            if (Vector2.Distance(here, to) <= GridStep)
            {
                var way = new List<(Vector2 Spot, float At)>();
                for (var back = cell; back != start; back = cameFrom[back]) way.Insert(0, (At(back), arrives[back]));
                bool EndsInOne(Vector2 w) => mine.Any(h => h.Covers(w) && (!h.Covers(from) || h.Depth is { } depth && depth(w) > depth(from) + DeeperSlack) && h.LiveAt(t + Vector2.Distance(from, w) / AiManager.RunSpeed));
                var step = way.Select(w => w.Spot).LastOrDefault(w => !EndsInOne(w) && !PathBlocked(role, t, from, w, around), from);
                var next = way.FirstOrDefault(w => Vector2.Distance(from, w.Spot) > EscapeReached, (Spot: step, At: float.PositiveInfinity));
                if (Vector2.Distance(from, step) <= EscapeReached && next.At - Vector2.Distance(from, next.Spot) / AiManager.RunSpeed <= t + PulseEvery) step = next.Spot;
                return (step, arrives[cell] + Vector2.Distance(here, to) / AiManager.RunSpeed);
            }
            var near = cell == start ? ((int)MathF.Round(from.X / GridStep), (int)MathF.Round(from.Y / GridStep)) : cell;
            for (var x = -1; x <= 1; x++)
                for (var y = -1; y <= 1; y++)
                {
                    var next = (near.Item1 + x, near.Item2 + y);
                    var spot = At(next);
                    if (next == cell || done.Contains(next) || Math.Abs(next.Item1) > across || spot.Length() > arenaReach || Forbidden(role, spot, t)) continue;
                    foreach (var leave in clears.Where(c => c > arrives[cell]).Prepend(arrives[cell]))
                    {
                        if (leave > arrives[cell] && !Safe(here, arrives[cell], leave)) break;
                        var at = leave + Vector2.Distance(here, spot) / AiManager.RunSpeed;
                        if (cell == start ? PathBlocked(role, leave, here, spot, around) || !Safe(spot, at, at) : !Safe(spot, leave, at)) continue;
                        Reach(next, cell, at);
                        break;
                    }
                }
        }
        return null;
    }

    private Vector2? Outwait(PartyRole role, float t, Vector2 from, IReadOnlyList<Hazard> around)
    {
        var standing = around.Where(h => h.Concerns(role) && h.Covers(from)).ToList();
        if (standing.Any(h => h.Strikes is null)) return null;
        var holds = standing.Count == 0 ? float.MaxValue : standing.Min(h => h.Strikes!.Value) - LeaveMargin;
        var leaves = around.Where(h => h.Concerns(role) && h.Strikes is not null).Select(h => h.Over + ClearStep)
            .Where(c => c > t && c < holds).Order().ToList();
        foreach (var leave in leaves)
            for (var r = 1f; r <= StepSearch; r += 1f)
                for (var i = 0; i < 24; i++)
                {
                    var p = from + UcobSpots.Bearing(i * MathF.Tau / 24f) * r;
                    if (Clear(role, p, t, around) && !PathBlocked(role, leave, from, p, around)) return from;
                }
        return null;
    }

    private Vector2? Nearest(PartyRole role, float t, Vector2 spot, IReadOnlyList<Hazard> around, Vector2? walkingFrom = null)
    {
        for (var r = 1f; r <= StepSearch; r += 1f)
            for (var i = 0; i < 24; i++)
            {
                var p = spot + UcobSpots.Bearing(i * MathF.Tau / 24f) * r;
                if (Clear(role, p, t, around) && (walkingFrom is not { } from || !PathBlocked(role, t, from, p, around))) return p;
            }
        return null;
    }

    private static bool PathBlocked(PartyRole role, float t, Vector2 from, Vector2 to, IReadOnlyList<Hazard> around)
    {
        var length = Vector2.Distance(from, to);
        foreach (var h in around.Where(h => h.Concerns(role)))
        {
            var leaving = h.Covers(from);
            for (var d = 1f; d < length; d += 1f)
            {
                var p = from + (to - from) * (d / length);
                if (!h.Covers(p))
                {
                    leaving = false;
                    continue;
                }
                if (!h.LiveAt(t + d / AiManager.RunSpeed)) continue;
                if (!leaving || h.Strikes is { } strikes && strikes > t && t + d / AiManager.RunSpeed >= strikes - MathF.Min(LeaveMargin, h.Margin)) return true;
                if (h.Depth is { } depth && depth(p) > depth(from) + DeeperSlack) return true;
            }
        }
        return false;
    }

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);
}

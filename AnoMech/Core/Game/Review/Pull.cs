using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.Game.Review;

// One seat at one moment: where it stood, and where the strat had it.
public readonly record struct SeatFrame(Vector2 At, float Facing, bool Alive, Vector2 Spot, float SpotFacing)
{
    public float Off => Vector2.Distance(At, Spot);

    // At a hit, for a player with a simulated ping: what it was decided by. The rest is their own screen.
    public JudgedSpot? Judged { get; init; }

    internal SeatFrame AsJudged => Judged is { } j ? this with { At = j.At, Facing = j.Facing, Spot = j.Spot, SpotFacing = j.SpotFacing } : this;
}

// Where the server had a player with a simulated ping as a hit was decided, and would have had them on
// the strat's own walk. OnScreen: where they were on their screen as it showed. Pending: what they had
// pressed against such a hit that didn't count yet, when it mattered.
public sealed record JudgedSpot(PartyRole Role, Vector2 At, float Facing, Vector2 Spot, float SpotFacing, float ShownAt, Vector2 OnScreen, IReadOnlyList<ushort> Pending)
{
    // A guest's comes after the hit was decided.
    public Vector2 OnScreen { get; internal set; } = OnScreen;
}

public sealed record PullFrame(float Time, SeatFrame?[] Seats);

// Somebody who isn't in the party, caught by a hit. Unlike a seat, its hitbox counts.
public sealed record PullNpc(uint BaseId, Vector2 At, float Hitbox);

// An action as it snapshot. Aimed: the seat it was cast at, or the one it came out of.
public sealed record PullHit(float Time, uint ActionId, AoeQuery? Area, PartyRole? Aimed, Vector2 Caster,
    IReadOnlyList<PartyRole> Hits, IReadOnlyList<PartyRole> Killed, IReadOnlyList<PullNpc> NpcHits)
{
    // Everyone with a simulated ping, as this was decided.
    public IReadOnlyList<JudgedSpot> Judged { get; init; } = [];

    public float Radius => Natives.Data.Action(ActionId)?.EffectRange ?? 0f;

    public Vector2 Centre => Area is { } area ? area.Source.Position2 : Caster;

    public bool Covers(Vector2 point) => Area?.SignedDistance(new Vector3(point.X, 0f, point.Y)) <= 0f;

    // The same area with its centre moved, or for a cone or a line its aim turned, to `point`.
    public bool CoversFrom(Vector2 point, PullNpc npc) => CoversFrom(point, npc.At, npc.Hitbox);

    public bool CoversFrom(Vector2 point, Vector2 target, float hitbox = 0f)
    {
        if (Area is not { } area) return false;
        var type = area.CastTypeOverride ?? Natives.Data.Action(ActionId)?.CastType;
        var source = type is CastType.Cone or CastType.Cone2 or CastType.Rectangle or CastType.Rectangle2 or CastType.Charge
            ? area.Source.Face(new Vector3(point.X, 0f, point.Y))
            : area.Source with { Position = new Vector3(point.X, area.Source.Position.Y, point.Y) };
        return area.From(source).SignedDistance(new Vector3(target.X, 0f, target.Y)) <= hitbox;
    }
}

public sealed record PullDeath(float Time, PartyRole Role, string Cause, uint? ActionId, ushort? StatusId);

public sealed record PullFailure(float Time, string Reason);

public enum MitSlip { NotPressed, RanOut, Recharging }

// A button of the mit plan that wasn't up on a hit. Through: what it would have let through. After: what they
// last saw land when it was time for it.
public sealed record PullMitSlip(PartyRole Seat, string Button, uint ActionId, MitSlip Slip, bool Required, float Through, bool Shield)
{
    public string? UsedFor { get; init; }
    public string? After { get; init; }
}

// Usual: it hit them as hard as it always does. The rest: whether the plan's missing buttons, or full HP, would have kept them alive.
public sealed record PullHp(PartyRole Role, uint Hp, uint Shield, uint Max, uint Took, bool Usual, bool PlanSaves, bool FullHpSaves);

// A hit that took someone's last HP, or came without what a strict plan needs.
public sealed record PullMit(float Time, uint ActionId, string Hit, bool Strict, IReadOnlyList<PullMitSlip> Slips, IReadOnlyList<PullHp> Fell)
{
    public string? After { get; init; }
}

public sealed record PullStatus(float Time, PartyRole Role, ushort StatusId, int Stacks);

public sealed record PullSeat(PartyRole Role, string? Name);

// Everything a review needs to know about one run (PullRecorder).
public sealed class Pull
{
    public Guid Id { get; } = Guid.NewGuid();
    public List<PullFrame> Frames { get; } = [];
    public List<PullHit> Hits { get; } = [];
    public List<PullDeath> Deaths { get; } = [];
    public List<PullFailure> Failures { get; } = [];
    public List<PullStatus> Statuses { get; } = [];
    public List<PullMit> Mits { get; } = [];
    public PullSeat?[] Seats { get; internal set; } = new PullSeat?[8];
    public bool GodMode { get; internal set; }
    public float End => Frames.Count > 0 ? Frames[^1].Time : 0f;

    // Between the frames around `time`; across a jump (a rewind, a teleport), the nearer one.
    public SeatFrame At(PartyRole role, float time)
    {
        var next = FirstFrameAfter(time);
        if (next >= Frames.Count) next = Frames.Count - 1;
        if (next < 0) return default;
        var b = Frames[next].Seats[(int)role] ?? default;
        if (next == 0) return b;
        var from = Frames[next - 1];
        var a = from.Seats[(int)role] ?? default;
        if (a.Judged is not null && time - from.Time < SameMoment) return a.AsJudged;
        if (b.Judged is not null && Frames[next].Time - time < SameMoment) return b.AsJudged;
        var span = Frames[next].Time - from.Time;
        return Between(a, b, span > 0f ? Math.Clamp((time - from.Time) / span, 0f, 1f) : 1f);
    }

    internal static SeatFrame Between(SeatFrame a, SeatFrame b, float k)
        => new(Between(a.At, b.At, k), k > 0.5f ? b.Facing : a.Facing, k < 1f ? a.Alive : b.Alive,
            Between(a.Spot, b.Spot, k), k > 0.5f ? b.SpotFacing : a.SpotFacing);

    private const float Jump = 3f;
    // A mechanic's own time for a hit comes up to a frame before the hit.
    private const float SameMoment = 0.02f;

    private static Vector2 Between(Vector2 a, Vector2 b, float k)
        => Vector2.Distance(a, b) > Jump ? (k > 0.5f ? b : a) : Vector2.Lerp(a, b, k);

    private int FirstFrameAfter(float time)
    {
        int low = 0, high = Frames.Count;
        while (low < high)
        {
            var mid = (low + high) / 2;
            if (Frames[mid].Time > time) high = mid;
            else low = mid + 1;
        }
        return low;
    }

    public SeatFrame?[] SeatsAt(float time)
        => Enum.GetValues<PartyRole>().Select(role => Seats[(int)role] is null ? (SeatFrame?)null : At(role, time)).ToArray();

    // Where this clock's zero is on the run's own.
    public float Zero { get; init; }

    // What happened between the two, on a clock that starts at `zero`.
    public Pull Stretch(float from, float until, float zero)
    {
        bool Within(float time) => time >= from && time < until;
        var stretch = new Pull { Seats = Seats, GodMode = GodMode, Zero = Zero + zero };
        stretch.Frames.AddRange(Frames.Where(f => Within(f.Time)).Select(f => f with { Time = f.Time - zero }));
        stretch.Hits.AddRange(Hits.Where(h => Within(h.Time)).Select(h => h with { Time = h.Time - zero, Judged = h.Judged.Select(j => j with { ShownAt = j.ShownAt - zero }).ToList() }));
        stretch.Deaths.AddRange(Deaths.Where(d => Within(d.Time)).Select(d => d with { Time = d.Time - zero }));
        stretch.Failures.AddRange(Failures.Where(f => Within(f.Time)).Select(f => f with { Time = f.Time - zero }));
        stretch.Mits.AddRange(Mits.Where(m => Within(m.Time)).Select(m => m with { Time = m.Time - zero }));
        stretch.Statuses.AddRange(Statuses.Where(s => Within(s.Time)).Select(s => s with { Time = s.Time - zero }));
        return stretch;
    }

    public IEnumerable<PullHit> HitsOf(params uint[] actionIds) => Hits.Where(h => actionIds.Contains(h.ActionId));

    // 0 while not held; a status that doesn't stack counts as one.
    public int Stacks(PartyRole role, ushort statusId, float time)
        => Statuses.LastOrDefault(s => s.Role == role && s.StatusId == statusId && s.Time <= time)?.Stacks ?? 0;

    public bool Dead(PartyRole role, float time) => !GodMode && Deaths.Any(d => d.Role == role && d.Time <= time);
}

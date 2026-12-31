using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using AnoMech.Core.Game.Party;

namespace AnoMech.Core.Game.Review;

// What the replay window shows of one run, and all a peer is sent of it. Texts are Voice templates.
public sealed record PullReview
{
    // The pull's: a later review of the same one takes its place.
    public Guid Id { get; init; }
    public required string Scenario { get; init; }
    public required string Strat { get; init; }
    public required float Length { get; init; }
    public bool GodMode { get; init; }
    public IReadOnlyList<PullSeat?> Seats { get; init; } = [];
    // Clockwise from true north, for a mechanic with a north of its own.
    public float North { get; init; }
    public string? NorthName { get; init; }
    public float ArenaRadius { get; init; }
    // Empty for a round arena.
    public IReadOnlyList<ReviewFloor> Floors { get; init; } = [];
    public IReadOnlyList<ReviewWaymark> Waymarks { get; init; } = [];
    public IReadOnlyList<ReviewStep> Steps { get; init; } = [];
    // By seat.
    public IReadOnlyList<IReadOnlyList<ReviewFact>> Facts { get; init; } = [];
    public IReadOnlyList<Mistake> Mistakes { get; init; } = [];
    public IReadOnlyList<ReviewName> Names { get; init; } = [];
    public IReadOnlyList<PullDeath> Deaths { get; init; } = [];
    public IReadOnlyList<MapMark> Marks { get; init; } = [];
    public required PullTrack Track { get; init; }

    [JsonIgnore] public bool Wiped => !GodMode && Deaths.Count > 0;

    public ReviewFloor? FloorAt(float time)
    {
        ReviewFloor? floor = null;
        foreach (var next in Floors)
            if (floor is null || next.From <= time) floor = next;
        return floor is { Round: false } ? floor : null;
    }

    // The last step begun by `time`; the first one before any has.
    public int StepAt(float time)
    {
        var step = 0;
        for (var i = 0; i < Steps.Count; i++)
            if (Steps[i].Time <= time + 0.05f) step = i;
        return step;
    }
}

// A rectangle the floor is from then on, or round again where it has no size.
public sealed record ReviewFloor(float From, float HalfWidth, float HalfDepth)
{
    [JsonIgnore] public bool Round => HalfWidth <= 0f || HalfDepth <= 0f;
}

public sealed record ReviewWaymark(WaymarkSlot Slot, float X, float Z);

public sealed record ReviewFact(string Label, string Text);

// Results: how it went for each seat.
public sealed record ReviewStep(string Name, float Time, string What, IReadOnlyList<string> Results);

// Time: when it was decided, often long before anyone died. By is empty when nobody was off their spot.
public sealed record Mistake(float Time, int Step, IReadOnlyList<PartyRole> By, string What, string How, IReadOnlyList<Fix> Fixes)
{
    public IReadOnlyList<PullDeath> Deaths { get; init; } = [];

    // False for one no analysis covers: What only says what hit whom.
    public bool Explained { get; init; } = true;
}

// Instead: the whole movement the mistake was in, and what to go on at each point of it. Why: how to work it out in another pattern.
public sealed record Fix(PartyRole Role, string Instead, string Why, Spot Where)
{
    // For several small moves in a row, which words alone don't get across.
    public IReadOnlyList<Picture> Pictures { get; init; } = [];
}

// A small map of one moment, Across yalms wide, with whoever the fix is for at At. The marks' times mean nothing here.
public sealed record Picture(string Title, string Caption, Spot At, Spot Middle, float Across, IReadOnlyList<MapMark> Marks);

// A word only this mechanic uses, and what it is. The window marks it wherever a text says it. `Also`: what else the texts call it.
public sealed record ReviewName(string Name, string Meaning, IReadOnlyList<string> Also);

// A point on the map, or wherever that seat is.
public readonly record struct Spot(float X, float Z, PartyRole? On = null)
{
    [JsonIgnore] public Vector2 At => new(X, Z);

    public static implicit operator Spot(Vector2 at) => new(at.X, at.Y);
    public static implicit operator Spot(Vector3 at) => new(at.X, at.Z);
    public static implicit operator Spot(PartyRole role) => new(0f, 0f, role);
}

public enum MarkKind
{
    // Size: radius.
    Circle,
    // Size: outer radius. Inner: inner radius.
    Ring,
    // Angle: facing. Width: half its angle. Size: length.
    Cone,
    // At: the middle of its back edge. Angle: facing. Size: length. Width: width.
    Rect,
    // At to To; red while shorter than Width.
    Line,
    Arrow,
    // An arc around At at radius Size from bearing Angle, turning by Width.
    Turn,
    Diamond,
    // A badge beside a seat's dot.
    Tag,
    Text,
    // Size: half its width.
    Cross,
    // A circle whose label is beside it, not on it. Size: radius.
    Server,
}

// Something drawn on the map from From until Until. Angles in the game's convention: 0 is +Z.
public sealed record MapMark(MarkKind Kind, float From, float Until, Spot At, uint Color)
{
    public Spot To { get; init; }
    public float Size { get; init; }
    public float Inner { get; init; }
    public float Angle { get; init; }
    public float Width { get; init; }
    public string? Label { get; init; }
    public bool Filled { get; init; }
}

// Every seat 10 times a second, packed: 10 bytes a seat a frame.
public sealed class PullTrack
{
    private const float PerYalm = 200f;
    private const int SeatBytes = 10;

    private readonly byte[] frames;
    private readonly float[] times;

    public string Frames => Convert.ToBase64String(frames);
    public string Times => Convert.ToBase64String(System.Runtime.InteropServices.MemoryMarshal.AsBytes(times.AsSpan()));

    [JsonConstructor]
    public PullTrack(string frames, string times)
    {
        this.frames = Convert.FromBase64String(frames);
        var raw = Convert.FromBase64String(times);
        this.times = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(raw).ToArray();
        if (this.frames.Length != this.times.Length * 8 * SeatBytes) throw new JsonException("track lengths disagree");
    }

    public PullTrack(Pull pull)
    {
        times = new float[pull.Frames.Count];
        frames = new byte[pull.Frames.Count * 8 * SeatBytes];
        for (var i = 0; i < pull.Frames.Count; i++)
        {
            times[i] = pull.Frames[i].Time;
            for (var seat = 0; seat < 8; seat++)
                if (pull.Frames[i].Seats[seat] is { } frame) Pack(frame, frames.AsSpan((i * 8 + seat) * SeatBytes, SeatBytes));
        }
    }

    [JsonIgnore] public int FrameCount => times.Length;
    [JsonIgnore] public float End => times.Length > 0 ? times[^1] : 0f;

    private static void Pack(SeatFrame seat, Span<byte> to)
    {
        BitConverter.TryWriteBytes(to, Fixed(seat.At.X));
        BitConverter.TryWriteBytes(to[2..], Fixed(seat.At.Y));
        BitConverter.TryWriteBytes(to[4..], Fixed(seat.Spot.X));
        BitConverter.TryWriteBytes(to[6..], Fixed(seat.Spot.Y));
        to[8] = (byte)(int)MathF.Round(seat.Facing / MathF.Tau * 256f);
        to[9] = (byte)(seat.Alive ? 1 : 0);
    }

    private static short Fixed(float yalms) => (short)Math.Clamp(yalms * PerYalm, short.MinValue, short.MaxValue);

    // SpotFacing isn't kept.
    public SeatFrame At(PartyRole role, float time)
    {
        if (times.Length == 0) return default;
        var next = Array.BinarySearch(times, time);
        if (next < 0) next = ~next;
        next = Math.Clamp(next, 0, times.Length - 1);
        var b = Read(next, role);
        if (next == 0) return b;
        var a = Read(next - 1, role);
        var span = times[next] - times[next - 1];
        return Pull.Between(a, b, span > 0f ? Math.Clamp((time - times[next - 1]) / span, 0f, 1f) : 1f);
    }

    private SeatFrame Read(int frame, PartyRole role)
    {
        var from = frames.AsSpan((frame * 8 + (int)role) * SeatBytes, SeatBytes);
        return new SeatFrame(Point(from), from[8] / 256f * MathF.Tau, from[9] != 0, Point(from[4..]), 0f);
    }

    private static Vector2 Point(ReadOnlySpan<byte> from)
        => new(BitConverter.ToInt16(from) / PerYalm, BitConverter.ToInt16(from[2..]) / PerYalm);
}

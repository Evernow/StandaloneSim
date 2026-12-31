using System;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

// How the bots move through one part of the fight. One is made for each run, on every client that walks bots.
// Times are the part's phase's, as in its script; spots are from the centre, x east and z south.
internal abstract class M12sWalks
{
    protected M12sState State { get; private set; } = null!;
    protected SimWorld World { get; private set; } = null!;
    protected M12sPart Part { get; private set; }
    protected M12sTankHands Tanks { get; private set; } = null!;

    protected Rolls<M12sRolls> Rolls => State.Rolls;
    protected M12sObjects Objects => State.Objects;
    protected SimEnemy? Boss => State.Boss;
    protected float Now => State.PhaseTime(World.Events.Elapsed);

    internal void Begin(M12sState state, SimWorld world, M12sPart part, M12sTankHands tanks) => (State, World, Part, Tanks) = (state, world, part, tanks);

    // At a moment of the phase, for a button to press; not in a run that starts later.
    protected void At(float time, Action action)
    {
        if (State.OnTheRunClock(time) is >= 0f and var at) World.Events.Add(at, action);
    }

    // Before any seat's walk, for what they all go by.
    public virtual void Prepare(Rng pace) { }

    public abstract void LayOut(SeatWalk walk, PartyRole role, Rng pace);

    public virtual void Tick() { }

    // Which way a bot looks that stands still; null: at the boss.
    public virtual float? Faces(PartyRole role) => null;

    protected static Vector3 Spot(float x, float z) => new(x, 0f, z);

    // Clockwise from north, in degrees.
    protected static Vector3 At(float degrees, float away, float toTheRight = 0f)
    {
        var (sin, cos) = MathF.SinCos(float.DegreesToRadians(degrees));
        return new Vector3(sin, 0f, -cos) * away + new Vector3(cos, 0f, sin) * toTheRight;
    }

    // One time out of a measured spread, given as the share of players who had gone by each.
    protected static float Drawn(Rng noise, (float Share, float Seconds)[] times)
    {
        var share = noise.NextSingle();
        var next = Math.Max(1, Array.FindIndex(times, t => t.Share >= share));
        var (before, after) = (times[next - 1], times[next]);
        return float.Lerp(before.Seconds, after.Seconds, (share - before.Share) / (after.Share - before.Share));
    }

    protected SimCharacter? Seat(PartyRole role) => World.Party.Get(role);
}

internal static class M12sSeats
{
    public static bool IsMelee(this PartyRole role) => role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB;
    public static bool IsHealer(this PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer;
    // West or north of its pair wherever a pair splits: main tank, regen healer, first melee, physical ranged.
    public static bool IsFirstOfItsPair(this PartyRole role) => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;
    // The two tanks, healers, melees and ranged.
    public static PartyRole Partner(this PartyRole role) => (PartyRole)((int)role ^ 1);
}

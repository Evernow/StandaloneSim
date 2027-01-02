using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Ucob;

public enum TankWay
{
    MainTank,
    OffTank,
    Together,
}

// A stretch of a phase whose tankbusters groups take in more than one way. Its tank has the boss from
// `From` on; the pick stops mattering at `Until`.
public sealed record TankStretch(string Label, float From = float.MinValue, float Until = float.MaxValue)
{
    private static readonly IReadOnlyList<TankWay> EitherTank = [TankWay.MainTank, TankWay.OffTank];
    private static readonly IReadOnlyList<TankWay> AloneOrShared = [TankWay.Together, TankWay.MainTank, TankWay.OffTank];

    // Both tanks share it, or one takes it alone and invulnerable.
    public bool Invulnerable { get; init; }
    // What follows a tank's name where they take it.
    public string Takes { get; init; } = "takes it";

    public IReadOnlyList<TankWay> Ways => Invulnerable ? AloneOrShared : EitherTank;

    public string Name(TankWay way) => way == TankWay.Together ? "Both tanks share it" : $"{(way == TankWay.MainTank ? "MT" : "OT")} {(Invulnerable ? "invulns" : Takes)}";

    public bool IsPlayedIn((float From, float Until) run) => From < run.Until && Until > run.From;
}

// What one of two seats does for everyone: `Usual`, unless the host picks the other. `At` is when, for a
// phase a run can start part way into.
public sealed record UcobDuty(string Label, PartyRole Usual, PartyRole Other, params float[] At)
{
    public IReadOnlyList<PartyRole> Seats => [Usual, Other];

    public PartyRole Seat(UcobTankPicks picked) => picked.Duty is { } seat && Seats.Contains(seat) ? seat : Usual;

    public bool IsPlayedIn((float From, float Until) run) => At.Length == 0 || At.Any(at => at >= run.From && at < run.Until);
}

// How the bot tanks play a phase: one way for each of its stretches, and who has its UcobDuty.
public sealed record UcobTanks(IReadOnlyList<TankStretch> Stretches, IReadOnlyList<TankWay> Ways, PartyRole? Duty = null)
{
    public static readonly (float From, float Until) WholePhase = (float.MinValue, float.MaxValue);

    public static bool IsTank(PartyRole role) => role is PartyRole.MainTank or PartyRole.OffTank;

    public static PartyRole Other(PartyRole tank) => tank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;

    // Whose turn it is at `t`. Sharing one leaves the boss on whoever has it.
    public PartyRole Holder(float t)
    {
        var holder = PartyRole.MainTank;
        for (var i = 0; i < Ways.Count; i++)
            if ((i == 0 || t >= Stretches[i].From) && Ways[i] != TankWay.Together) holder = Ways[i] == TankWay.MainTank ? PartyRole.MainTank : PartyRole.OffTank;
        return holder;
    }

    // The picks, with the strat's usual way wherever there is none or the earlier ones rule it out.
    public static UcobTanks Of(UcobTankPicks picked, IReadOnlyList<TankStretch> stretches, IReadOnlyList<TankWay> usual, (float From, float Until)? part = null, UcobDuty? duty = null)
    {
        var run = part ?? WholePhase;
        var ways = new List<TankWay>();
        for (var i = 0; i < stretches.Count; i++)
            ways.Add(picked[i] is { } wanted && stretches[i].Ways.Contains(wanted) && IsPossible(stretches, ways, wanted, run) ? wanted : Usual(stretches, usual, ways, run));
        return new UcobTanks(stretches, ways, duty?.Seat(picked));
    }

    // For the stretch after `before`.
    public static TankWay Usual(IReadOnlyList<TankStretch> stretches, IReadOnlyList<TankWay> usual, IReadOnlyList<TankWay> before, (float From, float Until) run)
        => usual[before.Count] is var way && IsPossible(stretches, before, way, run) ? way : stretches[before.Count].Ways.First(other => IsPossible(stretches, before, other, run));

    // No tank is invulnerable twice in one phase.
    public static bool IsPossible(IReadOnlyList<TankStretch> stretches, IReadOnlyList<TankWay> before, TankWay way, (float From, float Until) run)
        => way == TankWay.Together || !stretches[before.Count].Invulnerable || !before.Where((_, i) => stretches[i].Invulnerable && stretches[i].IsPlayedIn(run)).Contains(way);

    public int[] ToWire() => [.. Ways.Select(way => (int)way), .. Duty is { } seat ? new[] { (int)seat } : []];

    public static UcobTanks? FromWire(IReadOnlyList<TankStretch> stretches, int[]? sent, UcobDuty? duty = null)
    {
        if (sent is null || sent.Length != stretches.Count + (duty is null ? 0 : 1)) return null;
        var ways = sent.Take(stretches.Count).Select(way => (TankWay)way).ToList();
        PartyRole? seat = duty is null ? null : (PartyRole)sent[^1];
        return ways.Select((way, i) => stretches[i].Ways.Contains(way)).All(known => known) && (seat is null || duty!.Seats.Contains(seat.Value)) ? new UcobTanks(stretches, ways, seat) : null;
    }
}

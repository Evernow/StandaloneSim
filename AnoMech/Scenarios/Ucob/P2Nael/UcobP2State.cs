using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P2Nael;

public sealed record P2Dragon(DragonKind Kind, int Slot)
{
    public const float Radius = 24f;

    // Clockwise from north, the slots 45° apart.
    public float Bearing => Slot * MathF.PI / 4f;

    public Vector2 Spot => new(MathF.Sin(Bearing) * Radius, -MathF.Cos(Bearing) * Radius);
}

// One of Nael's moves: when it lands and which quote's draw picks its target.
public sealed record P2Move(NaelMove Move, float At, int Index);

// One run's draws, shared by the scenario and the strats.
public sealed class UcobP2State
{
    public P2Start Start { get; }
    public Rolls<UcobP2Rolls> Rolls { get; }
    public float Origin { get; }
    public bool KeepsGoing { get; }
    public float EndsAt { get; }
    public PartyRole? ThirdHealer { get; }
    public IReadOnlyList<P2Quote> Quotes { get; }
    public P2Quote DivebombQuote { get; }
    public IReadOnlyList<P2Move> Moves { get; }
    // Clockwise from north.
    public IReadOnlyList<P2Dragon> Dragons { get; }

    // The tank the strat has take the first Dalamud Dive.
    public UcobTanks Tanks { get; }

    public UcobP2State(P2Start start, bool keepsGoing, Rolls<UcobP2Rolls> rolls, PartyRole? thirdHealer, UcobTanks tanks)
    {
        Start = start;
        Tanks = tanks;
        Rolls = rolls;
        ThirdHealer = thirdHealer;
        Origin = P2Timeline.OriginOf(start);
        KeepsGoing = keepsGoing;
        EndsAt = P2Timeline.EndOf(start, keepsGoing);
        Quotes = [rolls.Get(UcobP2Rolls.FirstQuote), rolls.Get(UcobP2Rolls.SecondQuote), rolls.Get(UcobP2Rolls.ThirdQuote)];
        DivebombQuote = rolls.Get(UcobP2Rolls.DivebombQuote);
        var slots = UcobP2Rolls.DragonSlots[rolls.Get(UcobP2Rolls.Slots)];
        var kinds = UcobP2Rolls.DragonOrders[rolls.Get(UcobP2Rolls.Kinds)];
        Dragons = [.. slots.Select((slot, i) => new P2Dragon(kinds[i], slot))];
        Moves = BuildMoves();
    }

    public float At(float fightTime) => fightTime - Origin;

    // Whether a fight time is part of the run.
    public bool Plays(float fightTime) => At(fightTime) >= 0f && fightTime < EndsAt;

    // The other tank provokes as each Ravensbeak lands.
    public PartyRole HolderAt(float t)
    {
        var swaps = P2Timeline.Ravensbeaks.Count(r => t >= r + P2Timeline.RavensbeakLandsAfterCastPlusSwap);
        return swaps % 2 == 0 ? Tanks.Holder(t) : UcobTanks.Other(Tanks.Holder(t));
    }

    public IReadOnlyList<P2Quote> LoopQuotes => [Rolls.Get(UcobP2Rolls.FifthQuote), Rolls.Get(UcobP2Rolls.SixthQuote)];

    private List<P2Move> BuildMoves()
    {
        var moves = new List<P2Move>();
        var beams = 0;
        var ravens = 0;
        void Add(NaelMove move, float at)
        {
            var index = move == NaelMove.ThermionicBeam ? beams++ : move == NaelMove.RavenDive ? ravens++ : 0;
            moves.Add(new P2Move(move, at, index));
        }
        for (var q = 0; q < Quotes.Count; q++)
        {
            Add(Quotes[q].First, P2Timeline.QuoteMoves[q][0]);
            Add(Quotes[q].Second, P2Timeline.QuoteMoves[q][1]);
        }
        Add(DivebombQuote.First, P2Timeline.DivebombQuoteFirstMove);
        Add(DivebombQuote.Second, P2Timeline.DivebombQuoteSecondMove(DivebombQuote));
        for (var q = 0; q < LoopQuotes.Count; q++)
        {
            Add(LoopQuotes[q].First, P2Timeline.LoopQuoteMoves[q][0]);
            Add(LoopQuotes[q].Second, P2Timeline.LoopQuoteMoves[q][1]);
        }
        return moves;
    }

    // The quote whose moves come next after `fightTime`, and when it is yelled.
    public IEnumerable<(P2Quote Quote, float Yell)> Yells()
    {
        for (var q = 0; q < Quotes.Count; q++) yield return (Quotes[q], P2Timeline.QuoteMoves[q][0] - P2Timeline.YellBeforeMove);
        yield return (DivebombQuote, P2Timeline.DivebombQuote);
        for (var q = 0; q < LoopQuotes.Count; q++) yield return (LoopQuotes[q], P2Timeline.LoopQuoteMoves[q][0] - P2Timeline.YellBeforeMove);
    }

    public PartyRole IceTarget(int iceball) => Rolls.Get(UcobP2Rolls.IceOrder)[P2Timeline.IceballOrderIndex(iceball)];

    public PartyRole FireTarget(int fireball) => Rolls.Get(UcobP2Rolls.FireOrder)[fireball];

    // The second Fireball is its target's alone. The others are for everyone who isn't still burning, but
    // whoever has Chain Lightning's Thunderstruck on them stays away unless they need the fire.
    public const int AloneFire = 1;

    // What the dragons' fire and ice have left on everyone by `fightTime`, and when it runs out.
    public IReadOnlyDictionary<PartyRole, (bool Burning, float Until)> Scars(float fightTime)
    {
        var scars = new Dictionary<PartyRole, (bool Burning, float Until)>();
        var hits = P2Timeline.Fireballs.Select((at, i) => (At: at, Burns: true, Index: i)).Concat(P2Timeline.Iceballs.Select((at, i) => (At: at, Burns: false, Index: i)));
        foreach (var (at, burns, index) in hits.Where(hit => hit.At < fightTime).OrderBy(hit => hit.At))
        {
            foreach (var over in scars.Where(scar => scar.Value.Until <= at).Select(scar => scar.Key).ToList()) scars.Remove(over);
            var taken = !burns ? [IceTarget(index)] : index == AloneFire ? [FireTarget(index)]
                : UcobP2Rolls.Everyone.Where(r => r == FireTarget(index) || (scars.TryGetValue(r, out var scar) ? !scar.Burning : !IsThunderstruck(r, at))).ToList();
            var lands = at + (burns ? UcobActions.NaelFireball : UcobActions.Iceball).Timing.ImpactDelay;
            foreach (var role in taken)
                if (!scars.Remove(role)) scars[role] = (burns, lands + UcobActions.ScarSeconds);
        }
        return scars.Where(scar => scar.Value.Until > fightTime).ToDictionary();
    }

    public IReadOnlyList<PartyRole> Thunderstruck(int chain)
        => [.. UcobP2Rolls.Pairs[Rolls.Get(UcobP2Rolls.Thunders)[chain]].Select(i => UcobP2Rolls.Everyone[i])];

    private bool IsThunderstruck(PartyRole role, float fightTime)
        => P2Timeline.ChainLightnings.Select((at, chain) => (At: at, Chain: chain)).Any(chain =>
            fightTime >= chain.At + P2Timeline.ThunderstruckAfterChain && fightTime < chain.At + P2Timeline.SplashAfterChain && Thunderstruck(chain.Chain).Contains(role));

    // Shortest Doom first.
    public IReadOnlyList<PartyRole> Doomed(int deathstorm)
        => [.. UcobP2Rolls.Triple(Rolls.Get(UcobP2Rolls.Dooms)[deathstorm], 8).Take(P2Timeline.DoomSeconds[deathstorm].Length).Select(i => UcobP2Rolls.Everyone[i])];

    public PartyRole WingsTarget(int deathstorm, int wings)
        => UcobP2Rolls.Everyone[Rolls.Get(UcobP2Rolls.Wings)[P2Timeline.Wings.Take(deathstorm).Sum(w => w.Length) + wings]];

    public IReadOnlyList<PartyRole> MeteorTargets(int stream)
    {
        var first = UcobP2Rolls.Fours[Rolls.Get(UcobP2Rolls.Meteors)];
        return [.. Enumerable.Range(0, 8).Where(i => first.Contains(i) == (stream == 0)).Select(i => UcobP2Rolls.Everyone[i])];
    }

    public IReadOnlyList<PartyRole> LateMeteorTargets => [.. UcobP2Rolls.Fours[Rolls.Get(UcobP2Rolls.LateMeteors)].Select(i => UcobP2Rolls.Everyone[i])];

    public PartyRole RavenDiveTarget(int dive, PartyRole naelTank) => UcobP2Rolls.Everyone.Where(r => r != naelTank).ElementAt(Rolls.Get(UcobP2Rolls.RavenDives)[dive]);

    public PartyRole BeamTarget(int beam) => UcobP2Rolls.Everyone[Rolls.Get(UcobP2Rolls.Beams)[beam]];

    // The three divebomb marks in order, never on the tank Nael is on.
    public IReadOnlyList<PartyRole> Marks(PartyRole naelTank)
    {
        var seats = UcobP2Rolls.Everyone.Where(r => r != naelTank).ToList();
        return [.. UcobP2Rolls.Triple(Rolls.Get(UcobP2Rolls.Marks), 7).Select(i => seats[i])];
    }

    // Clockwise from north: the first two dive the first mark, the third the second, the last two the third.
    public IReadOnlyList<P2Dragon> Wave(int wave) => wave switch
    {
        0 => [Dragons[0], Dragons[1]],
        1 => [Dragons[2]],
        _ => [Dragons[3], Dragons[4]],
    };
}

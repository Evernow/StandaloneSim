using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P4Adds;

// One run's draws, shared by the scenario and the strats.
public sealed class UcobP4State
{
    public P4Start Start { get; }
    public Rolls<UcobP4Rolls> Rolls { get; }
    public float Origin { get; }
    public bool KeepsGoing { get; }
    public float EndsAt { get; }
    public PartyRole? ThirdHealer { get; }
    public UcobTanks Tanks { get; }

    // One of each opener, by loop.
    public IReadOnlyList<P4Quote> Quotes { get; }
    public float TwintaniaFalls { get; }
    public float NaelFalls => P4Timeline.NaelFalls;

    public UcobP4State(P4Start start, bool keepsGoing, Rolls<UcobP4Rolls> rolls, PartyRole? thirdHealer, UcobTanks tanks)
    {
        Start = start;
        Rolls = rolls;
        ThirdHealer = thirdHealer;
        Tanks = tanks;
        Origin = P4Timeline.OriginOf(start);
        KeepsGoing = keepsGoing;
        var first = rolls.Get(UcobP4Rolls.FirstQuote);
        Quotes = [first, P4Quote.All.Where(q => q.StartsIn != first.StartsIn).ElementAt(rolls.Get(UcobP4Rolls.SecondQuote))];
        var apart = rolls.Get(UcobP4Rolls.FallsApart) / 10f;
        TwintaniaFalls = NaelFalls + (rolls.Get(UcobP4Rolls.FirstToFall) == P4Add.Twintania ? -apart : apart);
        EndsAt = P4Timeline.EndOf(start, keepsGoing, MathF.Max(TwintaniaFalls, NaelFalls));
    }

    public float At(float fightTime) => fightTime - Origin;

    // Whether a fight time is part of the run.
    public bool Plays(float fightTime) => At(fightTime) >= 0f && fightTime < EndsAt;

    public bool IsHealer(PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer || role == ThirdHealer;

    public bool IsDps(PartyRole role) => !UcobTanks.IsTank(role) && !IsHealer(role);

    public PartyRole TwintaniaHolder(float t) => P4Timeline.SwapsBy(t) % 2 == 0 ? Tanks.Holder(t) : UcobTanks.Other(Tanks.Holder(t));

    public PartyRole NaelHolder(float t) => UcobTanks.Other(TwintaniaHolder(t));

    public IReadOnlyList<PartyRole> Hatches(int generate) => [.. Rolls.Get(UcobP4Rolls.Generates[generate]).Where(IsDps).Take(P4Timeline.OrbsPerGenerate)];

    public IReadOnlyList<PartyRole> UnderTwisters(int cast) => [.. Rolls.Get(UcobP4Rolls.Twisters[cast]).Take(P4Timeline.TwistersPerCast)];

    // Raven Dive falls on anyone but the tank holding her.
    public IReadOnlyList<PartyRole> RavenDiveOrder(int quote) => Rolls.Get(UcobP4Rolls.RavenDives[quote]);

    public IReadOnlyList<PartyRole> BeamOrder(int quote) => Rolls.Get(UcobP4Rolls.Beams[quote]);
}

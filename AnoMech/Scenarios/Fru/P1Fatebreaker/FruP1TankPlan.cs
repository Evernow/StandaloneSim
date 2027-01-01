using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// What the tank who has him does about a Powder Mark Trail.
public enum P1Trail
{
    InvulnerableAndKeepsHim,
    MitigatedThenSwap,
    InvulnerableThenSwap,
}

public enum P1SecondMark
{
    Apart,
    Together,
}

// How the bot tanks share the phase.
public sealed record FruP1TankPlan(P1Trail First, P1Trail Second, bool TogetherForTheSecondMark)
{
    // From one Powder Mark Trail to the next.
    public PartyRole HasHimBetween => HasHimAfter(First);
    public static PartyRole HasHimAfter(P1Trail first) => first == P1Trail.InvulnerableAndKeepsHim ? MainTank : OffTank;

    // Who has him for each of them, and how.
    public IReadOnlyList<TankHit> Trails(IReadOnlyList<KnownHit> known)
        => known.Where(h => h.ActionId == FruConstants.ActionId.PowderMarkTrail).OrderBy(h => h.At).Select((hit, i) => new TankHit(hit.ActionId, hit.At, i == 0 ? MainTank : HasHimBetween, (i == 0 ? First : Second) == P1Trail.MitigatedThenSwap ? Everything : null)).ToList();

    private static readonly MitButton[] Everything = [MitButton.BigMitigation, MitButton.Rampart, MitButton.ExtraMitigation, MitButton.ShortMitigation];

    // Whoever was invulnerable for the first can't be again.
    public static bool Allows(P1Trail first, P1Trail second) => first != P1Trail.InvulnerableAndKeepsHim || second == P1Trail.MitigatedThenSwap;

    // What most groups do for the second, by how they took the first.
    public static P1Trail SecondAsUsual(P1Trail first) => first == P1Trail.MitigatedThenSwap ? P1Trail.InvulnerableThenSwap : P1Trail.MitigatedThenSwap;

    public static FruP1TankPlan Of(FruP1FatebreakerSettings picked, FruP1FatebreakerMovementAi? strat)
    {
        var first = picked.FirstTrail ?? strat?.FirstTrailAsUsual ?? P1Trail.MitigatedThenSwap;
        var second = picked.SecondTrail is { } wanted && Allows(first, wanted) ? wanted : SecondAsUsual(first);
        return new FruP1TankPlan(first, second, strat is { SharesTheSecondMark: true } && picked.SecondMark == P1SecondMark.Together);
    }
}

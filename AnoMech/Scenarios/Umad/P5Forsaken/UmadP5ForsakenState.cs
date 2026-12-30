using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

public sealed class UmadP5ForsakenState
{
    public const int Sets = 4;

    // Set by set, who the stack lands on, the next in line if they have fallen.
    public IReadOnlyList<IReadOnlyList<PartyRole>> StackOrders { get; }

    // Set by set, whose place decides where the puddle goes that leaves no hole.
    public IReadOnlyList<IReadOnlyList<PartyRole>> PuddleOrders { get; }

    // What breaks depends on where that puddle goes too, so each set rolls a number to pick from what's left by.
    public IReadOnlyList<float> Breaks { get; }

    // Seeds when each bot goes, and where around its spot it ends up.
    public int BotPacing { get; }

    // Where its own clock starts on the run's.
    public float StartsAt { get; set; }

    public UmadP5ForsakenState(Rng rng, UmadP5ForsakenStateOverrides overrides)
    {
        StackOrders = Enumerable.Range(0, Sets).Select(_ => Order(rng, overrides.StackTarget)).ToList();
        PuddleOrders = Enumerable.Range(0, Sets).Select(_ => Order(rng, null)).ToList();
        Breaks = Enumerable.Range(0, Sets).Select(_ => rng.NextSingle()).ToList();
        BotPacing = rng.Fork("umad-p5-forsaken-bot-pacing").Seed;
    }

    // A peer's shadow of the host's roll (see IMultiplayerReplayable): only what the Ai reads.
    public UmadP5ForsakenState(int botPacing) => (StackOrders, PuddleOrders, Breaks, BotPacing) = ([], [], [], botPacing);

    private static IReadOnlyList<PartyRole> Order(Rng rng, PartyRole? first)
    {
        var rolled = rng.Shuffle(Enum.GetValues<PartyRole>());
        return first is { } wanted ? [wanted, .. rolled.Where(role => role != wanted)] : [.. rolled];
    }
}

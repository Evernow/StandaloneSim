using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Multiplayer;

// An Assignment's deal on the wire: its holders in Holders order, each with its card's index
// among the assignment's options.
public sealed record RolledAssignment(PartyRole[] Holders, int[] Cards)
{
    public static RolledAssignment Of<TCard>(Assignment<TCard> roll, Assigned<TCard> dealt) where TCard : notnull
    {
        var holders = dealt.Holders().ToArray();
        return new RolledAssignment(holders, holders.Select(role =>
        {
            dealt.TryGet(role, out var card);
            return roll.Options.ToList().IndexOf(card);
        }).ToArray());
    }

    // Pins every holder to its card and copy and everyone else to none, so the draw deals exactly
    // this or throws. False if the deal names a card or seat the assignment can't have.
    public bool TryPin<TCard>(RollPins pins, Assignment<TCard> roll) where TCard : notnull
    {
        if (Holders.Length != Cards.Length || Holders.Distinct().Count() != Holders.Length) return false;
        if (Holders.Any(r => !Enum.IsDefined(r)) || Cards.Any(c => c < 0 || c >= roll.Options.Count || roll.Options[c] == RollPins.NoCard))
            return false;
        var copies = new Dictionary<int, int>();
        try
        {
            for (var i = 0; i < Holders.Length; i++)
            {
                var copy = copies.GetValueOrDefault(Cards[i]);
                copies[Cards[i]] = copy + 1;
                pins.Pin(roll, Holders[i], (TCard)roll.Options[Cards[i]], copy);
            }
            foreach (var role in Enum.GetValues<PartyRole>().Except(Holders)) pins.PinNoCard(roll, role);
        }
        catch (ArgumentException)
        {
            return false;
        }
        return true;
    }
}

public static class RolledAssignments
{
    // Null unless every pin fits the fight's rolls.
    public static Rolls<TDefinition>? Draw<TDefinition>(RollPins pins, PartyRole player) where TDefinition : RollsDefinition<TDefinition>
    {
        try
        {
            return RollsDefinition<TDefinition>.Draw(Rng.Detached, pins, player);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException)
        {
            return null;
        }
    }
}

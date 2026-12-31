using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Core.Scenarios.Rolls;

// What one roll can see while a run's rolls are drawn, in declaration order.
internal sealed class RollContext(Rng rng, RollPins pins, PartyRole player, IReadOnlyList<Roll> all, IReadOnlyDictionary<Roll, object> drawn,
                                  IReadOnlyCollection<PartyRole>? seats = null)
{
    public Rng Rng => rng;

    // The fight's seats, in PartyRole order: every seat but a light party's empty ones.
    public IReadOnlyList<PartyRole> Seats { get; } =
        Enum.GetValues<PartyRole>().Where(role => seats?.Contains(role) ?? true).ToList();
    public RollPins Pins => pins;
    public PartyRole Player => player;

    // The card `role` holds in an assignment drawn earlier; null for none.
    public object? Held(IAssignment assignment, PartyRole role)
        => assignment is SeatsOf { Group: var group } ? (group.Contains(role) ? Picked.Yes : null) : drawn.TryGetValue((Roll)assignment, out var value)
               ? ((IAssigned)value).CardOf(role)
               : throw new InvalidOperationException($"{((Roll)assignment).Label ?? "An assignment"} is referred to before it is declared.");

    // What later rolls' pins need from `assignment`: a member pinned to a card there must satisfy,
    // here, the relations of one of that card's copies. A copy with no relation back here asks nothing.
    public IReadOnlyList<(PartyRole Role, IReadOnlyList<IReadOnlyList<Relation>> Copies)> Demands(IAssignment assignment)
        => all.OfType<IAssignment>()
              .SelectMany(later => pins.Seats((Roll)later, player)
                                       .Where(seat => seat.Value != RollPins.NoCard)
                                       .Select(seat => (Role: seat.Key,
                                                        Copies: (IReadOnlyList<IReadOnlyList<Relation>>)later
                                                            .RelationsOf(seat.Value)
                                                            .Select(copy => (IReadOnlyList<Relation>)copy.Where(relation => relation.Other == assignment).ToList())
                                                            .ToList())))
              .Where(demand => demand.Copies.All(copy => copy.Count > 0))
              .ToList();
}

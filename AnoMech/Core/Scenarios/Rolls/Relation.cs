using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Core.Scenarios.Rolls;

// A group of seats, as something a relation can refer to: whoever is in it holds a card.
internal sealed record SeatsOf(RoleGroup Group) : IAssignment
{
    IEnumerable<IReadOnlyList<Relation>> IAssignment.RelationsOf(object card) => [];
}

// What a card's holder must, or must not, hold in another assignment.
public sealed class Relation
{
    internal IAssignment Other { get; }
    internal bool IsAmong { get; }

    // Empty: any card.
    private readonly IReadOnlyList<object> cards;

    private Relation(IAssignment other, bool isAmong, IReadOnlyList<object> cards)
    {
        Other = other;
        IsAmong = isAmong;
        this.cards = cards;
    }

    // The holder holds none of `cards` in `other` (no card at all, without them).
    public static Relation Except<T>(Assignment<T> other, params T[] cards) where T : notnull
        => new(other, false, cards.Cast<object>().ToList());

    // The holder holds one of `cards` in `other` (any card, without them).
    public static Relation Among<T>(Assignment<T> other, params T[] cards) where T : notnull
        => new(other, true, cards.Cast<object>().ToList());

    // The holder is one of `group`.
    public static Relation In(RoleGroup group) => new(new SeatsOf(group), true, []);

    // Whether a member holding `card` in Other (null: none) satisfies this.
    internal bool Allows(object? card)
    {
        var matches = card != null && (cards.Count == 0 || cards.Contains(card));
        return IsAmong ? matches : !matches;
    }
}

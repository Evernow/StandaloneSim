using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P2Nael;

public enum DragonKind
{
    Firehorn,
    Iceclaw,
    Thunderwing,
    TailOfDarkness,
    FangOfLight,
}

public sealed class UcobP2Rolls : RollsDefinition<UcobP2Rolls>
{
    public const int MaxBeams = 5;
    public const int MaxRavenDives = 3;
    public const int RavenDiveSeats = 7;
    public const int WingsCount = 8;

    // Before the rolls: statics initialise in order.
    public static readonly IReadOnlyList<PartyRole> Everyone = [.. Enumerable.Range(0, 8).Select(i => (PartyRole)i)];

    public static readonly Choice<P2Quote> FirstQuote = Roll.OneOf(P2Quote.InOut, P2Quote.InStack).Ui("Quote 1");
    public static readonly Choice<P2Quote> SecondQuote = Roll.OneOf(P2Quote.StackIn, P2Quote.StackOut).Ui("Quote 2");
    public static readonly Choice<P2Quote> ThirdQuote = Roll.OneOf(P2Quote.SpreadOut, P2Quote.SpreadIn).Ui("Quote 3");
    public static readonly Choice<P2Quote> DivebombQuote = Roll.OneOf(P2Quote.MeteorDive, P2Quote.DiveStack).Ui("Divebomb quote");
    public static readonly Choice<P2Quote> FifthQuote = Roll.OneOf(P2Quote.Loop.ToArray()).Ui("Quote 5");
    public static readonly Choice<P2Quote> SixthQuote = Roll.OneOf(P2Quote.Loop.ToArray()).Ui("Quote 6");

    // Index into DragonSlots: the five of the eight slots round the arena the dragons take.
    public static readonly Choice<int> Slots = Roll.OneOf(Enumerable.Range(0, 56).ToArray());
    // Index into DragonOrders: which dragon takes each of those slots, clockwise from north.
    public static readonly Choice<int> Kinds = Roll.OneOf(Enumerable.Range(0, 120).ToArray());

    public static readonly Shuffled<PartyRole> IceOrder = Roll.Shuffle(Everyone.ToArray());
    // The first four take the Fireballs in order.
    public static readonly Shuffled<PartyRole> FireOrder = Roll.Shuffle(Everyone.ToArray());
    // Index into Pairs, one per Chain Lightning.
    public static readonly Repeated<int> Thunders = Roll.Repeat(4, Roll.OneOf(Enumerable.Range(0, 28).ToArray()));
    // Index into Triples, one per Deathstorm: its Dooms in order of length.
    public static readonly Repeated<int> Dooms = Roll.Repeat(3, Roll.OneOf(Enumerable.Range(0, 336).ToArray()));
    // Index into Everyone: the player each Wings of Salvation drops on.
    public static readonly Repeated<int> Wings = Roll.Repeat(WingsCount, Roll.OneOf(Enumerable.Range(0, 8).ToArray()));
    // Index into Fours: the first Meteor Stream's four; the other four take the second.
    public static readonly Choice<int> Meteors = Roll.OneOf(Enumerable.Range(0, 70).ToArray());
    // Index into Fours: the four the divebomb quote's Meteor Stream lands on.
    public static readonly Choice<int> LateMeteors = Roll.OneOf(Enumerable.Range(0, 70).ToArray());
    // One per Raven Dive: index into the seven seats Nael isn't on.
    public static readonly Repeated<int> RavenDives = Roll.Repeat(MaxRavenDives, Roll.OneOf(Enumerable.Range(0, RavenDiveSeats).ToArray()));
    // Index into Everyone, one per Thermionic Beam.
    public static readonly Repeated<int> Beams = Roll.Repeat(MaxBeams, Roll.OneOf(Enumerable.Range(0, 8).ToArray()));
    // Index into Triples over the seven seats Nael isn't on: the three divebomb marks in order.
    public static readonly Choice<int> Marks = Roll.OneOf(Enumerable.Range(0, 210).ToArray());
    // For the pace each bot keeps, the same on every client.
    public static readonly Choice<int> BotSeed = Roll.OneOf(Enumerable.Range(0, UcobPace.Seeds).ToArray());

    public static readonly IReadOnlyList<IReadOnlyList<int>> DragonSlots = [.. Combinations([.. Enumerable.Range(0, 8)], 5)];
    public static readonly IReadOnlyList<IReadOnlyList<DragonKind>> DragonOrders = [.. Permutations([.. System.Enum.GetValues<DragonKind>()])];
    public static readonly IReadOnlyList<IReadOnlyList<int>> Pairs = [.. Combinations([.. Enumerable.Range(0, 8)], 2)];
    public static readonly IReadOnlyList<IReadOnlyList<int>> Fours = [.. Combinations([.. Enumerable.Range(0, 8)], 4)];

    // Ordered picks of three of `count`, the index counting through them in a fixed order.
    public static IReadOnlyList<int> Triple(int index, int count)
    {
        var first = index / ((count - 1) * (count - 2));
        var rest = index % ((count - 1) * (count - 2));
        var second = rest / (count - 2);
        var third = rest % (count - 2);
        var left = Enumerable.Range(0, count).Where(i => i != first).ToList();
        var secondPick = left[second];
        left.Remove(secondPick);
        return [first, secondPick, left[third]];
    }

    private static IEnumerable<IReadOnlyList<T>> Permutations<T>(IReadOnlyList<T> items)
        => items.Count == 1 ? [items] : items.SelectMany((first, i) => Permutations(items.Where((_, j) => j != i).ToList()).Select(rest => (IReadOnlyList<T>)[first, .. rest]));

    private static IEnumerable<IReadOnlyList<int>> Combinations(IReadOnlyList<int> items, int k)
        => k == 0 ? [[]] : items.Count < k ? [] :
            Combinations(items.Skip(1).ToList(), k - 1).Select(rest => (IReadOnlyList<int>)[items[0], .. rest])
                .Concat(Combinations(items.Skip(1).ToList(), k));
}

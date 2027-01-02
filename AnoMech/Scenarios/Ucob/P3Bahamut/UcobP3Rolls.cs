using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

// Fellruin's quote, in the order Nael says the two moves.
public sealed record P3Quote(ushort Yell, bool SpreadFirst) : IRollValue
{
    public string Label => SpreadFirst ? "Spread then In" : "In then Spread";

    public static readonly P3Quote SpreadIn = new(UcobConstants.NpcYellId.FellruinSpreadIn, true);
    public static readonly P3Quote InSpread = new(UcobConstants.NpcYellId.FellruinInSpread, false);

    public static readonly IReadOnlyList<P3Quote> All = [SpreadIn, InSpread];
}

// Spots count 45° steps clockwise from north unless said otherwise; an order of
// seats is read from its front, by the class the mechanic marks.
public sealed class UcobP3Rolls : RollsDefinition<UcobP3Rolls>
{
    // Before the rolls: statics initialise in order.
    private static readonly PartyRole[] Everyone = [.. Enumerable.Range(0, 8).Select(i => (PartyRole)i)];

    private static Shuffled<PartyRole> Seats() => Roll.Shuffle(Everyone);

    private static Choice<int> Index(int options) => Roll.OneOf(Enumerable.Range(0, options).ToArray());

    public static readonly Choice<int> QuickmarchFrom = Index(8);
    public static readonly Shuffled<PartyRole> QuickmarchTwisters = Seats();
    public static readonly Shuffled<PartyRole> QuickmarchStack = Seats();
    public static readonly Shuffled<PartyRole> QuickmarchSpread = Seats();
    public static readonly Shuffled<PartyRole> QuickmarchPuddles = Seats();
    public static readonly Shuffled<PartyRole> QuickmarchTethers = Seats();

    // Nael's spot; the other two always take the same ones from her.
    public static readonly Choice<int> BlackfireFrom = Index(8);
    public static readonly Shuffled<PartyRole> BlackfireDive = Seats();
    public static readonly Shuffled<PartyRole> BlackfireLiquidHells = Seats();
    public static readonly Shuffled<PartyRole> BlackfireBeam = Seats();
    public static readonly Shuffled<PartyRole> BlackfireStack = Seats();
    public static readonly Shuffled<PartyRole> BlackfireHypernovas = Seats();

    // Index into Orders: who takes the spots at 60°, 180° and 300°.
    public static readonly Choice<int> FellruinPlaces = Index(6);
    public static readonly Choice<P3Quote> FellruinQuote = Roll.OneOf(P3Quote.All.ToArray()).Ui("Fellruin quote");
    public static readonly Shuffled<PartyRole> FellruinRavenDive = Seats();
    public static readonly Shuffled<PartyRole> FellruinTethers = Seats();
    public static readonly Shuffled<PartyRole> FellruinMeteors = Seats();

    // The middle of the three neighbouring spots, and an index into Orders: who takes them, clockwise.
    public static readonly Choice<int> HeavensfallFrom = Index(8);
    public static readonly Choice<int> HeavensfallPlaces = Index(6);
    public static readonly Shuffled<PartyRole> HeavensfallDives = Seats();
    public static readonly Shuffled<PartyRole> HeavensfallTwisters = Seats();
    public static readonly Shuffled<PartyRole> HeavensfallPuddles = Seats();
    // Index into TowerSets.
    public static readonly Choice<int> HeavensfallTowers = Index(12870);
    // 22.5° steps clockwise from north: the first two slices' line.
    public static readonly Choice<int> HeavensfallBursts = Index(8);
    public static readonly Choice<bool> HeavensfallClockwise = Roll.Bool().Ui("Heavensfall slices turn clockwise");
    public static readonly Shuffled<PartyRole> HeavensfallHypernovas = Seats();
    public static readonly Shuffled<PartyRole> HeavensfallFireball = Seats();

    public static readonly Shuffled<PartyRole> TenstrikeHatches = Seats();
    public static readonly Shuffled<PartyRole> TenstrikeMeteors = Seats();
    // The first four take the first set of Earth Shakers, the rest the second.
    public static readonly Shuffled<PartyRole> TenstrikeShakers = Seats();

    // Index into Triples(8): Bahamut's, Nael's and Twintania's spots; the dragons take the other five.
    public static readonly Choice<int> OctetFrom = Index(336);
    // Index into DragonOrders: which dragon takes each of those five, clockwise from north.
    public static readonly Choice<int> OctetDragons = Index(120);
    // Nael's, the five dragons', Bahamut's and Twintania's marks.
    public static readonly Shuffled<PartyRole> OctetMarks = Seats();
    // Index into Fours.
    public static readonly Choice<int> OctetTowers = Index(70);
    public static readonly Shuffled<PartyRole> OctetStack = Seats();
    public static readonly Shuffled<PartyRole> OctetTwisters = Seats();

    // For the pace each bot keeps, the same on every client.
    public static readonly Choice<int> BotSeed = Index(UcobPace.Seeds);

    public static readonly IReadOnlyList<IReadOnlyList<int>> Orders = [.. Permutations([0, 1, 2])];
    public static readonly IReadOnlyList<IReadOnlyList<int>> DragonOrders = [.. Permutations([0, 1, 2, 3, 4])];
    public static readonly IReadOnlyList<IReadOnlyList<int>> Fours = [.. Combinations([.. Enumerable.Range(0, 8)], 4)];
    public static readonly IReadOnlyList<IReadOnlyList<int>> TowerSets = [.. Combinations([.. Enumerable.Range(0, 16)], 8)];
    public static readonly IReadOnlyList<IReadOnlyList<int>> Triples =
        [.. from a in Enumerable.Range(0, 8) from b in Enumerable.Range(0, 8) from c in Enumerable.Range(0, 8) where a != b && b != c && a != c select (IReadOnlyList<int>)[a, b, c]];

    private static IEnumerable<IReadOnlyList<int>> Permutations(IReadOnlyList<int> items)
        => items.Count == 1 ? [items] : items.SelectMany((first, i) => Permutations(items.Where((_, j) => j != i).ToList()).Select(rest => (IReadOnlyList<int>)[first, .. rest]));

    private static IEnumerable<IReadOnlyList<int>> Combinations(IReadOnlyList<int> items, int k)
        => k == 0 ? [[]] : items.Count < k ? [] :
            Combinations(items.Skip(1).ToList(), k - 1).Select(rest => (IReadOnlyList<int>)[items[0], .. rest])
                .Concat(Combinations(items.Skip(1).ToList(), k));
}

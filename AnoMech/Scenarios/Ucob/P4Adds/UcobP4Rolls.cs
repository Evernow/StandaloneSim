using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.Ucob.P4Adds;

public enum P4Add
{
    Twintania,
    Nael,
}

// An order of seats is read from its front, by the class the mechanic marks.
public sealed class UcobP4Rolls : RollsDefinition<UcobP4Rolls>
{
    // Before the rolls: statics initialise in order.
    private static readonly PartyRole[] Everyone = [.. Enumerable.Range(0, 8).Select(i => (PartyRole)i)];

    private static Shuffled<PartyRole> Seats() => Roll.Shuffle(Everyone);

    public static readonly Choice<P4Quote> FirstQuote = Roll.OneOf(P4Quote.All.ToArray()).Ui("First quote");
    // Index into the two quotes that open the other way: a pull always has one of each.
    public static readonly Choice<int> SecondQuote = Roll.OneOf(0, 1);

    public static readonly Shuffled<PartyRole> FirstGenerate = Seats();
    public static readonly Shuffled<PartyRole> SecondGenerate = Seats();
    public static readonly Shuffled<PartyRole> FirstTwisters = Seats();
    public static readonly Shuffled<PartyRole> SecondTwisters = Seats();
    public static readonly Shuffled<PartyRole> ThirdTwisters = Seats();
    public static readonly Shuffled<PartyRole> FourthTwisters = Seats();
    public static readonly Shuffled<PartyRole> FirstRavenDive = Seats();
    public static readonly Shuffled<PartyRole> SecondRavenDive = Seats();
    public static readonly Shuffled<PartyRole> FirstBeam = Seats();
    public static readonly Shuffled<PartyRole> SecondBeam = Seats();

    public static readonly Choice<P4Add> FirstToFall = Roll.AnyOf<P4Add>().Ui("First to fall").Weighted(add => add == P4Add.Twintania ? 55 : 45);
    // Tenths of a second between the two.
    public static readonly Choice<int> FallsApart =
        Roll.OneOf(0, 10, 20, 30, 40, 50, 60).Weighted(apart => apart switch { 0 => 31, 10 => 23, 20 => 25, 30 => 12, 40 => 5, 50 => 3, _ => 1 });

    // For the pace each bot keeps, the same on every client.
    public static readonly Choice<int> BotSeed = Roll.OneOf(Enumerable.Range(0, UcobPace.Seeds).ToArray());

    public static readonly IReadOnlyList<Shuffled<PartyRole>> Generates = [FirstGenerate, SecondGenerate];
    public static readonly IReadOnlyList<Shuffled<PartyRole>> Twisters = [FirstTwisters, SecondTwisters, ThirdTwisters, FourthTwisters];
    public static readonly IReadOnlyList<Shuffled<PartyRole>> RavenDives = [FirstRavenDive, SecondRavenDive];
    public static readonly IReadOnlyList<Shuffled<PartyRole>> Beams = [FirstBeam, SecondBeam];
}

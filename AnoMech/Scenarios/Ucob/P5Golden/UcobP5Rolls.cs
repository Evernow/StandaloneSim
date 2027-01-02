using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Ucob.P5Exaflares;

namespace AnoMech.Scenarios.Ucob.P5Golden;

// An order of seats is read from its front.
public sealed class UcobP5Rolls : RollsDefinition<UcobP5Rolls>
{
    // Before the rolls: statics initialise in order.
    private static readonly PartyRole[] Everyone = [.. Enumerable.Range(0, 8).Select(i => (PartyRole)i)];
    private static readonly int[] LaneOrders = [.. Enumerable.Range(0, UcobP5ExaflaresState.LaneOrders.Count)];

    private static Shuffled<PartyRole> Seats() => Roll.Shuffle(Everyone);

    // Eighths of a turn from the last set: never none.
    private static Choice<int> Turn() => Roll.OneOf(1, 2, 3, 4, 5, 6, 7);

    private static Choice<int> Lanes() => Roll.OneOf(LaneOrders);

    public static readonly Choice<Direction> FirstToward = Roll.AnyDirection().Ui("First Exaflares roll toward");
    public static readonly Choice<int> SecondTurn = Turn();
    public static readonly Choice<int> ThirdTurn = Turn();
    public static readonly Choice<int> FourthTurn = Turn();
    // Index into UcobP5ExaflaresState.LaneOrders.
    public static readonly Choice<int> FirstLanes = Lanes();
    public static readonly Choice<int> SecondLanes = Lanes();
    public static readonly Choice<int> ThirdLanes = Lanes();
    public static readonly Choice<int> FourthLanes = Lanes();

    public static readonly Shuffled<PartyRole> FirstMornAfah = Seats();
    public static readonly Shuffled<PartyRole> SecondMornAfah = Seats();
    public static readonly Shuffled<PartyRole> ThirdMornAfah = Seats();
    public static readonly Shuffled<PartyRole> FourthMornAfah = Seats();
    public static readonly Shuffled<PartyRole> FifthMornAfah = Seats();
    // The party's enmity, behind both tanks.
    public static readonly Shuffled<PartyRole> Enmity = Seats();

    // For the pace each bot keeps, the same on every client.
    public static readonly Choice<int> BotSeed = Roll.OneOf(Enumerable.Range(0, UcobPace.Seeds).ToArray());

    public static readonly IReadOnlyList<Choice<int>> Turns = [SecondTurn, ThirdTurn, FourthTurn];
    public static readonly IReadOnlyList<Choice<int>> LaneSets = [FirstLanes, SecondLanes, ThirdLanes, FourthLanes];
    public static readonly IReadOnlyList<Shuffled<PartyRole>> MornAfahs = [FirstMornAfah, SecondMornAfah, ThirdMornAfah, FourthMornAfah, FifthMornAfah];
}

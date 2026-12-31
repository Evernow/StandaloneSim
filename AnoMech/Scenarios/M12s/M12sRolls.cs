using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Scenarios.M12s.M12sRolls;

namespace AnoMech.Scenarios.M12s;

// Mortal Slayer's four pairs of orbs as they appear, each "west|east": T hits a tank, o anyone.
public sealed record OrbOrder(string Label, params string[] Pairs) : IRollValue
{
    public static readonly OrbOrder West11 = new("1st pair, west", "TT|", "|oo", "o|o", "o|o");
    public static readonly OrbOrder East11 = new("1st pair, east", "|TT", "oo|", "o|o", "o|o");
    public static readonly OrbOrder West12 = new("1st and 2nd, west", "T|o", "T|o", "oo|", "|oo");
    public static readonly OrbOrder East12 = new("1st and 2nd, east", "o|T", "o|T", "|oo", "oo|");
    public static readonly OrbOrder West13 = new("1st and 3rd, west", "T|o", "o|o", "T|o", "o|o");
    public static readonly OrbOrder East13 = new("1st and 3rd, east", "o|T", "o|o", "o|T", "o|o");
    public static readonly OrbOrder West14 = new("1st and 4th, west", "T|o", "o|o", "o|o", "T|o");
    public static readonly OrbOrder East14 = new("1st and 4th, east", "o|T", "oo|", "|oo", "o|T");
    public static readonly OrbOrder West22 = new("2nd pair, west", "o|o", "TT|", "|oo", "o|o");
    public static readonly OrbOrder East22 = new("2nd pair, east", "o|o", "|TT", "oo|", "o|o");
    public static readonly OrbOrder West23 = new("2nd and 3rd, west", "o|o", "T|o", "T|o", "o|o");
    public static readonly OrbOrder East23 = new("2nd and 3rd, east", "oo|", "o|T", "o|T", "|oo");
    public static readonly OrbOrder West24 = new("2nd and 4th, west", "|oo", "T|o", "o|o", "To|");
    public static readonly OrbOrder East24 = new("2nd and 4th, east", "o|o", "o|T", "o|o", "o|T");
    public static readonly OrbOrder West33 = new("3rd pair, west", "|oo", "oo|", "TT|", "|oo");
    public static readonly OrbOrder East33 = new("3rd pair, east", "|oo", "oo|", "|TT", "oo|");
    public static readonly OrbOrder West34 = new("3rd and 4th, west", "o|o", "o|o", "T|o", "T|o");
    public static readonly OrbOrder East34 = new("3rd and 4th, east", "o|o", "o|o", "o|T", "o|T");
    public static readonly OrbOrder West44 = new("4th pair, west", "o|o", "o|o", "|oo", "TT|");
    public static readonly OrbOrder East44 = new("4th pair, east", "o|o", "o|o", "oo|", "|TT");
}

// Which way of its owner a cone goes, seen from them.
public enum Facing { Front, Right, Back, Left }

// Which arms come down first and where, as he shows it before the orbs go off.
public sealed record ArmsTell(string Label, uint Tell, bool FistsFirst, bool WestFirst) : IRollValue
{
    public static readonly ArmsTell SnakesWest = new("Snakes west first", ActionId.ArmsSnakesWestFirst, false, true);
    public static readonly ArmsTell FistsWest = new("Fists west first", ActionId.ArmsFistsWestFirst, true, true);
    public static readonly ArmsTell SnakesEast = new("Snakes east first", ActionId.ArmsSnakesEastFirst, false, false);
    public static readonly ArmsTell FistsEast = new("Fists east first", ActionId.ArmsFistsEastFirst, true, false);
}

// Where Double Sobat's second kick goes, seen from the first.
public sealed record SobatTurn(string Label, uint FirstKick, float Degrees) : IRollValue
{
    public static readonly SobatTurn Ahead = new("Same way", ActionId.DoubleSobatThenAhead, 0f);
    public static readonly SobatTurn Left = new("Boss's left", ActionId.DoubleSobatThenLeft, 90f);
    public static readonly SobatTurn Behind = new("Behind", ActionId.DoubleSobatThenBehind, 180f);
    public static readonly SobatTurn Right = new("Boss's right", ActionId.DoubleSobatThenRight, -90f);
}

public enum Reach { Near, Far }

public enum CloneAttack { Projection, Burst, Slam, Splash }

public enum Mutation { Alpha, Beta }

// The two spheres close to one of the holes; the first is the north one.
public sealed record CloseSpheres(string Label, SphereKind North, SphereKind South) : IRollValue
{
    public static readonly CloseSpheres WaterAndThunder = new("Water and thunder", SphereKind.Water, SphereKind.Thunder);
    public static readonly CloseSpheres WindAndFire = new("Wind and fire", SphereKind.Wind, SphereKind.Fire);

    public CloseSpheres Others => this == WaterAndThunder ? WindAndFire : WaterAndThunder;
}

public enum SphereKind { Water, Wind, Thunder, Fire }

public sealed class M12sRolls : RollsDefinition<M12sRolls>
{
    public static readonly RoleGroup Tanks = new("Tanks", [PartyRole.MainTank, PartyRole.OffTank]);
    public static readonly RoleGroup Healers = new("Healers", [PartyRole.RegenHealer, PartyRole.ShieldHealer]);

    // -- Mortal Slayer --

    public static readonly Roll<OrbOrder> FirstOrbs = Roll.AnyOf<OrbOrder>().Ui("Mortal Slayer purples");
    public static readonly Roll<OrbOrder> SecondOrbs = Roll.AnyOf<OrbOrder>().Ui("Mortal Slayer 2 purples");

    // -- Act 1 --

    public static readonly Roll<RoleGroup> Bursting = Roll.SupportsOrDps().Ui("Act 1 spread");

    // Among the other four.
    public static readonly Roll<int> SharedAmongTheRest = Roll.OneOf(0, 1, 2, 3);

    public static readonly Assignment<Facing> ConeFacings = Roll.Assign(
        Facing.Front, Facing.Front, Facing.Right, Facing.Right, Facing.Back, Facing.Back, Facing.Left, Facing.Left).Ui("Act 1 cone");

    public static readonly Roll<Direction> RavenousReachSafe = Roll.OneOf(Direction.W, Direction.E).Ui("Ravenous Reach safe side", "West, then east", "East, then west");

    // Where the bursts leave a corner free: the northeast, or the northwest.
    public static readonly Roll<Direction> BurstsLeave = Roll.OneOf(Direction.NE, Direction.NW).Ui("Burst safe corner");

    public static readonly Roll<int> MarkedHealer = Roll.OneOf(0, 1);

    // -- Act 2 --

    // The gap opens a quarter turn counterclockwise from there, and moves on that way.
    public static readonly Roll<Direction> CruelCoilFrom = Roll.AnyCardinal().Ui("Cruel Coil starts");

    // The first of the inner two; every other blob's place follows from it.
    public static readonly Roll<Direction> FirstBlob = Roll.AnyIntercardinal().Ui("First blob");

    public static readonly Roll<RoleGroup> Alphas = Roll.SupportsOrDps().Ui("Alpha");

    public static readonly Assignment<int> LineNumbers = Roll.Assign(
        [.. new[] { 1, 2, 3, 4 }.Select(n => (n, Relation.In(RoleGroup.Supports))), .. new[] { 1, 2, 3, 4 }.Select(n => (n, Relation.In(RoleGroup.Dps)))]).Ui("In line", "1st", "2nd", "3rd", "4th");

    // -- Act 3 --

    public static readonly Roll<bool> CardinalsStay = Roll.Bool().Ui("Act 3 platforms", "Cardinals", "Corners");

    public static readonly Assignment<Direction> Arrows = Roll.Assign(
        [.. new[] { Direction.N, Direction.E, Direction.S, Direction.W }.Select(d => (d, Relation.In(RoleGroup.Supports))), .. new[] { Direction.N, Direction.E, Direction.S, Direction.W }.Select(d => (d, Relation.In(RoleGroup.Dps)))]).Ui("Act 3 arrow");

    // -- Curtain Call; Ravenous Reach goes over the side that was safe in Act 1 --

    public static readonly Roll<RoleGroup> Rotting = Roll.SupportsOrDps().Ui("Curtain Call rot");

    // A support and a DPS have the same number.
    public static readonly Assignment<int> ChainPairs = Roll.Assign(
        [.. new[] { 1, 2, 3, 4 }.Select(n => (n, Relation.In(RoleGroup.Supports))), .. new[] { 1, 2, 3, 4 }.Select(n => (n, Relation.In(RoleGroup.Dps)))]).Ui("Curtain Call chain", "1", "2", "3", "4");

    public static readonly Roll<Direction> SecondBurstsLeave = Roll.OneOf(Direction.NE, Direction.NW).Ui("Curtain Call burst safe corner");

    // -- Slaughtershed, each of its three rounds --

    public static readonly Roll<IReadOnlyList<RoleGroup>> SlaughtershedSpreads = Roll.Repeat(3, Roll.SupportsOrDps());

    // Among those who can have it: the two healers, or the four DPS.
    public static readonly Roll<IReadOnlyList<int>> SlaughtershedStacks = Roll.Repeat(3, Roll.OneOf(0, 1, 2, 3));

    public static readonly Roll<IReadOnlyList<Direction>> SlaughtershedOrbs = Roll.Repeat(3, Roll.OneOf(Direction.W, Direction.E));

    public static readonly Roll<IReadOnlyList<ArmsTell>> SlaughtershedTells = Roll.Repeat(3, Roll.AnyOf<ArmsTell>());

    // -- Replication 1, Double Sobat, Replication 2 --

    public static readonly Roll<Direction> WingedScourges = Roll.OneOf(Direction.N, Direction.E).Ui("Winged Scourge cones", "North and south", "East and west");

    public static readonly Roll<Direction> TopTierSlam = Roll.AnyCardinal().Ui("Fire clone");

    // The second time: the diagonal the north and south clones split along, and whether the east clone's outer copy goes north.
    public static readonly Roll<Direction> NorthAndSouthSplit = Roll.OneOf(Direction.NE, Direction.NW);
    public static readonly Roll<bool> EastSplitsNorth = Roll.Bool();

    // The first of them who lives and hasn't got the boss.
    public static readonly Roll<IReadOnlyList<PartyRole>> FirstSnakingKick = Roll.Shuffle(PerRole.All);

    public static readonly Roll<IReadOnlyList<SobatTurn>> DoubleSobats = Roll.Repeat(3, Roll.AnyOf<SobatTurn>());

    public static readonly Assignment<Direction> UnderstudyPlaces = Roll.Assign(Direction.All.ToArray()).Ui("Replication 2 player clone");

    // Clockwise from north.
    public static readonly Roll<IReadOnlyList<CloneAttack>> CloneRing = Roll.Shuffle(
        CloneAttack.Projection, CloneAttack.Projection, CloneAttack.Burst, CloneAttack.Burst, CloneAttack.Slam, CloneAttack.Slam);

    // Whom each clone of the ring is tied to at first, then whom the boss is; one is left out.
    public static readonly Roll<IReadOnlyList<PartyRole>> FirstCloneTethers = Roll.Shuffle(PerRole.All);

    public static readonly Roll<IReadOnlyList<PartyRole>> SecondSnakingKick = Roll.Shuffle(PerRole.All);

    public static readonly Roll<Reach> Netherwrath = Roll.AnyOf<Reach>().Ui("Netherwrath");

    // -- Mutating Cells, Netherworld --

    public static readonly Assignment<Mutation> Mutations = Roll.Assign(
        (Mutation.Alpha, Relation.In(Tanks)), (Mutation.Alpha, Relation.In(Healers)), (Mutation.Alpha, Relation.In(RoleGroup.Dps)), (Mutation.Alpha, Relation.In(RoleGroup.Dps)),
        (Mutation.Beta, Relation.In(Tanks)), (Mutation.Beta, Relation.In(Healers)), (Mutation.Beta, Relation.In(RoleGroup.Dps)), (Mutation.Beta, Relation.In(RoleGroup.Dps))).Ui("Mutation");

    public static readonly Roll<Direction> CloseSpheresAt = Roll.OneOf(Direction.W, Direction.E).Ui("Close spheres", "West", "East");
    public static readonly Roll<CloseSpheres> CloseKinds = Roll.AnyOf<CloseSpheres>().Ui("Close spheres are");
    // Which way the north one is off.
    public static readonly Roll<Direction> CloseSpheresLean = Roll.OneOf(Direction.NW, Direction.NE);

    public static readonly Roll<Reach> Netherworld = Roll.AnyOf<Reach>().Ui("Netherworld");

    // -- Idyllic Dream --

    public static readonly Roll<bool> CardinalUnderstudiesFirst = Roll.Bool().Ui("First player clones", "Cardinals", "Intercardinals");

    public static readonly Assignment<Direction> DreamPlaces = Roll.Assign(Direction.All.ToArray()).Ui("Idyllic Dream player clone");

    // Where the clone with cones to the east and west stands; the one with cones to the north and south is across.
    public static readonly Roll<Direction> SidewaysClone = Roll.OneOf(Direction.N, Direction.S).Ui("East-west cones", "North clone", "South clone");

    public static readonly Roll<bool> CardinalsHoldStacks = Roll.Bool().Ui("Stack tethers", "Cardinals", "Intercardinals");

    // Where the clone each is tied to at first stands.
    public static readonly Assignment<Direction> FirstDreamTethers = Roll.Assign(Direction.All.ToArray());

    public static readonly Roll<RoleGroup> ArcadianArcanumOn = Roll.SupportsOrDps().Ui("Arcadian Arcanum on");

    // Whether dark and earth are the towers further out on the west platform, and nearer in on the east one.
    public static readonly Roll<bool> DarkIsOutsideWest = Roll.Bool().Ui("Dark and earth towers", "Outside west", "Outside east");

    // Which of the clones with cones goes into the tear.
    public static readonly Roll<bool> TearTakesSideways = Roll.Bool();

    public static readonly Roll<Direction> KickPlatform = Roll.OneOf(Direction.W, Direction.E).Ui("Kick platform", "West", "East");

    // How the bots time their steps, so a peer's bot times its seat's as the host's does. Last, so
    // it never shifts the rolls above.
    public static readonly Roll<int> BotPacing = Roll.OneOf(Enumerable.Range(0, 1000).ToArray());

    // The parts of the fight each is used in.
    public static IEnumerable<M12sPart> PartsOf(Roll roll) => Parts.Where(p => p.Rolls.Contains(roll)).Select(p => p.Part);

    private static (M12sPart Part, Roll[] Rolls)[] Parts =>
    [
        (M12sPart.MortalSlayer, [FirstOrbs]),
        (M12sPart.Act1, [Bursting, SharedAmongTheRest, ConeFacings, RavenousReachSafe, BurstsLeave, MarkedHealer]),
        (M12sPart.SecondMortalSlayer, [SecondOrbs]),
        (M12sPart.Act2, [CruelCoilFrom, FirstBlob, Alphas, LineNumbers]),
        (M12sPart.Act3, [CardinalsStay, Arrows]),
        (M12sPart.CurtainCall, [CardinalsStay, RavenousReachSafe, Rotting, ChainPairs, SecondBurstsLeave]),
        (M12sPart.Slaughtershed, [SlaughtershedSpreads, SlaughtershedStacks, SlaughtershedOrbs, SlaughtershedTells]),
        (M12sPart.Replication1, [WingedScourges, TopTierSlam, NorthAndSouthSplit, EastSplitsNorth, FirstSnakingKick, DoubleSobats]),
        (M12sPart.Replication2, [UnderstudyPlaces, CloneRing, FirstCloneTethers, SecondSnakingKick, Netherwrath]),
        (M12sPart.MutatingCells, [Mutations, CloseSpheresAt, CloseKinds, CloseSpheresLean, Netherworld]),
        (M12sPart.IdyllicDream, [CardinalUnderstudiesFirst, DreamPlaces, SidewaysClone, CardinalsHoldStacks, FirstDreamTethers]),
        (M12sPart.IdyllicTowers, [ArcadianArcanumOn, DarkIsOutsideWest, TearTakesSideways, KickPlatform]),
    ];
}

public static class M12sRollsExtensions
{
    extension(Rolls<M12sRolls> rolls)
    {
        public OrbOrder Orbs(bool second) => rolls.Get(second ? SecondOrbs : FirstOrbs);
        public RoleGroup Bursting => rolls.Get(Bursting);
        public PartyRole Shared => (rolls.Get(Bursting) == RoleGroup.Dps ? RoleGroup.Supports : RoleGroup.Dps).Roles[rolls.Get(SharedAmongTheRest)];
        public Facing ConeFacing(PartyRole role) => rolls.Get(ConeFacings).TryGet(role, out var facing) ? facing : Facing.Front;
        public Direction RavenousReachSafe => rolls.Get(RavenousReachSafe);
        public Direction BurstsLeave => rolls.Get(BurstsLeave);
        public PartyRole MarkedHealer => Healers.Roles[rolls.Get(MarkedHealer)];

        public Direction CruelCoilFrom => rolls.Get(CruelCoilFrom);
        public Direction FirstBlob => rolls.Get(FirstBlob);
        public RoleGroup Alphas => rolls.Get(Alphas);
        // First to fourth, 1 to 4.
        public int InLine(PartyRole role) => rolls.Get(LineNumbers).TryGet(role, out var place) ? place : 0;
        public PartyRole InLine(int place, bool alpha) => rolls.Get(LineNumbers).Holders(place).First(role => rolls.Get(Alphas).Contains(role) == alpha);

        public bool CardinalsStay => rolls.Get(CardinalsStay);
        public Direction Arrow(PartyRole role) => rolls.Get(Arrows).TryGet(role, out var way) ? way : Direction.N;
        public RoleGroup Rotting => rolls.Get(Rotting);
        public PartyRole ChainPartner(PartyRole role) => rolls.Get(ChainPairs).TryGet(role, out var pair) ? rolls.Get(ChainPairs).Holders(pair).First(other => other != role) : role;
        public Direction SecondBurstsLeave => rolls.Get(SecondBurstsLeave);

        // `round`: 0 to 2.
        public RoleGroup SlaughtershedSpread(int round) => rolls.Get(SlaughtershedSpreads)[round];
        public PartyRole SlaughtershedStack(int round) => rolls.SlaughtershedSpread(round) == RoleGroup.Dps
            ? Healers.Roles[rolls.Get(SlaughtershedStacks)[round] % 2]
            : RoleGroup.Dps.Roles[rolls.Get(SlaughtershedStacks)[round]];
        public Direction SlaughtershedOrb(int round) => rolls.Get(SlaughtershedOrbs)[round];
        public ArmsTell SlaughtershedArms(int round) => rolls.Get(SlaughtershedTells)[round];

        public Direction WingedScourges => rolls.Get(WingedScourges);
        public Direction TopTierSlam => rolls.Get(TopTierSlam);
        public Direction NorthAndSouthSplit => rolls.Get(NorthAndSouthSplit);
        public bool EastSplitsNorth => rolls.Get(EastSplitsNorth);
        public IReadOnlyList<PartyRole> SnakingKick(bool second) => rolls.Get(second ? SecondSnakingKick : FirstSnakingKick);
        // `which`: 0 to 2.
        public SobatTurn DoubleSobat(int which) => rolls.Get(DoubleSobats)[which];
        public Assigned<Direction> UnderstudyPlaces => rolls.Get(UnderstudyPlaces);
        public IReadOnlyList<CloneAttack> CloneRing => rolls.Get(CloneRing);
        public IReadOnlyList<PartyRole> FirstCloneTethers => rolls.Get(FirstCloneTethers);
        public Reach Netherwrath => rolls.Get(Netherwrath);

        public Mutation Mutation(PartyRole role) => rolls.Get(Mutations).Holds(role, AnoMech.Scenarios.M12s.Mutation.Alpha) ? AnoMech.Scenarios.M12s.Mutation.Alpha : AnoMech.Scenarios.M12s.Mutation.Beta;
        public Direction CloseSpheresAt => rolls.Get(CloseSpheresAt);
        public CloseSpheres CloseKinds => rolls.Get(CloseKinds);
        public Direction CloseSpheresLean => rolls.Get(CloseSpheresLean);
        public Reach Netherworld => rolls.Get(Netherworld);

        public bool CardinalUnderstudiesFirst => rolls.Get(CardinalUnderstudiesFirst);
        public Assigned<Direction> DreamPlaces => rolls.Get(DreamPlaces);
        public Direction SidewaysClone => rolls.Get(SidewaysClone);
        public bool CardinalsHoldStacks => rolls.Get(CardinalsHoldStacks);
        public Assigned<Direction> FirstDreamTethers => rolls.Get(FirstDreamTethers);
        public RoleGroup ArcadianArcanumOn => rolls.Get(ArcadianArcanumOn);
        public bool DarkIsOutsideWest => rolls.Get(DarkIsOutsideWest);
        public bool TearTakesSideways => rolls.Get(TearTakesSideways);
        public Direction KickPlatform => rolls.Get(KickPlatform);

        public int BotPacing => rolls.Get(BotPacing);
    }
}

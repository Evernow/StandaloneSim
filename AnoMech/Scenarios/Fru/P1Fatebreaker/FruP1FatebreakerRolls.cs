using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerRolls;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed record CyclonicBreakKind(string Label, uint Cast, uint ImageCast) : IRollValue
{
    public static readonly CyclonicBreakKind Pairs = new("Pairs", ActionId.CyclonicBreakPairs, ActionId.CyclonicBreakPairsImage);
    public static readonly CyclonicBreakKind Spread = new("Spread", ActionId.CyclonicBreakSpread, ActionId.CyclonicBreakSpreadImage);
}

public sealed record UtopianSkyKind(string Label, uint Cast) : IRollValue
{
    public static readonly UtopianSkyKind Stacks = new("Stacks", ActionId.UtopianSkyStack);
    public static readonly UtopianSkyKind Spread = new("Spread", ActionId.UtopianSkySpread);
}

public sealed record FatebreakerElement(string Label, uint TurnOfTheHeavens, uint FallOfFaith, ushort FallOfFaithTether, EnemyAction FallOfFaithCharge,
    EnemyAction TowersStrike, EnemyAction TowersFollowUp, IReadOnlyList<EnemyAction> Towers, EnemyAction TowerFailure) : IRollValue
{
    public static readonly FatebreakerElement Fire = new("Fire", ActionId.TurnOfTheHeavensFire, ActionId.FallOfFaithFire, TetherId.FaithFire, Actions.FallOfFaithChargeFire,
        Actions.BurntStrikeFireTowers, Actions.BlastburnTowers, Actions.FireTowers, Actions.FireTowerFailure);
    public static readonly FatebreakerElement Lightning = new("Lightning", ActionId.TurnOfTheHeavensLightning, ActionId.FallOfFaithLightning, TetherId.FaithLightning, Actions.FallOfFaithChargeLightning,
        Actions.BurntStrikeLightningTowers, Actions.BurnoutTowers, Actions.LightningTowers, Actions.LightningTowerFailure);
}

// How many each tower takes.
public sealed record TowerSizes(int North, int Middle, int South) : IRollValue
{
    public static readonly TowerSizes[] All =
        [new(2, 2, 2), new(1, 1, 4), new(1, 4, 1), new(4, 1, 1), new(1, 2, 3), new(1, 3, 2), new(2, 1, 3), new(2, 3, 1), new(3, 1, 2), new(3, 2, 1)];

    public string Label => $"{North}-{Middle}-{South}";
    // How often each comes up: one tower for four in three pulls out of eight.
    public int Weight => North == 4 || Middle == 4 || South == 4 ? 7 : 5;
    public int this[int tower] => tower switch { 0 => North, 1 => Middle, _ => South };
}

public sealed class FruP1FatebreakerRolls : RollsDefinition<FruP1FatebreakerRolls>
{
    public static readonly RoleGroup Tanks = new("Tanks", [PartyRole.MainTank, PartyRole.OffTank]);
    public static readonly RoleGroup Healers = new("Healers", [PartyRole.RegenHealer, PartyRole.ShieldHealer]);

    public static readonly Roll<CyclonicBreakKind> FirstCyclonicBreak = Roll.AnyOf<CyclonicBreakKind>().Ui("Cyclonic Break 1");

    public static readonly Roll<UtopianSkyKind> UtopianSky = Roll.AnyOf<UtopianSkyKind>().Ui("Utopian Sky");

    // The one line across the arena that no image cuts through.
    public static readonly Roll<Direction> SafeLine = Roll.AnyDirectionPair().Ui("Safe line");

    // On each of the other three, clockwise from the safe one: whether its first end's image swings, or the one across.
    public static readonly Roll<IReadOnlyList<bool>> FirstEndSwings = Roll.Repeat(3, Roll.Bool());

    public static readonly Roll<RoleGroup> SinboundFires = Roll.OneOf(Tanks, Healers).Ui("Sinbound Fire on");

    public static readonly Roll<CyclonicBreakKind> SecondCyclonicBreak = Roll.AnyOf<CyclonicBreakKind>().Ui("Cyclonic Break 2");

    public static readonly Roll<FatebreakerElement> TurnOfTheHeavens = Roll.AnyOf<FatebreakerElement>().Ui("Turn of the Heavens");

    public static readonly Roll<Direction> SmallOrbs = Roll.OneOf(Direction.W, Direction.E).Ui("Small orbs", "West", "East");

    public static readonly Assignment<Picked> BoundOfFaith = Roll.PickRoles(2).Ui("Bound of Faith tether");

    public static readonly Assignment<int> FallOfFaith = Roll.Assign(1, 2, 3, 4).Ui("Fall of Faith tether", "1st", "2nd", "3rd", "4th");

    public static readonly Roll<IReadOnlyList<FatebreakerElement>> FallOfFaithElements = Roll.Repeat(4, Roll.AnyOf<FatebreakerElement>());

    public static readonly Roll<FatebreakerElement> LastLine = Roll.AnyOf<FatebreakerElement>().Ui("Last line");

    public static readonly Roll<Direction> TowerSide = Roll.OneOf(Direction.W, Direction.E).Ui("Towers", "West", "East");

    public static readonly Roll<TowerSizes> Sizes = Roll.OneOf(TowerSizes.All).Weighted(sizes => sizes.Weight).Ui("Tower sizes");

    // How the bots time their steps, so a peer's bot times its seat's as the host's does. Last, so
    // it never shifts the rolls above.
    public static readonly Roll<int> BotPacing = Roll.OneOf(Enumerable.Range(0, 1000).ToArray());

    // The part of the phase each belongs to.
    public static P1Practice PartOf(Roll roll)
        => roll == LastLine || roll == TowerSide || roll == Sizes ? P1Practice.LastTowers
            : roll == FallOfFaith || roll == FallOfFaithElements ? P1Practice.FallOfFaith
            : P1Practice.CyclonicBreak;
}

public static class FruP1FatebreakerRollsExtensions
{
    extension(Rolls<FruP1FatebreakerRolls> rolls)
    {
        public CyclonicBreakKind FirstCyclonicBreak => rolls.Get(FirstCyclonicBreak);
        public UtopianSkyKind UtopianSky => rolls.Get(UtopianSky);
        public Direction SafeLine => rolls.Get(SafeLine);
        public RoleGroup SinboundFires => rolls.Get(SinboundFires);
        public IReadOnlyList<bool> FirstEndSwings => rolls.Get(FirstEndSwings);
        public CyclonicBreakKind SecondCyclonicBreak => rolls.Get(SecondCyclonicBreak);
        public FatebreakerElement TurnOfTheHeavens => rolls.Get(TurnOfTheHeavens);
        public Direction SmallOrbs => rolls.Get(SmallOrbs);
        public IReadOnlyList<PartyRole> BoundOfFaith => rolls.Get(BoundOfFaith).Holders();
        // The southwest image's, then the southeast one's.
        public PartyRole BoundOfFaithTarget(int image) => rolls.BoundOfFaith[image];
        public PartyRole FallOfFaithTarget(int order) => rolls.Get(FallOfFaith).Holders(order + 1)[0];
        public int? FallOfFaithOrder(PartyRole role) => rolls.Get(FallOfFaith).TryGet(role, out var order) ? order - 1 : null;
        public FatebreakerElement FallOfFaithElement(int order) => rolls.Get(FallOfFaithElements)[order];
        public FatebreakerElement LastLine => rolls.Get(LastLine);
        public Direction TowerSide => rolls.Get(TowerSide);
        public TowerSizes TowerSizes => rolls.Get(Sizes);
        public int BotPacing => rolls.Get(BotPacing);

        // Where round the edge the three that swing stand.
        public IReadOnlyList<Direction> SwingingImages
            => rolls.Get(FirstEndSwings).Select((first, line) => rolls.SafeLine.Rotate(line + 1 + (first ? 0 : 4))).ToList();
    }
}

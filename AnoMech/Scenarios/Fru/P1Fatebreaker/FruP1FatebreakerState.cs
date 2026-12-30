using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Multiplayer;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerState(Rolls<FruP1FatebreakerRolls> rolls, P1Practice practice, bool keepsGoing, FruP1TankPlan tanks)
{
    // Every time in the phase counts from its first cast, this long after the pull.
    public const float FirstCastAfterPull = 7.67f;

    public Rolls<FruP1FatebreakerRolls> Rolls { get; } = rolls;
    public P1Practice Practice { get; } = practice;
    public bool KeepsGoing { get; } = keepsGoing;
    public FruP1TankPlan Tanks { get; } = tanks;
    public FruP1FatebreakerObjects Objects { get; } = new();

    public bool FromThePull => FruP1FatebreakerSettings.Of(Practice).Start == 0f;

    // Whom he's on as the run starts.
    public PartyRole HasHimFirst => FromThePull ? PartyRole.MainTank : Tanks.HasHimBetween;

    public bool Plays(P1Practice part) => FruP1FatebreakerSettings.Plays(Practice, KeepsGoing, part);

    // A moment of the phase on the run's own clock, which starts where the run does.
    public float OnTheRunClock(float time) => time + FirstCastAfterPull - FruP1FatebreakerSettings.Of(Practice).Start;

    // -- Multiplayer: the rolls and the tanks' plan a peer's shadow of the host's bots needs --

    internal FruP1FatebreakerAiReplayStateMessage ToMessage() => new(
        Practice, KeepsGoing,
        Rolls.FirstCyclonicBreak == CyclonicBreakKind.Pairs, Rolls.UtopianSky == UtopianSkyKind.Stacks, Rolls.SafeLine.Index(), Rolls.FirstEndSwings.ToArray(), Rolls.SinboundFires == FruP1FatebreakerRolls.Tanks,
        Rolls.SecondCyclonicBreak == CyclonicBreakKind.Pairs, Rolls.TurnOfTheHeavens == FatebreakerElement.Fire, Rolls.SmallOrbs == Direction.W, Rolls.BoundOfFaith.ToArray(),
        Enumerable.Range(0, 4).Select(Rolls.FallOfFaithTarget).ToArray(), Enumerable.Range(0, 4).Select(i => Rolls.FallOfFaithElement(i) == FatebreakerElement.Fire).ToArray(),
        Rolls.LastLine == FatebreakerElement.Fire, Rolls.TowerSide == Direction.W, Array.IndexOf(TowerSizes.All, Rolls.TowerSizes), Rolls.BotPacing, Tanks.First, Tanks.Second, Tanks.TogetherForTheSecondMark);

    internal static FruP1FatebreakerState? FromMessage(FruP1FatebreakerAiReplayStateMessage msg)
    {
        if (!Enum.IsDefined(msg.Practice) || !Enum.IsDefined(msg.FirstTrail) || !Enum.IsDefined(msg.SecondTrail) || msg.SafeLine is < 0 or > 3 || msg.TowerSizes < 0 || msg.TowerSizes >= TowerSizes.All.Length
            || msg.FirstEndSwings is not { Length: 3 } || msg.FallOfFaithFires is not { Length: 4 } || !AreRoles(msg.BoundOfFaith, 2) || !AreRoles(msg.FallOfFaith, 4))
            return null;
        return new FruP1FatebreakerState(new Rolls<FruP1FatebreakerRolls>(new Dictionary<Roll, object>
        {
            [FruP1FatebreakerRolls.FirstCyclonicBreak] = Kind(msg.FirstPairs),
            [FruP1FatebreakerRolls.UtopianSky] = msg.SkyStacks ? UtopianSkyKind.Stacks : UtopianSkyKind.Spread,
            [FruP1FatebreakerRolls.SafeLine] = Direction.All[msg.SafeLine],
            [FruP1FatebreakerRolls.FirstEndSwings] = msg.FirstEndSwings,
            [FruP1FatebreakerRolls.SinboundFires] = msg.FiresOnTanks ? FruP1FatebreakerRolls.Tanks : FruP1FatebreakerRolls.Healers,
            [FruP1FatebreakerRolls.SecondCyclonicBreak] = Kind(msg.SecondPairs),
            [FruP1FatebreakerRolls.TurnOfTheHeavens] = Element(msg.TurnIsFire),
            [FruP1FatebreakerRolls.SmallOrbs] = Side(msg.SmallOrbsWest),
            [FruP1FatebreakerRolls.BoundOfFaith] = new Assigned<Picked>(msg.BoundOfFaith, msg.BoundOfFaith.ToDictionary(role => role, _ => Picked.Yes)),
            [FruP1FatebreakerRolls.FallOfFaith] = new Assigned<int>(msg.FallOfFaith, msg.FallOfFaith.Select((role, i) => (role, i)).ToDictionary(o => o.role, o => o.i + 1)),
            [FruP1FatebreakerRolls.FallOfFaithElements] = msg.FallOfFaithFires.Select(Element).ToList(),
            [FruP1FatebreakerRolls.LastLine] = Element(msg.LastLineIsFire),
            [FruP1FatebreakerRolls.TowerSide] = Side(msg.TowersWest),
            [FruP1FatebreakerRolls.Sizes] = TowerSizes.All[msg.TowerSizes],
            [FruP1FatebreakerRolls.BotPacing] = msg.BotPacing,
        }), msg.Practice, msg.KeepsGoing, new FruP1TankPlan(msg.FirstTrail, msg.SecondTrail, msg.TogetherForTheSecondMark));
    }

    private static CyclonicBreakKind Kind(bool pairs) => pairs ? CyclonicBreakKind.Pairs : CyclonicBreakKind.Spread;
    private static FatebreakerElement Element(bool fire) => fire ? FatebreakerElement.Fire : FatebreakerElement.Lightning;
    private static Direction Side(bool west) => west ? Direction.W : Direction.E;
    private static bool AreRoles(PartyRole[]? roles, int count) => roles is not null && roles.Length == count && roles.All(Enum.IsDefined) && roles.Distinct().Count() == count;
}

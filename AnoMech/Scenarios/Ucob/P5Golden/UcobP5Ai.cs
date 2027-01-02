using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Ucob.P5Exaflares;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Scenarios.Ucob.UcobSpots;

namespace AnoMech.Scenarios.Ucob.P5Golden;

public sealed class UcobP5Ai(P5Plan plan) : IScenarioAi<UcobP5State>, IUcobStrat
{
    public string Name => plan.Name;
    public string Group => plan.Region;
    public PartyRole? ThirdHealerSeat => plan.ThirdHealerSeat;
    public IReadOnlyList<TankWay> Tanks => plan.Tanks;

    private const float Reaction = 0.5f;
    private const float StackRadius = 0.6f;
    private const float InFront = 5f;
    private const float Behind = 4f;
    private const float PartySpacing = 1.1f;
    private const float TanksApart = 0.6f;
    private const float RegroupsAfterAkhMorn = 2.5f;
    private const float StaysMiddle = 3f;
    private const float TanksStepOut = 0.5f;
    private const float PartyStepsOut = 2.2f;
    private const float RegroupsWithin = 3f;
    private const float InPlaceBefore = 0.5f;

    private SimWorld world = null!;
    private UcobP5State state = null!;
    private AiManager ai = null!;
    private UcobPace pace = null!;
    private float facing;
    private readonly List<PlannedMove> moves = [];

    private sealed record PlannedMove(float At, Func<PartyRole, float> Within, Func<PartyRole, Vector2, Vector2> Spot, bool HeStandsStill, float? By);

    public void Run(UcobP5State stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        ai = new AiManager(world);
        pace = new UcobPace(state.Rolls.Get(UcobP5Rolls.BotSeed));
        facing = 0f;
        moves.Clear();

        Plan(float.MinValue, _ => 0f, Stacked);
        for (var i = 0; i < P5Timeline.MornAfahs.Length; i++)
        {
            var landed = P5Timeline.MornAfahs[i] + P5Timeline.MornAfahLandsAfterCast + Reaction;
            var next = Array.FindIndex(P5Timeline.AkhMorns, akhMorn => akhMorn > landed);
            if (next < 0) Plan(landed, _ => 0f, (role, _) => plan.EnrageSpread[role]);
            else if (next == 0) Plan(P5Timeline.AkhMorns[0] + TanksStepOut, role => UcobTanks.IsTank(role) ? 0f : PartyStepsOut - TanksStepOut, (role, centre) => InFrontOrBehind(role, centre, next));
            else Plan(landed, _ => RegroupsWithin, (role, centre) => InFrontOrBehind(role, centre, next), heStandsStill: true);
        }
        for (var set = 0; set < P5Timeline.Exaflares.Length; set++)
        {
            if (state.Plays(P5Timeline.Exaflares[set])) _ = new ExaflareDodge(state.ExaflareSets[set], world, state.At(P5Timeline.SetStarts(set)));
            var over = P5Timeline.SetStarts(set) + state.ExaflareSets[set].LastHitAt + Reaction / 2f;
            if (state.Plays(over)) world.Events.Add(state.At(over), TurnWhereHeFaces);
            if (set == 0) Plan(over, _ => RegroupsWithin, (role, centre) => InFrontOrBehind(role, centre, 1), by: P5Timeline.AkhMorns[1] + P5Timeline.AkhMornLandsAfterCast - InPlaceBefore);
            else Plan(over, _ => RegroupsWithin, Stacked);
        }
        Plan(P5Timeline.AkhMornEnds(1) + RegroupsAfterAkhMorn, _ => RegroupsWithin, Stacked);
        StandWhereThePhaseLeftThem(moves.Where(move => move.At < state.Origin).MaxBy(move => move.At)!.Spot);
        foreach (var move in moves) Each(move);
        PlanProvokes();
    }

    private void Plan(float fightTime, Func<PartyRole, float> within, Func<PartyRole, Vector2, Vector2> spot, bool heStandsStill = false, float? by = null) => moves.Add(new PlannedMove(fightTime, within, spot, heStandsStill, by));

    private void StandWhereThePhaseLeftThem(Func<PartyRole, Vector2, Vector2> spot)
    {
        if (state.Start != P5Start.MornAfah1) UcobSteering.PutBotsOn(world, role => spot(role, Centre()));
        ai.Move(0f, () => Spots(role => spot(role, Centre())));
    }

    private void Each(PlannedMove move)
    {
        if (!state.Plays(move.At)) return;
        Vector2? stood = null;
        if (move.HeStandsStill) world.Events.Add(state.At(move.At), () => stood = Centre());
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var leaves = pace.Within(role, move.At, move.At, move.At + move.Within(role));
            void Go(float delay) => ai.Move(delay, () => Spots(mover => mover == role ? move.Spot(role, stood ?? Centre()) : null));
            if (move.By is not { } by)
            {
                Go(state.At(leaves));
                continue;
            }
            world.Events.Add(state.At(move.At), () =>
            {
                var walk = world.Party.Get(role) is { } member ? Vector2.Distance(Flat(world.Party.StratPosition(member)), move.Spot(role, Centre())) / AiManager.RunSpeed : 0f;
                Go(MathF.Max(0f, MathF.Min(leaves, by - walk) - move.At));
            });
        }
    }

    private void PlanProvokes()
    {
        foreach (var stretch in P5Timeline.Tanks.Skip(1))
        {
            var taker = state.Tanks.Holder(stretch.From);
            if (taker != state.Tanks.Holder(stretch.From - 0.1f) && state.Plays(stretch.From)) ai.UseAction(state.At(stretch.From), taker, JobActions.Provoke, Bahamut);
        }
    }

    private SimEnemy? Bahamut() => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.BahamutPrime && !e.Dead);

    private Vector2 Centre()
    {
        if (Bahamut() is not { } bahamut) return Vector2.Zero;
        var at = Flat(bahamut.Position);
        return at.Length() > StaysMiddle ? Vector2.Normalize(at) * StaysMiddle : at;
    }

    private void TurnWhereHeFaces()
    {
        if (plan.AlwaysNorth || Bahamut() is not { ShownTarget: { } tank } bahamut) return;
        var toTank = Flat(tank.Position) - Flat(bahamut.Position);
        if (toTank.LengthSquared() > 1f) facing = MathF.Round(DegreesOf(toTank) / 45f) * 45f;
    }

    private static IAiMove Spots(Func<PartyRole, Vector2?> spot) => AiMove.Create([.. Enum.GetValues<PartyRole>().Select(spot)]).NaturalOrder();

    private static Vector2 Stacked(PartyRole role, Vector2 centre) => centre + Polar(45f * (int)role, StackRadius);

    private Vector2 InFrontOrBehind(PartyRole role, Vector2 centre, int akhMorn)
    {
        var front = centre + Polar(facing, InFront);
        var behind = centre + Polar(facing + 180f, Behind);
        var shared = state.Tanks.Ways[akhMorn] == TankWay.Together;
        return !UcobTanks.IsTank(role) || (role != state.Tanks.Holder(P5Timeline.AkhMorns[akhMorn]) && !shared)
            ? behind + Polar(60f * (int)role, PartySpacing)
            : shared ? front + Polar(facing + (role == PartyRole.MainTank ? -90f : 90f), TanksApart) : front;
    }
}

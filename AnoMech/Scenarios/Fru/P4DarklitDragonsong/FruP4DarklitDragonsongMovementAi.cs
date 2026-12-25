using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4DarklitDragonsong.FruP4DarklitDragonsongState;

namespace AnoMech.Scenarios.Fru.P4DarklitDragonsong;

public abstract class FruP4DarklitDragonsongMovementAi : IScenarioAi<FruP4DarklitDragonsongState>, IDarklitStrat
{
    private const float PuddlesHit = 9.15f;
    private const float CursesStart = 28.9f;
    private const float ConesHit = 33.05f;
    private const float SpiritTakerHits = 35.6f;
    private const float WingHits = 40.03f;
    private const float FarSomberDanceHits = 43.8f;
    private const float OracleHasLanded = 44.9f;

    private static readonly Vector3 FragmentPosition = new(0f, 0f, -16f);

    public abstract string Name { get; }
    public abstract string Group { get; }
    public abstract string LineOrder { get; }
    public abstract string FreeCorners { get; }
    public abstract Vector3 PuddleBait { get; }

    protected abstract PartyRole[] SeatEveryone();
    protected abstract Vector3 OpeningSpot(PartyRole role);
    protected abstract float OpeningScatter { get; }
    protected abstract Vector3 LineupSpot(PartyRole role);
    protected abstract Vector3 SpiritTakerLineSpot(PartyRole role);
    protected abstract Vector3 AkhMornSpot(PartyRole role);

    protected FruP4DarklitDragonsongState State { get; private set; } = null!;
    protected SimWorld World { get; private set; } = null!;
    private RoomToSpread room = null!;
    private SeatWalks walks = null!;
    private PartyRole[] seats = [];
    private PartyRole[] seatsAfterTheWaterSwap = [];
    private PartyRole somberTank;
    private Vector3 farSomberDanceSpot;
    private Vector3 oracleBeforeTheSomberDance;

    public IReadOnlyList<PartyRole> Seats => seats;
    public IReadOnlyList<PartyRole> SeatsAfterTheWaterSwap => seatsAfterTheWaterSwap;
    public PartyRole SomberTank => somberTank;

    public void Run(FruP4DarklitDragonsongState state, SimWorld world)
    {
        State = state;
        World = world;
        seats = SeatEveryone();
        seatsAfterTheWaterSwap = SwapFreeWaterWithItsPartnerWhenWatersShareASide();
        somberTank = state.SomberTank ??= ChooseSomberTank();
        room = new RoomToSpread(world, SpiritTakerHits, FragmentPosition, SpiritTakerSpot);
        walks = new SeatWalks(world);
        world.Events.Add(40.5f, PickAWallForSomberDance);
        var noise = new Rng(state.BotPacing).Fork("fru-p4-darklit-dragonsong-ai");
        foreach (var role in Enum.GetValues<PartyRole>()) LayOutTheWalk(role, noise.Fork(role.ToString()));
    }

    public void Tick(FruP4DarklitDragonsongState state, SimWorld world, float delta)
    {
        room.Look(world.Events.Elapsed);
        walks.Tick();
    }

    private void LayOutTheWalk(PartyRole role, Rng pace)
    {
        var walk = walks.For(role, pace);
        walk.Leave(0.3f, 2.5f, () => PuddleBait, 0.6f);
        walk.Leave(6.75f, 7.7f, () => OpeningSpot(role), OpeningScatter, inPlaceBy: PuddlesHit - 0.2f);
        walk.Leave(15f, 17.8f, () => LineupSpot(role), 2.4f);
        walk.Leave(23.8f, 26.4f, () => TowerOrConeSpot(role), Chained(role) ? 0.8f : 0.6f, inPlaceBy: CursesStart - 0.5f);
        var ownSpot = SpiritTakerSpot(role) + SeatWalk.Somewhere(pace, 1f);
        walk.Leave(ConesHit + 0.35f, ConesHit + 1.6f, () => room.SpotFor(role, ownSpot), inPlaceBy: SpiritTakerHits - 0.2f);
        walk.Leave(36.2f, 38.5f, () => WaterStack(role), 1.3f, inPlaceBy: WingHits - 0.3f);
        if (role == somberTank) TakeBothSomberDancesAtTheWall(walk);
        else DriftBackToTheMiddle(walk, role);
    }

    private void TakeBothSomberDancesAtTheWall(SeatWalk walk)
    {
        walk.Leave(40.6f, 41.6f, () => farSomberDanceSpot, 0.6f, inPlaceBy: FarSomberDanceHits - 0.3f, sprints: true);
        walk.Once(OracleJumpedAtTheBait, 0.15f, 0.55f, JustPastOracleFromCenter, atTheLatest: OracleHasLanded + 0.8f);
        walk.Leave(48.2f, 50f, () => AkhMornSpot(somberTank), 0.5f);
    }

    private void DriftBackToTheMiddle(SeatWalk walk, PartyRole role)
    {
        walk.Leave(42f, 46f, () => AFewStepsIn(role), 0.9f);
        walk.Leave(47.3f, 53.3f, () => AkhMornSpot(role), 0.5f);
    }

    private PartyRole[] SwapFreeWaterWithItsPartnerWhenWatersShareASide()
    {
        var after = seats.ToArray();
        var free = Array.IndexOf(after, State.FreeWater);
        var partner = 11 - free;
        if ((Array.IndexOf(after, State.TetherWater) < 2) == (free < 6)) (after[free], after[partner]) = (after[partner], after[free]);
        return after;
    }

    protected virtual PartyRole ChooseSomberTank() => PartyRole.MainTank;

    private Vector3 OraclePosition()
        => World.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP4)?.Position ?? Vector3.Zero;

    private void PickAWallForSomberDance()
    {
        oracleBeforeTheSomberDance = OraclePosition();
        var isClearlyOnTheirHalf = OnTheSafeHalf(oracleBeforeTheSomberDance).X > 3f;
        farSomberDanceSpot = OnTheSafeHalf(isClearlyOnTheirHalf ? new Vector3(-15.5f, 0f, 2f) : new Vector3(17.8f, 0f, 0.5f));
    }

    private bool OracleJumpedAtTheBait() => Vector3.Distance(OraclePosition(), oracleBeforeTheSomberDance) > 0.01f;

    private Vector3 JustPastOracleFromCenter()
    {
        var oracle = OraclePosition();
        return oracle.LengthSquared() > 0.01f ? oracle + Vector3.Normalize(oracle) * 2f : oracle;
    }

    protected int Seat(PartyRole role) => Array.IndexOf(seatsAfterTheWaterSwap, role);
    protected bool Chained(PartyRole role) => Seat(role) < 4;
    protected bool North(PartyRole role) => Seat(role) % 4 < 2;
    protected bool West(PartyRole role) => Seat(role) % 4 is 0 or 3;

    public Vector3? SpreadSpot(PartyRole role) => SpiritTakerSpot(role);
    public Vector3? WaterSpot(PartyRole role) => WaterStack(role);
    public Vector3? DanceSpot(PartyRole role) => role == somberTank ? farSomberDanceSpot : AFewStepsIn(role);

    private Vector3 TowerOrConeSpot(PartyRole role)
        => Chained(role) ? InTheirCorner(role, 1.65f, 7.7f, 8.9f) : InTheirCorner(role, 3.7f, 1.75f, 1.75f);

    private Vector3 SpiritTakerSpot(PartyRole role) => Chained(role) ? InTheirCorner(role, 6f, 7.4f, 9.5f) : SpiritTakerLineSpot(role);

    private Vector3 InTheirCorner(PartyRole role, float sideways, float north, float south) => new(West(role) ? -sideways : sideways, 0f, North(role) ? -north : south);

    private Vector3 WaterStack(PartyRole role) => OnTheSafeHalf(North(role) ? new Vector3(5f, 0f, -5.8f) : new Vector3(4.2f, 0f, 7.8f));

    private Vector3 AFewStepsIn(PartyRole role) => OnTheSafeHalf(North(role) ? new Vector3(2.7f, 0f, -4.7f) : new Vector3(2f, 0f, 6.8f));

    private Vector3 OnTheSafeHalf(Vector3 east) => State.EastWing ? east with { X = -east.X } : east;
}

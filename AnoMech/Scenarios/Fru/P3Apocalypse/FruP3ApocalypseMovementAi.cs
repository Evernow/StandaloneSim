using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P3Apocalypse.FruP3ApocalypseState;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

public abstract class FruP3ApocalypseMovementAi : IScenarioAi<FruP3ApocalypseState>, IApocalypseStrat
{
    private const float SpiritTakerHits = 24.8f;
    private const float DanceBaitOut = 17.9f;
    private const PartyRole DanceTank = PartyRole.OffTank;

    protected readonly record struct Place(bool TankHealerGroup, bool Near, bool Right);

    public abstract string Name { get; }
    public abstract string Group { get; }
    public abstract string WhichLine { get; }
    public abstract string SpreadRule { get; }

    protected abstract float TankHealerOpeningOctant { get; }
    protected abstract float TankHealerSafeLineOctant { get; }
    protected abstract Place OpeningPlace(PartyRole role);
    protected abstract Place StackPlace(PartyRole role);
    protected abstract Place SafeLinePlace(PartyRole role);

    protected FruP3ApocalypseState State { get; private set; } = null!;
    private SimWorld world = null!;
    private RoomToSpread room = null!;
    private SeatWalks walks = null!;
    private readonly int[] slots = new int[8];

    public void Run(FruP3ApocalypseState state, SimWorld simWorld)
    {
        State = state;
        world = simWorld;
        SwapHigherPriorityDuplicates();
        room = new RoomToSpread(world, SpiritTakerHits, placeOf: SpiritTakerSpot, lastToLeaveForTheirPlace: 0.55f);
        walks = new SeatWalks(world);
        var noise = new Rng(state.BotPacing).Fork("fru-p3-apocalypse-ai");
        foreach (var role in Enum.GetValues<PartyRole>()) LayOutTheWalk(role, noise.Fork(role.ToString()));
    }

    public void Tick(FruP3ApocalypseState state, SimWorld simWorld, float delta)
    {
        room.Look(world.Events.Elapsed);
        walks.Tick();
    }

    private void LayOutTheWalk(PartyRole role, Rng pace)
    {
        var walk = walks.For(role, pace);
        walk.Leave(0.3f, 4.5f, () => WaitingSpot(role), 2.2f);
        if (Swaps(role)) walk.Leave(13.9f, 16.1f, () => FirstWaterStack(role), 1.2f);
        else walk.Leave(15f, 20.5f, () => FirstWaterStack(role), 1.2f, inPlaceBy: WaterMarkerAt(1) + 3.5f);
        SpreadForSpiritTaker(walk, role, pace);
        walk.Leave(25.8f, 28.6f, () => SafeLineSpot(role), 0.35f, inPlaceBy: WaveAt(0) - 0.5f);
        GoBackInOnceEruptionHits(walk, role);
        if (role == DanceTank) walk.Leave(41.85f, 42.35f, () => DanceBait(6.2f), 0.3f).Then(() => DanceBait(DanceBaitOut), 0.5f);
        else walk.Leave(43.2f, 45.6f, () => DriftingIn(role), 1f);
        walk.Once(OracleHasLanded, 0.05f, role == DanceTank ? 0.2f : 0.55f, () => InFrontOfOracle(role), 0.6f);
        walk.Leave(48.35f, 48.75f, () => LastWaterStack(role), 0.9f, inPlaceBy: WaterAt(3) - 0.4f, sprints: true);
    }

    private void SpreadForSpiritTaker(SeatWalk walk, PartyRole role, Rng pace)
    {
        var ownSpot = SpiritTakerSpot(role) + SeatWalk.Somewhere(pace, 0.6f);
        walk.Leave(23.3f, StackPlace(role).Near ? 24.1f : 24f, () => room.SpotFor(role, ownSpot), inPlaceBy: SpiritTakerHits + 0.4f);
    }

    private void GoBackInOnceEruptionHits(SeatWalk walk, PartyRole role)
    {
        var place = SafeLinePlace(role);
        if (!place.Near)
        {
            walk.Leave(36.1f, 36.5f, () => OnTheirSafeLine(role, 15.4f), 0.3f);
            walk.Then(() => SecondWaterStack(role), 0.35f);
        }
        else if (IsOneWaymarkFurther(place)) walk.Leave(36.05f, 36.25f, () => SecondWaterStack(role), 0.35f);
        else walk.Leave(36.05f, 36.9f, () => SecondWaterStack(role), 0.35f);
    }

    private void SwapHigherPriorityDuplicates()
    {
        for (var i = 0; i < slots.Length; i++) slots[i] = i;
        var supports = HigherPriorityDuplicates(0);
        var dps = HigherPriorityDuplicates(4);
        for (var i = 0; i < supports.Length; i++)
            (slots[supports[i]], slots[dps[i]]) = (slots[dps[i]], slots[supports[i]]);
    }

    private int[] HigherPriorityDuplicates(int start) => Enumerable.Range(0, 4)
        .Where(duration => Enumerable.Range(start, 4).Count(i => State.WaterDurations[i] == duration) == 2)
        .Select(duration => Enumerable.Range(start, 4).First(i => State.WaterDurations[i] == duration))
        .ToArray();

    public PartyRole PlaceOf(PartyRole role) => (PartyRole)slots[(int)role];
    private bool Swaps(PartyRole role) => PlaceOf(role) != role;
    protected bool TankHealerGroup(PartyRole role, bool afterSwaps = true) => (afterSwaps ? slots[(int)role] : (int)role) < 4;
    protected int AgainstTheLights => State.Clockwise ? -1 : 1;

    public Vector3? EruptionSpot(PartyRole role) => SafeLineSpot(role);

    private Vector3 WaitingSpot(PartyRole role)
    {
        var place = OpeningPlace(role);
        return LookingOut(OpeningOctant(place), place.Near ? 5.8f : 8.8f, ToTheirSide(place, place.Near ? 0.9f : 1.5f));
    }

    private Vector3 FirstWaterStack(PartyRole role)
    {
        var place = StackPlace(role);
        return LookingOut(OpeningOctant(place), place.Near ? 6.7f : 7.7f, ToTheirSide(place, 0.4f));
    }

    private Vector3 SpiritTakerSpot(PartyRole role)
    {
        var place = StackPlace(role);
        return LookingOut(OpeningOctant(place), place.Near ? 5f : 14.4f, ToTheirSide(place, 5.3f));
    }

    private Vector3 SafeLineSpot(PartyRole role)
    {
        var place = SafeLinePlace(role);
        var line = SafeLineOctant(place.TankHealerGroup);
        if (!place.Near) return AtOctant(line + (place.Right ? 10.9f : -10.9f) / 45f, 19f);
        return AtOctant(IsOneWaymarkFurther(place) ? line + AgainstTheLights * 43f / 45f : line, 10.2f);
    }

    private bool IsOneWaymarkFurther(Place place) => place.Right == !State.Clockwise;

    private Vector3 OnTheirSafeLine(PartyRole role, float yalmsOut) => AtOctant(SafeLineOctant(SafeLinePlace(role).TankHealerGroup), yalmsOut);

    private Vector3 SecondWaterStack(PartyRole role) => AtOctant(SafeLineOctant(TankHealerGroup(role)), 3.7f);

    private Vector3 DriftingIn(PartyRole role) => AtOctant(SafeLineOctant(TankHealerGroup(role)), 1.8f);

    private Vector3 DanceBait(float yalmsOut) => AtOctant(SafeLineOctant(TankHealerGroup(DanceTank)) + AgainstTheLights, yalmsOut);

    private Vector3 OraclePosition()
        => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OracleP3)?.Position ?? Vector3.Zero;

    private bool OracleHasLanded() => OraclePosition().LengthSquared() > 0.01f;

    private Vector3 InFrontOfOracle(PartyRole role)
    {
        var oracle = OraclePosition();
        var aside = 1.5f * Math.Clamp((oracle.Length() - 2f) / 7f, 0f, 1f);
        return oracle + TowardTheMiddle(oracle) * 3.6f + ToTheirSideOfOracle(role, oracle) * aside;
    }

    private Vector3 LastWaterStack(PartyRole role)
    {
        var oracle = OraclePosition();
        return TowardTheMiddle(oracle) * -1.9f + ToTheirSideOfOracle(role, oracle) * 5.3f;
    }

    private Vector3 ToTheirSideOfOracle(PartyRole role, Vector3 oracle)
    {
        var inward = TowardTheMiddle(oracle);
        return new Vector3(-inward.Z, 0f, inward.X) * (TankHealerGroup(role) ? 1f : -1f);
    }

    private static Vector3 TowardTheMiddle(Vector3 oracle) => oracle.LengthSquared() > 0.01f ? Vector3.Normalize(-oracle) : Vector3.UnitZ;

    private float OpeningOctant(Place place) => TankHealerOpeningOctant + (place.TankHealerGroup ? 0f : 4f);
    private float SafeLineOctant(bool tankHealers) => TankHealerSafeLineOctant + (tankHealers ? 0f : 4f);

    private static float ToTheirSide(Place place, float yalms) => place.Right ? yalms : -yalms;

    private static Vector3 AtOctant(float octant, float yalmsOut) => LookingOut(octant, yalmsOut, 0f);

    private static Vector3 LookingOut(float octant, float yalmsOut, float yalmsRight)
    {
        var angle = octant * MathF.PI / 4f;
        return new Vector3(MathF.Sin(angle), 0f, -MathF.Cos(angle)) * yalmsOut + new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * yalmsRight;
    }
}

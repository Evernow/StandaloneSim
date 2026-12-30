using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.CrystallizeTimeAssignment;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeRoutes;
using static AnoMech.Scenarios.Fru.P4CrystallizeTime.FruP4CrystallizeTimeState;

namespace AnoMech.Scenarios.Fru.P4CrystallizeTime;

public enum CrystallizeTimeAssignment { AeroWest, IceWest, Eruption, Ice, Darkness, Water, AeroEast, IceEast }

public abstract class FruP4CrystallizeTimeMovementAi : IScenarioAi<FruP4CrystallizeTimeState>, ICrystallizeStrat
{
    private const float ThrowerHasSettled = 24.9f;
    private const float ThrowerIsOffTheirSpot = 0.5f;
    private const float ThrowerIsElsewhere = 4f;
    private const float AeroHits = 25.92f;
    private const float DarkBlizzardHits = 25.92f;
    private const float TheHeadIsLate = 26.1f;
    private const float AeroThrowEnds = 27.46f;
    // Unholy Darkness goes off at 28.8: somebody a step short of their spot is still in the stack.
    private const float InTheStackBy = 29f;
    private const float TheHeadIsNotComing = 31f;
    private const float StepAsideForAStrip = 0.6f;
    private const float CloseToAStrip = 0.3f;
    private const float TimeToTurnRound = 0.4f;
    private const float LastToLeaveForReturn = 41.6f;
    private const float ForGood = 100f;
    private const float CertainItHasHit = 0.05f;
    private const float CloseEnoughToMakeReturn = 17.5f;
    private const float SpiritTakerHits = 48.5f;
    private const float WingsStart = 51.6f;

    public abstract string Name { get; }
    public abstract string Group { get; }
    public abstract string WhoGoesWest { get; }
    public abstract bool HasSpiritTakerSpots { get; }
    public abstract bool BlocksFirstWing { get; }
    public abstract string SpiritTakerOrder { get; }
    public abstract string ReturnPlace(PartyRole role);
    public abstract Vector3 RewindSpot(PartyRole role);
    public abstract Vector3 AkhMornSpot(PartyRole role);

    protected abstract IReadOnlyList<PartyRole> WestFirst { get; }
    protected abstract float ReturnScatter(PartyRole role);
    protected abstract Vector3 SpiritTakerSpot(PartyRole role);

    protected FruP4CrystallizeTimeState State { get; private set; } = null!;
    protected SimWorld World { get; private set; } = null!;
    private Rng noise = null!;
    private RoomToSpread room = null!;
    private readonly Dictionary<PartyRole, CrystallizeTimeAssignment> assignments = [];
    private SeatWalks walks = null!;

    public virtual void Run(FruP4CrystallizeTimeState state, SimWorld world)
    {
        State = state;
        World = world;
        noise = new Rng(state.BotPacing).Fork("fru-p4-crystallize-time-ai");
        room = new RoomToSpread(world, SpiritTakerHits, FragmentPosition);
        AssignSidesByPriority();
        walks = new SeatWalks(world);
        foreach (var assignment in Enum.GetValues<CrystallizeTimeAssignment>()) LayOutTheWalk(assignment);
    }

    public void Tick(FruP4CrystallizeTimeState state, SimWorld world, float delta)
    {
        room.Look(world.Events.Elapsed);
        walks.Tick();
    }

    public CrystallizeTimeAssignment RouteOf(PartyRole role) => assignments[role];

    private void AssignSidesByPriority()
    {
        assignments.Clear();
        foreach (var role in Enum.GetValues<PartyRole>())
            assignments[role] = State.Debuff(role) switch
            {
                CrystallizeDebuff.RedAero => IsWestOfPair(role) ? AeroWest : AeroEast,
                CrystallizeDebuff.RedIce => IsWestOfPair(role) ? IceWest : IceEast,
                CrystallizeDebuff.BlueEruption => Eruption,
                CrystallizeDebuff.BlueIce => Ice,
                CrystallizeDebuff.BlueDarkness => Darkness,
                _ => Water,
            };
    }

    private bool IsWestOfPair(PartyRole role) => WestFirst.First(r => State.Debuff(r) == State.Debuff(role)) == role;

    private PartyRole RoleOf(CrystallizeTimeAssignment assignment) => assignments.First(a => a.Value == assignment).Key;

    private void LayOutTheWalk(CrystallizeTimeAssignment assignment)
    {
        var role = RoleOf(assignment);
        var pace = noise.Fork(role.ToString());
        var walk = walks.For(role, pace);
        walk.Leave(1f, 9f, () => new Vector3(0, 0, 1.7f), 3.4f);
        switch (assignment)
        {
            case AeroWest or AeroEast: ThrowTheBluesAndMeetTheHeadFartherSouth(walk, role, assignment == AeroWest); break;
            case IceWest or IceEast: LetTheHeadComeAndGoNorth(walk, role, assignment == IceWest); break;
            case Eruption: WaitAloneBehindTheNorthSlowHourglass(walk); break;
            default: GetThrownAcrossByDarkAero(walk, inFront: pace.NextSingle(1.4f, 2.3f)); break;
        }
        if (assignment is AeroWest or AeroEast or IceWest or IceEast) CrossTheStripsStraightToTheCorner(walk, role, startsNorth: assignment is IceWest or IceEast);
        else CrossTheStripsThroughMyPuddle(walk, role, assignment);
        SetReturnAndSpread(walk, role, assignment);
        walk.Rest(WingsStart);
        walk.Leave(60.9f, 63.1f, () => AkhMornSpot(role), 0.4f);
    }

    private void ThrowTheBluesAndMeetTheHeadFartherSouth(SeatWalk walk, PartyRole role, bool west)
    {
        var side = west ? -1f : 1f;
        var isBehindTheSlowHourglass = west != State.SlowNorthwest;
        walk.Leave(14.4f, 16.8f, () => new Vector3(12f * side, 0, 14.9f), 0.4f);
        if (isBehindTheSlowHourglass)
        {
            walk.Leave(22.95f, 24f, ThrowersSpot, 0.15f);
            walk.Leave(26.6f, 27.8f, () => new Vector3(7.8f * side, 0, 17f), 0.5f);
            walk.Leave(28.2f, 29f, () => new Vector3(7.3f * side, 0, 10.8f), 0.3f);
        }
        else
        {
            walk.Leave(23.2f, 24.9f, () => new Vector3(9.7f * side, 0, 16.6f), 0.3f);
            walk.Leave(26.6f, 27.4f, () => new Vector3(6.6f * side, 0, 17.9f), 0.3f);
            walk.Leave(28.5f, 29.05f, () => new Vector3(7.3f * side, 0, 10.8f), 0.3f);
        }
        walk.Once(LostClaw(role), 0f, 0.7f, () => InTheWavesFrame(-1.4f, 17.4f), 0.8f, atTheLatest: TheHeadIsNotComing);
    }

    private void LetTheHeadComeAndGoNorth(SeatWalk walk, PartyRole role, bool west)
    {
        var side = west ? -1f : 1f;
        walk.Leave(14.4f, 16.8f, () => new Vector3(12.4f * side, 0, 0), 0.4f);
        var theNorthSlowHourglassIsMine = west == State.SlowNorthwest;
        if (theNorthSlowHourglassIsMine)
        {
            walk.Once(LostClaw(role), 0.05f, 0.5f, UnholyDarknessStack, 1.2f, notBefore: DarkBlizzardHits, hurriesFrom: TheHeadIsLate);
            walk.Leave(29.85f, 30.8f, NorthWall, 1.2f);
        }
        else
        {
            walk.Once(LostClaw(role), 0.05f, 0.5f, () => new Vector3(18.1f * side, 0, 3.7f), 0.3f, notBefore: DarkBlizzardHits, hurriesFrom: TheHeadIsLate);
            walk.Leave(28.42f, 28.95f, () => new Vector3(12.8f * side, 0, -8f), 0.6f);
            walk.Then(NorthWall, 1.2f);
        }
    }

    private void WaitAloneBehindTheNorthSlowHourglass(SeatWalk walk)
    {
        walk.Leave(15.6f, 17.4f, () => TowardTheNorthSlowHourglass(11.8f, -15.3f), 0.4f);
        walk.Leave(26.3f, 28.2f, UnholyDarknessStack, 1.2f);
        walk.Leave(29.85f, 30.8f, NorthWall, 1.2f);
    }

    private void GetThrownAcrossByDarkAero(SeatWalk walk, float inFront)
    {
        walk.Leave(15.6f, 17.4f, () => TowardTheNorthSlowHourglass(-12.4f, 14.2f), 0.6f);
        walk.Leave(23.1f, 24.3f, () => BetweenTheThrowerAndTheNorthSlowHourglass(inFront), 0.18f);
        walk.Rest(AeroHits);
        walk.Leave(AeroThrowEnds, AeroThrowEnds + 0.35f, UnholyDarknessStack, 1.2f, inPlaceBy: InTheStackBy, sprints: true);
        walk.Leave(29.85f, 30.8f, NorthWall, 1.2f);
    }

    private Vector3 BetweenTheThrowerAndTheNorthSlowHourglass(float inFront)
    {
        var thrower = ThrowersSpot();
        if (World.Events.Elapsed >= ThrowerHasSettled && World.Party.Get(RoleOf(State.SlowNorthwest ? AeroEast : AeroWest)) is { } person
            && Vector3.Distance(person.Position, thrower) is > ThrowerIsOffTheirSpot and < ThrowerIsElsewhere)
            thrower = person.Position;
        return thrower + Vector3.Normalize(TowardTheNorthSlowHourglass(9f, -10f) - thrower) * inFront;
    }

    private Vector3 ThrowersSpot() => TowardTheNorthSlowHourglass(-9.7f, 16.75f);

    private Vector3 UnholyDarknessStack() => TowardTheNorthSlowHourglass(12.6f, -13.1f);
    private Vector3 NorthWall() => InTheWavesFrame(-1.7f, -17f);

    private void CrossTheStripsStraightToTheCorner(SeatWalk walk, PartyRole role, bool startsNorth)
    {
        var side = startsNorth ? -1f : 1f;
        walk.Leave(33.7f, 34.8f, () => NotIntoAStripAboutToHit(role, InTheWavesFrame(1f, 15.8f * side), until: 36.1f), 0.5f);
        walk.Leave(35.1f, 36.1f, () => InTheWavesFrame(2.2f, 11.3f * side), 1f);
        if (startsNorth == State.North)
        {
            walk.Then(() => NotIntoAStripAboutToHit(role, NearEnoughToReturn(role, InTheWavesFrame(3f, 8.2f * side)), until: 39.6f), 1.4f);
            walk.Leave(38.75f, 39.6f, () => InTheWavesFrame(4.2f, 11.5f * side), 0.9f);
        }
        else walk.Then(() => NotIntoAStripAboutToHit(role, NearEnoughToReturn(role, InTheWavesFrame(3f, 2.2f * side)), LastToLeaveForReturn), 1.6f);
    }

    private void CrossTheStripsThroughMyPuddle(SeatWalk walk, PartyRole role, CrystallizeTimeAssignment blue)
    {
        var source = PuddleOf(blue);
        var isWhereTheWavesEnd = (source is IceWest or AeroWest) == State.East;
        var isTheHeadsFirst = source is IceWest or IceEast;
        var towardTheCorner = State.North ? -1f : 1f;
        var untilItIsSafe = () => NearEnoughToReturn(role, (isWhereTheWavesEnd, isTheHeadsFirst) switch
        {
            (true, true) => State.North ? InTheWavesFrame(-5f, 1.8f) : InTheWavesFrame(-5f, -1.8f),
            (true, false) => State.North ? InTheWavesFrame(-2f, 1.9f) : InTheWavesFrame(-1f, 11.4f),
            (false, true) => InTheWavesFrame(8.5f, -1.8f * towardTheCorner),
            (false, false) => State.North ? InTheWavesFrame(5.4f, 1.9f) : InTheWavesFrame(7f, 11.4f),
        });
        switch (isWhereTheWavesEnd, isTheHeadsFirst)
        {
            case (true, true):
                walk.Leave(33.7f, 34.8f, () => NotIntoAStripAboutToHit(role, InTheWavesFrame(1.2f, -11.5f)), 0.5f);
                walk.Then(() => NotIntoAStripAboutToHit(role, InTheWavesFrame(1.2f, -4.2f)), 0.5f);
                walk.Then(() => NotIntoAStripAboutToHit(role, InTheWavesFrame(-4f, -1.7f)), 0.5f);
                break;
            case (true, false):
                walk.Leave(33.7f, 34.7f, () => NotIntoAStripAboutToHit(role, InTheWavesFrame(1.1f, -9f)), 0.5f);
                walk.Then(() => NotIntoAStripAboutToHit(role, InTheWavesFrame(1.1f, -3.5f)), 0.5f);
                break;
            case (false, true):
                walk.Leave(33.7f, 34.8f, () => NotIntoAStripAboutToHit(role, InTheWavesFrame(2.6f, -13f)), 0.5f);
                break;
            default:
                walk.Leave(33.7f, 34.8f, () => NotIntoAStripAboutToHit(role, InTheWavesFrame(2.2f, -10f)), 0.5f);
                break;
        }
        walk.Then(() => State.DragonPuddles.TryGetValue(RoleOf(source), out var puddle)
            ? NotIntoAStripAboutToHit(role, puddle - new Vector3(0, 0, 0.5f * towardTheCorner))
            : NotIntoAStripAboutToHit(role, untilItIsSafe(), LastToLeaveForReturn));
        walk.Once(LostFang(role), 0.05f, 0.35f, () => NotIntoAStripAboutToHit(role, untilItIsSafe(), LastToLeaveForReturn), 0.5f);
    }

    private void SetReturnAndSpread(SeatWalk walk, PartyRole role, CrystallizeTimeAssignment assignment)
    {
        var isAlreadyOnTheCornersSide = assignment switch
        {
            IceWest or IceEast => State.North,
            AeroWest or AeroEast => !State.North,
            _ => !State.North && PuddleOf(assignment) is AeroWest or AeroEast,
        };
        var (from, to, notBefore) = isAlreadyOnTheCornersSide ? (41f, 42.1f, 39.9f) : (40.75f, 41.5f, TidalLightHitsAt(true, 1) + CertainItHasHit);
        walk.Leave(from, to, () => NotIntoAStripAboutToHit(role, RewindSpot(role), ForGood), ReturnScatter(role), inPlaceBy: 43.9f, notBefore);
        var home = SpiritTakerSpot(role);
        walk.Leave(45.1f, 46.8f, () => room.SpotFor(role, home), inPlaceBy: 47.9f);
    }

    private Vector3 NearEnoughToReturn(PartyRole role, Vector3 wait)
    {
        var place = RewindSpot(role);
        var acrossTheStrips = MathF.Abs(place.Z - wait.Z);
        var alongThem = MathF.Sqrt(MathF.Max(CloseEnoughToMakeReturn * CloseEnoughToMakeReturn - acrossTheStrips * acrossTheStrips, 0f));
        return wait with { X = Math.Clamp(wait.X, place.X - alongThem, place.X + alongThem) };
    }

    private Vector3 NotIntoAStripAboutToHit(PartyRole role, Vector3 spot, float until = 0f)
    {
        if (World.Party.Get(role) is not { } member) return spot;
        var now = World.Events.Elapsed;
        var at = World.Party.StratPosition(member);
        foreach (var strip in TidalLights().Where(s => s.HitsAt + CertainItHasHit > now).OrderBy(s => s.HitsAt))
        {
            var left = strip.HitsAt + CertainItHasHit - now;
            var way = Vector3.Distance(at, spot);
            if (MathF.Max(way / SeatWalk.RunSpeed + TimeToTurnRound, until - now) < left) break;
            var whenItHits = way <= SeatWalk.RunSpeed * left ? spot : at + (spot - at) / way * SeatWalk.RunSpeed * left;
            var (then, mine) = strip.AlongX ? (whenItHits.X, at.X) : (whenItHits.Z, at.Z);
            if (then < strip.From - CloseToAStrip || then > strip.To + CloseToAStrip) continue;
            var outside = mine > (strip.From + strip.To) / 2 ? strip.To + StepAsideForAStrip : strip.From - StepAsideForAStrip;
            var straight = mine > strip.From && mine < strip.To ? at : spot;
            return strip.AlongX ? straight with { X = outside } : straight with { Z = outside };
        }
        return spot;
    }

    private IEnumerable<(bool AlongX, float From, float To, float HitsAt)> TidalLights()
    {
        foreach (var second in new[] { false, true })
        {
            var travel = State.WaveDirection(second);
            for (var step = 0; step < 4; step++)
            {
                var origin = State.WaveOrigin(second, step);
                var (from, toward) = second ? (origin.Z, travel.Z) : (origin.X, travel.X);
                yield return (!second, MathF.Min(from, from + 10 * toward), MathF.Max(from, from + 10 * toward), TidalLightHitsAt(second, step));
            }
        }
    }

    private Func<bool> LostClaw(PartyRole role) => () => World.Party.Get(role)?.HasStatus(StatusId.Wyrmclaw) == false;
    private Func<bool> LostFang(PartyRole role) => () => World.Party.Get(role)?.HasStatus(StatusId.Wyrmfang) == false;

    private Vector3 TowardTheNorthSlowHourglass(float x, float z) => new(State.SlowNorthwest ? -x : x, 0, z);
    private Vector3 InTheWavesFrame(float x, float z) => new(State.East ? x : -x, 0, z);
}

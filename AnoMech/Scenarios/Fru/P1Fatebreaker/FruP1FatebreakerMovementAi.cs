using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public abstract class FruP1FatebreakerMovementAi : IScenarioAi<FruP1FatebreakerState>
{
    protected const float North = 0f, East = 90f, South = 180f, West = 270f;
    private const float ConeApart = 45f;
    private const float ToTheGap = 21f;
    private const float ClearOfACone = 13.5f;
    private const float FirstCones = 7.09f, SecondCones = 49.02f, ConesEvery = 2.06f;
    private const float SameWay = 0.999f;
    private static readonly Vector3 WhereHeStops = new(0f, 0f, 0.25f);

    public abstract string Name { get; }
    public abstract string Group { get; }

    internal abstract float Clock(PartyRole role);
    protected virtual bool SpreadsClockwise(PartyRole role) => role.IsDps();
    internal abstract Direction SkyImage(PartyRole role);
    internal abstract bool TanksOutsideInTheSky { get; }
    protected abstract bool StartsTheTurnNorth(PartyRole role);
    internal abstract IReadOnlyList<PartyRole> NorthInBoundOfFaith(IReadOnlyList<PartyRole> tethered);
    internal abstract PartyRole[] FaithLine { get; }
    internal abstract bool FaithRunsNorthToSouth { get; }
    protected virtual bool EarlierGoesNorthForLightning => false;
    internal abstract int TowerFor(PartyRole role, TowerSizes sizes);
    internal abstract string TowersRule { get; }
    internal virtual P1Trail FirstTrailAsUsual => P1Trail.MitigatedThenSwap;
    internal virtual bool SharesTheSecondMark => false;

    protected FruP1FatebreakerState State { get; private set; } = null!;
    private SimWorld world = null!;
    private SeatWalks walks = null!;
    private readonly List<float> cones = [];
    private int conesSeen;

    public void Run(FruP1FatebreakerState state, SimWorld simWorld)
    {
        (State, world, walks) = (state, simWorld, new SeatWalks(simWorld));
        cones.Clear();
        conesSeen = 0;
        sky = new FruP1SkyWatch(state, SkyImage);
        stands = new FruP1StandWatch();
        madeRoom.Clear();
        turned.Clear();
        var pacing = new Rng(state.Rolls.BotPacing).Fork("fru-p1-fatebreaker-ai");
        foreach (var role in Enum.GetValues<PartyRole>()) LayOutTheWalk(role, pacing.Fork(role.ToString()));
        new FruP1FatebreakerTankAi(state, world, pacing.Fork("tanks")).LayOut();
    }

    public void Tick(FruP1FatebreakerState state, SimWorld simWorld, float delta)
    {
        SeeTheCones();
        LookAtTheOthers();
        walks.Tick();
        foreach (var member in world.Party.ActiveMembers().Where(world.Party.StratMoves).ToList())
            if (member.MoveDestination is null && LooksAwayFromHim(member)) member.Face(Boss);
    }

    private SimEnemy? Boss => State.Objects.Fatebreaker;
    private float PhaseTime => world.Events.Elapsed - State.OnTheRunClock(0f);

    private bool LooksAwayFromHim(SimCharacter member)
        => Boss is { } boss && FruP1Script.Apart(member, boss) > 0.5f && MathF.Cos(member.Rotation - member.Placement().Face(boss.Position).Rotation) < SameWay;

    private void LayOutTheWalk(PartyRole role, Rng pace)
    {
        var walk = walks.Onward(role, pace, State.OnTheRunClock(0f));
        readsAfter[role] = pace.Fork("reads").NextSingle(0.25f, 0.7f);
        if (State.Plays(P1Practice.CyclonicBreak))
        {
            RunIn(walk, role);
            CyclonicBreak(walk, role, pace, State.Rolls.FirstCyclonicBreak, FirstCones);
            AfterTheCones(walk, role);
            UtopianSky(walk, role, pace);
            CyclonicBreak(walk, role, pace, State.Rolls.SecondCyclonicBreak, SecondCones);
            TurnOfTheHeavens(walk, role, pace);
            AfterTheTurn(walk, role);
        }
        if (State.Plays(P1Practice.FallOfFaith))
        {
            if (State.Practice == P1Practice.FallOfFaith) AfterTheTurn(walk, role);
            FallOfFaith(walk, role, pace);
            AfterFallOfFaith(walk, role, 107.3f, role.IsTank() ? 108.8f : 109.7f);
        }
        if (State.Plays(P1Practice.LastTowers))
        {
            if (State.Practice == P1Practice.LastTowers) AfterFallOfFaith(walk, role, 116.8f, 117.6f);
            Towers(walk, role);
            AfterTheTowers(walk, role);
        }
    }

    private void RunIn(SeatWalk walk, PartyRole role)
    {
        if (role == MainTank)
        {
            walk.Leave(-7.62f, -7.5f, () => At(South, 7.75f), 0.2f);
            walk.Leave(-5.7f, -5.3f, () => WhereHeStops + At(North, 5.9f), 0.4f);
            return;
        }
        walk.Leave(-6.9f, -5.4f, () => WhereHeStops + At(Clock(role), role.IsTank() ? 5.5f : 6.6f), 0.8f);
    }

    private protected abstract IReadOnlyDictionary<PartyRole, FruP1FatebreakerIdle> Idles { get; }

    private FruP1FatebreakerIdle IdleOnceHeIsBack(PartyRole role)
    {
        var asUsual = FruP1TankPlan.HasHimAfter(FirstTrailAsUsual) == State.Tanks.HasHimBetween;
        return Idles[asUsual ? role : role switch { MainTank => OffTank, OffTank => MainTank, _ => role }];
    }

    private void AfterTheCones(SeatWalk walk, PartyRole role) => walk.Leave(13.7f, 15.3f, () => Flat(Idles[role].AfterTheCones), role switch
    {
        MainTank => 0.9f,
        OffTank => 1.6f,
        MeleeDpsA or MeleeDpsB => 2.2f,
        _ => 3.8f,
    });

    private void AfterTheTurn(SeatWalk walk, PartyRole role)
        => walk.Leave(72.1f, role.IsTank() || role is MeleeDpsA or MeleeDpsB ? 73.2f : 74.4f, () => Flat(IdleOnceHeIsBack(role).AfterTheTurn), 2.6f);

    private void AfterFallOfFaith(SeatWalk walk, PartyRole role, float from, float to) => walk.Leave(from, to, () => Flat(IdleOnceHeIsBack(role).AfterFallOfFaith), role.IsTank() ? 1.5f : 1.9f);

    private void AfterTheTowers(SeatWalk walk, PartyRole role)
    {
        var towerSide = State.Rolls.TowerSide == Direction.E ? 1f : -1f;
        var hurries = role.IsTank() || role is MeleeDpsA or MeleeDpsB;
        walk.Leave(139.2f, hurries ? 140.4f : 142.2f, () => Flat(FruP1FatebreakerIdles.AfterTheTowers(role) * new Vector2(towerSide, 1f)), 5f);
    }

    private static Vector3 Flat(Vector2 spot) => new(spot.X, 0f, spot.Y);

    private Vector3 HisPosition => Boss?.Position ?? Vector3.Zero;

    private void CyclonicBreak(SeatWalk walk, PartyRole role, Rng pace, CyclonicBreakKind kind, float conesAt)
    {
        var (first, pairs) = (conesAt == FirstCones, kind == CyclonicBreakKind.Pairs);
        var own = Clock(role) + pace.NextSingle(-2.5f, 2.5f);
        var clockwise = pairs ? role.IsDps() : SpreadsClockwise(role);
        var gap = own + (clockwise ? ToTheGap : -ToTheGap);
        float Out(int wave) => first ? CyclonicBreakOutByWave(role, pairs, wave) : SecondCyclonicBreakOutByWave(role, pairs, wave);
        Vector3 Spot(float degrees, int wave) => (first ? HisPosition : Vector3.Zero) + At(degrees, Out(wave));

        if (first) walk.Leave(1.7f, 5.4f, () => Spot(own, 0), 0.25f, inPlaceBy: conesAt - 0.5f);
        else
        {
            var (from, to) = LeavesTheSafeLine(role);
            if (role is RegenHealer or ShieldHealer)
            {
                walk.Leave(from, to, () => At(own, HealersRunInTo), 1.2f);
                walk.Leave(46.7f, 48.2f, () => Spot(own, 0), 0.25f, inPlaceBy: conesAt - 0.4f);
            }
            else walk.Leave(from, to, () => Spot(own, 0), 0.25f, inPlaceBy: conesAt - 0.4f);
        }
        walk.Leave(conesAt + 0.08f, conesAt + 0.45f, () => Spot(Clear(gap, 0), 1), inPlaceBy: conesAt + ConesEvery - 0.25f);
        if (first)
        {
            walk.Leave(conesAt + ConesEvery + 0.12f, conesAt + ConesEvery + 0.65f, () => Spot(Clear(own, 1), 2), inPlaceBy: conesAt + 2f * ConesEvery - 0.25f);
            walk.Leave(conesAt + 2f * ConesEvery + 0.12f, conesAt + 2f * ConesEvery + 0.75f, () => Spot(Clear(gap, 2), 3), inPlaceBy: conesAt + 3f * ConesEvery - 0.25f);
            return;
        }
        var pole = StartsTheTurnNorth(role) ? North : South;
        var (toThePole, wayRound) = (MathF.Abs(Turn(Clock(role), pole)), Towards(Clock(role), pole) ?? (clockwise ? 1f : -1f));
        var (third, fourth, thirdOut, fourthOut) = toThePole switch
        {
            > 100f => (own + 45f * wayRound, own + 69f * wayRound, 9.5f, 11.2f),
            > 80f => (own, own + 30f * wayRound, Out(2), Out(3)),
            _ => (own, own + ToTheGap * wayRound, Out(2), Out(3)),
        };
        walk.Leave(conesAt + ConesEvery + 0.08f, conesAt + ConesEvery + 0.35f, () => At(Clear(third, 1), thirdOut), inPlaceBy: conesAt + 2f * ConesEvery - 0.2f);
        walk.Leave(conesAt + 2f * ConesEvery + 0.08f, conesAt + 2f * ConesEvery + 0.35f, () => At(Clear(fourth, 2), fourthOut), inPlaceBy: conesAt + 3f * ConesEvery - 0.2f);
    }

    protected virtual float CyclonicBreakOutByWave(PartyRole role, bool pairs, int wave) => role switch
    {
        MainTank => pairs ? Each(wave, 5.7f, 6.4f, 6.2f, 6.3f) : 5.8f,
        OffTank => pairs ? Each(wave, 6f, 6.6f, 6.4f, 6.5f) : 6.1f,
        MeleeDpsA or MeleeDpsB => 6.4f,
        RegenHealer or ShieldHealer => pairs ? 7.2f : Each(wave, 13.8f, 15f, 12.8f, 10.4f),
        PhysRangedDps => pairs ? Each(wave, 7.9f, 7.6f, 8.4f, 8.8f) : Each(wave, 14f, 15.6f, 13.6f, 11.8f),
        _ => pairs ? Each(wave, 8.8f, 8f, 8.8f, 8.7f) : Each(wave, 13f, 14.4f, 12.2f, 11.1f),
    };

    protected virtual float SecondCyclonicBreakOutByWave(PartyRole role, bool pairs, int wave) => role switch
    {
        MainTank => pairs ? Each(wave, 8f, 9.1f, 12.2f, 14.2f) : Each(wave, 7.3f, 6.9f, 11.4f, 14.1f),
        OffTank => pairs ? Each(wave, 7.5f, 8.3f, 10.6f, 13f) : Each(wave, 7.3f, 6.5f, 10f, 13f),
        RegenHealer => pairs ? Each(wave, 6.5f, 7.2f, 8.4f, 11.2f) : Each(wave, 8.6f, 14.8f, 12.4f, 12.2f),
        ShieldHealer => pairs ? Each(wave, 6.4f, 7.4f, 10.1f, 12.8f) : Each(wave, 9f, 14.6f, 14f, 14.3f),
        MeleeDpsA or MeleeDpsB => pairs ? Each(wave, 6.9f, 7.2f, 10.7f, 13f) : Each(wave, 7f, 6.5f, 10.4f, 13.2f),
        PhysRangedDps => pairs ? Each(wave, 9f, 9.2f, 11.9f, 13.6f) : Each(wave, 12.5f, 16.3f, 15f, 14.7f),
        _ => pairs ? Each(wave, 8.8f, 8.9f, 11f, 12.7f) : Each(wave, 11f, 15.8f, 14.2f, 14f),
    };

    private const float HealersRunInTo = 3.4f;

    private static (float From, float To) LeavesTheSafeLine(PartyRole role) => role switch
    {
        RegenHealer => (43f, 43.7f),
        ShieldHealer => (43.05f, 43.85f),
        MainTank or OffTank => (43.25f, 44f),
        MeleeDpsA or MeleeDpsB => (43.2f, 44.05f),
        _ => (43.3f, 44.25f),
    };

    protected static float Each(int wave, params float[] distances) => distances[wave];

    private static float? Towards(float from, float to)
    {
        var turn = Turn(from, to);
        return MathF.Abs(turn) is < 1f or > 179f ? null : MathF.Sign(turn);
    }

    private void SeeTheCones()
    {
        if (!State.Plays(P1Practice.CyclonicBreak) || conesSeen > 1 || PhaseTime < (conesSeen == 0 ? FirstCones : SecondCones)) return;
        var centre = conesSeen == 0 ? HisPosition : Vector3.Zero;
        conesSeen++;
        cones.Clear();
        foreach (var member in world.Party.ActiveMembers())
        {
            var from = member.Position - centre;
            cones.Add(float.RadiansToDegrees(MathF.Atan2(from.X, -from.Z)));
        }
    }

    private float Clear(float degrees, int turns)
    {
        for (var aside = 0f; aside <= ConeApart / 4f; aside += 1f)
            foreach (var tried in new[] { degrees + aside, degrees - aside })
                if (cones.All(cone => MathF.Abs(Turn(cone + turns * ConeApart / 2f, tried)) >= ClearOfACone)) return tried;
        return degrees;
    }

    private static float Turn(float from, float to) => MathF.IEEERemainder(to - from, 360f);

    private void UtopianSky(SeatWalk walk, PartyRole role, Rng pace)
    {
        var image = SkyImage(role);
        var under = Degrees(image) + role switch { MainTank => 3.6f, OffTank => MathF.Sign(Turn(Degrees(image), North)) * 3.6f, _ => 0f };
        var away = role.IsTank() ? 18.5f : 17f;
        var (from, to) = role switch
        {
            RegenHealer => (28.2f, 31f),
            ShieldHealer => (28.4f, 31.3f),
            PhysRangedDps or CasterDps => (26.4f, 28.8f),
            _ => (27.2f, 29f),
        };
        var post = At(under, away) + SeatWalk.Somewhere(pace, role.IsTank() ? 0.4f : 0.9f);
        walk.Leave(from, to, () => post, inPlaceBy: 33.2f);

        var swinging = State.Rolls.SwingingImages.Select(d => d.Index()).ToList();
        var reads = readsAfter[role] = pace.NextSingle(0.25f, 0.7f);
        var staysOut = !swinging.Contains(image.Index()) && !swinging.Contains(image.Flip().Index());
        if (swinging.Contains(image.Index()))
        {
            var stepsIn = FruProvoke.Drawn(pace, AfterItsArmGoesUp);
            walk.Leave(stepsIn, stepsIn, () => At(under, 6.4f), 1.8f);
        }
        else
        {
            var (across, inside) = (pace.NextSingle(33.9f, 35.6f), At(under, 8.4f) + SeatWalk.Somewhere(pace, 1.8f));
            bool ComesIn() => PhaseTime >= across && sky.SteppedIn(image.Flip(), PhaseTime - reads) && FreeLine(role) != image.Index() % 4;
            walk.Then(() => ComesIn() ? inside : post);
        }
        var moves = staysOut ? pace.NextSingle(35.4f, 39.6f)
            : pace.NextSingle(35.75f, 37.35f) + role switch { ShieldHealer => 0.4f, OffTank or MeleeDpsA => -0.45f, _ => 0f };
        walk.Once(() => FreeLine(role) is not null, 0f, 0f, () => SkySpot(role), SkyScatter, notBefore: moves, inPlaceBy: 41.3f);
    }

    private static readonly (float Share, float Seconds)[] AfterItsArmGoesUp = [(0f, 33.35f), (0.25f, 33.8f), (0.5f, 34.3f), (0.75f, 34.9f), (0.95f, 36f), (1f, 36.8f)];

    private readonly Dictionary<PartyRole, float> readsAfter = [];
    private FruP1SkyWatch sky = null!;
    internal FruP1SkyWatch Sky => sky;
    private FruP1StandWatch stands = null!;

    private bool Sees(PartyRole role) => world.Party.Get(role) is { } member && world.Party.IsDrivenHere(member);
    private int? FreeLine(PartyRole role) => sky.FreeLine(PhaseTime - readsAfter[role]) is { } looksFree ? Sees(role) ? looksFree : State.Rolls.SafeLine.Index() % 4 : null;

    private void LookAtTheOthers()
    {
        var everyone = world.Party.FilledSlots().Where(s => s.member.IsAlive()).Select(s => (s.role, new Vector2(s.member.Position.X, s.member.Position.Z)));
        if (State.Plays(P1Practice.CyclonicBreak) && PhaseTime is >= FruP1SkyWatch.ArmsUp and < 42f) sky.Look(PhaseTime, everyone);
        if (PhaseTime is >= 66f and < 107f) stands.Look(PhaseTime, everyone);
    }

    private float SkyScatter => State.Rolls.UtopianSky == UtopianSkyKind.Stacks ? 0.7f : 0.25f;

    private Vector3 SkySpot(PartyRole role)
    {
        var line = FreeLine(role) ?? SkyImage(role).Index() % 4;
        var firstEnd = line == 0 ? North : (line + 4) * 45f;
        var end = role is MainTank or RegenHealer or MeleeDpsA or PhysRangedDps ? firstEnd : firstEnd + 180f;
        if (State.Rolls.UtopianSky == UtopianSkyKind.Stacks) return At(end, 14.2f);
        return role switch
        {
            MeleeDpsA or MeleeDpsB => At(end, 18.4f, 5.75f),
            PhysRangedDps or CasterDps => At(end, 18.4f, -5.75f),
            _ => At(end, role.IsTank() == TanksOutsideInTheSky ? 19.35f : 13.05f),
        };
    }

    private const float ThrownFromBesideTheFireLine = 1.5f;

    private void TurnOfTheHeavens(SeatWalk walk, PartyRole role, Rng pace)
    {
        var east = State.Rolls.SmallOrbs == Direction.E ? 1f : -1f;
        var tethered = State.Rolls.BoundOfFaith;
        var south = NorthInBoundOfFaith(tethered).Contains(role) ? -1f : 1f;
        var poleSouth = StartsTheTurnNorth(role) ? -1f : 1f;

        var farRound = MathF.Abs(Turn(Clock(role), StartsTheTurnNorth(role) ? North : South)) > 80f;
        var stopsShort = farRound ? 3.2f * MathF.Sign(At(Clock(role), 1f).X) : 0f;
        walk.Leave(55.3f, farRound ? 55.8f : 56.3f, () => new Vector3(stopsShort, 0f, 14.4f * poleSouth), 0.8f, inPlaceBy: 57.7f);
        walk.Leave(57.85f, 59.1f, () => new Vector3(6.8f * east, 0f, 14.6f * poleSouth), 0.6f);
        walk.Leave(59.5f, 60.3f, () => new Vector3(7.4f * east, 0f, 4.4f * south), 0.7f, inPlaceBy: 63f);
        walk.Leave(64.05f, 64.7f, () => new Vector3(ThrownFromBesideTheFireLine * east, 0f, 5f * south), 0.4f, inPlaceBy: 65.7f);
        walk.Rest(65.9f);
        var isTethered = tethered.Contains(role);
        walk.Leave(isTethered ? 66.38f : 66.45f, isTethered ? 66.6f : 66.7f, () => new Vector3(11.6f * east, 0f, 5.35f * south), 0.12f);
        var stack = new Vector3(4.1f * east, 0f, (isTethered ? 4.3f : 4.9f) * south);
        if (isTethered)
        {
            walk.Leave(67.26f, 67.3f, () => stack, 0.3f);
            return;
        }
        var beside = SeatWalk.Somewhere(pace, 1.1f);
        walk.Leave(67.6f, 68.6f, () => WithTheirTether(role, stack, south) + beside, inPlaceBy: 71f);
    }

    private Vector3 WithTheirTether(PartyRole role, Vector3 stack, float south)
    {
        var held = State.Rolls.BoundOfFaith.Select(r => StandingAsSeenBy(role, r)).OfType<Vector3>().Where(at => at.Z * south > 0f).ToList();
        return held.Count == 1 && Vector3.Distance(held[0], stack) is > 1f and < 10f ? held[0] : stack;
    }

    private Vector3? StandingAsSeenBy(PartyRole role, PartyRole other, float notSince = float.MinValue)
        => world.Party.Get(other) is { } member && member.IsAlive() && stands.Standing(other, PhaseTime - readsAfter[role], notSince) is { } at ? new Vector3(at.X, 0f, at.Y) : null;

    private const float ChargedOut = 5.5f, ChargedLaterOut = 5f, WaitsOut = 7.3f, StacksOut = 7.45f, LightningAside = 2f;
    private const float ApartInLine = 1.9f, InMyPlace = 1.1f, RoomInLine = 1.65f;
    private const float AllInLine = 84.5f;
    private const float SamePlace = 0.3f, TooFarToFollow = 8f;

    private static readonly float[] Tethers = [85.49f, 88.65f, 91.16f, 93.67f];
    private static readonly float[] Hits = [98.66f, 101.69f, 104.21f, 106.71f];

    private static readonly (float Share, float Seconds)[] AfterATether = [(0f, 0.45f), (0.05f, 0.7f), (0.25f, 1.1f), (0.5f, 1.45f), (0.75f, 1.85f), (0.95f, 2.7f), (1f, 3f)];
    private static readonly (float Share, float Seconds)[] OnceTheFourthIsOut = [(0f, 94.1f), (0.05f, 94.35f), (0.25f, 94.9f), (0.5f, 95.35f), (0.75f, 95.85f), (0.95f, 96.5f), (1f, 96.8f)];

    private float FirstSide => FaithRunsNorthToSouth ? North : West;
    private float SideOf(int charge) => FirstSide + (charge % 2 == 0 ? 0f : 180f);
    private static float OutFor(int charge) => charge < 2 ? ChargedOut : ChargedLaterOut;
    private bool IsFire(int charge) => State.Rolls.FallOfFaithElement(charge) == FatebreakerElement.Fire;

    private void FallOfFaith(SeatWalk walk, PartyRole role, Rng pace)
    {
        var holdsHim = role == State.Tanks.HasHimBetween;
        if (holdsHim) walk.Leave(78.6f, 81f, () => new Vector3(0f, 0f, -3.3f), 1.5f);
        walk.Leave(holdsHim ? 86f : 79.2f, holdsHim ? 88.3f : 82.6f, () => InTheFaithLine(role), 0.3f, inPlaceBy: holdsHim ? null : 85.6f, stopsToCast: !holdsHim);
        if (State.Rolls.FallOfFaithOrder(role) is { } order)
        {
            var goes = Tethers[order] + FruProvoke.Drawn(pace, AfterATether);
            if (order < 2)
            {
                walk.Leave(goes, goes, () => At(SideOf(order), ChargedOut), 0.2f);
                walk.Leave(Hits[order] + 0.6f, Hits[order] + 1.4f, () => BehindTheCharged(role, order + 2, WaitsOut), 0.35f);
                return;
            }
            walk.Leave(goes, goes, () => BehindTheCharged(role, order - 2, WaitsOut), 0.35f, inPlaceBy: 97.6f, notBefore: Tethers[order] + AfterATether[0].Seconds);
            walk.Leave(Hits[order - 2] + 0.3f, Hits[order - 2] + 0.65f, () => At(SideOf(order), ChargedLaterOut), 0.2f);
            return;
        }
        var free = FaithLine.Where(r => State.Rolls.FallOfFaithOrder(r) is null).ToList();
        var nth = free.IndexOf(role);
        var half = nth < 2 ? 0 : 1;
        var setsOff = FruProvoke.Drawn(pace, OnceTheFourthIsOut);
        walk.Leave(setsOff, setsOff, () => FreeSpot(role, free, nth, half), ScatterFor(half), inPlaceBy: 97.6f, notBefore: OnceTheFourthIsOut[0].Seconds);
        walk.Leave(Hits[half] + 0.45f, Hits[half] + 1.7f, () => FreeSpot(role, free, nth, half + 2), ScatterFor(half + 2), inPlaceBy: Hits[half + 2] - 0.6f);
    }

    private float ScatterFor(int charge) => IsFire(charge) ? 0.55f : 0.2f;

    private Vector3 InTheFaithLine(PartyRole role)
    {
        var place = Array.IndexOf(FaithLine, role);
        var (along, toward) = madeRoom.GetValueOrDefault(role, ((place - 3.5f) * ApartInLine, 0));
        if (Sees(role) && PhaseTime >= AllInLine)
        {
            var here = StandingAsSeenBy(role, role) is { } stood && Vector3.Distance(stood, InLine(along)) < InMyPlace ? stood : InLine(along);
            foreach (var other in FaithLine.Where(r => r != role && !(State.Rolls.FallOfFaithOrder(r) is { } order && PhaseTime >= Tethers[order] + readsAfter[role])))
            {
                var away = Math.Sign(place - Array.IndexOf(FaithLine, other));
                if (toward == -away || StandingAsSeenBy(role, other) is not { } at || Vector3.Distance(at, here) >= InMyPlace) continue;
                along = (FaithRunsNorthToSouth ? at.Z : at.X) + away * RoomInLine;
                madeRoom[role] = (along, away);
                break;
            }
        }
        return InLine(along);
    }

    private readonly Dictionary<PartyRole, (float Along, int Toward)> madeRoom = [];

    private Vector3 InLine(float along) => FaithRunsNorthToSouth ? new Vector3(-5.5f, 0f, along) : new Vector3(along, 0f, 5.2f);

    private Vector3 FreeSpot(PartyRole role, IReadOnlyList<PartyRole> free, int nth, int charge)
    {
        if (IsFire(charge)) return BehindTheCharged(role, charge, StacksOut);
        var side = SideOf(charge);
        var acrossTheLine = nth is 0 or 3;
        if (EarlierGoesNorthForLightning && !FaithRunsNorthToSouth) acrossTheLine = nth % 2 == 0;
        var clockwiseIsAcross = FaithRunsNorthToSouth ? side == North : side == West;
        var turn = acrossTheLine == clockwiseIsAcross ? 90f : -90f;
        var charged = ChargedAsSeenBy(role, charge);
        var (mine, theirs) = (charged + At(side + turn, LightningAside), charged + At(side - turn, LightningAside));
        if (Sees(role) && StandingAsSeenBy(role, free[nth ^ 1]) is { } at && Vector3.Distance(at, mine) < MathF.Min(LightningAside, Vector3.Distance(at, theirs))) turn = -turn;
        return AroundTheCharged(role, charge, turn, LightningAside);
    }

    private Vector3 BehindTheCharged(PartyRole role, int charge, float away)
        => IsFire(charge) ? ChargedAsSeenBy(role, charge) + At(SideOf(charge), away - OutFor(charge)) : AroundTheCharged(role, charge, 0f, away - OutFor(charge));

    private const float InwardBy = 10f, OutwardBy = 12f, BehindBy = 28f;
    private const float InTheirCone = 68f, ClearOfTheirCone = 76f, Beside = 3.2f, OnceTheyHaveSwapped = 2f;

    private Vector3 AroundTheCharged(PartyRole role, int charge, float usual, float away)
    {
        var (side, charged) = (SideOf(charge), ChargedAsSeenBy(role, charge));
        var turn = turned.TryGetValue((role, charge), out var last) && last.From == usual ? last.To : usual;
        if (Sees(role) && PhaseTime >= (charge < 2 ? Tethers[3] : Hits[charge - 2] + OnceTheyHaveSwapped) + readsAfter[role])
        {
            var others = FaithLine.Where(r => r != role && r != State.Rolls.FallOfFaithTarget(charge)).Select(r => StandingAsSeenBy(role, r)).OfType<Vector3>()
                .Select(at => at - charged).Where(at => at.Length() is > 0.3f and < Beside).Select(at => float.RadiansToDegrees(MathF.Atan2(at.X, -at.Z)) - side).ToList();
            if (Gap(turn) < InTheirCone)
                turn = Enumerable.Range(0, 29).SelectMany(n => new[] { usual + n, usual - n }).Where(t => MathF.Abs(t - usual) <= (usual == 0f ? BehindBy : MathF.Abs(t) > 90f ? InwardBy : OutwardBy)).MaxBy(t => MathF.Min(Gap(t), ClearOfTheirCone));
            turned[(role, charge)] = (usual, turn);

            float Gap(float tried) => others.Select(other => MathF.Abs(Turn(other, tried))).DefaultIfEmpty(180f).Min();
        }
        return charged + At(side + turn, away);
    }

    private readonly Dictionary<(PartyRole, int), (float From, float To)> turned = [];

    private Vector3 ChargedAsSeenBy(PartyRole role, int charge)
    {
        var usual = At(SideOf(charge), OutFor(charge));
        if (!Sees(role)) return usual;
        var (setsOff, settled) = charge < 2 ? (Tethers[charge], 95.5f) : (Hits[charge - 2], Hits[charge - 2] + 1.5f);
        var asOf = PhaseTime - readsAfter[role];
        return StandingAsSeenBy(role, State.Rolls.FallOfFaithTarget(charge), asOf >= settled ? float.MinValue : setsOff) is { } at
            && Vector3.Distance(at, usual) is > SamePlace and < TooFarToFollow && Vector3.Dot(at, At(SideOf(charge), 1f)) > 1.5f ? at : usual;
    }

    protected virtual (float Waiting, float Thrown) TanksApartAtTheLastLine => (1.9f, 3.2f);
    protected virtual Vector2 ForTheSecondBurnMark(PartyRole tank) => tank == MainTank ? new(7.6f, -6f) : new(7f, 6f);
    private static readonly Vector2 TogetherForTheSecondBurnMark = new(6.4f, 0f);

    private static readonly float[] WaitsForATower = [-1.2f, 0.7f, 5.8f], WaitsOnHimForATower = [-0.7f, 0.3f, 2.8f], ThrownToATower = [-6.8f, 0.1f, 7.1f];

    private void Towers(SeatWalk walk, PartyRole role)
    {
        var fire = State.Rolls.LastLine == FatebreakerElement.Fire;
        var towerSide = State.Rolls.TowerSide == Direction.E ? 1f : -1f;
        if (role.IsTank())
        {
            var (side, north) = (-towerSide, role == MainTank ? -1f : 1f);
            var burns = State.Tanks.TogetherForTheSecondMark ? TogetherForTheSecondBurnMark : ForTheSecondBurnMark(role);
            walk.Leave(128.95f, 130.3f, () => new Vector3(6.6f * side, 0f, TanksApartAtTheLastLine.Waiting * north), 0.4f, inPlaceBy: 134f);
            if (fire) BesideTheLastLine(walk, side, TanksApartAtTheLastLine.Thrown * north);
            else walk.Leave(133.9f, 135.15f, () => new Vector3(13.8f * side, 0f, MathF.Max(TanksApartAtTheLastLine.Thrown, 4.9f) * north), 0.5f, inPlaceBy: 136.5f);
            walk.Leave(fire ? 137.55f : 136.5f, fire ? 137.75f : 137.1f, () => new Vector3(burns.X * side, 0f, burns.Y), 0.4f, inPlaceBy: 139f);
            return;
        }
        var tower = TowerFor(role, State.Rolls.TowerSizes);
        var staysOnHim = role is MeleeDpsA or MeleeDpsB;
        walk.Leave(129f, 130.8f, () => new Vector3(6.6f * towerSide, 0f, (staysOnHim ? WaitsOnHimForATower : WaitsForATower)[tower]), 0.7f, inPlaceBy: 133.6f);
        if (fire)
        {
            if (staysOnHim) walk.Leave(133.5f, 135.3f, () => new Vector3(6.8f * towerSide, 0f, 0.42f * ThrownToATower[tower]), 0.4f);
            else walk.Leave(131.4f, 133.2f, () => new Vector3(7.3f * towerSide, 0f, 0.93f * ThrownToATower[tower]), 0.5f);
            BesideTheLastLine(walk, towerSide, ThrownToATower[tower]);
        }
        var (from, to) = (fire, role) switch
        {
            (true, _) => (137.55f, 137.8f),
            (_, MeleeDpsA or MeleeDpsB) => (133.75f, 134.95f),
            (_, RegenHealer or ShieldHealer) => (131f, 133.4f),
            _ => (130.7f, 132.5f),
        };
        walk.Leave(from, to, () => FruP1Towers.Tower(State.Rolls.TowerSide, tower), 1.2f, inPlaceBy: fire ? 138.4f : staysOnHim ? 136.35f : 135.9f);
    }

    private static void BesideTheLastLine(SeatWalk walk, float side, float north)
    {
        walk.Leave(135.1f, 135.8f, () => new Vector3(ThrownFromBesideTheFireLine * side, 0f, north), 0.4f, inPlaceBy: 136.8f);
        walk.Rest(137f);
    }

    private static float Degrees(Direction direction) => direction.Index() * 45f;

    private static Vector3 At(float degrees, float away, float toTheRight = 0f)
    {
        var (sin, cos) = MathF.SinCos(float.DegreesToRadians(degrees));
        return new Vector3(sin, 0f, -cos) * away + new Vector3(cos, 0f, sin) * toTheRight;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P2DiamondDust;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantScenario;
using static AnoMech.Scenarios.Fru.P2LightRampant.FruP2LightRampantState;

namespace AnoMech.Scenarios.Fru.P2LightRampant;

public abstract class FruP2LightRampantMovementAi : IScenarioAi<FruP2LightRampantState>, ILightRampantStrat
{
    private const float FirstPuddleSnapshot = 15.5f;
    private const float FirstOrbsBurst = 27.15f;
    private const float LateOrbsBurst = 30.13f;
    private const float OrbReach = 11f;
    private const float EveryoneCanCountTheirStacks = 28.5f;
    private const float MiddleTowerGoesOff = 33.8f;
    private const float BanishHits = 37.1f;
    private const float OuterHalfOfTheTower = 18f;
    private const float AlongTheWall = 17.4f;
    private const float SeesThePuddleGo = 0.2f;
    private const float LooksForAWayAroundEvery = 0.25f;
    private const float GetsOutBy = 0.4f;
    private const float LooksAheadWithTheHammers = 0.9f;
    private const float BurnsAlmost = 0.25f;
    private const float SeesTheTowersGoOff = 0.2f;
    private const float LeavesWithTimeToSpare = 0.6f;

    public abstract string Name { get; }
    public abstract string Group { get; }
    public abstract string WhyTower(PartyRole role);
    public abstract string LineupRule { get; }
    public abstract string HammerPath(PartyRole role);
    public abstract string WhichHammerPath { get; }
    public virtual Vector3? DiamondSpot(PartyRole role) => null;
    public virtual bool StacksNorth(PartyRole role) => State.NorthGroup(role);

    protected abstract void LineUp(AiManager ai);
    protected abstract (float From, float To) LeavesForTheTower { get; }
    protected abstract (float From, float To) LeavesForTheFirstPuddle { get; }
    protected abstract Vector3[] PuddleTrail(PartyRole role);
    protected virtual (float From, float To) LeavesForTheMiddle => (29.8f, 30.7f);
    protected virtual (Vector3 PastTheEarlyOne, Vector3 BesideIt) InPastTheLateOrbs => (new(2.1f, 0, -12.2f), new(10f, 0, -8.7f));
    protected abstract int PairOctant(PartyRole role);
    protected abstract int ClockOctant(PartyRole role);

    protected FruP2LightRampantState State { get; private set; } = null!;
    private SimWorld world = null!;
    private SeatWalks walks = null!;
    private SeenHolyPuddles puddles = null!;
    private readonly Dictionary<PartyRole, (SeatWalk Walk, Rng Pace)> seats = [];
    private readonly Dictionary<PartyRole, (Vector3 Goal, Vector3 Leg, float LooksAgainAt)> detours = [];
    private readonly HashSet<PartyRole> staysOutOfTheMiddle = [];
    private float pairsStandAt;

    public void Run(FruP2LightRampantState state, SimWorld simWorld)
    {
        (State, world) = (state, simWorld);
        walks = new SeatWalks(world);
        puddles = new SeenHolyPuddles(world, PuddleArmsAfterShowing, PuddleFadesAfterShowing + SeesThePuddleGo);
        detours.Clear();
        staysOutOfTheMiddle.Clear();
        LineUp(new AiManager(world));
        var noise = new Rng(state.BotPacing).Fork("fru-p2-light-rampant-ai");
        pairsStandAt = noise.NextSingle(7.9f, 9.5f);
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var pace = noise.Fork(role.ToString());
            var walk = walks.For(role, pace, (from, goal) => AroundThePuddles(role, from, goal));
            seats[role] = (walk, pace);
            if (state.BaitsHammer(role)) DropThePuddles(walk, role, pace);
            else SoakTheTowerAndRunToTheStack(walk, role, pace);
            StepFromOneOrbToTheOther(walk, role);
        }
        world.Events.Add(EveryoneCanCountTheirStacks, () =>
        {
            foreach (var role in Enum.GetValues<PartyRole>()) FinishTheWalk(role);
        });
    }

    public void Tick(FruP2LightRampantState state, SimWorld simWorld, float delta)
    {
        puddles.Live();
        walks.Tick();
    }

    private void DropThePuddles(SeatWalk walk, PartyRole role, Rng pace)
    {
        var trail = PuddleTrailAtTheirStride(role, pace);
        var ahead = pace.NextSingle(-0.1f, 0.2f);
        walk.Leave(LeavesForTheFirstPuddle.From, LeavesForTheFirstPuddle.To, () => trail[0] * 0.93f, 0.9f, inPlaceBy: FirstPuddleSnapshot - 1f);
        walk.Leave(LeavesForTheFirstPuddle.To + 0.4f, LeavesForTheFirstPuddle.To + 2.6f, () => trail[0], inPlaceBy: FirstPuddleSnapshot - 0.3f);
        for (var drop = 1; drop < HammerWaves; drop++)
        {
            var (halfway, there) = (trail[2 * drop - 1], trail[2 * drop]);
            var (soonest, latest) = drop == 1 ? (0.5f, 0.85f) : (0.2f, 0.45f);
            walk.Leave(HammerAt(drop - 1) + soonest, HammerAt(drop - 1) + latest, () => halfway);
            var setsOff = HammerAt(drop) - ahead - Vector3.Distance(halfway, there) / SeatWalk.RunSpeed;
            walk.Leave(setsOff, setsOff, () => there);
        }
        walk.Leave(HammerAt(HammerWaves - 1) + 0.05f, HammerAt(HammerWaves - 1) + 0.3f, () => OnTheirSide(role, 0f, -15.2f), 0.4f, inPlaceBy: PowerfulLightAt - 1.4f, sprints: true);
        walk.Then(() => StackPlace(role), 0.8f);
    }

    private Vector3[] PuddleTrailAtTheirStride(PartyRole role, Rng pace)
    {
        var usual = PuddleTrail(role);
        var trail = new Vector3[usual.Length];
        trail[0] = usual[0] + SeatWalk.Somewhere(pace, 0.4f);
        var (stride, turns) = (pace.NextSingle(0.98f, 1.16f), pace.NextSingle(-8f, 3f));
        for (var i = 1; i < usual.Length; i++)
        {
            var step = usual[i] - usual[i - 1];
            trail[i] = trail[i - 1] + At(Bearing(step) + turns, step.Length() * stride);
        }
        return trail;
    }

    private void SoakTheTowerAndRunToTheStack(SeatWalk walk, PartyRole role, Rng pace)
    {
        walk.Leave(LeavesForTheTower.From, LeavesForTheTower.To, () => TowerPlace(role), 0.9f, inPlaceBy: CursesAt - 0.5f);
        var tower = Bearing(TowerPlace(role));
        var turn = MathF.IEEERemainder(Bearing(StackPlace(role)) - tower, 360f);
        Vector3 PartOfTheWay(float part) => At(tower + turn * part, AlongTheWall);
        if (MathF.Abs(turn) > 60f)
        {
            walk.Leave(TowerAt + 0.65f, TowerAt + 1.25f, () => PartOfTheWay(0.35f), 0.6f);
            walk.Then(() => PartOfTheWay(0.7f), 0.6f);
            walk.Then(() => StackPlace(role), 0.8f);
            return;
        }
        var hasFarther = MathF.Abs(turn) > 30f;
        walk.Leave(TowerAt + 0.7f, TowerAt + (hasFarther ? 1.7f : 3.4f), () => PartOfTheWay(0.55f), 0.6f);
        walk.Leave(hasFarther ? 21.2f : 21.6f, hasFarther ? 23.3f : 23.9f, () => StackPlace(role), 0.8f);
    }

    private void StepFromOneOrbToTheOther(SeatWalk walk, PartyRole role)
    {
        if (EarlyOrbIsStraightAhead(role)) walk.Leave(PowerfulLightAt + 0.1f, 26.1f, () => WaitByTheLateOrb(role), 0.5f, inPlaceBy: FirstOrbsBurst - 0.6f);
        walk.Leave(FirstOrbsBurst + 0.3f, FirstOrbsBurst + 1.15f, () => WhereTheEarlyOrbWas(role), 0.6f);
        walk.Then(() => InPastTheLateOrb(role), 0.6f);
    }

    private void FinishTheWalk(PartyRole role)
    {
        var (walk, pace) = seats[role];
        var (offLine, spreadsAt, endsAt) = (pace.NextSingle(-1.3f, 1.3f), SpreadDistance(role) + pace.NextSingle(-1.8f, 1.8f), LastDistance(role) + pace.NextSingle(-1.5f, 1.5f));
        Vector3 Clock(float away) => At(45f * ClockOctant(role) + offLine, away);
        Vector3 Banish() => State.Pairs ? BanishPlace(role) : Clock(spreadsAt);

        if (HasTwoStacks(role))
        {
            walk.Leave(LeavesForTheMiddle.From, LeavesForTheMiddle.To, () => At(45f * ClockOctant(role), 1.3f), 1.4f);
            walk.Leave(MiddleTowerGoesOff + 0.45f, MiddleTowerGoesOff + 1.4f, Banish, State.Pairs ? 0.45f : 0f, inPlaceBy: BanishHits - 0.4f);
        }
        else
        {
            staysOutOfTheMiddle.Add(role);
            walk.Leave(LeavesForTheMiddle.From + 0.35f, LeavesForTheMiddle.To + 0.6f, () => Clock(7.6f), 0.6f);
            walk.Leave(32.8f, 35.6f, Banish, State.Pairs ? 0.45f : 0f, inPlaceBy: BanishHits - 0.4f);
        }
        walk.Leave(BanishHits + 0.5f, BanishHits + 3.4f, () => Clock(endsAt));
    }

    private bool HasTwoStacks(PartyRole role) => world.Party.Get(role)?.FindStatus(StatusId.Lightsteeped)?.Stacks == 2;

    private Vector3 AroundThePuddles(PartyRole role, Vector3 from, Vector3 goal)
    {
        var now = world.Events.Elapsed;
        if (State.BaitsHammer(role) && now < HammerAt(HammerWaves - 1)) return PastTheirOwnPuddles(role, from, goal, now);
        var keepsOutOf = WhatToKeepOutOf(role, now).Select(danger => NeverDeeperInto(danger, from, now)).ToList();
        var staysOutOfTheGoal = keepsOutOf.Any(danger => HasToLeave(danger, from, now) && IsIn(danger, goal));
        if (!staysOutOfTheGoal && WalkableFloor.CanCross(from, goal, now, SeatWalk.RunSpeed, keepsOutOf)) return goal;
        if (detours.TryGetValue(role, out var chosen) && chosen.Goal == goal && now < chosen.LooksAgainAt) return chosen.Leg;
        var floor = new WalkableFloor(from, now, SeatWalk.RunSpeed, keepsOutOf);
        var reachable = !staysOutOfTheGoal && floor.ArrivalAt(goal) < float.PositiveInfinity ? goal
            : floor.Nearest(goal, (spot, _) => keepsOutOf.All(danger => Vector3.Distance(danger.Center, spot) > danger.Reach + 0.5f)) ?? from;
        var leg = floor.FirstLegTo(reachable);
        if (!keepsOutOf.Any(danger => IsIn(danger, from)) && !WalkableFloor.CanCross(from, leg, now, SeatWalk.RunSpeed, keepsOutOf)) leg = from;
        detours[role] = (goal, leg, now + LooksForAWayAroundEvery);
        return leg;
    }

    // Bears away from the usual trail by no more than it takes: the hammers' puddles have to land about there.
    private Vector3 PastTheirOwnPuddles(PartyRole role, Vector3 from, Vector3 goal, float now)
    {
        if (detours.TryGetValue(role, out var chosen) && chosen.Goal == goal && now < chosen.LooksAgainAt) return chosen.Leg;
        var seen = puddles.Live();
        bool IsClear(Vector3 to) => seen.All(puddle => PassesClearOf(puddle, from, to, now));
        if (IsClear(goal)) return goal;
        var step = goal - from;
        var around = Enumerable.Range(1, 18).SelectMany(i => new[] { 5f * i, -5f * i }).Select(turn => from + At(Bearing(step) + turn, step.Length()));
        var leg = around.Where(IsClear).Select(to => (Vector3?)to).FirstOrDefault() ?? (IsClear(from) ? from : goal);
        detours[role] = (goal, leg, now + LooksForAWayAroundEvery);
        return leg;
    }

    // Too near one that's about to burn, only a way that leads off from it will do.
    private static bool PassesClearOf(SeenHolyPuddles.Puddle puddle, Vector3 from, Vector3 to, float now)
    {
        if (puddle.ArmsAt <= now + LooksAheadWithTheHammers && IsIn(puddle, to) && !IsIn(puddle, from)) return false;
        var (length, nearest) = (Vector3.Distance(from, to), Vector3.Distance(puddle.Center, from));
        for (var along = 0.5f; along < length + 0.5f; along += 0.5f)
        {
            var reached = MathF.Min(along, length);
            var burns = now + reached / SeatWalk.RunSpeed > puddle.ArmsAt - BurnsAlmost;
            if (burns && Vector3.Distance(puddle.Center, Vector3.Lerp(from, to, reached / length)) < MathF.Min(puddle.Reach + GetsOutBy, nearest + reached / 2f)) return false;
        }
        return true;
    }

    private static bool IsIn(SeenHolyPuddles.Puddle danger, Vector3 at) => Vector3.Distance(danger.Center, at) < danger.Reach + GetsOutBy;

    private static bool HasToLeave(SeenHolyPuddles.Puddle danger, Vector3 from, float now)
        => now > TowerAt + SeesTheTowersGoOff && now > danger.ArmsAt - LeavesWithTimeToSpare - (danger.Reach + GetsOutBy - Vector3.Distance(danger.Center, from)) / SeatWalk.RunSpeed;

    private IEnumerable<SeenHolyPuddles.Puddle> WhatToKeepOutOf(PartyRole role, float now)
    {
        var orbs = now switch
        {
            < PowerfulLightAt => [],
            < FirstOrbsBurst + 0.1f => State.Orbs(first: true),
            < LateOrbsBurst + 0.1f => State.Orbs(first: false),
            _ => [],
        };
        var burstsBy = now < FirstOrbsBurst + 0.1f ? FirstOrbsBurst + 0.1f : LateOrbsBurst + 0.1f;
        var middleTower = staysOutOfTheMiddle.Contains(role) && now < MiddleTowerGoesOff
            ? [new SeenHolyPuddles.Puddle(Vector3.Zero, 0f, MiddleTowerGoesOff + SeesThePuddleGo, TowerRadius + 1.5f)]
            : Array.Empty<SeenHolyPuddles.Puddle>();
        return puddles.Live().Concat(orbs.Select(orb => new SeenHolyPuddles.Puddle(orb, 0f, burstsBy, OrbReach))).Concat(middleTower);
    }

    private static SeenHolyPuddles.Puddle NeverDeeperInto(SeenHolyPuddles.Puddle danger, Vector3 from, float now)
        => danger.ArmsAt > now ? danger : danger with { Reach = MathF.Min(danger.Reach, Vector3.Distance(danger.Center, from) - 0.45f) };

    private static float SpreadDistance(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank or PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 11.2f,
        PartyRole.RegenHealer or PartyRole.ShieldHealer => 10.2f,
        _ => 11.8f,
    };

    private static float LastDistance(PartyRole role) => role.IsDps() ? 7.1f : 6.4f;

    private bool EarlyOrbIsStraightAhead(PartyRole role) => State.NorthOrbsFirst == StacksNorth(role);

    private Vector3 OnTheirSide(PartyRole role, float x, float z) => new Vector3(x, 0f, z) * (StacksNorth(role) ? 1f : -1f);

    private Vector3 TowerPlace(PartyRole role) => Vector3.Normalize(Tower(State.Index(role))) * OuterHalfOfTheTower;
    private Vector3 StackPlace(PartyRole role) => OnTheirSide(role, 5.8f, -17.4f);
    private Vector3 WaitByTheLateOrb(PartyRole role) => EarlyOrbIsStraightAhead(role) ? OnTheirSide(role, 12f, -14.3f) : StackPlace(role);
    private Vector3 WhereTheEarlyOrbWas(PartyRole role) => EarlyOrbIsStraightAhead(role) ? OnTheirSide(role, 3.9f, -15.3f) : OnTheirSide(role, 11.4f, -12f);
    private Vector3 InPastTheLateOrb(PartyRole role) => (EarlyOrbIsStraightAhead(role) ? InPastTheLateOrbs.PastTheEarlyOne : InPastTheLateOrbs.BesideIt) * (StacksNorth(role) ? 1f : -1f);
    private Vector3 BanishPlace(PartyRole role) => State.Pairs ? At(45f * PairOctant(role), pairsStandAt) : At(45f * ClockOctant(role), SpreadDistance(role));

    public Vector3? TowerSpot(PartyRole role) => State.BaitsHammer(role) ? null : TowerPlace(role);
    public Vector3? StackSpot(PartyRole role) => StackPlace(role);
    public Vector3? OrbSpot(PartyRole role, bool first) => first ? WaitByTheLateOrb(role) : InPastTheLateOrb(role);
    public Vector3? BanishSpot(PartyRole role) => BanishPlace(role);
    public Vector3? ClockSpot(PartyRole role) => At(45f * ClockOctant(role), LastDistance(role));

    private static float Bearing(Vector3 at) => MathF.Atan2(at.X, -at.Z) * 180f / MathF.PI;
    protected static Vector3 At(float bearing, float away) => new(MathF.Sin(bearing * MathF.PI / 180f) * away, 0f, -MathF.Cos(bearing * MathF.PI / 180f) * away);

    protected static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Array.ConvertAll(Enum.GetValues<PartyRole>(), role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null)).NaturalOrder();
}

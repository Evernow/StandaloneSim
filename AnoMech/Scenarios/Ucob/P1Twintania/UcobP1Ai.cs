using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

public sealed class UcobP1Ai(P1Plan plan) : IScenarioAi<UcobP1State>, IUcobStrat
{
    public string Name => plan.Name;
    public string Group => plan.Region;
    public PartyRole? ThirdHealerSeat => plan.ThirdHealerSeat;
    public IReadOnlyList<TankWay> Tanks => plan.Tanks;

    private const float LeavesAt = P1Timeline.PushAt + P1Timeline.UntargetableAfterPush;
    private const float Reaction = 0.6f;
    private const float TwintaniaStopsShort = BossHitbox + 0.5f;
    private const float DragSlack = 0.4f;
    private const float DragPoll = 0.3f;
    private const float DragGiveUp = 8f;
    private const float SettleDelay = 0.3f;
    private const float TwisterBarShare = 0.7f;
    private const float TwisterBar = P1Timeline.TwisterSnapshotAfterCast;
    private const float DodgeLength = 7f;
    private const float TankDodgeLength = 5.5f;
    private const float TankDodgeLead = 0.35f;
    private const float DodgeClearance = 3.5f;
    private const float TwisterPassing = 1.6f;
    private const float LinkApproachOut = 4.8f;
    private const float LinkApproachIn = 1.7f;
    private const float CrossingCue = 1.5f;
    private const float TwisterLeftBehind = 2.6f;
    private const float BotsArriveEarlyBy = 0.25f;
    private const float HatchClearance = 9.5f;
    private const float HolderHatchClearance = 8.5f;
    private const float OrbClearance = 3f;
    private const float HatchEarly = 1.2f;
    private const float DriftKept = 2f;
    private const float DriftSeen = 0.4f;
    private const float LooksAgainAfter = 0.5f;
    private const float PlummetSeenEarly = 0.6f;
    private const float PlummetPlanned = 6f;
    private const float PlummetSnapshotSlack = 0.15f;
    private const float OrbContact = 1.5f;
    private const float HolderOrbClearance = OrbContact + 0.3f;
    private const float OrbTouch = OrbContact + 0.5f;
    private const float HolderAsideStep = MathF.Tau / 72f;
    private const float HolderAsideLead = 0.6f;
    private const float TwisterWayAround = 2.5f;
    private const float TwisterDetour = 2f;
    private const float StepsAsideFor = 0.05f;
    private const float SteersWell = 1f;
    private const int TwisterDetours = 2;
    private static readonly float[] DetourWidths = [1f, 1.5f];
    private const float LateReach = 8f;
    private const float OnSpot = 1f;
    private const int HolderNearSide = 13;
    private const float DetourMargin = 0.5f;
    private const float FartherThanHatchTargets = 1f;
    private static readonly float[] ChainRadii = [P1Plan.RimRadius, P1Plan.RimRadius + 1f, P1Plan.RimRadius + 2f];
    private const float StackBehind = 4.6f;
    private const float FireballClearance = 5.5f;
    private const float MeetInward = 8f;
    private const float DropClearance = 7f;
    private const float PoolClearance = 7f;
    private const float PoolEdge = 6.5f;
    private const float TwisterClearance = 2.8f;
    private const float WalkStep = 0.5f;
    private const float WalkJitter = 0.3f;
    private const float BaitDecides = 5.5f;
    private static readonly float[] DetourRadii = [8f, 12f, 15f, 18f];
    private const float NearerThanBait = 2.5f;
    private const float PlummetClearance = Deg70;
    private const float Deg70 = 1.2217305f;
    private const float PlummetReach = 12.5f;
    private const float PlummetHalfAngle = 1.05f;
    private const float PlummetEdgeMargin = 1f;
    private const float HolderComesBackIn = 1f;
    private const float ArenaReach = 20f;
    private const float BossHitbox = 3.96f;
    private const float SideSpotRight = 4.4f;
    private const float SideSpotBack = 0.5f;
    private static readonly Vector2 BesideHolder = new(4.2f, -1.4f);

    private SimWorld world = null!;
    private UcobP1State state = null!;
    private AiManager ai = null!;
    private readonly List<Vector2> links = [];
    private readonly float[] busyUntil = new float[8];
    private readonly List<Avoid> avoids = [];
    private readonly Dictionary<PartyRole, Vector2> dodgeSnapshots = [];
    private readonly Dictionary<PartyRole, Vector2> aims = [];
    private readonly Dictionary<PartyRole, Vector2> dodgeEnds = [];
    private readonly List<(Vector2 Stand, Vector2 Spot, float At)> hatchZones = [];
    private readonly List<Drag> drags = [];
    private (PartyRole Bait, Vector2 Spot, float Until)? meet;

    private sealed record Avoid(float From, float Until, Func<Vector2, float, bool> ClearAt, PartyRole? Exempt = null, Func<Vector2, float, bool>? TouchedAt = null)
    {
        public bool StaysClear(Vector2 p, float t) => FirstUnclear(p, t) == float.PositiveInfinity;

        public bool BlocksAt(Vector2 p, float at, bool wasClear) => at >= From && at < Until && (wasClear && !ClearAt(p, at) || TouchedAt?.Invoke(p, at) == true);

        public bool ClearUntil(Vector2 p, float t, float until) => FirstUnclear(p, t) > until;

        public float FirstUnclear(Vector2 p, float t)
        {
            for (var at = MathF.Max(t, From); at < Until; at += 0.2f)
                if (!ClearAt(p, at)) return at;
            return float.PositiveInfinity;
        }
    }

    private sealed record Drag(float From, Vector2 Point)
    {
        public bool Done { get; set; }
    }

    public void Run(UcobP1State stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        ai = new AiManager(world);
        links.Clear();
        hatchZones.Clear();
        dodgeSnapshots.Clear();
        dodgeEnds.Clear();
        aims.Clear();
        Array.Fill(busyUntil, float.MinValue);
        avoids.Clear();
        meet = null;
        PlanDrags();

        Settle(SettleDelay - P1Timeline.OpeningLead);
        foreach (var step in state.Steps) Plan(step);
        Settle(LeavesAt + 0.5f, gather: true);
    }

    private void Plan(P1Step step)
    {
        switch (step.Kind)
        {
            case P1Kind.Twister:
                var dodge = step.At + TwisterBar * TwisterBarShare;
                var tankDodge = step.At + P1Timeline.TwisterSnapshotAfterCast - TankDodgeLead;
                At(dodge, () => Dodge(step, dodge, tanks: false));
                At(tankDodge, () => Dodge(step, tankDodge, tanks: true));
                Settle(TwistersShow(step) + SettleDelay);
                break;
            case P1Kind.Fireball:
                Settle(state.Steps.Where(s => s.Kind == P1Kind.Twister && s.At < step.At + Reaction && TwistersShow(s) > step.At)
                    .Select(s => TwistersShow(s) + SettleDelay).DefaultIfEmpty(step.At + Reaction).Max());
                Settle(step.At + P1Timeline.FireballLandsAfterMark(step.Band) + SettleDelay);
                break;
            case P1Kind.Plummet:
                At(step.At - PlummetPlanned, () => avoids.Add(new Avoid(step.At - PlummetPlanned, step.At + PlummetSnapshotSlack,
                    (p, at) => at < step.At - PlummetSeenEarly || OutOfPlummet(p, at), state.HolderAt(step.At))));
                break;
            case P1Kind.DeathSentence:
                var lands = step.At + P1Timeline.DeathSentenceLandsAfterCast;
                ai.UseAction(Offset(lands + SettleDelay), state.HolderAt(lands + SettleDelay), JobActions.Provoke, Twintania);
                Settle(lands + 2 * SettleDelay);
                break;
            case P1Kind.LiquidHell:
                At(step.At - BaitDecides, () => Bait(step));
                break;
            case P1Kind.Generate:
                var seen = step.At + Reaction;
                At(seen, () => Hatch(step, seen));
                break;
            case P1Kind.Neurolink when step.Band < 2:
                At(step.At + P1Timeline.LinkAfterTimeline + 0.05f, () => links.Add(Flat(Twintania()?.Position ?? Vector3.Zero)));
                Settle(step.At + P1Timeline.LinkAfterTimeline + SettleDelay);
                break;
        }
    }

    private void PlanDrags()
    {
        drags.Clear();
        var moves = state.Steps.Where(s => s.Kind == P1Kind.Neurolink && s.At < P1Timeline.PushAt)
            .Select(s => (Instant: s.At, Start: s.At + P1Timeline.LinkAfterTimeline + SettleDelay)).ToList();
        foreach (var (instant, start) in moves)
        {
            var from = UcobP1TwintaniaScenario.Parked(plan, state, instant - 0.01f).Spot;
            var to = UcobP1TwintaniaScenario.Parked(plan, state, instant + 0.01f).Spot;
            if (Vector2.Distance(from, to) < 0.5f) continue;
            var drag = new Drag(start, to + Vector2.Normalize(to - from) * TwintaniaStopsShort);
            drags.Add(drag);
            var due = start + Vector2.Distance(from, to) / UcobConstants.BossRunSpeed;
            At(due, () => AwaitArrival(drag, due, due + DragGiveUp));
        }
    }

    private void AwaitArrival(Drag drag, float now, float giveUp)
    {
        var boss = Twintania();
        if (boss is null || now >= giveUp || Vector2.Distance(Flat(boss.Position), drag.Point) <= TwintaniaStopsShort + DragSlack)
        {
            drag.Done = true;
            Settle(now + SettleDelay);
            return;
        }
        At(now + DragPoll, () => AwaitArrival(drag, now + DragPoll, giveUp));
    }

    private static float TwistersShow(P1Step twister) => twister.At + P1Timeline.TwisterResolvesAfterCast + P1Timeline.TwistersShowAfterResolve;

    private float Offset(float fightTime) => state.At(fightTime) - world.Events.Elapsed;

    private void At(float fightTime, Action action) => world.Events.Add(Offset(fightTime), action);

    private void Settle(float fightTime, IReadOnlyCollection<PartyRole>? only = null, bool gather = false)
    {
        gather |= fightTime >= LeavesAt;
        At(fightTime, () => ai.Move(0f, () => AiMove.Create(Aim([.. Enum.GetValues<PartyRole>().Select(role =>
            (only is null || only.Contains(role)) && busyUntil[(int)role] <= fightTime
                ? WhenPathClear(role, fightTime, gather ? plan.Gather : Desired(role, fightTime))
                : null)])).NaturalOrder()));
    }

    private Vector2?[] Aim(Vector2?[] moves)
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (moves[(int)role] is { } spot) aims[role] = spot;
        return moves;
    }

    private Vector2 Stands(PartyRole role, SimCharacter member) => OnItsSpot(role, Flat(world.Party.StratPosition(member)));

    private Vector2 OnItsSpot(PartyRole role, Vector2 at)
        => aims.TryGetValue(role, out var aim) && Vector2.Distance(at, aim) <= OnSpot ? aim : at;

    private Vector2? WhenPathClear(PartyRole role, float fightTime, Vector2 to)
    {
        if (world.Party.Get(role) is not { } member) return to;
        var from = Stands(role, member);
        if (avoids.Any(a => a.Exempt != role && fightTime >= a.From && fightTime < a.Until && !a.ClearAt(from, fightTime))
            && StepOut(role, fightTime, from) is { } exit)
        {
            Settle(fightTime + Vector2.Distance(from, exit) / AiManager.RunSpeed + SettleDelay, [role]);
            return exit;
        }
        if (LiveTwisters().Where(twister => Vector2.Distance(from, twister) is > 0.1f and < TwisterWayAround && Vector2.Dot(to - from, twister - from) > 0f).Cast<Vector2?>().FirstOrDefault() is { } beside)
        {
            var aside = beside + Vector2.Normalize(from - beside) * TwisterClearance;
            Settle(fightTime + Vector2.Distance(from, aside) / AiManager.RunSpeed + StepsAsideFor, [role]);
            return aside;
        }
        if (BlockedOnTheWay(role, fightTime, from, to) is not { } blocking)
        {
            if (!UcobTanks.IsTank(role) && !KeepsClear(role, to, fightTime)) LookAgain(role, fightTime + LooksAgainAfter);
            return AroundTwisters(role, fightTime, from, to);
        }
        Settle(blocking.Until + 0.05f, [role]);
        return null;
    }

    private bool KeepsClear(PartyRole role, Vector2 spot, float t) => avoids.All(a => a.Exempt == role || a.StaysClear(spot, t));

    private bool TwisterDodge(float t)
        => state.Steps.Any(s => s.Kind == P1Kind.Twister && t >= s.At + TwisterBar * TwisterBarShare && t < TwistersShow(s) + SettleDelay);

    private void LookAgain(PartyRole role, float fightTime)
        => At(fightTime, () =>
        {
            if (busyUntil[(int)role] > fightTime || !aims.TryGetValue(role, out var aim) || KeepsClear(role, aim, fightTime)) return;
            if (TwisterDodge(fightTime) || Vector2.Distance(Desired(role, fightTime), aim) <= OnSpot) LookAgain(role, fightTime + LooksAgainAfter);
            else Settle(fightTime, [role]);
        });

    private Vector2? StepOut(PartyRole role, float t, Vector2 from)
    {
        var pools = Pools();
        var twisters = LiveTwisters();
        for (var r = 1f; r <= 12f; r += 1f)
            for (var i = 0; i < 24; i++)
            {
                var p = from + P1Plan.Bearing(i * MathF.Tau / 24f) * r;
                if (p.Length() <= ArenaReach && pools.All(pool => Vector2.Distance(p, pool) >= PoolClearance)
                    && twisters.All(twister => Vector2.Distance(p, twister) >= TwisterClearance)
                    && avoids.All(a => a.Exempt == role || a.StaysClear(p, t + r / AiManager.RunSpeed)))
                    return p;
            }
        return null;
    }

    private Avoid? BlockedOnTheWay(PartyRole role, float fightTime, Vector2 from, Vector2 to)
    {
        var arrives = fightTime + Vector2.Distance(from, to) / AiManager.RunSpeed;
        var ahead = avoids.Where(a => a.Exempt != role && fightTime < a.Until && arrives >= a.From)
            .Select(a => (Avoid: a, WasClear: fightTime < a.From || a.ClearAt(from, fightTime))).Where(a => a.WasClear || a.Avoid.TouchedAt is not null).ToList();
        if (ahead.Count == 0) return null;
        foreach (var walk in Walks(from, to))
            for (var i = 0; i < walk.Count; i++)
            {
                var passes = fightTime + (i + 1) * WalkStep / AiManager.RunSpeed;
                if (ahead.FirstOrDefault(a => a.Avoid.BlocksAt(walk[i], passes, a.WasClear)).Avoid is { } blocking) return blocking;
            }
        return null;
    }

    private IEnumerable<List<Vector2>> Walks(Vector2 from, Vector2 to)
    {
        var walk = Walk(from, to);
        yield return walk;
        var way = to - from;
        if (way.LengthSquared() < 0.01f) yield break;
        var aside = Vector2.Normalize(new Vector2(-way.Y, way.X)) * WalkJitter;
        bool Straight(Vector2 end) => Walk(from, end).All(p => DistanceToSegment(p, from, end) < 0.1f);
        if (Straight(to) && Straight(to + aside) && Straight(to - aside)) yield break;
        yield return Walk(from, to, 1);
        yield return Walk(from, to, -1);
    }

    private List<Vector2> Walk(Vector2 from, Vector2 to, int prefer = 0)
    {
        var goal = world.Obstacles.ClampForSteering(to);
        var walk = new List<Vector2>();
        var side = 0;
        for (var at = from; Vector2.Distance(at, goal) > WalkStep && walk.Count * WalkStep < 2f * Vector2.Distance(from, goal);)
        {
            var left = goal - at;
            if (side == 0) side = prefer;
            at += world.Obstacles.Steer(at, Vector2.Normalize(left), left.Length(), ref side) * WalkStep;
            walk.Add(at);
        }
        return walk;
    }

    private Vector2 Desired(PartyRole role, float t)
    {
        var (spot, facing) = UcobP1TwintaniaScenario.Parked(plan, state, t);
        var holder = state.HolderAt(t);
        if (role == holder)
            return drags.FirstOrDefault(d => d.From <= t && !d.Done) is { } drag ? drag.Point : HolderSpotNow(spot, facing);
        if (role is PartyRole.MainTank or PartyRole.OffTank)
            return SafeSpot(role, t, OtherTankSpot(role, spot, facing, t));
        var want = plan.Spread[role];
        var home = P1Plan.Relative(spot, facing, want);
        if (ActiveFireball(t) is { } fireball)
        {
            var (stackers, at) = Stack(fireball, spot, facing, t);
            if (stackers.Contains(role)) return at;
            if (Vector2.Distance(home, at) < FireballClearance)
                return SafeSpot(role, t, home, p => Vector2.Distance(p, at) >= FireballClearance);
        }
        return SafeSpot(role, t, home);
    }

    private Vector2 HolderSpotNow(Vector2 spot, float facing)
    {
        var boss = TwintaniaAt(spot);
        return HolderSpot(Vector2.Distance(boss, spot) <= DriftKept ? boss : spot, facing);
    }

    private static Vector2 HolderSpot(Vector2 spot, float facing)
        => P1Plan.Relative(spot, facing, new Vector2(0f, -P1Plan.TankReach));

    private Vector2 OtherTankSpot(PartyRole role, Vector2 spot, float facing, float t)
    {
        if (!plan.TanksSwapSpots) return P1Plan.Relative(spot, facing, plan.Spread[role]);
        return state.VulnerableAt(t)?.Tank == role
            ? P1Plan.Relative(spot, facing, new Vector2(SideSpotRight, SideSpotBack))
            : P1Plan.Relative(spot, facing, BesideHolder);
    }

    private P1Step? ActiveFireball(float t)
        => state.Steps.FirstOrDefault(s => s.Kind == P1Kind.Fireball && s.At + Reaction <= t + 0.01f && t < s.At + P1Timeline.FireballLandsAfterMark(s.Band));

    private static (float Length, Vector2 Next) PathAround(Vector2 from, Vector2 to, IReadOnlyList<Vector2> twisters, int detours)
    {
        if (twisters.Where(twister => DistanceToSegment(twister, from, to) < TwisterWayAround).OrderBy(twister => Vector2.Distance(from, twister))
                .Cast<Vector2?>().FirstOrDefault() is not { } blocking)
            return (Vector2.Distance(from, to), to);
        if (detours == 0) return (float.PositiveInfinity, to);
        var along = to - from;
        var side = Vector2.Normalize(new Vector2(-along.Y, along.X)) * (TwisterWayAround + DetourMargin);
        return DetourWidths.Select(width => new[] { blocking + side * width, blocking - side * width }.Select(w => twisters.All(twister => DistanceToSegment(twister, from, w) >= TwisterWayAround)
            ? (Vector2.Distance(from, w) + PathAround(w, to, twisters, detours - 1).Length, w)
            : (float.PositiveInfinity, w)).MinBy(way => way.Item1)).FirstOrDefault(way => float.IsFinite(way.Item1), (float.PositiveInfinity, to));
    }

    private Vector2 AroundTwisters(PartyRole role, float t, Vector2 from, Vector2 to)
    {
        var (length, next) = PathAround(from, to, LiveTwisters(), TwisterDetours);
        if (next == to || !float.IsFinite(length) || Walk(from, to).Count * WalkStep <= length + SteersWell) return to;
        var there = t + Vector2.Distance(from, next) / AiManager.RunSpeed;
        At(there, () =>
        {
            if (busyUntil[(int)role] > there || aims.GetValueOrDefault(role) != next || world.Party.Get(role) is not { } member || !member.IsAlive()) return;
            Go(role, there, AroundTwisters(role, there, Flat(world.Party.StratPosition(member)), to));
        });
        return next;
    }

    private (IReadOnlySet<PartyRole> Stackers, Vector2 At) Stack(P1Step fireball, Vector2 spot, float facing, float t)
    {
        var target = state.FireballTarget(fireball);
        var holder = state.HolderAt(fireball.At);
        var all = Enum.GetValues<PartyRole>().ToHashSet();
        HashSet<PartyRole> stackers;
        if (fireball.Band == 0 && (plan.Fireballs == FireballRule.Jp || fireball.Index == 0))
        {
            var healer = state.FireballHealer;
            var spare = plan.Fireballs == FireballRule.Jp ? PartyRole.PhysRangedDps : healer == PartyRole.RegenHealer ? PartyRole.ShieldHealer : PartyRole.RegenHealer;
            stackers = [.. all.Except([PartyRole.MainTank, PartyRole.OffTank, target == healer ? spare : healer])];
        }
        else if (fireball.Band == 0 && plan.Fireballs == FireballRule.Lpdu)
            stackers = [.. all.Except([PartyRole.MainTank, PartyRole.OffTank])];
        else
            stackers = [.. all.Except([holder])];
        stackers.Add(target);
        if (meet is { } m && fireball.At < m.Until)
        {
            if (target == m.Bait) return (stackers, m.Spot);
            stackers.Remove(m.Bait);
        }
        var twisters = LiveTwisters();
        var walkers = stackers.Select(r => world.Party.Get(r)).Where(w => w is not null && w.IsAlive()).Select(w => Flat(w!.Position)).ToList();
        var decided = MathF.Max(fireball.At + Reaction, t);
        var reach = MathF.Max(0f, fireball.At + P1Timeline.FireballLandsAfterMark(fireball.Band) - decided) * AiManager.RunSpeed - TwisterDetour;
        bool InReach(Vector2 p) => walkers.All(from => PathAround(from, p, twisters, TwisterDetours).Length <= reach);
        bool ClearOfTwisters(Vector2 p) => InReach(p) && walkers.All(from => twisters.All(twister => DistanceToSegment(twister, from, p) >= TwisterWayAround));
        var want = P1Plan.Relative(spot, facing, new Vector2(0f, StackBehind));
        var wayAround = SafeSpot(null, decided, want, ClearOfTwisters);
        if (ClearOfTwisters(wayAround)) return (stackers, wayAround);
        var near = SafeSpot(null, decided, want, InReach);
        if (InReach(near)) return (stackers, near);
        int Reaching(Vector2 p) => walkers.Count(from => PathAround(from, p, twisters, TwisterDetours).Length <= reach);
        for (var enough = walkers.Count - 1; enough >= P1Timeline.FireballStackSize; enough--)
        {
            var most = SafeSpot(null, decided, want, p => Reaching(p) >= enough);
            if (Reaching(most) >= enough) return (stackers, most);
        }
        var latest = new Dictionary<Vector2, float>();
        float Latest(Vector2 p) => latest.TryGetValue(p, out var known) ? known : latest[p] = walkers.Max(from => PathAround(from, p, twisters, TwisterDetours).Length);
        for (var late = 1f; late <= LateReach; late += 1f)
        {
            var soonest = SafeSpot(null, decided, want, p => Latest(p) <= reach + late);
            if (Latest(soonest) <= reach + late) return (stackers, soonest);
        }
        return (stackers, SafeSpot(null, decided, want));
    }

    private Vector2 SafeSpot(PartyRole? role, float t, Vector2 want, Func<Vector2, bool>? also = null)
    {
        var pools = Pools();
        var twisters = LiveTwisters();
        var from = role is { } seat && world.Party.Get(seat) is { } member ? Stands(seat, member) : (Vector2?)null;
        bool Standable(Vector2 p) => p.Length() <= ArenaReach && (also?.Invoke(p) ?? true) && pools.All(pool => Vector2.Distance(p, pool) >= PoolClearance)
            && twisters.All(twister => Vector2.Distance(p, twister) >= TwisterClearance)
            && (from is not { } f || role is not { } who || BlockedOnTheWay(who, t, f, p) is null);
        bool Ok(Vector2 p) => Standable(p) && avoids.All(a => role is not null && a.Exempt == role || a.StaysClear(p, t));
        if (Ok(want)) return want;
        for (var r = 1f; r <= 16f; r += 1f)
            for (var i = 0; i < 24; i++)
            {
                var p = want + P1Plan.Bearing(i * MathF.Tau / 24f) * r;
                if (Ok(p)) return p;
            }
        var anywhere = ArenaSpots().ToList();
        if (anywhere.Where(Ok).OrderBy(p => Vector2.Distance(p, want)).Cast<Vector2?>().FirstOrDefault() is { } open) return open;
        var fallback = anywhere.Where(Standable).Prepend(want);
        if (from is { } here && pools.All(pool => Vector2.Distance(here, pool) >= PoolEdge) && twisters.All(twister => Vector2.Distance(here, twister) >= TwisterClearance))
            fallback = fallback.Prepend(here);
        return fallback.OrderByDescending(p => SafeUntil(role, p, t)).ThenBy(p => Vector2.Distance(p, want)).First();
    }

    private static IEnumerable<Vector2> ArenaSpots()
    {
        yield return Vector2.Zero;
        for (var r = 2f; r <= ArenaReach; r += 2f)
            for (var i = 0; i < 36; i++)
                yield return P1Plan.Bearing(i * MathF.Tau / 36f) * r;
    }

    private float SafeUntil(PartyRole? role, Vector2 p, float t)
        => avoids.Where(a => role is null || a.Exempt != role).Select(a => a.FirstUnclear(p, t)).DefaultIfEmpty(float.PositiveInfinity).Min();

    private bool OutOfPlummet(Vector2 p, float t)
    {
        var (spot, facing) = UcobP1TwintaniaScenario.Parked(plan, state, t);
        var boss = TwintaniaAt(spot);
        var to = p - boss;
        if (to.Length() > PlummetReach) return true;
        var tanks = new List<Vector2> { HolderSpotNow(spot, facing) };
        if (Offset(t) < HolderComesBackIn && world.Party.Get(state.HolderAt(t)) is { } holder && holder.IsAlive()) tanks.Add(OnItsSpot(state.HolderAt(t), Flat(holder.Position)));
        var axes = tanks.Where(tank => Vector2.Distance(tank, boss) > 0.5f).Select(tank => Vector2.Normalize(tank - boss)).Append(P1Plan.Bearing(facing));
        var away = Vector2.Normalize(to);
        return axes.All(axis => MathF.Acos(Math.Clamp(Vector2.Dot(away, axis), -1f, 1f)) is var off
            && off >= PlummetClearance && to.Length() * MathF.Sin(MathF.Min(off - PlummetHalfAngle, MathF.PI / 2f)) >= PlummetEdgeMargin);
    }

    private Vector2 Standing(PartyRole role, Vector2 at, float t)
        => Desired(role, t) is var spot && Vector2.Distance(at, spot) <= OnSpot ? spot : at;

    private void Dodge(P1Step twister, float t, bool tanks)
    {
        var moves = new Vector2?[8];
        var boss = TwintaniaAt(t);
        var pools = Pools();
        var walked = AiManager.RunSpeed * MathF.Max(0f, twister.At + P1Timeline.TwisterSnapshotAfterCast - t);
        var snapshots = new Dictionary<PartyRole, Vector2>();
        foreach (var role in Enum.GetValues<PartyRole>())
            if (world.Party.Get(role) is { } m && m.IsAlive())
                snapshots[role] = tanks && dodgeSnapshots.TryGetValue(role, out var dodged) ? dodged : Standing(role, Stands(role, m), t);
        if (!tanks) { dodgeSnapshots.Clear(); dodgeEnds.Clear(); }
        var taken = new Dictionary<PartyRole, Vector2>(dodgeEnds);
        var holder = state.HolderAt(t);
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var isTank = role is PartyRole.MainTank or PartyRole.OffTank;
            if (isTank != tanks || busyUntil[(int)role] > t || !snapshots.TryGetValue(role, out var from)) continue;
            var out_ = from - boss;
            var outward = out_.LengthSquared() > 0.01f ? Vector2.Normalize(out_) : Vector2.UnitY;
            var tangent = new Vector2(-outward.Y, outward.X);
            var partner = world.Party.Get(role == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank);
            var turn = partner is not null && Vector2.Dot(tangent, from - Flat(partner.Position)) < 0f ? -1f : 1f;
            var returnAt = TwistersShow(twister) + SettleDelay;
            var home = ActiveFireball(t) is { } fireball && fireball.At + P1Timeline.FireballLandsAfterMark(fireball.Band) < returnAt
                ? Desired(role, t)
                : Desired(role, returnAt);
            var backBy = returnAt + DodgeLength / AiManager.RunSpeed;
            IEnumerable<Vector2> ends;
            if (role == holder)
            {
                var radius = MathF.Min(out_.Length(), P1Plan.TankReach);
                var arc = 2f * MathF.Asin(MathF.Min(1f, TankDodgeLength / (2f * radius)));
                ends = Enumerable.Range(0, 24).Select(i => boss + Rotate(outward * radius, turn * arc + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * MathF.Tau / 36f));
            }
            else
            {
                var next = home - from;
                var way = isTank ? tangent * turn : next.Length() > 1f ? Vector2.Normalize(next) : outward;
                float[] lengths = isTank ? [TankDodgeLength, DodgeLength] : [DodgeLength];
                ends = lengths.SelectMany(length => Enumerable.Range(0, 24).Select(i => from + Rotate(way, (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * MathF.Tau / 24f) * length));
            }
            var candidates = ends.ToList();
            Vector2 SnapshotOn(Vector2 end) => from + (end - from) * MathF.Min(1f, walked / MathF.Max(0.01f, Vector2.Distance(from, end)));
            var others = snapshots.Where(kv => kv.Key != role).Select(kv => kv.Value).ToList();
            bool Crosses(Vector2 end, bool touchOnly = false) => avoids.Where(a => a.Exempt != role).Any(a => (!touchOnly && (t < a.From || a.ClearAt(from, t))) is var wasClear
                && Enumerable.Range(1, (int)MathF.Ceiling(Vector2.Distance(from, end) / WalkStep))
                    .Any(i => a.BlocksAt(Vector2.Lerp(from, end, MathF.Min(1f, i * WalkStep / Vector2.Distance(from, end))), t + i * WalkStep / AiManager.RunSpeed, wasClear)));
            var safe = candidates.Where(end =>
                end.Length() <= ArenaReach && (role == holder || Vector2.Distance(end, boss) > BossHitbox + 0.5f)
                && Vector2.Distance(end, SnapshotOn(end)) >= TwisterClearance
                && pools.All(pool => Vector2.Distance(end, pool) >= PoolClearance)
                && avoids.All(a => a.Exempt == role || a.ClearUntil(end, t, backBy)) && !Crosses(end)).ToList();
            var aroundClear = safe.Where(end => role == holder || WayBackClear(role, end, SnapshotOn(end), home, returnAt) && others.All(o => DistanceToSegment(o, end, home) >= TwisterWayAround)).ToList();
            float Room(Vector2 end)
            {
                var own = SnapshotOn(end);
                var room = others.Count == 0 ? float.MaxValue : others.Min(o => MathF.Min(Vector2.Distance(end, o) - DodgeClearance, DistanceToSegment(o, own, end) - TwisterPassing));
                return taken.Where(e => e.Key != role).Select(e => Vector2.Distance(own, e.Value) - TwisterClearance).Append(room).Min();
            }
            bool OffEveryTwister(Vector2 end) => others.All(o => Vector2.Distance(end, o) >= TwisterClearance)
                && taken.Where(e => e.Key != role).All(e => Vector2.Distance(SnapshotOn(end), e.Value) >= TwisterClearance);
            Vector2? Pick(ICollection<Vector2> among)
            {
                var pool = aroundClear.Concat(safe).Where(among.Contains).ToList();
                return pool.Where(end => Room(end) >= 0f).Cast<Vector2?>().FirstOrDefault()
                    ?? pool.Where(OffEveryTwister).Cast<Vector2?>().MaxBy(end => Room(end!.Value));
            }
            var chosen = (role == holder ? Pick(candidates.Take(HolderNearSide).ToList()) : null) ?? Pick(candidates)
                ?? (aroundClear.Count > 0 ? aroundClear.MaxBy(Room) : safe.Count > 0 ? safe.MaxBy(Room) : candidates.Where(end => end.Length() <= ArenaReach).DefaultIfEmpty(candidates[0]).MaxBy(end => (!Crosses(end, touchOnly: true), OffEveryTwister(end), !Crosses(end), SafeUntil(role, end, t))));
            moves[(int)role] = chosen;
            snapshots[role] = SnapshotOn(chosen);
            taken[role] = chosen;
            if (!tanks) { dodgeSnapshots[role] = snapshots[role]; dodgeEnds[role] = chosen; }
        }
        ai.Move(0f, () => AiMove.Create(Aim(moves)).NaturalOrder(), jitter: 0f);
    }

    private void Bait(P1Step chain)
    {
        var t0 = chain.At;
        var drops = Enumerable.Range(0, P1Timeline.LiquidHellDrops).Select(i => t0 + i * P1Timeline.LiquidHellInterval).ToList();
        var hatching = HatchTargetsBusyAt(t0);
        var bait = plan.Baiters.FirstOrDefault(r => !hatching.Contains(r) && world.Party.Get(r).IsAlive(), plan.Baiters[0]);
        var spots = ClearOfHatches(plan.ChainSpots(chain.Band, chain.Count), drops, t0 - BaitDecides);
        var end = drops[^1] + 0.6f;
        busyUntil[(int)bait] = end;
        avoids.Add(new Avoid(t0 - BaitDecides, drops[^1] + 1f, (p, _) => spots.All(s => Vector2.Distance(p, s) >= DropClearance), bait));
        avoids.Add(new Avoid(t0 - BaitDecides, t0 + 0.2f, (p, at) =>
        {
            var boss = TwintaniaAt(at);
            return Vector2.Distance(p, boss) <= Vector2.Distance(spots[0], boss) - NearerThanBait;
        }, bait));
        GoAround(bait, t0 - BaitDecides, spots[0]);
        Settle(t0 - BaitDecides + 0.05f);
        for (var drop = 2; drop < drops.Count; drop++)
            Go(bait, drops[drop - 1] + 0.05f, spots[P1Plan.ChainSpotOfDrop(drop)]);
        if (state.Steps.FirstOrDefault(s => s.Kind == P1Kind.Fireball && s.At > t0 - 1f && s.At < drops[^1]) is { } fireball)
        {
            var boss = UcobP1TwintaniaScenario.Parked(plan, state, fireball.At).Spot;
            var last = spots[^1];
            var meetAt = last + Vector2.Normalize(boss - last) * MeetInward;
            meet = (bait, meetAt, fireball.At + P1Timeline.FireballLandsAfterMark(fireball.Band));
            At(fireball.At + Reaction, () =>
            {
                if (state.FireballTarget(fireball) == bait) GoAround(bait, drops[^1] + 0.05f, meetAt);
            });
        }
        Settle(end, [bait]);
    }

    private void Hatch(P1Step generate, float t)
    {
        var targets = state.GenerateTargets(generate).OrderBy(r => IndexIn(plan.HatchOrder, r)).ToList();
        var boss = TwintaniaAt(t);
        var departs = generate.At + P1Timeline.GenerateCastAfterMark + P1Timeline.GenerateResolvesAfterCast + P1Timeline.OrbSetsOffAfterResolve;
        var shows = Twintania() is { } twintania ? Flat(twintania.Position) : boss;
        var orbEnds = new List<Vector2>();
        var lastHatch = departs;
        for (var i = 0; i < targets.Count && links.Count > 0; i++)
        {
            var role = targets[i];
            var dropped = links[Math.Min(i, links.Count - 1)];
            var link = plan.Spots.Where(spot => Vector2.Distance(spot, dropped) <= DriftSeen).Append(dropped).First();
            var off = dropped - link;
            var away = Vector2.Distance(link, boss) > 0.01f ? Vector2.Normalize(link - boss) : Vector2.UnitY;
            var hatchesAt = departs + MathF.Max(0f, Vector2.Distance(link, boss) - OrbContact) / P1Timeline.OrbSpeed;
            var twister = state.Steps.FirstOrDefault(s => s.Kind == P1Kind.Twister
                && s.At + P1Timeline.TwisterSnapshotAfterCast > t && s.At + P1Timeline.TwisterSnapshotAfterCast < hatchesAt + 0.5f);
            var path = link;
            var hatchSpot = link - away * OrbContact;
            if (twister is not null)
            {
                var snapshot = twister.At + P1Timeline.TwisterSnapshotAfterCast;
                var wait = link + away * LinkApproachOut;
                var inside = link - away * LinkApproachIn;
                Go(role, t, wait + off);
                Go(role, snapshot - CrossingCue, inside + off, arrival: snapshot + TwisterLeftBehind / AiManager.RunSpeed + BotsArriveEarlyBy, jitter: 0f);
                hatchesAt = MathF.Max(departs + MathF.Max(0f, Vector2.Distance(inside, boss) - OrbContact) / P1Timeline.OrbSpeed, TwistersShow(twister));
                hatchSpot = inside - away * OrbContact;
                path = wait;
            }
            else
                Go(role, t, dropped, jitter: 0.2f);
            var done = MathF.Min(hatchesAt + 1.2f, LeavesAt + 0.3f);
            busyUntil[(int)role] = done;
            var reach = Vector2.Distance(shows, hatchSpot + off);
            var toward = reach > 0.01f ? (hatchSpot + off - shows) / reach : Vector2.Zero;
            var hatches = hatchesAt;
            orbEnds.Add(hatchSpot + off);
            hatchZones.Add((path, hatchSpot, hatches));
            lastHatch = MathF.Max(lastHatch, hatches);
            bool OrbWithin(Vector2 p, float at, float distance) => at >= departs && at <= hatches
                && Vector2.Distance(p, shows + toward * MathF.Min(reach, P1Timeline.OrbSpeed * (at - departs))) < distance;
            avoids.Add(new Avoid(t, hatches + 0.5f, (p, at) =>
                (at < hatches - HatchEarly || Vector2.Distance(p, hatchSpot) >= HatchClearance) && !OrbWithin(p, at, OrbClearance), role, (p, at) => OrbWithin(p, at, OrbTouch)));
            Settle(done, [role]);
        }
        At(departs - HolderAsideLead, () => StepAsideOfOrbs(orbEnds, departs, lastHatch));
        Settle(t + 0.05f);
    }

    private void StepAsideOfOrbs(IReadOnlyList<Vector2> ends, float departs, float hatched)
    {
        if (ends.Count == 0 || Twintania() is not { } twintania) return;
        var holder = state.HolderAt(departs);
        var boss = Flat(twintania.Position);
        var (spot, facing) = UcobP1TwintaniaScenario.Parked(plan, state, departs);
        var stand = HolderSpotNow(spot, facing);
        if (world.Party.Get(holder) is { } member && Vector2.Distance(Flat(member.Position), stand) <= OnSpot) stand = Flat(member.Position);
        float Clearance(Vector2 p) => ends.Min(end => DistanceToSegment(p, boss, end));
        bool OffHatches(Vector2 p, float clearance) => ends.All(end => Vector2.Distance(p, end) >= clearance);
        if (Clearance(stand) >= HolderOrbClearance && OffHatches(stand, HolderHatchClearance)) return;
        var asides = Enumerable.Range(1, 12).SelectMany(i => new[] { i, -i })
            .Select(i => boss + Rotate(stand - boss, i * HolderAsideStep))
            .Where(p => Clearance(p) >= HolderOrbClearance && Pools().All(pool => Vector2.Distance(p, pool) >= PoolClearance)).ToList();
        if ((asides.Where(p => OffHatches(p, HatchClearance)).Cast<Vector2?>().FirstOrDefault()
             ?? asides.Where(p => OffHatches(p, HolderHatchClearance)).Cast<Vector2?>().FirstOrDefault()) is not { } side) return;
        var step = new Drag(departs - HolderAsideLead, side);
        drags.Add(step);
        Go(holder, departs - HolderAsideLead, side, jitter: 0f);
        At(hatched + SettleDelay, () => step.Done = true);
        Settle(hatched + 2 * SettleDelay, [holder]);
    }

    private IReadOnlyList<Vector2> ClearOfHatches(IReadOnlyList<Vector2> nominal, IReadOnlyList<float> drops, float leaves)
    {
        var boss = TwintaniaAt(leaves);
        var zones = hatchZones.Where(z => z.At + 0.5f > leaves && z.At - HatchEarly < drops[^1]).ToList();
        if (zones.Count == 0) return nominal;
        var farthest = zones.Max(z => Vector2.Distance(z.Stand, boss)) + FartherThanHatchTargets;
        bool Fits(IReadOnlyList<Vector2> chain) => Vector2.Distance(chain[0], boss) >= farthest
            && Enumerable.Range(0, chain.Count).All(k =>
            {
                var from = k == 0 ? leaves : drops[k];
                var until = k + 1 < chain.Count ? drops[k + 1] : drops[^1] + 1f;
                return zones.All(z => z.At + 0.5f < from || z.At - HatchEarly > until || Vector2.Distance(chain[k], z.Spot) >= HatchClearance);
            });
        return Enumerable.Range(0, 13).SelectMany(i => i == 0 ? [0] : new[] { i, -i })
            .SelectMany(i => ChainRadii.Select(r => (IReadOnlyList<Vector2>)nominal.Select(s => Rotate(s, i * MathF.Tau / 72f) * (r / s.Length())).ToList()))
            .FirstOrDefault(Fits) ?? nominal;
    }

    private bool WayBackClear(PartyRole role, Vector2 end, Vector2 twister, Vector2 home, float returnAt)
    {
        var back = home - end;
        if (back.LengthSquared() < 0.01f || DistanceToSegment(twister, end, home) >= TwisterWayAround) return true;
        var side = Vector2.Normalize(new Vector2(-back.Y, back.X)) * TwisterWayAround;
        return avoids.All(a => a.Exempt == role || (a.StaysClear(twister + side, returnAt) && a.StaysClear(twister - side, returnAt)));
    }

    private IReadOnlySet<PartyRole> HatchTargetsBusyAt(float t)
        => state.Steps.Where(s => s.Kind == P1Kind.Generate && s.At <= t && s.At + 12f >= t)
            .SelectMany(state.GenerateTargets).ToHashSet();

    private void GoAround(PartyRole role, float fightTime, Vector2 spot, float? arrival = null)
        => At(fightTime, () =>
        {
            if (world.Party.Get(role) is not { } member || BlockedOnTheWay(role, fightTime, Flat(world.Party.StratPosition(member)), spot) is not { } blocking)
            {
                Go(role, fightTime, spot, arrival);
                return;
            }
            var from = Flat(world.Party.StratPosition(member));
            var pools = Pools();
            var detours = DetourRadii.SelectMany(r => Enumerable.Range(0, 24).Select(i => P1Plan.Bearing(i * MathF.Tau / 24f) * r))
                .Where(w => pools.All(pool => Vector2.Distance(pool, w) >= PoolClearance))
                .Where(w => BlockedOnTheWay(role, fightTime, from, w) is null
                            && BlockedOnTheWay(role, fightTime + Vector2.Distance(from, w) / AiManager.RunSpeed, w, spot) is null)
                .OrderBy(w => Vector2.Distance(from, w) + Vector2.Distance(w, spot)).ToList();
            if (detours.Count == 0)
            {
                GoAround(role, blocking.Until + 0.05f, spot, arrival);
                return;
            }
            Go(role, fightTime, detours[0], jitter: 0f);
            GoAround(role, fightTime + Vector2.Distance(from, detours[0]) / AiManager.RunSpeed, spot, arrival);
        });

    private void Go(PartyRole role, float fightTime, Vector2 spot, float? arrival = null, float jitter = 0.3f)
    {
        if (state.At(fightTime) < 0f) return;
        var moves = new Vector2?[8];
        moves[(int)role] = spot;
        At(fightTime, () => ai.Move(0f, () => AiMove.Create(Aim(moves)).NaturalOrder(), jitter, arrival is { } a ? Offset(a) : null));
    }

    private List<Vector2> Pools() => world.Children.OfType<SimEventObject>()
        .Where(o => o.IsAlive && o.EObjRowId == EObjId.LiquidHell).Select(o => Flat(o.Position)).ToList();

    private List<Vector2> LiveTwisters() => world.Children.OfType<SimEventObject>()
        .Where(o => o.IsAlive && o.EObjRowId == EObjId.Twister).Select(o => Flat(o.Position)).ToList();

    private Vector2 TwintaniaAt(float t) => TwintaniaAt(UcobP1TwintaniaScenario.Parked(plan, state, t).Spot);

    private Vector2 TwintaniaAt(Vector2 parked)
        => Twintania() is { } twintania && Vector2.Distance(Flat(twintania.Position), parked) > DriftSeen ? Flat(twintania.Position) : parked;

    private SimEnemy? Twintania() => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Twintania && !e.Dead);

    private static int IndexIn(IReadOnlyList<PartyRole> order, PartyRole role)
    {
        var i = order.ToList().IndexOf(role);
        return i < 0 ? order.Count : i;
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector2 Rotate(Vector2 v, float radians)
    {
        var (sin, cos) = MathF.SinCos(radians);
        return new Vector2(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos);
    }

    private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        var ab = b - a;
        var len = ab.LengthSquared();
        if (len < 1e-4f) return Vector2.Distance(p, a);
        var k = Math.Clamp(Vector2.Dot(p - a, ab) / len, 0f, 1f);
        return Vector2.Distance(p, a + ab * k);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public sealed record HolyWalk(float Octants, bool WithoutStopping, float LeavesEarliest, float LeavesLatest, float HeadStart = 0f);

internal sealed record HolyParty(PartyRole Healer, IReadOnlyList<PartyRole> Members, float LandingOctant, HolyWalk Walk)
{
    public int Way => float.Sign(Walk.Octants);
    public float FinishOctants => float.Abs(Walk.Octants);
}

internal sealed class FruP2DiamondDustHolyWalkAi(SimWorld world, Rng noise, SeenHolyPuddles puddles,
    IReadOnlyList<HolyParty> parties, FruP2DiamondDustIceAi ice, Func<PartyRole, bool> hasSprinted)
{
    private const float Poll = 0.1f;
    private const float GatherAt = 30.35f;
    private const float WalkEnds = 39.9f;
    private const float SprintSeconds = 10f;
    private const float SprintFromTheEdgeRunsOut = 33.4f;
    private const float SmallestFinishRadius = 14f;
    private const float TightestFinishRadius = 13f;
    private const float PuddleClearance = SeenHolyPuddles.Radius + 0.4f;
    private const float TightFinishClearance = SeenHolyPuddles.Radius + 0.45f;
    private const float FinishClearance = SeenHolyPuddles.Radius + 0.9f;
    private const float ArmingMargin = 0.25f;
    private const float FarthestFromHealer = 4.5f;
    private const float CloseEnough = 3.3f;
    private const float StandingSpeed = 1.5f;
    private const float MovedOff = 0.12f;
    private const float FallingBehind = 4.5f;
    private const float InsideLine = 3.2f;
    private const float LookAhead = 0.4f;
    private const float LooksAgainEvery = 0.25f;
    private const float ReachedIt = 0.35f;
    private const float AtTheSpot = 0.3f;
    private const float ExactlyThere = 0.05f;
    private const float KeepsBetweenTheParties = 10f;
    private const float ClearOfTheOtherStack = 7.5f;
    private static readonly float[] NinetyDegreesByHit = [0f, 0.18f, 0.39f, 0.62f];
    private static readonly float[] LongerWalkByHit = [0f, 0.15f, 0.35f, 0.58f];

    private readonly Dictionary<PartyRole, List<(float At, Vector3 Position)>> healerTrail = [];
    private readonly Dictionary<PartyRole, float> healerProgress = [];
    private readonly Dictionary<PartyRole, float> healerProgressAtHit = [];
    private readonly Dictionary<PartyRole, float> leadersProgress = [];
    private readonly List<Walker> walkers = [];

    private sealed class Walker(PartyRole role, HolyParty party)
    {
        public PartyRole Role { get; } = role;
        public HolyParty Party { get; } = party;
        public bool Leads => Role == Party.Healer;
        public float Reaction { get; init; }
        public float LandingRadius { get; init; }
        public float Radius { get; init; }
        public float FinishRadius { get; init; }
        public float HeadStart { get; init; }
        public float Pace { get; init; }
        public float Ahead { get; init; }
        public float Outward { get; init; }
        public float Nerve { get; init; }
        public float FinishOffset { get; init; }
        public float[] LeavesAfterHit { get; init; } = [];
        public float SprintsUntil { get; set; } = float.NegativeInfinity;
        public bool SprintSpent { get; set; }
        public Vector3? Ordered { get; set; }
        public Vector3? Finish { get; set; }
        public bool FinishLeadsOn { get; set; }
        public float LooksForAFinishAgainAt { get; set; }
        public bool MustSprintToFinish { get; set; }
    }

    public void Start()
    {
        foreach (var party in parties)
        {
            healerTrail[party.Healer] = [];
            healerProgress[party.Healer] = 0f;
            healerProgressAtHit[party.Healer] = 0f;
            leadersProgress[party.Healer] = 0f;
            foreach (var role in party.Members)
                walkers.Add(new Walker(role, party)
                {
                    SprintSpent = hasSprinted(role),
                    Reaction = noise.NextSingle(0.15f, 0.35f),
                    LandingRadius = noise.NextSingle(17.6f, 18.6f),
                    Radius = party.Walk.WithoutStopping ? noise.NextSingle(16.5f, 18f) : noise.NextSingle(17f, 18.4f),
                    FinishRadius = noise.NextSingle(15.6f, 17.9f),
                    HeadStart = noise.NextSingle(0f, party.Walk.HeadStart),
                    Pace = noise.NextSingle(0.88f, 1.14f),
                    Ahead = Spread(1.1f, 2.4f),
                    Outward = noise.NextSingle(-1.6f, 0.6f),
                    Nerve = noise.NextSingle(0.1f, 0.45f),
                    FinishOffset = Spread(0.08f, 0.2f),
                    LeavesAfterHit = Enumerable.Range(0, HolyWaves).Select(wave => LeavingAfterHit(party.Walk, wave)).ToArray(),
                });
        }
        world.Events.Add(GatherAt - 0.5f, WatchHealers);
        for (var wave = 0; wave < HolyWaves; wave++)
        {
            var w = wave;
            world.Events.Add(HolyAt(w), () => SeeHolyLand(w));
        }
        foreach (var walker in walkers)
            world.Events.Add(GatherAt + noise.NextSingle(0f, Poll), () => Look(walker));
    }

    private float LeavingAfterHit(HolyWalk walk, int wave)
        => wave == 0 ? noise.NextSingle(walk.LeavesEarliest, walk.LeavesLatest)
            : wave == HolyWaves - 1 && !walk.WithoutStopping ? noise.NextSingle(0.1f, 0.8f) : noise.NextSingle(0.05f, 0.6f);

    private float Spread(float deviation, float limit)
        => float.Clamp(deviation * (noise.NextSingle(-1f, 1f) + noise.NextSingle(-1f, 1f) + noise.NextSingle(-1f, 1f)), -limit, limit);

    private float Now => world.Events.Elapsed;

    private void WatchHealers()
    {
        if (Now > WalkEnds) return;
        foreach (var party in parties)
        {
            if (Alive(party.Healer) is not { } healer) continue;
            var trail = healerTrail[party.Healer];
            trail.Add((Now, healer.Position));
            if (trail.Count > 15) trail.RemoveAt(0);
            healerProgress[party.Healer] = Progress(party, healer.Position, healerProgress[party.Healer]);
            leadersProgress[party.Healer] = Progress(party, world.Party.StratPosition(healer), leadersProgress[party.Healer]);
        }
        world.Events.Add(0.05f, WatchHealers);
    }

    private void SeeHolyLand(int wave)
    {
        foreach (var party in parties)
        {
            if (Alive(party.Healer) is not { } healer) continue;
            puddles.Foresee(wave, Seen(party.Healer, FruHolyPuddles.SnapshotBeforeHit)?.Position ?? healer.Position);
            healerProgressAtHit[party.Healer] = healerProgress[party.Healer];
            DiagnosticLog.Info($"[DiamondDust] Holy {wave + 1} on {party.Healer} ({healer.Position.X:F1},{healer.Position.Z:F1}): "
                + string.Join(", ", party.Members.Where(r => r != party.Healer).Select(r => Alive(r) is { } m ? $"{r} {Vector3.Distance(m.Position, healer.Position):F1}y" : $"{r} dead")) + ".");
        }
    }

    private void Look(Walker walker)
    {
        if (Now < WalkEnds) world.Events.Add(LookAndWalk(walker), () => Look(walker));
    }

    private float LookAndWalk(Walker walker)
    {
        if (Alive(walker.Role) is not { } member || !world.Party.StratMoves(member)) return Poll;
        var from = world.Party.StratPosition(member);
        var live = puddles.Live();
        var spot = Now >= HolyAt(HolyWaves - 1) + walker.LeavesAfterHit[^1] || Alive(walker.Party.Healer) is null || MustHurryAfterTheLastHit(walker, from, live)
            ? FinishSpot(walker, from, live)
            : walker.Leads ? LeadersSpot(walker, from) : FollowersSpot(walker, from);
        if (Vector3.Distance(spot, from) < CloseEnough && !MayStand(walker, from, Now, live)) spot = FurtherAlong(walker, from, live);
        var to = Toward(walker, from, spot, live);
        return Walk(walker, member, from, to, aroundACorner: to != spot, exactly: spot == walker.Finish, live);
    }

    private bool MustHurryAfterTheLastHit(Walker walker, Vector3 from, IReadOnlyList<SeenHolyPuddles.Puddle> live)
    {
        if (Now < HolyAt(HolyWaves - 1) + walker.Reaction) return false;
        FinishSpot(walker, from, live);
        return walker.MustSprintToFinish;
    }

    private Vector3 Toward(Walker walker, Vector3 from, Vector3 spot, IReadOnlyList<SeenHolyPuddles.Puddle> live)
    {
        var speed = Speed(walker);
        if (MayStand(walker, spot, Now + Vector3.Distance(from, spot) / speed, live) && WalkableFloor.CanCross(from, spot, Now, speed, live)) return spot;
        var floor = new WalkableFloor(from, Now, speed, live);
        return floor.Nearest(spot, (there, at) => MayStand(walker, there, at, live)) is { } reachable ? floor.FirstLegTo(reachable) : from;
    }

    private Vector3 LeadersSpot(Walker walker, Vector3 from)
    {
        var party = walker.Party;
        var progress = leadersProgress[party.Healer];
        var way = WayTheyGo(party, progress);
        if (Now < HolyAt(0) + walker.LeavesAfterHit[0]) return Rim(party, party.Way * walker.HeadStart, walker.LandingRadius);
        if (IsBot(party.Healer) && SomeoneFallsBehind(party, from)) return from;
        var target = way * party.FinishOctants;
        if (!party.Walk.WithoutStopping)
        {
            var hit = Enumerable.Range(0, HolyWaves).Last(w => Now >= HolyAt(w));
            var step = Now >= HolyAt(hit) + walker.LeavesAfterHit[hit] ? hit + 1 : hit;
            if (step < HolyWaves) target *= walker.Pace * (party.FinishOctants > 2.5f ? LongerWalkByHit : NinetyDegreesByHit)[step];
        }
        if ((target - progress) * way <= 0f) return from;
        var next = Rim(party, progress + float.Clamp(target - progress, -LookAhead, LookAhead), walker.Radius);
        return RunsIntoTheOtherParty(walker, from, next) ? from : next;
    }

    private bool RunsIntoTheOtherParty(Walker walker, Vector3 from, Vector3 next)
        => parties.Where(party => party != walker.Party).Any(party =>
        {
            if (Seen(party.Healer, walker.Reaction) is not { } other) return false;
            var untilTheNextHit = Enumerable.Range(0, HolyWaves).Select(HolyAt).Where(hit => hit > Now).Select(hit => hit - Now).DefaultIfEmpty(0f).First();
            var there = other.Position + other.Velocity * (untilTheNextHit + walker.Reaction);
            return Vector3.Distance(there, next) < float.Min(KeepsBetweenTheParties, Vector3.Distance(there, from));
        });

    private bool SomeoneFallsBehind(HolyParty party, Vector3 healer)
        => party.Members.Select(Alive).OfType<SimCharacter>().Any(member =>
            Vector3.Distance(member.Position, healer) > FallingBehind
            && (healerProgress[party.Healer] - Progress(party, member.Position, healerProgress[party.Healer])) * WayTheyGo(party) > 0f);

    private Vector3 FollowersSpot(Walker walker, Vector3 from)
    {
        var party = walker.Party;
        if (Seen(party.Healer, walker.Reaction) is not { } healer) return Rim(party, 0f, walker.LandingRadius);
        var way = WayTheyGo(party);
        var hit = Enumerable.Range(0, HolyWaves).Where(w => Now >= HolyAt(w) + walker.LeavesAfterHit[w]).DefaultIfEmpty(-1).Last();
        if (healer.Velocity.Length() > StandingSpeed)
        {
            var soon = healer.Position + healer.Velocity * (walker.Reaction + 0.3f);
            return IsSprinting(party.Healer, walker.Reaction) && CannotSprintTheWholeWalk(walker) ? OnTheInsideOf(soon) : AwayFromTheOtherStack(walker, soon, Beside(walker, soon, way));
        }
        var healerHasMoved = float.Abs(healerProgress[party.Healer] - healerProgressAtHit[party.Healer]) > MovedOff;
        if (hit >= 0 && Now < HolyAt(hit) + 1.2f && !healerHasMoved)
            return Limited(healer.Position, Rim(party, healerProgress[party.Healer] + way * LookAhead, walker.Radius), FarthestFromHealer);
        return AwayFromTheOtherStack(walker, healer.Position,
            Now > HolyAt(0) && Vector3.Distance(from, healer.Position) <= CloseEnough ? from : Beside(walker, healer.Position, way));
    }

    private static Vector3 Beside(Walker walker, Vector3 healer, int way)
    {
        var radius = healer.Length();
        if (radius < 4f) return healer;
        var spot = Point(OctantOf(healer) + way * walker.Ahead / radius * 4f / MathF.PI, float.Clamp(radius + walker.Outward, 0f, WalkableFloor.RimLimit));
        return Limited(healer, spot, CloseEnough);
    }

    private Vector3 AwayFromTheOtherStack(Walker walker, Vector3 healer, Vector3 spot)
    {
        foreach (var party in parties)
        {
            if (party == walker.Party || Seen(party.Healer, walker.Reaction) is not { } other) continue;
            var there = other.Position + other.Velocity * (walker.Reaction + 0.3f);
            if (Vector3.Distance(there, spot) < ClearOfTheOtherStack && Vector3.Distance(there, healer) > 1f)
                return OnTheFloor(healer + Vector3.Normalize(healer - there) * CloseEnough);
        }
        return spot;
    }

    private static Vector3 OnTheFloor(Vector3 spot) => spot.Length() <= WalkableFloor.RimLimit ? spot : Vector3.Normalize(spot) * WalkableFloor.RimLimit;

    private static Vector3 OnTheInsideOf(Vector3 healer) => healer * float.Max(0f, 1f - InsideLine / float.Max(InsideLine, healer.Length()));

    private static Vector3 Limited(Vector3 around, Vector3 spot, float distance)
    {
        var offset = spot - around;
        return offset.Length() <= distance ? spot : around + Vector3.Normalize(offset) * distance;
    }

    private int WayTheyGo(Walker walker)
        => WayTheyGo(walker.Party, walker.Leads ? leadersProgress[walker.Role] : healerProgress[walker.Party.Healer]);

    private int WayTheyGo(HolyParty party) => WayTheyGo(party, healerProgress[party.Healer]);

    private int WayTheyGo(HolyParty party, float progress)
    {
        if (float.Abs(progress) > 0.4f && Now > HolyAt(0) + 0.5f) return float.Sign(progress);
        var others = party.Members.Where(role => role != party.Healer).Select(Alive).OfType<SimCharacter>().ToList();
        return others.Count > 1 && others.Count(member => Progress(party, member.Position, 0f) * party.Way < -0.25f) * 2 > others.Count ? -party.Way : party.Way;
    }

    private Vector3 FinishSpot(Walker walker, Vector3 from, IReadOnlyList<SeenHolyPuddles.Puddle> live)
    {
        var chosen = walker.Finish is { } finishing && IsClear(finishing, live, TightFinishClearance) ? walker.Finish : null;
        if (Now < walker.LooksForAFinishAgainAt) return chosen ?? FurtherAlong(walker, from, live);
        walker.LooksForAFinishAgainAt = Now + LooksAgainEvery;
        var party = walker.Party;
        var way = WayTheyGo(walker);
        var wanted = way * party.FinishOctants + walker.FinishOffset;
        var speed = walker.SprintSpent ? Speed(walker) : AiManager.SprintSpeed;
        var floor = new WalkableFloor(from, Now, speed, live);
        var stands = chosen is { } reached && Vector3.Distance(reached, from) < ReachedIt;
        if (chosen is { } stillThere && walker.FinishLeadsOn && floor.ArrivalAt(stillThere) < WalkEnds + 0.1f && WithAWayOn(party, [stands ? from : stillThere], []) is not null)
        {
            walker.MustSprintToFinish = CannotRunThere(stillThere, from, live);
            return stillThere;
        }
        var candidates = Enumerable.Range(0, 120).Select(i => wanted + (i % 2 == 0 ? -way : way) * ((i + 1) / 2) * 0.04f)
            .SelectMany(octants => new[] { walker.FinishRadius, SmallestFinishRadius + 0.5f, WalkableFloor.RimLimit, TightestFinishRadius + 0.7f, TightestFinishRadius + 0.1f }.Select(radius => Rim(party, octants, radius)))
            .Append(from).Concat(WhereOthersStand(walker))
            .OrderBy(spot => float.Abs(Progress(party, spot, wanted) - wanted) + (spot == from ? 0.6f : 0f))
            .Where(spot => !(stands && Vector3.Distance(spot, from) < ExactlyThere) && spot.Length() >= TightestFinishRadius && IsClear(spot, live, TightFinishClearance) && floor.ArrivalAt(spot) < WalkEnds - 0.05f).ToList();
        var roomy = candidates.ToLookup(spot => IsClear(spot, live, FinishClearance));
        var leadsOn = WithAWayOn(party, roomy[true].ToList(), roomy[false].ToList());
        walker.FinishLeadsOn = leadsOn is not null;
        walker.Finish = leadsOn ?? (stands ? chosen : null) ?? candidates.Cast<Vector3?>().FirstOrDefault()
            ?? floor.Nearest(Rim(party, wanted, walker.FinishRadius), (spot, at) => spot.Length() >= TightestFinishRadius && at < WalkEnds && IsClear(spot, live, TightFinishClearance));
        if (walker.Finish is not { } finish)
        {
            DiagnosticLog.Info($"[DiamondDust] {walker.Role} finds nowhere to stand for the ice from ({from.X:F1},{from.Z:F1}).");
            walker.MustSprintToFinish = true;
            return FurtherAlong(walker, from, live);
        }
        walker.MustSprintToFinish = CannotRunThere(finish, from, live);
        return finish;
    }

    private IEnumerable<Vector3> WhereOthersStand(Walker walker)
        => walker.Party.Members.Where(role => role != walker.Role).Select(Alive).OfType<SimCharacter>().Select(member => member.Position);

    private bool CannotRunThere(Vector3 finish, Vector3 from, IReadOnlyList<SeenHolyPuddles.Puddle> live)
        => new WalkableFloor(from, Now, AiManager.RunSpeed, live).ArrivalAt(finish) > WalkEnds - 0.3f;

    private Vector3? WithAWayOn(HolyParty party, IReadOnlyList<Vector3> roomy, IReadOnlyList<Vector3> tight)
        => (party.Walk.WithoutStopping ? SomeOf(roomy, 3).Take(14).Where(spot => ice.CanSlideFrom(spot) || ice.CanSlideFromAfterAnEarlySlide(spot)) : [])
            .Concat(SomeOf(roomy, 3).Concat(SomeOf(tight, 3)).Where(ice.CanSlideFrom))
            .Concat(SomeOf(roomy, 6).Take(14).Concat(SomeOf(tight, 6).Take(14)).Where(ice.CanSlideFromAfterAnEarlySlide))
            .Concat(roomy.Concat(tight).Where(ice.CanJustSlideFrom))
            .Concat(roomy.Take(20).Concat(tight.Take(20)).Where(ice.CanJustSlideFromAfterEarlySlides))
            .Cast<Vector3?>().FirstOrDefault();

    private static IEnumerable<Vector3> SomeOf(IReadOnlyList<Vector3> spots, int everyNth) => spots.Where((_, i) => spots.Count <= 20 || i % everyNth == 0);

    private static bool IsClear(Vector3 spot, IReadOnlyList<SeenHolyPuddles.Puddle> live, float clearance)
        => live.All(p => Vector3.Distance(p.Center, spot) > clearance);

    private static bool MayStand(Walker walker, Vector3 spot, float at, IReadOnlyList<SeenHolyPuddles.Puddle> live)
        => live.All(p => at + walker.Nerve < LatestLeave(p, spot));

    private static float LatestLeave(SeenHolyPuddles.Puddle puddle, Vector3 spot)
    {
        var inside = PuddleClearance - Vector3.Distance(puddle.Center, spot);
        return inside < 0f ? float.PositiveInfinity : puddle.ArmsAt - ArmingMargin - inside / AiManager.RunSpeed;
    }

    private Vector3 FurtherAlong(Walker walker, Vector3 from, IReadOnlyList<SeenHolyPuddles.Puddle> live)
    {
        var party = walker.Party;
        var way = WayTheyGo(walker);
        var octant = OctantOf(from) - party.LandingOctant;
        return Enumerable.Range(0, 40).Select(i => Rim(party, octant + way * i * 0.06f, float.Clamp(from.Length(), SmallestFinishRadius, WalkableFloor.RimLimit)))
            .Where(spot => IsClear(spot, live, FinishClearance)).DefaultIfEmpty(from).First();
    }

    private static bool CannotSprintTheWholeWalk(Walker walker) => walker.SprintSpent && walker.SprintsUntil < HolyAt(HolyWaves - 1);

    private float Speed(Walker walker) => Now < walker.SprintsUntil ? AiManager.SprintSpeed : AiManager.RunSpeed;

    private float Walk(Walker walker, SimCharacter member, Vector3 from, Vector3 to, bool aroundACorner, bool exactly, IReadOnlyList<SeenHolyPuddles.Puddle> live)
    {
        var distance = Vector3.Distance(from, to);
        if (distance < (aroundACorner || exactly ? ExactlyThere : AtTheSpot))
        {
            if (walker.Ordered is not null && Vector3.Distance(walker.Ordered.Value, to) > 0.3f) member.StopMoving();
            walker.Ordered = null;
            return Poll;
        }
        if (NeedsToSprint(walker, from, live)) Sprint(walker, member);
        walker.Ordered = to;
        member.MoveTo(to, Speed(walker));
        return aroundACorner ? float.Min(Poll, distance / Speed(walker)) : Poll;
    }

    private void Sprint(Walker walker, SimCharacter member)
    {
        if (!walker.SprintSpent)
        {
            walker.SprintSpent = true;
            walker.SprintsUntil = Now + SprintSeconds;
            (member as ISimPartyMember)?.UseAction(JobActions.Sprint);
        }
        else if (hasSprinted(walker.Role) && Now < SprintFromTheEdgeRunsOut) walker.SprintsUntil = SprintFromTheEdgeRunsOut;
    }

    private bool NeedsToSprint(Walker walker, Vector3 from, IReadOnlyList<SeenHolyPuddles.Puddle> live)
    {
        if (Now >= HolyAt(0) && Now < HolyAt(HolyWaves - 1) && !walker.Leads && Alive(walker.Party.Healer) is { } healer
            && (Vector3.Distance(healer.Position, from) > FallingBehind + 0.5f || IsSprinting(walker.Party.Healer, walker.Reaction))) return true;
        return walker.MustSprintToFinish || live.Any(p => Now > LatestLeave(p, from) + 0.1f);
    }

    private bool IsSprinting(PartyRole healer, float secondsAgo) => Seen(healer, secondsAgo) is { } seen && seen.Velocity.Length() > AiManager.RunSpeed + 0.8f;

    private bool IsBot(PartyRole role) => world.Party.Get(role) is { } member && world.Party.IsDrivenHere(member);

    private SimCharacter? Alive(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private (Vector3 Position, Vector3 Velocity)? Seen(PartyRole healer, float secondsAgo)
    {
        var trail = healerTrail[healer];
        if (Alive(healer) is null || trail.Count == 0) return null;
        var seen = trail.FindLastIndex(t => t.At <= Now - secondsAgo);
        if (seen < 0) return (trail[0].Position, Vector3.Zero);
        var before = Math.Max(0, seen - 3);
        var elapsed = trail[seen].At - trail[before].At;
        return (trail[seen].Position, elapsed > 0f ? (trail[seen].Position - trail[before].Position) / elapsed : Vector3.Zero);
    }

    private static Vector3 Rim(HolyParty party, float progress, float radius) => Point(party.LandingOctant + progress, radius);

    private static float OctantOf(Vector3 position) => MathF.Atan2(position.X, -position.Z) * 4f / MathF.PI;

    private static float Progress(HolyParty party, Vector3 position, float near)
    {
        if (position.Length() < 4f) return near;
        var octants = OctantOf(position) - party.LandingOctant - near;
        return near + octants - MathF.Round(octants / 8f) * 8f;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Ucob.P2Nael;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Scenarios.Ucob.UcobSpots;

namespace AnoMech.Scenarios.Ucob.P4Adds;

public sealed class UcobP4Ai(P4Plan plan) : IScenarioAi<UcobP4State>, IUcobStrat
{
    public string Name => plan.Name;
    public string Group => plan.Region;
    public PartyRole? ThirdHealerSeat => plan.ThirdHealerSeat;
    public IReadOnlyList<TankWay> Tanks => plan.Tanks;

    private const float Reaction = 0.6f;
    private const float ReadsQuote = 0.9f;
    private const float HitAfterSnapshot = 0.3f;
    private const float PickUp = 1.5f;
    private const float ArenaReach = 20.6f;
    private const float BaitRadius = 18f;
    private const float BaitWalksOut = 4.5f;
    private const float HuddleRadius = 0.6f;
    private const float UnderNaelSpacing = 1.4f;
    private const float FarHatchStandsOff = 5f;
    private const float MovesBeforeLock = 0.35f;
    private const float StepLength = 5f;
    private const float OnSpot = 1f;
    private const float StepsFor = 1.2f;
    private const float StillRunning = 1.5f;
    private const float TwisterCheck = 0.2f;
    private const float RunSpeed = 6f;
    private const float PoolClearance = 6.7f;
    private const float PassesPools = 0.3f;
    private const float TwisterClearance = 2.4f;
    private const float HatchClearance = 9.3f;
    private const float HatchLook = 2.4f;
    private const float HatchSpan = 0.3f;
    private const float FarHatchSpan = 1.1f;
    private const float OrbReach = 1.5f;
    private const float OrbClearance = 2.4f;
    private const float OrbLook = 1.2f;
    private const float CutsCloser = 0.2f;
    private const float Parked = 2.5f;
    private const float StopsShort = 0.5f;
    private const float DragArrived = 0.7f;
    private const float LeavesForTwisters = 3f;
    private const float HealersLeaveForTwisters = 1.2f;
    private const float LingersOut = 1f;
    private const float RejoinsWithin = 6f;
    private const float RejoinsAt = 4f;
    private const float HealersLingerOut = 2.5f;

    private SimWorld world = null!;
    private UcobP4State state = null!;
    private AiManager ai = null!;
    private UcobSteering steering = null!;
    private UcobPace pace = null!;
    private readonly Dictionary<SimEventObject, float> poolsSeen = [];
    private readonly Dictionary<(PartyRole Role, int Generate), Vector2> besides = [];
    private readonly Dictionary<(PartyRole Role, int Cast), Vector2> steps = [];
    private readonly Dictionary<(PartyRole Role, int Cast), Vector2> locked = [];
    private readonly Dictionary<PartyRole, (uint Add, Vector2 Spot)> drags = [];

    public void Run(UcobP4State stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        ai = new AiManager(world);
        pace = new UcobPace(state.Rolls.Get(UcobP4Rolls.BotSeed));
        poolsSeen.Clear();
        besides.Clear();
        steps.Clear();
        locked.Clear();
        drags.Clear();
        PlanProvokes();
        steering = new UcobSteering(world, state.Origin, ArenaReach, (role, t) => Desired(role, t), Hazards) { Until = state.EndsAt };
        steering.Start(inPlace: state.Start != P4Start.LiquidHell1);
    }

    private void PlanProvokes()
    {
        foreach (var sentence in P4Timeline.DeathSentences)
        {
            var swap = sentence + P4Timeline.BusterLandsAfterCast + P4Timeline.SwapAfterBuster;
            if (!state.Plays(swap)) continue;
            ai.UseAction(state.At(swap) - world.Events.Elapsed, state.TwintaniaHolder(swap), JobActions.Provoke, Twintania);
            ai.UseAction(state.At(swap) - world.Events.Elapsed, state.NaelHolder(swap), JobActions.Provoke, Nael);
        }
    }

    private SimEnemy? Twintania() => Boss(BNpcBaseId.Twintania);

    private SimEnemy? Nael() => Boss(BNpcBaseId.NaelDeusDarnus);

    private SimEnemy? Boss(uint baseId) => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == baseId && !e.Dead);

    private Vector2 TwintaniaAt() => Twintania() is { } twintania ? Flat(twintania.Position) : plan.TwintaniaSpot;

    private Vector2 NaelAt() => Nael() is { } nael ? Flat(nael.Position) : plan.NaelSpot;

    private static Vector2 Huddle(PartyRole role) => Polar(45f * (int)role, HuddleRadius);

    private Vector2 Spot(P4Spread spread, PartyRole role, float t)
        => UcobTanks.IsTank(role) ? state.TwintaniaHolder(t) == role ? spread.OnTwintania : spread.OnNael : spread.Party[role];

    private Vector2 Desired(PartyRole role, float t)
    {
        for (var loop = 0; loop < P4Timeline.Quotes.Length; loop++)
        {
            if (QuoteSpot(role, t, loop) is { } quote) return quote;
            if (HatchSpot(role, t, loop) is { } hatch) return hatch;
            if (BaitSpot(role, t, loop) is { } bait) return bait;
        }
        return TwisterSpot(role, t) ?? Drag(role, t) ?? Rejoins(role, t) ?? Spot(plan.Waits, role, t);
    }

    private Vector2? Rejoins(PartyRole role, float t)
    {
        var fallen = MathF.Max(state.TwintaniaFalls, state.NaelFalls);
        return UcobTanks.IsTank(role) && t >= pace.Within(role, fallen, fallen + Reaction, fallen + RejoinsWithin) ? Polar(45f * (int)role, RejoinsAt) : null;
    }

    private Vector2? Drag(PartyRole role, float t)
    {
        if (!UcobTanks.IsTank(role) || world.Events.Elapsed < PickUp || world.Party.Get(role) is not { } tank) return null;
        var onTwintania = state.TwintaniaHolder(t) == role;
        if ((onTwintania ? Twintania() : Nael()) is not { } add || add.ShownTarget != tank) return null;
        var from = Flat(add.Position);
        var to = onTwintania ? plan.TwintaniaSpot : plan.NaelSpot;
        var left = to - from;
        if (left.Length() < Parked)
        {
            drags.Remove(role);
            return null;
        }
        if (!drags.TryGetValue(role, out var drag) || drag.Add != add.BNpcBaseId || Vector2.Distance(Flat(tank.Position), drag.Spot) < DragArrived)
            drags[role] = drag = (add.BNpcBaseId, to + Vector2.Normalize(left) * (add.HitboxRadius + StopsShort));
        return drag.Spot;
    }

    private float QuoteOver(int loop) => P4Timeline.MoveAt(state.Quotes[loop], loop, 2) + HitAfterSnapshot;

    private Vector2? QuoteSpot(PartyRole role, float t, int loop)
    {
        if (t < P4Timeline.Quotes[loop] + ReadsQuote || t >= QuoteOver(loop)) return null;
        var quote = state.Quotes[loop];
        var move = 0;
        while (t >= P4Timeline.MoveAt(quote, loop, move) + HitAfterSnapshot) move++;
        switch (quote.Moves[move])
        {
            case NaelMove.LunarDynamo:
                if (role == plan.DynamoFromAfar) return plan.AfarSpot;
                var nael = NaelAt();
                var inward = nael.LengthSquared() > 1f ? -Vector2.Normalize(nael) : Vector2.UnitY;
                return nael + inward + Polar(45f * (int)role, UnderNaelSpacing);
            case NaelMove.ThermionicBeam:
                return (quote.StartsIn ? plan.BeamAfterIn : Vector2.Zero) + Huddle(role);
            case NaelMove.RavenDive:
                return Spot(move == 1 && quote.StartsIn ? plan.SpreadFromNael : plan.SpreadFromMiddle, role, t);
            default:
                return Huddle(role);
        }
    }

    private int LinkOf(PartyRole role, int generate)
    {
        if (plan.HatchLinks.TryGetValue(role, out var link)) return link;
        var hatches = state.Hatches(generate);
        return plan.HatchLinks.First(pair => !hatches.Contains(pair.Key)).Value;
    }

    private static float OrbsLeave(int generate) => P4Timeline.Generates[generate] + UcobOrbs.LeavesAfterCast;

    private float HatchesAt(int generate, Vector2 link)
        => OrbsLeave(generate) + (Vector2.Distance(TwintaniaAt(), link) - OrbReach) / UcobField.OrbSpeed;

    private float BurstOver(int generate, Vector2 link)
        => HatchesAt(generate, link) is var hatches && hatches < TwisterLocks(2 * generate) ? hatches + HatchSpan : hatches + FarHatchSpan;

    private Vector2 BurstsAt(Vector2 link) => link + Vector2.Normalize(TwintaniaAt() - link) * OrbReach;

    private float TwisterLocks(int cast) => P4Timeline.Twisters[cast] + P4Timeline.TwisterLocksAfterCast;

    private Vector2? HatchSpot(PartyRole role, float t, int generate)
    {
        if (t < P4Timeline.Generates[generate] + Reaction || !state.Hatches(generate).Contains(role)) return null;
        var link = plan.Links[LinkOf(role, generate)];
        var hatches = HatchesAt(generate, link);
        if (t >= hatches + HitAfterSnapshot && (t >= hatches + FarHatchSpan || world.Party.Get(role)?.ShowsStatus(StatusId.ManaHypersensitivity) == true)) return null;
        var locks = TwisterLocks(2 * generate);
        if (hatches < locks || t >= locks - MovesBeforeLock) return link;
        return BesideLink(role, link, generate, t);
    }

    private Vector2 BesideLink(PartyRole role, Vector2 link, int generate, float t)
    {
        if (besides.TryGetValue((role, generate), out var known)) return known;
        var from = TwintaniaAt();
        var pools = plan.BaitBearings.Select(bearing => Polar(bearing, BaitRadius)).ToList();
        var others = Enum.GetValues<PartyRole>().Where(other => other != role).Select(other => Spot(plan.TwisterSpread, other, t)).ToList();
        return besides[(role, generate)] = Enumerable.Range(0, 24)
            .Select(i => link + Polar(i * 15f, FarHatchStandsOff))
            .Where(p => p.Length() < ArenaReach && UcobSteering.SegmentDistance(from, link, p) > OrbClearance + 0.5f && pools.All(pool => Vector2.Distance(pool, p) > PoolClearance + 0.3f))
            .DefaultIfEmpty(link + Vector2.Normalize(link) * FarHatchStandsOff)
            .MaxBy(p => others.Min(other => Vector2.Distance(other, p)));
    }

    private Vector2? BaitSpot(PartyRole role, float t, int chain)
    {
        var first = P4Timeline.LiquidHells[chain];
        if (role != PartyRole.PhysRangedDps || t < first - BaitWalksOut) return null;
        var drop = (int)MathF.Floor((t - first) / P4Timeline.LiquidHellInterval) + 1;
        return drop >= P4Timeline.LiquidHellDrops ? null : Polar(plan.BaitBearings[Math.Max(drop, 0)], BaitRadius);
    }

    private Vector2? TwisterSpot(PartyRole role, float t)
    {
        for (var cast = 0; cast < P4Timeline.Twisters.Length; cast++)
        {
            var from = cast % 2 == 1 ? QuoteOver(cast / 2) : UcobTanks.IsTank(role) ? P4Timeline.Twisters[cast] + Reaction / 2f : P4Timeline.Generates[cast / 2] + (IsHealer(role) ? HealersLeaveForTwisters : LeavesForTwisters);
            var locks = TwisterLocks(cast) - MovesBeforeLock;
            if (t < from || t >= pace.Within(role, locks, locks + StepsFor, locks + StepsFor + (IsHealer(role) ? HealersLingerOut : LingersOut))) continue;
            var spot = TwisterSpread(role, t, cast);
            return t < locks ? spot : StepOff(role, spot, t, cast);
        }
        return null;
    }

    private bool IsHealer(PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer || role == plan.ThirdHealerSeat;

    private Vector2 TwisterSpread(PartyRole role, float t, int cast)
    {
        if (cast % 2 == 0 && !plan.HatchLinks.ContainsKey(PartyRole.CasterDps) && state.Hatches(cast / 2).Contains(PartyRole.CasterDps))
        {
            var covers = plan.HatchLinks.Keys.First(other => !state.Hatches(cast / 2).Contains(other));
            if (role == covers) return Spot(plan.TwisterSpread, PartyRole.CasterDps, t);
            if (role == PartyRole.CasterDps) return Spot(plan.TwisterSpread, covers, t);
        }
        return Spot(plan.TwisterSpread, role, t);
    }

    private Vector2 StepOff(PartyRole role, Vector2 spot, float t, int cast)
    {
        if (steps.TryGetValue((role, cast), out var known)) return known;
        var at = world.Party.Get(role) is { } member && Vector2.Distance(Flat(world.Party.StratPosition(member)), spot) > OnSpot ? Flat(world.Party.StratPosition(member)) : spot;
        var left = spot - at;
        if (left.Length() > MovesBeforeLock * RunSpeed + StepLength) return steps[(role, cast)] = spot;
        var home = left.Length() > StillRunning ? left : Spot(plan.Waits, role, t) - at;
        var hatching = cast % 2 == 1 ? [] : state.Hatches(cast / 2).Where(other => other != role).Select(other => plan.Links[LinkOf(other, cast / 2)])
            .Where(link => BurstOver(cast / 2, link) > t).Select(BurstsAt).ToList();
        var others = Enum.GetValues<PartyRole>().Where(other => other != role).Select(other => TwisterSpread(other, t, cast)).ToList();
        var pools = poolsSeen.Where(pool => t < pool.Value + UcobPuddle.LiquidHell.Lasts).Select(pool => Flat(pool.Key.Position)).ToList();
        int Trouble(Vector2 p)
            => (hatching.Any(burst => Vector2.Distance(burst, p) <= HatchClearance) ? 4 : 0)
                + (pools.Any(pool => UcobSteering.SegmentDistance(at, p, pool) <= PoolClearance + PassesPools) ? 4 : 0)
                + (others.Any(other => UcobSteering.SegmentDistance(at, p, other) <= TwisterClearance + MovesBeforeLock * RunSpeed) ? 2 : 0);
        return steps[(role, cast)] = Enumerable.Range(0, 24).Select(i => at + Polar(i * 15f, StepLength))
            .Where(p => p.Length() < ArenaReach)
            .OrderBy(Trouble).ThenByDescending(p => Vector2.Dot(p - at, home)).First();
    }

    private IEnumerable<Hazard> Hazards(float t)
    {
        foreach (var eObj in world.Children.OfType<SimEventObject>())
            if (eObj.EObjRowId == EObjId.LiquidHell)
            {
                poolsSeen.TryAdd(eObj, t);
                var pool = UcobPuddle.LiquidHell;
                yield return Hazard.Circle(Flat(eObj.Position), PoolClearance, strikes: poolsSeen[eObj] + pool.Burns - pool.Shows, until: poolsSeen[eObj] + pool.Lasts, margin: CutsCloser);
            }
            else if (eObj.EObjRowId == EObjId.Twister) yield return Hazard.Circle(Flat(eObj.Position), TwisterClearance);

        for (var cast = 0; cast < P4Timeline.Twisters.Length; cast++)
        {
            if (t < TwisterLocks(cast) || t >= TwisterLocks(cast) + UcobField.TwistersShowAfterLock + TwisterCheck) continue;
            foreach (var role in Enum.GetValues<PartyRole>())
            {
                if (world.Party.Get(role) is not { } member) continue;
                locked.TryAdd((role, cast), Flat(member.Position));
                yield return Hazard.Circle(locked[(role, cast)], TwisterClearance);
            }
        }

        for (var generate = 0; generate < P4Timeline.Generates.Length; generate++)
        {
            var leaves = OrbsLeave(generate);
            if (t < leaves - HatchLook) continue;
            foreach (var role in state.Hatches(generate))
            {
                var link = plan.Links[LinkOf(role, generate)];
                var hatches = HatchesAt(generate, link);
                var over = BurstOver(generate, link);
                if (t >= over) continue;
                if (t >= hatches - HatchLook) yield return Hazard.Circle(BurstsAt(link), HatchClearance, role, hatches, until: over, margin: CutsCloser);
                if (t < leaves - Reaction) continue;
                var from = TwintaniaAt();
                var way = Vector2.Normalize(link - from);
                var length = Vector2.Distance(from, link);
                var near = from + way * Math.Clamp((t - leaves) * UcobField.OrbSpeed, 0f, length);
                var far = from + way * Math.Clamp((t - leaves + OrbLook) * UcobField.OrbSpeed, 0f, length);
                yield return new Hazard(p => UcobSteering.SegmentDistance(near, far, p) < OrbClearance, Exempt: role, Depth: p => -UcobSteering.SegmentDistance(near, far, p));
            }
        }
    }
}

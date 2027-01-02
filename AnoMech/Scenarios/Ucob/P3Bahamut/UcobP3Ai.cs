using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Scenarios.Ucob.UcobSpots;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

public sealed class UcobP3Ai(P3Plan plan) : IScenarioAi<UcobP3State>, IUcobStrat
{
    public string Name => plan.Name;
    public string Group => plan.Region;
    public PartyRole? ThirdHealerSeat => plan.ThirdHealerSeat;
    public IReadOnlyList<TankWay> Tanks => plan.Tanks;

    private const float Reaction = 0.6f;
    private const float ArenaReach = 20.6f;
    private const float RimRadius = 19.5f;
    private const float HuddleRadius = 0.6f;
    private const float KnockbackEarly = 0.3f;
    private const float KnockbackQuiet = 1f;
    private const float HitAfterSnapshot = 0.3f;
    private const float LimitBreakBeforeBlaze = 7.9f;
    private const float ComesInAfterBlaze = 0.1f;
    private const float StepsOffTwister = 0.35f;
    private const float TwistersGone = UcobField.TwistersLockAfterDive + UcobField.TwistersShowAfterLock + UcobField.TwistersStand;
    private const float LeavesAsBossesShow = 0.8f;
    private const float MegaflareBand = 6.7f;
    private const float AddBand = 4.7f;
    private const float CauterizeBand = 10.8f;
    private const float PuddleClearance = 6.4f;
    private const float PoolClearance = 6.7f;
    private const float NovaClearance = 5.7f;
    private const float ShakenClearance = 4.7f;
    private const float SplashClearance = 5.8f;
    private const float InReach = 3.2f;
    private const float InSpacing = 1.2f;
    private const float LinkRadius = 1.1f;
    private const float GrabAhead = 1.6f;
    private const float GrabAheadSpread = 5.2f;
    private const float RavenApart = 4f;
    private const float WaitsOutRaven = 1f;
    private const float GrabReach = 4.5f;
    private const float TankReach = 4.2f;
    private const float LastTankBearing = 180f;
    private const float DriftsInFrom = 0.8f;
    private const float DriftsInBy = 4.4f;
    private const float ProvokesFrom = 1f;
    private const float ProvokesBy = 4f;
    private const float BreathAngle = MathF.PI / 4f;
    private const float SliceHalfAngle = 15f;
    private const float SliceMargin = 0.9f;
    private const float WingLook = 1.7f;
    private const float BeamClearance = 1.6f;
    private const float CutsClose = 0.4f;
    private const float CutsCloser = 0.2f;
    private const float SpreadDone = 0.12f;

    private SimWorld world = null!;
    private UcobP3State state = null!;
    private AiManager ai = null!;
    private UcobSteering steering = null!;
    private UcobPace pace = null!;
    private readonly List<Puddle> puddles = [];
    private readonly List<Line> lines = [];
    private readonly Dictionary<PartyRole, int> hatchLinks = [];
    private readonly Dictionary<PartyRole, int> coverLinks = [];
    private readonly Dictionary<PartyRole, int> idleLinks = [];
    private readonly HashSet<PartyRole> grabbing = [];
    private readonly Dictionary<PartyRole, Vector2> headings = [];

    private readonly record struct Puddle(Vector2 Spot, float Clearance, float From, float Until);
    private readonly record struct Line(Vector2 From, Vector2 Toward, float HalfWidth, float Seen, float Strikes);

    public void Run(UcobP3State stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        ai = new AiManager(world);
        pace = new UcobPace(state.Rolls.Get(UcobP3Rolls.BotSeed));
        puddles.Clear();
        lines.Clear();
        hatchLinks.Clear();
        coverLinks.Clear();
        idleLinks.Clear();
        grabbing.Clear();
        headings.Clear();
        PlanHatches();

        PlanWatches();
        PlanProvokes();
        At(P3Timeline.CalamitousBlaze - LimitBreakBeforeBlaze, LimitBreak);
        At(P3Timeline.GrandOctet + P3Timeline.Go.Towers + LimitBreakAfterTowers, LimitBreak);
        steering = new UcobSteering(world, state.Origin, ArenaReach, Desired, Hazards)
        {
            Frozen = t => Thrown(t, P3Timeline.SeventhUmbralEra) || Thrown(t, P3Timeline.Heavensfall + P3Timeline.Hf.Heavensfall),
            Exact = (role, t) => (UcobTanks.IsTank(role) && grabbing.Contains(role)) || InLinks(t),
            LeavesBy = (role, t, _) => MovesOn(role, t),
            Forbidden = OffSpiral,
            StopsToCast = (role, t) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer && WalksIn(t),
            Until = state.EndsAt,
        };
        steering.Start(inPlace: state.Start != P3Start.Opening);
    }

    private static bool WalksIn(float t)
        => t > P3Timeline.Heavensfall + P3Timeline.Hf.Bursts[0] + P3Timeline.Hf.BurstLandsAfterCast && t < P3Timeline.Heavensfall + P3Timeline.Hf.Fireball - LastStop;

    private const float LastStop = 2.5f;
    private const float SpiralSlack = 0.6f;
    private const float SpiralRushes = 2.5f;
    private const float KeepsRunning = 1.2f;

    private static readonly float[] Stances =
    [
        P3Timeline.Quickmarch + P3Timeline.AddsShowAfterTrio + LeavesAsBossesShow,
        P3Timeline.Quickmarch + P3Timeline.Qm.Dives + P3Timeline.LandsAfterCast + StepsOffTwister,
        P3Timeline.Quickmarch + P3Timeline.Qm.Spread + SpreadDone,
        P3Timeline.Blackfire + BlackfireLeaves,
        P3Timeline.Blackfire + BlackfireSplits,
        P3Timeline.Blackfire + P3Timeline.Bf.StackMarks + Reaction,
        P3Timeline.Heavensfall + P3Timeline.Hf.Dives + P3Timeline.LandsAfterCast + StepsOffTwister,
        P3Timeline.Heavensfall + HeavensfallToTower,
        P3Timeline.Heavensfall + P3Timeline.Hf.Bursts[0] + P3Timeline.Hf.BurstLandsAfterCast,
        P3Timeline.GrandOctet + OctetLeaves,
    ];

    private bool OffSpiral(PartyRole role, Vector2 p, float t)
    {
        var at = t - P3Timeline.Heavensfall;
        if (at < P3Timeline.Hf.Bursts[0] + Reaction || at >= HeavensfallCentre || Spot(role) is not { } from) return false;
        return p.Length() > MathF.Max(from.Length(), SpiralRadius(at)) + SpiralSlack || p.Length() < MathF.Min(from.Length(), SpiralRadius(at) - SpiralRushes) - 0.1f;
    }

    private static float SpiralRadius(float at) => SpiralIn.Last(s => at >= s.At || s == SpiralIn[0]).Radius;

    private float? MovesOn(PartyRole role, float t)
    {
        const float stacks = P3Timeline.Blackfire + P3Timeline.Bf.Stack + HitAfterSnapshot;
        const float towers = P3Timeline.Blackfire + P3Timeline.Bf.Towers + TowerTaken;
        if (!state.BlackfireStack.Contains(role) && t >= P3Timeline.Blackfire + P3Timeline.Bf.Hypernovas[0] + Reaction && t < towers) return towers;
        if (state.BlackfireStack.Contains(role) && t >= P3Timeline.Blackfire + P3Timeline.Bf.StackMarks + Reaction && t < stacks) return stacks;
        if (t >= P3Timeline.GrandOctet + OctetLeaves && t < P3Timeline.GrandOctet + OctetToCentre) return t + KeepsRunning;
        foreach (var ends in Stances)
            if (t < ends && t >= ends - StanceLooksBack) return ends;
        return null;
    }

    private const float StanceLooksBack = 5f;

    private static bool InLinks(float t)
        => t >= P3Timeline.Fellruin + P3Timeline.Fr.SecondMove + HitAfterSnapshot && t < P3Timeline.Fellruin + P3Timeline.Fr.TempestSplash + HitAfterSnapshot;

    private static bool Thrown(float t, float knockback) => t >= knockback - KnockbackEarly && t < knockback + KnockbackQuiet;

    private float Now() => world.Events.Elapsed + state.Origin;

    private void At(float fightTime, Action action)
    {
        if (state.Plays(fightTime)) world.Events.Add(state.At(fightTime) - world.Events.Elapsed, action);
    }

    private void LimitBreak() => TankLimitBreak.Press(world, state.LimitBreakTank, UcobTanks.Other(state.LimitBreakTank));

    private void PlanProvokes()
    {
        foreach (var trio in P3Timeline.Trios.Take(P3Timeline.Tanks.Count - 1))
        {
            var next = state.Tanks.Holder(trio + P3Timeline.HidesAfterTrio);
            var at = pace.Within(next, trio, trio + ProvokesFrom, trio + ProvokesBy);
            if (next != state.Tanks.Holder(trio) && state.Plays(at)) ai.UseAction(state.At(at) - world.Events.Elapsed, next, JobActions.Provoke, () => Boss(BNpcBaseId.BahamutPrime));
        }
    }

    private PartyRole Playing(PartyRole role) => !UcobTanks.IsTank(role) ? role : role == state.Tanks.Holder(Now()) ? PartyRole.MainTank : PartyRole.OffTank;

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private Vector2? Spot(PartyRole role) => Seat(role) is { } member ? Flat(world.Party.StratPosition(member)) : null;

    private SimEnemy? Boss(uint baseId) => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == baseId && !e.Dead);

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector2 Huddle(PartyRole role) => Polar(45f * (int)role, HuddleRadius);

    private void PlanWatches()
    {
        const float bf = P3Timeline.Blackfire;
        for (var i = 0; i < P3Timeline.Bf.LiquidHells.Length; i++)
            WatchPuddle(bf + P3Timeline.Bf.LiquidHells[i], state.BlackfireLiquidHells[i], PoolClearance, UcobPuddle.LiquidHell);
        for (var i = 0; i < P3Timeline.Bf.Hypernovas.Length; i++)
            WatchPuddle(bf + P3Timeline.Bf.Hypernovas[i], state.BlackfireHypernovas[i], NovaClearance, UcobPuddle.Hypernova);
        for (var i = 0; i < P3Timeline.Hf.Hypernovas.Length; i++)
            WatchPuddle(P3Timeline.Heavensfall + P3Timeline.Hf.Hypernovas[i], state.HeavensfallHypernovas[i], NovaClearance, UcobPuddle.Hypernova, Reaction);
        foreach (var role in state.QuickmarchPuddles) WatchCircle(P3Timeline.Quickmarch + P3Timeline.Qm.Puddles, role);
        foreach (var role in state.HeavensfallPuddles) WatchCircle(P3Timeline.Heavensfall + P3Timeline.Hf.Puddles, role);
        foreach (var role in state.QuickmarchShakers) WatchPuddle(P3Timeline.Quickmarch + P3Timeline.Qm.Shakers, role, ShakenClearance, UcobPuddle.EarthShaker, Reaction);
        for (var set = 0; set < 2; set++)
            foreach (var role in state.TenstrikeShakers(set))
                WatchPuddle(P3Timeline.Tenstrike + P3Timeline.Ts.Shakers[set], role, ShakenClearance, UcobPuddle.EarthShaker, Reaction);

        WatchLine(bf + P3Timeline.Bf.DiveMark, bf + P3Timeline.Bf.Dive, state.BlackfireBahamut.Spot, state.BlackfireDive, MegaflareBand);
        const float hf = P3Timeline.Heavensfall;
        WatchLine(hf + P3Timeline.Hf.DiveMarks, hf + P3Timeline.Hf.Dives, state.HeavensfallBahamut.Spot, state.HeavensfallMegaflareDive, MegaflareBand);
        WatchLine(hf + P3Timeline.Hf.DiveMarks, hf + P3Timeline.Hf.Dives, state.HeavensfallTwintania.Spot, state.HeavensfallTwistingDive, AddBand);
        const float go = P3Timeline.GrandOctet;
        WatchLine(go + P3Timeline.Go.LunarMark, go + P3Timeline.Go.LunarDive, state.OctetNael.Spot, state.OctetLunarMark, AddBand);
        for (var dive = 0; dive < P3Timeline.Go.Cauterizes.Length; dive++)
            WatchLine(go + P3Timeline.Go.Cauterizes[dive], go + P3Timeline.Go.Cauterizes[dive], state.OctetDragons[dive].Perch.Spot, state.OctetDragonMark(dive), CauterizeBand);
        WatchLine(go + P3Timeline.Go.MegaflareMark, go + P3Timeline.Go.MegaflareDive, state.OctetBahamut.Spot, state.OctetMegaflareMark, MegaflareBand);
        WatchLine(go + P3Timeline.Go.TwistingMark, go + P3Timeline.Go.TwistingDive, state.OctetTwintania.Spot, state.OctetTwistingMark, AddBand);

        const float qm = P3Timeline.Quickmarch;
        var ahead = -state.QuickmarchBahamut.Spot;
        foreach (var (spot, width) in new[] { (state.QuickmarchBahamut.Spot, MegaflareBand), (state.QuickmarchNael, AddBand), (state.QuickmarchTwintania, AddBand) })
            lines.Add(new Line(spot, spot + ahead, width, qm + P3Timeline.AddsShowAfterTrio + Reaction, qm + P3Timeline.Qm.Dives + P3Timeline.LandsAfterCast - HitAfterSnapshot));
    }

    private void WatchPuddle(float drop, PartyRole on, float clearance, UcobPuddle kind, float seenAfter = 0f) => At(drop, () =>
    {
        if (Spot(on) is not { } spot) return;
        var puddle = new Puddle(spot, clearance, drop + kind.Burns, drop + kind.Shows + kind.Lasts);
        if (seenAfter > 0f) At(drop + seenAfter, () => puddles.Add(puddle));
        else puddles.Add(puddle);
    });

    private void WatchCircle(float cast, PartyRole under) => At(cast, () =>
    {
        var strikes = cast + P3Timeline.PuddleLandsAfterCast - HitAfterSnapshot;
        if (Spot(under) is { } spot) puddles.Add(new Puddle(spot, PuddleClearance, strikes, strikes + HitAfterSnapshot));
    });

    private void WatchLine(float aim, float cast, Vector2 from, PartyRole marked, float halfWidth) => At(aim, () =>
    {
        if (Spot(marked) is { } spot) lines.Add(new Line(from, spot, halfWidth, aim + Reaction, cast + P3Timeline.LandsAfterCast - HitAfterSnapshot));
    });

    private IEnumerable<Hazard> Hazards(float t)
    {
        foreach (var puddle in puddles)
            if (t < puddle.Until)
                yield return Hazard.Circle(puddle.Spot, puddle.Clearance, strikes: puddle.From, until: puddle.Until, margin: CutsCloser);
        foreach (var line in lines)
            if (t >= line.Seen && t < line.Strikes + HitAfterSnapshot)
            {
                var direction = line.Toward - line.From;
                if (direction.LengthSquared() < 0.01f) continue;
                direction = Vector2.Normalize(direction);
                float Off(Vector2 p) => MathF.Abs((p.X - line.From.X) * direction.Y - (p.Y - line.From.Y) * direction.X);
                yield return new Hazard(p => Off(p) < line.HalfWidth && Vector2.Dot(p - line.From, direction) > -line.HalfWidth, Strikes: line.Strikes, Depth: p => -Off(p), Margin: CutsCloser);
            }
        const float hf = P3Timeline.Heavensfall;
        for (var pair = 0; pair < P3Timeline.Hf.Bursts.Length; pair++)
        {
            var cast = hf + P3Timeline.Hf.Bursts[pair];
            var strikes = cast + P3Timeline.Hf.BurstLandsAfterCast - HitAfterSnapshot;
            if (t < cast + Reaction || t >= strikes + HitAfterSnapshot) continue;
            var bearing = state.HeavensfallBurst(pair);
            yield return new Hazard(p => InSlice(p, bearing), Strikes: strikes, Depth: p => -MathF.Abs(OffAxis(DegreesOf(p), bearing)), Margin: CutsClose);
        }
        const float wingLands = P3Timeline.Quickmarch + P3Timeline.Qm.TempestWing;
        if (t >= P3Timeline.Quickmarch + P3Timeline.Qm.Tethers && t < wingLands)
            foreach (var tank in BothTanks.Where(Holds))
            {
                if (Spot(tank) is not { } at) continue;
                foreach (var role in Enum.GetValues<PartyRole>())
                    if (!UcobTanks.IsTank(role) && !Holds(role) && !(state.QuickmarchShakers.Contains(role) && t < P3Timeline.Quickmarch + P3Timeline.Qm.Shakers + HitAfterSnapshot))
                        yield return new Hazard(p => UcobSteering.SegmentDistance(Vector2.Zero, at, p) < BeamClearance, Strikes: t, For: role, Until: wingLands, Depth: p => -UcobSteering.SegmentDistance(Vector2.Zero, at, p), Margin: CutsCloser);
            }
        foreach (var (wing, splash) in Wings)
            if (t >= wing - WingLook && t < splash + HitAfterSnapshot)
                foreach (var tank in BothTanks)
                {
                    if (Spot(tank) is { } at) yield return Hazard.Circle(at, SplashClearance, tank, splash);
                    if (wing < P3Timeline.Blackfire) yield return Hazard.Circle(Turned(QuickmarchAfter(tank), state.QuickmarchBahamut.Bearing), SplashClearance, tank, splash);
                }
    }

    private static readonly PartyRole[] BothTanks = [PartyRole.MainTank, PartyRole.OffTank];

    private static readonly (float Wing, float Splash)[] Wings =
    [
        (P3Timeline.Quickmarch + P3Timeline.Qm.TempestWing, P3Timeline.Quickmarch + P3Timeline.Qm.TempestSplash),
        (P3Timeline.Fellruin + P3Timeline.Fr.TempestWing, P3Timeline.Fellruin + P3Timeline.Fr.TempestSplash),
    ];

    private static float OffAxis(float degrees, float axis) => MathF.IEEERemainder(degrees - axis, 180f);

    private static bool InSlice(Vector2 p, float axis)
    {
        var off = MathF.Abs(OffAxis(DegreesOf(p), axis));
        return off < SliceHalfAngle || p.Length() * MathF.Sin((off - SliceHalfAngle) * MathF.PI / 180f) < SliceMargin;
    }

    private Vector2? Desired(PartyRole role, float t)
    {
        if (t < 0f) return Opening(role, t);
        if (t < P3Timeline.Quickmarch) return Waits(role, plan.OpeningTankBearing);
        if (t < P3Timeline.Blackfire) return Quickmarch(role, t, t - P3Timeline.Quickmarch);
        if (t < P3Timeline.Fellruin) return Blackfire(role, t - P3Timeline.Blackfire);
        if (t < P3Timeline.Heavensfall) return Fellruin(role, t, t - P3Timeline.Fellruin);
        if (t < P3Timeline.Tenstrike) return Heavensfall(role, t - P3Timeline.Heavensfall);
        if (t < P3Timeline.GrandOctet) return Tenstrike(role, t - P3Timeline.Tenstrike);
        return GrandOctet(role, t - P3Timeline.GrandOctet);
    }

    private static readonly IReadOnlyDictionary<PartyRole, Vector2> Behind = new Dictionary<PartyRole, Vector2>
    {
        [PartyRole.MainTank] = new(0f, -TankReach),
        [PartyRole.OffTank] = new(3.9f, 0.8f),
        [PartyRole.MeleeDpsA] = new(-3.7f, 2f),
        [PartyRole.MeleeDpsB] = new(3f, 3.1f),
        [PartyRole.RegenHealer] = new(-1.8f, 4.6f),
        [PartyRole.ShieldHealer] = new(1.2f, 4.9f),
        [PartyRole.PhysRangedDps] = new(-0.7f, 5.7f),
        [PartyRole.CasterDps] = new(2.8f, 4.9f),
    };

    private Vector2 Waits(PartyRole role, float north) => Turned(Behind[Playing(role)], north);

    private Vector2 DriftsIn(PartyRole role, float trio, float at, Vector2 from)
        => at < pace.Within(role, trio, DriftsInFrom, DriftsInBy) ? from : Huddle(role);

    private Vector2 Opening(PartyRole role, float t)
    {
        if (t < P3Timeline.SeventhUmbralEra + KnockbackQuiet) return plan.OpeningWait + Huddle(role);
        if (t < P3Timeline.CalamitousBlaze + ComesInAfterBlaze) return Vector2.Normalize(plan.OpeningWait) * RimRadius + Huddle(role);
        return Waits(role, plan.OpeningTankBearing);
    }

    private (int Index, bool Left) SideOf(PartyRole role, IReadOnlyList<PartyRole> left, IReadOnlyList<PartyRole> right)
    {
        for (var i = 0; i < 4; i++)
        {
            if (left[i] == role) return (i, true);
            if (right[i] == role) return (i, false);
        }
        return (0, false);
    }

    private Vector2 Side(PartyRole role, IReadOnlyList<Vector2> spots)
    {
        var (index, left) = SideOf(role, plan.QuickmarchLeft, plan.QuickmarchRight);
        return left ? P3Plan.Mirrored(spots[index]) : spots[index];
    }

    private Vector2 Quickmarch(PartyRole role, float t, float at)
    {
        var north = state.QuickmarchBahamut.Bearing;
        if (at < P3Timeline.AddsShowAfterTrio + LeavesAsBossesShow) return DriftsIn(role, P3Timeline.Quickmarch, at, Waits(role, plan.OpeningTankBearing));
        if (at < P3Timeline.Qm.Dives + P3Timeline.LandsAfterCast + StepsOffTwister) return Turned(Side(role, plan.QuickmarchRim), north);
        if (at < P3Timeline.Qm.Spread + SpreadDone) return Turned(Side(role, plan.QuickmarchStep), north);
        if (at >= P3Timeline.Qm.TempestSplash + Reaction + 1f)
            return at < pace.Within(role, P3Timeline.Quickmarch + QuickmarchSettles, QuickmarchSettlesFrom, QuickmarchSettles) ? Turned(QuickmarchAfter(role), north) : Waits(role, north + plan.QuickmarchTankBearing);
        if (UcobTanks.IsTank(role))
        {
            if (at >= QuickmarchGrabs && Grab(role, Vector2.Zero, GrabReach) is { } grab) return grab;
            return at < P3Timeline.Qm.ShakerMarks + Reaction ? Turned(Side(role, plan.QuickmarchCollapse), north)
                : at < P3Timeline.Qm.Shakers + HitAfterSnapshot ? Turned(plan.TankShakers[role], north) : Turned(QuickmarchAfter(role), north);
        }
        if (at >= P3Timeline.Qm.ShakerMarks + Reaction)
        {
            if (state.QuickmarchShakers.Contains(role) && at < P3Timeline.Qm.Shakers + HitAfterSnapshot)
                return Turned(plan.HealerShakers.TryGetValue(role, out var shaker) ? shaker : plan.DpsShaker, north);
            if (state.QuickmarchStack.Contains(role) && at < P3Timeline.Qm.Shakers + HitAfterSnapshot) return Turned(plan.QuickmarchStack, north) + Huddle(role);
            return Turned(plan.QuickmarchParty, north) + Huddle(role);
        }
        return Turned(Side(role, plan.QuickmarchCollapse), north);
    }

    private const float QuickmarchSettlesFrom = 31f;
    private const float QuickmarchSettles = 37.1f;
    private const float QuickmarchGrabs = 19.9f;

    private Vector2 QuickmarchAfter(PartyRole role)
        => Playing(role) == PartyRole.MainTank ? Polar(plan.QuickmarchTankBearing, TankReach)
            : Playing(role) == PartyRole.OffTank ? plan.QuickmarchOffTank
            : plan.QuickmarchParty + Huddle(role) * 2f;

    private Vector2? Grab(PartyRole role, Vector2 bahamut, float reach, float? ahead = null, float apart = 0f, float left = 0f)
    {
        grabbing.Remove(role);
        if (Holds(role)) return null;
        var holders = Enum.GetValues<PartyRole>().Where(r => !UcobTanks.IsTank(r) && Holds(r) && Seat(r) is not null).ToList();
        if (holders.Count == 0 || Spot(role) is not { } from) return null;
        grabbing.Add(role);
        var other = role == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;
        Vector2 OnTheWay(Vector2 p) => Vector2.Distance(from, p) is var far && far > left * AiManager.RunSpeed ? from + (p - from) / far * left * AiManager.RunSpeed : p;
        float Clearance(Vector2 p) => MathF.Min(Room(role, p), Room(role, OnTheWay(p)));
        Vector2 Beam(PartyRole holder)
        {
            var at = Spot(holder)!.Value;
            var length = Vector2.Distance(at, bahamut);
            if (length < 0.1f) return bahamut;
            var along = ahead is { } a ? MathF.Max(length - a, 0.5f) : MathF.Min(reach, length - 0.5f);
            var toward = (at - bahamut) / length;
            if (apart <= 0f || Clearance(bahamut + toward * along) >= apart) return bahamut + toward * along;
            var roomiest = Enumerable.Range(1, 40).Select(i => i * 0.5f).Where(step => step <= length - GrabAhead).Select(step => bahamut + toward * step)
                .OrderByDescending(p => MathF.Min(Clearance(p), apart)).ThenBy(p => Vector2.Distance(from, p)).FirstOrDefault(bahamut + toward * along);
            return left <= WaitsOutRaven && Clearance(roomiest) < apart && Clearance(from) > Clearance(roomiest) ? from : roomiest;
        }
        if (holders.Count == 1 || Holds(other) || Spot(other) is not { } otherFrom)
            return Beam(holders.OrderBy(h => Vector2.Distance(from, Beam(h))).First());
        var (a0, b0) = (Beam(holders[0]), Beam(holders[1]));
        var straight = Vector2.Distance(from, a0) + Vector2.Distance(otherFrom, b0);
        var crossed = Vector2.Distance(from, b0) + Vector2.Distance(otherFrom, a0);
        if (MathF.Abs(straight - crossed) < 0.5f) return role == PartyRole.MainTank ? a0 : b0;
        return straight < crossed ? a0 : b0;
    }

    private Vector2 KeepsApart(PartyRole role, Vector2 to, float left)
    {
        var reach = MathF.Max(0f, left) * AiManager.RunSpeed;
        if (Spot(role) is not { } here || Vector2.Distance(here, to) <= reach && Room(role, to) >= RavenApart) return to;
        return Enumerable.Range(0, (int)reach + 1).SelectMany(r => Enumerable.Range(0, r == 0 ? 1 : 24).Select(i => here + Polar(i * 15f, r)))
            .OrderByDescending(p => MathF.Round(MathF.Min(Room(role, p), RavenApart), 1)).ThenBy(p => Vector2.Distance(p, to)).First();
    }

    private Vector2 Heading(PartyRole role, Vector2 to)
    {
        headings[role] = to;
        return to;
    }

    private float Room(PartyRole role, Vector2 p)
        => Enum.GetValues<PartyRole>().Where(r => r != role).Select(r => headings.TryGetValue(r, out var to) ? to : Seat(r) is { } other ? Flat(other.Position) : (Vector2?)null).OfType<Vector2>().Select(there => Vector2.Distance(there, p)).DefaultIfEmpty(float.MaxValue).Min();

    private bool Holds(PartyRole role) => Seat(role)?.HasTetherInSlot0(TetherId.TempestWing) == true;

    private const float BlackfireLeaves = 9.6f;
    private const float BlackfireSplits = 13.3f;
    private const float BlackfireComesBack = 24f;
    private const float FinishesCast = 1.25f;
    private const float SlidesOutOfCast = 0.9f;
    private const float ArrivesAhead = 0.3f;
    private const float BlackfireRangedStay = 7f;
    private static readonly Vector2 BlackfireUnderNael = new(0f, -18.8f);
    private static readonly Vector2 BlackfireAside = new(11.5f, -11f);
    private static readonly Vector2 BlackfireStackSpot = new(0f, 8.8f);

    private Vector2 Blackfire(PartyRole role, float at)
    {
        var north = state.BlackfireNael.Bearing;
        if (at < BlackfireLeaves) return DriftsIn(role, P3Timeline.Blackfire, at, Waits(role, state.QuickmarchBahamut.Bearing + plan.QuickmarchTankBearing));
        if (at < BlackfireSplits) return Turned(BlackfireUnderNael, north) + Huddle(role);
        var left = plan.BlackfireLeft.Contains(role);
        var aside = Turned(left ? P3Plan.Mirrored(BlackfireAside) : BlackfireAside, north) + Huddle(role);
        if (at < P3Timeline.Bf.StackMarks + Reaction) return aside;
        var marked = state.BlackfireStack.Contains(role);
        var stack = Turned(BlackfireStackSpot, north) + Huddle(role);
        var leaves = P3Timeline.Bf.Stack - Vector2.Distance(aside, stack) / AiManager.RunSpeed - ArrivesAhead;
        if (Heals(role) && at < (marked ? MathF.Min(P3Timeline.Bf.StackMarks + Reaction + SlidesOutOfCast, leaves) : P3Timeline.Bf.StackMarks + Reaction + FinishesCast)) return aside;
        if (marked) return at >= BlackfireComesBack ? Waits(role, north) : stack;
        var unmarked = (left ? plan.BlackfireLeft : plan.BlackfireRight).Where(r => !state.BlackfireStack.Contains(r)).ToList();
        var near = unmarked.IndexOf(role) == 0;
        var bearing = north + (left ? near ? 315f : 225f : near ? 45f : 135f);
        if (at < P3Timeline.Bf.Hypernovas[1] + Reaction && !Puddled(Polar(bearing, RimRadius))) return Polar(bearing, RimRadius);
        var stays = role is PartyRole.PhysRangedDps or PartyRole.CasterDps ? BlackfireRangedStay : 1f;
        if (at < pace.Within(role, P3Timeline.Blackfire + P3Timeline.Bf.Towers, P3Timeline.Bf.Towers + TowerTaken, P3Timeline.Bf.Towers + TowerTaken + stays))
            return InTower(Polar(bearing, 14f), P3Timeline.Blackfire + P3Timeline.Bf.Towers + TowerTaken);
        return Waits(role, north);
    }

    private bool Heals(PartyRole role) => role is PartyRole.RegenHealer or PartyRole.ShieldHealer || role == state.ThirdHealer;

    private const float TowerReach = 2.2f;
    private const float TowerTaken = P3Timeline.TowerLandsAfterCast + HitAfterSnapshot;

    private bool Puddled(Vector2 spot) => puddles.Any(b => b.Until > Now() && Vector2.Distance(spot, b.Spot) < b.Clearance);

    private Vector2 InTower(Vector2 tower, float lands)
    {
        bool Burns(Vector2 p) => puddles.Any(b => b.From < lands && b.Until > Now() && Vector2.Distance(p, b.Spot) < b.Clearance);
        if (!Burns(tower)) return tower;
        for (var i = 0; i < 16; i++)
            if (tower + Polar(22.5f * i, TowerReach) is var spot && !Burns(spot)) return spot;
        return tower;
    }

    private const float FellruinRegroups = 24.3f;
    private const float FellruinRangedStay = 24.9f;
    private const float FellruinRegroupTakes = 1f;
    private const float FellruinGrabUntil = 18.9f;
    private const float FellruinTankOut = 2.6f;
    private const float FellruinPartyIn = 6.4f;
    private static readonly IReadOnlyDictionary<PartyRole, Vector2> MeteorSpread = new Dictionary<PartyRole, Vector2>
    {
        [PartyRole.MainTank] = new(-5.2f, -12.5f),
        [PartyRole.OffTank] = new(5.6f, -10f),
        [PartyRole.MeleeDpsA] = new(-7f, -2f),
        [PartyRole.MeleeDpsB] = new(7f, -2f),
        [PartyRole.RegenHealer] = new(-4.5f, 6f),
        [PartyRole.ShieldHealer] = new(4.5f, 6f),
        [PartyRole.PhysRangedDps] = new(-10.5f, 9.5f),
        [PartyRole.CasterDps] = new(10.5f, 9.5f),
    };

    private Vector2 MeteorSpot(PartyRole role)
    {
        var bahamut = state.FellruinBahamut.Bearing;
        var party = PartyLinkBearing();
        var side = MathF.Sign(Wrapped(party - bahamut));
        if (UcobTanks.IsTank(role))
            return Turned(plan.FellruinLinkIsNaels && MathF.Abs(Wrapped(TankLinkBearing(role) - bahamut)) > 60f ? new Vector2(-8f * side, -7.5f) : MeteorSpread[Playing(role)], bahamut);
        if (!plan.FellruinLinkIsNaels || role is not (PartyRole.MeleeDpsA or PartyRole.MeleeDpsB)) return Turned(MeteorSpread[role], party + 180f);
        return Turned(role == PartyRole.MeleeDpsA ? new Vector2(-side, 0.3f) : new Vector2(4.5f * side, -3.5f), party + 180f);
    }

    private Vector2 AfterFellruin(PartyRole role)
    {
        var bahamut = state.FellruinBahamut;
        return Playing(role) == PartyRole.MainTank ? Polar(bahamut.Bearing, bahamut.Radius + FellruinTankOut)
            : Playing(role) == PartyRole.OffTank ? Turned(new Vector2(5.5f, -9.5f), bahamut.Bearing)
            : Turned(Behind[role] with { Y = Behind[role].Y - FellruinPartyIn }, bahamut.Bearing);
    }

    private Vector2 Fellruin(PartyRole role, float t, float at)
    {
        var bahamut = state.FellruinBahamut;
        var party = PartyLinkBearing();
        if (at < P3Timeline.Fr.Quote + Reaction) return DriftsIn(role, P3Timeline.Fellruin, at, Waits(role, state.BlackfireNael.Bearing));
        var spreadFirst = state.FellruinQuote.SpreadFirst;
        var tank = UcobTanks.IsTank(role);
        var first = P3Timeline.Fr.FirstMove + HitAfterSnapshot;
        var second = P3Timeline.Fr.SecondMove + HitAfterSnapshot;
        if (at < second)
        {
            var spread = spreadFirst == at < first;
            if (tank && at >= first && Grab(role, bahamut.Spot, 0f, spread ? GrabAheadSpread : GrabAhead, spread ? RavenApart : 0f, P3Timeline.Fr.SecondMove - at) is { } grab) return Heading(role, grab);
            if (spread) return tank && at >= first ? Heading(role, KeepsApart(role, Turned(plan.FellruinSpread[role], party + 180f), P3Timeline.Fr.SecondMove - at)) : Turned(plan.FellruinSpread[role], party + 180f);
            return UnderNael(role, bahamut.Spot);
        }
        if (at < P3Timeline.Fr.TempestSplash + HitAfterSnapshot)
        {
            if (tank)
            {
                if (at < FellruinGrabUntil && Grab(role, bahamut.Spot, 0f, GrabAhead) is { } grab) return grab;
                return Link(TankLinkBearing(role));
            }
            return Link(party) + Polar(60f * (int)role, LinkRadius);
        }
        var stays = role is PartyRole.PhysRangedDps or PartyRole.CasterDps ? FellruinRangedStay : FellruinRegroups;
        return at < pace.Within(role, P3Timeline.Fellruin + FellruinRegroups, stays, stays + FellruinRegroupTakes) ? MeteorSpot(role) : AfterFellruin(role);
    }

    private Vector2 NaelAt() => Boss(BNpcBaseId.NaelDeusDarnus) is { } nael ? Flat(nael.Position) : state.FellruinNael.Spot;

    private Vector2 UnderNael(PartyRole role, Vector2 bahamut)
    {
        var nael = NaelAt();
        var inward = nael.LengthSquared() > 1f ? -Vector2.Normalize(nael) : Vector2.UnitY;
        var ahead = Vector2.Normalize(bahamut - nael);
        return nael + (UcobTanks.IsTank(role) ? ahead * InReach : inward * 1f) + Huddle(role) * InSpacing;
    }

    private float PartyLinkBearing() => plan.FellruinLinkIsNaels ? state.FellruinNael.Bearing : state.FellruinBahamut.Bearing + 180f;

    private float TankLinkBearing(PartyRole tank) => PartyLinkBearing() + (tank == PartyRole.MainTank ? 120f : -120f);

    private Vector2 Link(float bearing) => plan.Links.MinBy(link => MathF.Abs(Wrapped(DegreesOf(link) - bearing)));

    private const float HeavensfallStepDegrees = 16f;
    private const float HeavensfallToTower = 15.45f;
    private const float HeavensfallWaitRadius = 8.8f;
    private const float HeavensfallTowerRadius = 20.4f;
    private const float HeavensfallCentre = 31.9f;
    private static readonly float[] DivesAcrossNael = [10f, 80f, 98f, 171f];
    private static readonly float[] AfterDives = [26f, 65f, 110f, 157f];
    private static readonly float[] StayRight = [35f, 57f, 80f, 102f];
    private static readonly float[] StayLeft = [80f, 102f, 125f, 147f];
    private static readonly (float At, float Radius)[] SpiralIn = [(22.5f, 18f), (24.6f, 17f), (26f, 15.5f), (27.8f, 13.5f), (28.8f, 10.5f), (29.6f, 8f), (30.5f, 7f)];

    private float HeavensfallDive(PartyRole role)
    {
        var (index, left) = SideOf(role, plan.HeavensfallLeft, plan.HeavensfallRight);
        var middle = state.HeavensfallMiddle;
        var nael = state.HeavensfallNael.Bearing;
        var side = left ? -1f : 1f;
        var naelSide = MathF.Round(Wrapped(nael - middle) / 45f);
        if (plan.HeavensfallSidesStay && naelSide != 0f)
            return middle + side * (naelSide == side ? StayRight : StayLeft)[index];
        return index is 0 or 3 ? nael + side * DivesAcrossNael[index] : middle + side * DivesAcrossNael[index];
    }

    private Vector2 Heavensfall(PartyRole role, float at)
    {
        if (at < P3Timeline.Hf.DiveMarks + Reaction) return DriftsIn(role, P3Timeline.Heavensfall, at, AfterFellruin(role));
        var dodge = HeavensfallDive(role);
        if (at < P3Timeline.Hf.Dives + P3Timeline.LandsAfterCast + StepsOffTwister) return Polar(dodge, RimRadius);
        var (index, left) = SideOf(role, plan.HeavensfallLeft, plan.HeavensfallRight);
        var side = left ? -1f : 1f;
        if (at < HeavensfallToTower)
        {
            var turn = Wrapped(state.HeavensfallNael.Bearing + side * AfterDives[index] - dodge);
            var step = MathF.Abs(turn) < 1f ? side : MathF.Sign(turn);
            return Polar(dodge + step * HeavensfallStepDegrees, RimRadius);
        }
        var tower = state.HeavensfallTowers[left ? 7 - index : index].Bearing;
        if (at < P3Timeline.Hf.Heavensfall) return Polar(tower, HeavensfallWaitRadius);
        if (at < P3Timeline.Hf.Towers + TowerTaken) return Polar(tower, HeavensfallTowerRadius);
        if (at >= HeavensfallCentre)
            return at < P3Timeline.Hf.Gigaflare + P3Timeline.GigaflareLandsAfterCast ? Huddle(role) : Waits(role, plan.HeavensfallTankBearing ?? state.HeavensfallMiddle);
        var radius = SpiralRadius(at);
        if (at < P3Timeline.Hf.Bursts[0] + Reaction) return Polar(tower, radius);
        var axis = state.HeavensfallBurst(0);
        var off = OffAxis(tower, axis);
        var landed = at >= P3Timeline.Hf.Bursts[0] + P3Timeline.Hf.BurstLandsAfterCast - HitAfterSnapshot + 0.05f;
        var clear = SliceHalfAngle + 6f;
        var beside = landed ? 0f : MathF.Abs(off) < clear ? (off < 0f ? -clear : clear) : Math.Clamp(off, -clear, clear);
        return Polar(tower - off + beside, radius + 1.2f * (index % 2));
    }

    private const float TenstrikeSpreadsOut = 4.5f;
    private const float SlotTurn = 37f;
    private const float SlotRadius = 14.5f;
    private const float WallRadius = 19.8f;
    private const float OrbContact = 1.5f;
    private const float LeavesAfterHatch = 0.35f;
    private const float CoversFrom = 16.6f;
    private const float SecondHatchDone = 18.7f;

    private void PlanHatches()
    {
        var hatchers = state.TenstrikeHatches;
        Vector2 Home(PartyRole role) => plan.TenstrikeSpread[role];
        float Walk(PartyRole role, Vector2 to) => Vector2.Distance(Home(role), to);
        var best = UcobP3Rolls.Orders.MinBy(order => Enumerable.Range(0, 3).Sum(i => Walk(hatchers[i], plan.Links[order[i]])))!;
        for (var i = 0; i < 3; i++) hatchLinks[hatchers[i]] = best[i];
        var others = plan.Clockwise.Where(r => !hatchers.Contains(r)).OrderBy(r => state.IsDps(r) ? 0 : state.IsHealer(r) ? 1 : 2).ToList();
        var covers = others.Take(3).ToList();
        var cover = UcobP3Rolls.Orders.MinBy(order => Enumerable.Range(0, 3).Sum(i => Walk(covers[i], Slot(order[i], 1f))))!;
        for (var i = 0; i < 3; i++) coverLinks[covers[i]] = cover[i];
        var idle = others.Skip(3).ToList();
        var free = UcobP3Rolls.Orders.MinBy(order => Enumerable.Range(0, 2).Sum(i => Walk(idle[i], Slot(order[i], -1f))))!;
        for (var i = 0; i < 2; i++) idleLinks[idle[i]] = free[i];
    }

    private static float FirstHatch(Vector2 link) => P3Timeline.Ts.Generates[0] + UcobOrbs.LeavesAfterCast + (link.Length() - OrbContact) / UcobField.OrbSpeed;

    private Vector2 Slot(int link, float turn) => Polar(DegreesOf(plan.Links[link]) + turn * SlotTurn, SlotRadius);

    private Vector2 Tenstrike(PartyRole role, float at)
    {
        if (at < TenstrikeSpreadsOut) return Waits(role, plan.HeavensfallTankBearing ?? state.HeavensfallMiddle);
        if (at < P3Timeline.Ts.GenerateMarks[0] + Reaction) return plan.TenstrikeSpread[role];
        if (at < SecondHatchDone)
        {
            if (hatchLinks.TryGetValue(role, out var hatch))
                return at < FirstHatch(plan.Links[hatch]) + LeavesAfterHatch ? plan.Links[hatch] : Vector2.Normalize(plan.Links[hatch]) * WallRadius;
            if (coverLinks.TryGetValue(role, out var cover)) return at < CoversFrom ? Slot(cover, 1f) : plan.Links[cover];
            return Slot(idleLinks[role], -1f);
        }
        if (at < P3Timeline.Ts.ShakerMarks[0] + Reaction) return plan.FirstShakersWait * 0.7f + Huddle(role) * 2f;
        for (var set = 0; set < 2; set++)
        {
            if (at >= (set == 0 ? P3Timeline.Ts.ShakerMarks[1] + Reaction : P3Timeline.Ts.Shakers[1] + HitAfterSnapshot)) continue;
            var marked = plan.Clockwise.Where(state.TenstrikeShakers(set).Contains).ToList();
            var slot = marked.IndexOf(role);
            if (slot >= 0) return (set == 0 ? plan.FirstShakers : plan.SecondShakers)[slot];
            return (set == 0 ? plan.FirstShakersWait : plan.SecondShakersWait) + Huddle(role) * 2f;
        }
        return Waits(role, LastTankBearing);
    }

    private const float LimitBreakAfterTowers = 1.1f;
    private const float OctetLeaves = 12.9f;
    private const float OctetTurnsIn = 29f;
    private const float OctetLead = 1f;
    private const float OctetToCentre = 31.6f;
    private const float OctetInwardTurn = 70f;
    private const float OctetInwardRadius = 12f;
    private const float OctetBaitGoes = 34.5f;
    private const float OctetSteps = 42.95f;
    private const float BaitTurn = -36f;
    private const float StepOutRadius = 18.2f;
    private const float StepStackRadius = 4.8f;
    private const float OctetRim = 19.5f;
    private static readonly (float At, float Turn)[] OctetRun = [(16.4f, 180f), (19.5f, 212f), (23f, 280f), (25f, 304f), (26.5f, 324f), (28f, 350f), (29f, 370f), (30f, 380f)];

    private float OctetTurn(float at)
    {
        var start = MathF.Abs(Wrapped(state.OctetNael.Bearing - state.OctetBahamut.Bearing)) > 170f ? 225f : 180f;
        if (at <= OctetRun[0].At) return start;
        for (var i = 1; i < OctetRun.Length; i++)
            if (at < OctetRun[i].At)
            {
                var share = (at - OctetRun[i - 1].At) / (OctetRun[i].At - OctetRun[i - 1].At);
                return MathF.Max(start, OctetRun[i - 1].Turn + share * (OctetRun[i].Turn - OctetRun[i - 1].Turn));
            }
        return OctetRun[^1].Turn;
    }

    private Vector2 GrandOctet(PartyRole role, float at)
    {
        if (at < OctetLeaves) return DriftsIn(role, P3Timeline.GrandOctet, at, Waits(role, LastTankBearing));
        if (at < OctetTurnsIn)
            return Polar(state.OctetBahamut.Bearing + state.OctetDirection * OctetTurn(at + OctetLead), OctetRim) + Huddle(role);
        if (at < OctetToCentre)
            return Polar(state.OctetBahamut.Bearing + state.OctetDirection * OctetInwardTurn, OctetInwardRadius) + Huddle(role);
        var gone = P3Timeline.Go.TwistingDive + P3Timeline.LandsAfterCast + TwistersGone;
        if (at >= gone) return Waits(role, LastTankBearing);
        var bait = state.OctetTwistingMark;
        var baitSpot = Polar(state.OctetTwintania.Bearing + BaitTurn, OctetRim);
        if (role == bait && at >= OctetBaitGoes && at < P3Timeline.Go.TwistingMark + 0.2f) return baitSpot;
        if (at < P3Timeline.Go.StackMarks + Reaction) return Huddle(role);
        var stack = state.OctetStack;
        if (stack.Contains(role)) return at < OctetSteps ? Huddle(role) : Polar(45f * StackSlot(role) + 22.5f, StepStackRadius);
        var tower = OctetTower(role, stack, bait, baitSpot);
        return at < OctetSteps ? tower : Vector2.Normalize(tower) * StepOutRadius;
    }

    private int StackSlot(PartyRole role) => 2 * plan.Clockwise.Where(state.OctetStack.Contains).ToList().IndexOf(role);

    private Vector2 OctetTower(PartyRole role, IReadOnlyList<PartyRole> stack, PartyRole bait, Vector2 baitSpot)
    {
        var towers = state.OctetTowers.OrderBy(tower => (DegreesOf(tower) + 360f) % 360f).ToList();
        var soakers = plan.Clockwise.Where(r => !stack.Contains(r)).ToList();
        if (soakers.Contains(bait))
        {
            var nearest = towers.MinBy(tower => Vector2.Distance(tower, baitSpot));
            if (role == bait) return nearest;
            towers.Remove(nearest);
            soakers.Remove(bait);
        }
        return towers[soakers.IndexOf(role)];
    }
}

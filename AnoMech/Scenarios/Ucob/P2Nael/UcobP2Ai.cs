using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P2Nael;

public sealed class UcobP2Ai(P2Plan plan) : IScenarioAi<UcobP2State>, IUcobStrat
{
    public string Name => plan.Name;
    public string Group => plan.Region;
    public PartyRole? ThirdHealerSeat => plan.ThirdHealerSeat;
    public IReadOnlyList<TankWay> Tanks => plan.Tanks;

    private const float Reaction = 0.6f;
    private const float PickUp = 1.5f;
    private const float InReach = 3.7f;
    private const float TankBehind = 2f;
    private const float OutReach = 12.5f;
    private const float OutKept = 11.5f;
    private const float ChariotSlack = 2f;
    private const float OutTurnStep = MathF.PI / 12f;
    private const float WingsTurn = MathF.PI / 2f;
    private const float WingsReach = 4.2f;
    private const float WingsClearance = 5.5f;
    private const float EdgeWait = 0.5f;
    private const float SplashLook = 1f;
    private const float CarrierWatch = 2f;
    private const float LimitBreakTrusted = 1f;
    private const float WingsTurnMargin = 1f;
    private const float WingsSetLinger = 1.5f;
    private const float EarReach = 5f;
    private const float HolderEarReach = 3.2f;
    private const float BurstSlack = 0.5f;
    private const float HolderEarSpread = 0.21f;
    private const float BesideHolderEarReach = 5.4f;
    private const float DynamoSafe = 5.5f;
    private const float EarSpread = 0.96f;
    private const float SplashClearance = 6.5f;
    private const float SplashMisses = 5.6f;
    private const float DynamoMisses = 5.5f;
    private const float SplashWatch = 1f;
    private const float FireOutReach = 8f;
    private const float FireClearance = 5.5f;
    private const float HolderSitsOut = 3f;
    private const float CleanseStay = 0.5f;
    private const float CleanseWorksAfterLanding = P2Timeline.CleanseAfterLanding + P2Timeline.CleanseWorksAfterShowing;
    private const float OthersCleanseClearance = 2.5f;
    private const float DoomAfterSplash = 3f;
    private const float EarSlack = 1f;
    private const float PuddleExit = 1f;
    private const float NaelHomeSlack = 1f;
    private const float NaelAwaited = 2f;
    private const float NaelStill = 0.1f;
    private const float MeteorClearance = 4.8f;
    private const float MakesRoomFor = 1.5f;
    private const float BeamShiftEarly = 1f;
    private const float BeamStandsOff = 11f;
    private const float BeamFit = 2.5f;
    private const float BeamReachSlack = 0.5f;
    private const float BeamShiftMax = 12f;
    private const float RavenSpacing = 4.2f;
    private static readonly float[] RavenSqueeze = [1f, 0.9f, 0.8f, 0.7f, 0.65f];
    private const float LimitBreakBeforeBands = 3f;
    private const float LimitBreakRetry = 0.2f;
    private const float LimitBreakAfterFirstWave = 3.3f;
    private static readonly float[] BeamBaitRadii = [5f, 6f, 7f, 8f, 9f, 10f, 11f, 12f, 13f, 14f, 16f, 19f];
    private const float BeamBaitMin = 5f;
    private const int Cornered = 10;
    private const float ExitSlack = 2f;
    private const float MeteorSpacing = 5.5f;
    private const float MeteorDrift = 1f;
    private const float CleanseClearance = 2.5f;
    private const float CleanseSnap = 3f;
    private const float PuddleClearance = 6.5f;
    private const float PuddleBurnsAfterCast = P2Timeline.HypernovaPuddleShows + P2Timeline.HypernovaPuddleBurns;
    private const float PuddleGoneAfterCast = P2Timeline.HypernovaPuddleShows + P2Timeline.HypernovaPuddleLasts;
    private const float PuddleSeenEarly = 1f;
    private const float BandHalfWidth = 10f;
    private const float BandClearance = 11.5f;
    private const float BandMisses = 10.4f;
    private const float BandLength = 48f;
    private const float DiveClearance = 6.5f;
    private const float DiveLingers = 0.2f;
    private const float HeadingHome = 0.9f;
    private const float StackAllowance = 1.5f;
    private const float SlotAllowance = 1f;
    private const float BaitRadius = 19f;
    private static readonly float[] BaitRadii = [BaitRadius, 16f];
    private const float ArenaReach = 19.5f;
    private const float Lookahead = 1.2f;
    private const float DropAside = 0.37f;
    private const float LockHold = 0.15f;
    private const float KnockbackQuiet = 1f;
    private const float KnockbackEarly = 0.3f;
    private const float HitAfterSnapshot = 0.3f;
    private const float MarkPreference = 0.5f;
    private const float TravelSlack = 0.6f;
    private const float WingsLandsSlack = 0.2f;
    private const float BurstsMoveAfterLanding = 0.1f;
    private const float RegroupAfterDive = 0.3f;
    private const float QuoteDone = 0.3f;
    private const float FireDone = 0.3f;
    private const float SlowestReader = 1.8f;
    private const float SlowestToSettle = 1.2f;
    private const float Tight = 0.5f;
    private const float Close = 0.9f;
    private const float Loose = 2.4f;
    private const float LeavesAt = P2Timeline.Push;

    private SimWorld world = null!;
    private UcobP2State state = null!;
    private AiManager ai = null!;
    private UcobSteering steering = null!;
    private UcobPace pace = null!;
    private readonly Dictionary<(int Set, int Index), Vector2> wingsSpots = [];
    private readonly int[] wingsTurns = new int[3];
    private readonly Vector2[] wingsPivots = new Vector2[3];
    private readonly bool[] routeOut = new bool[3];
    private readonly Vector2?[] baits = new Vector2?[3];
    private readonly Vector2?[] drops = new Vector2?[3];
    private readonly Vector2?[] lockedOn = new Vector2?[3];
    private readonly List<(Vector2 Spot, float Cast)> novas = [];
    private readonly Dictionary<(int Chain, PartyRole Role), Vector2> ears = [];
    private readonly Dictionary<(int Fire, PartyRole Role), Vector2> fireOut = [];
    private readonly Dictionary<float, Vector2> ravenFrom = [];
    private Vector2 naelSeen;
    private float naelSeenAt;
    private float? naelAwaitedSince;
    private readonly Dictionary<(int Chain, PartyRole Role), Vector2> earsOut = [];
    private readonly Dictionary<PartyRole, bool> cutOff = [];
    private readonly Dictionary<(int Wave, PartyRole Role), Vector2> gaps = [];

    public void Run(UcobP2State stateParam, SimWorld worldParam)
    {
        state = stateParam;
        world = worldParam;
        ai = new AiManager(world);
        pace = new UcobPace(state.Rolls.Get(UcobP2Rolls.BotSeed));
        wingsSpots.Clear();
        Array.Clear(wingsTurns);
        Array.Clear(routeOut);
        Array.Clear(baits);
        Array.Clear(drops);
        Array.Clear(lockedOn);
        novas.Clear();
        ears.Clear();
        fireOut.Clear();
        ravenFrom.Clear();
        naelSeenAt = float.MinValue;
        naelAwaitedSince = null;
        earsOut.Clear();
        cutOff.Clear();
        gaps.Clear();

        PlanWatches();
        PlanProvokes();
        if (plan.LimitBreakForLastWave) At(P2Timeline.Cauterizes[0] + LimitBreakAfterFirstWave, LimitBreak);
        steering = new UcobSteering(world, state.Origin, ArenaReach, (role, t) => Loosely(role, t, DesiredNow(role, t)), Hazards)
        {
            LeavesBy = (role, t, _) => LeavesBy(role, t, Desired(role, t)),
            Forbidden = CleanseNotMine,
            Frozen = t => t >= P2Timeline.Heavensfall - KnockbackEarly && t < P2Timeline.Heavensfall + KnockbackQuiet,
            Until = MathF.Min(LeavesAt, state.EndsAt),
        };
        steering.Start(inPlace: state.Start != P2Start.Heavensfall);
    }

    private float Now() => world.Events.Elapsed + state.Origin;

    private float Offset(float fightTime) => state.At(fightTime) - world.Events.Elapsed;

    private void At(float fightTime, Action action)
    {
        if (state.Plays(fightTime)) world.Events.Add(Offset(fightTime), action);
    }

    private void PlanWatches()
    {
        for (var s = 0; s < P2Timeline.Wings.Length; s++)
        {
            var set = s;
            for (var k = 0; k < P2Timeline.Wings[s].Length; k++)
            {
                var index = k;
                var cast = P2Timeline.Wings[s][k];
                At(cast + Reaction, () => TurnFromWings(set, index));
            }
            At(state.Moves[2 * s + 1].At, () => routeOut[set] = state.Quotes[set].Second == NaelMove.IronChariot);
        }
        for (var n = 0; n < P2Timeline.ChainLightnings.Length; n++)
        {
            var chain = n;
            At(P2Timeline.ChainLightnings[n] + P2Timeline.ThunderstruckAfterChain + Reaction, () => PlaceEars(chain));
        }
        for (var w = 0; w < P2Timeline.DivebombMarks.Length; w++)
        {
            var wave = w;
            At(P2Timeline.DivebombMarks[w] + Reaction, () => ChooseBait(wave));
            At(P2Timeline.Cauterizes[w], () => lockedOn[wave] = Seat(Marks()[wave]) is { } mark ? Flat(mark.Position) : baits[wave]);
            At(P2Timeline.Cauterizes[w] + Reaction, () =>
            {
                for (var later = wave + 1; later < P2Timeline.DivebombMarks.Length; later++)
                    if (baits[later] is { } bait && OtherBandsCover(later, bait)) ChooseBait(later);
            });
        }
        for (var i = 0; i < P2Timeline.Hypernovas.Length; i++)
        {
            var cast = P2Timeline.Hypernovas[i];
            var wave = i / 2;
            At(cast, () =>
            {
                if (Seat(Marks()[wave]) is { } mark) novas.Add((Flat(mark.Position), cast));
            });
        }
    }

    private void PlanProvokes()
    {
        foreach (var swap in P2Timeline.Ravensbeaks.Select(beak => beak + P2Timeline.RavensbeakLandsAfterCastPlusSwap).Prepend(P2Timeline.Tanks[1].From))
            if (state.Plays(swap) && state.HolderAt(swap + 0.01f) != state.HolderAt(swap - 0.01f))
                ai.UseAction(Offset(swap), state.HolderAt(swap + 0.01f), JobActions.Provoke, Nael);
    }

    private void LimitBreak()
    {
        var holder = state.HolderAt(Now());
        var free = holder == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;
        var (tank, other) = Marks().Take(2).Contains(free) || Seat(free) is null ? (holder, free) : (free, holder);
        var latest = P2Timeline.Cauterizes[^1] + P2Timeline.CauterizeLandsAfterCast - LimitBreakBeforeBands;
        if (Seat(tank) is { } member && Vector2.Distance(Flat(member.Position), plan.DiveStack) > StackAllowance && Now() < latest)
        {
            At(Now() + LimitBreakRetry, LimitBreak);
            return;
        }
        TankLimitBreak.Press(world, tank, other);
    }

    private Vector2 DesiredNow(PartyRole role, float t)
    {
        if (t > naelSeenAt) WatchNael(t);
        return Desired(role, t);
    }

    private void WatchNael(float t)
    {
        var at = NaelAt();
        if (BringNaelBack(state.HolderAt(t), t) is null) naelAwaitedSince = null;
        else if (naelAwaitedSince is null || Vector2.Distance(at, naelSeen) > NaelStill) naelAwaitedSince = t;
        naelSeen = at;
        naelSeenAt = t;
    }

    private Vector2 Desired(PartyRole role, float t)
    {
        if (t < P2Timeline.DalamudDive + RegroupAfterDive) return Transition(role, t);
        if (MarkDuty(role, t) is { } mark) return mark;
        if (DoomDuty(role, t) is { } doom) return doom;
        if (ThunderDuty(role, t) is { } ear) return ear;
        if (DivebombStance(role, t) is { } dive) return dive;
        if (QuoteStance(role, t) is { } quote) return quote;
        if (BringNaelBack(role, t) is { } pull) return pull;
        if (FireDuty(role, t) is { } fire) return fire;
        if (role == state.HolderAt(t) && !InFireStack(t) && !EarsOut(t)) return NaelAt() - PartySide() * TankBehind;
        return Anchor(t);
    }

    private static readonly IReadOnlyDictionary<PartyRole, Vector2> Places = new Dictionary<PartyRole, Vector2>
    {
        [PartyRole.MainTank] = new(0.1f, -0.6f),
        [PartyRole.OffTank] = new(0.9f, -0.3f),
        [PartyRole.MeleeDpsA] = new(-0.9f, -0.3f),
        [PartyRole.MeleeDpsB] = new(0.6f, 0.5f),
        [PartyRole.RegenHealer] = new(-0.5f, 0.6f),
        [PartyRole.ShieldHealer] = new(0.2f, 1f),
        [PartyRole.PhysRangedDps] = new(-0.8f, 1.3f),
        [PartyRole.CasterDps] = new(0.9f, 1.3f),
    };

    private Vector2 Loosely(PartyRole role, float t, Vector2 want)
    {
        if (t < P2Timeline.DalamudDive + RegroupAfterDive || !Together(role, t, want)) return want;
        var side = PartySide();
        var place = Places[role] * MathF.Min(Looseness(role, t), Looseness(role, t - pace.Within(role, float.MinValue, 0f, SlowestToSettle)));
        return Within(want + new Vector2(-side.Y, side.X) * place.X + side * place.Y);
    }

    private bool Together(PartyRole role, float t, Vector2 want)
        => want == Anchor(t) || want == plan.DiveStack || (QuoteStance(role, t) == want && NextMove(role, t) != NaelMove.RavenDive);

    private float Looseness(PartyRole role, float t)
    {
        if (DivebombWindow(t) || InWingsSet(t) || Enumerable.Range(0, P2Timeline.Fireballs.Length).Any(f => FireWindow(f, t))
            || P2Timeline.ChainLightnings.Any(chain => t >= chain && t < chain + P2Timeline.SplashAfterChain + QuoteDone)) return Tight;
        return QuoteStance(role, t) is null ? Loose : Close;
    }

    private Vector2 Transition(PartyRole role, float t)
    {
        if (t < P2Timeline.Heavensfall + KnockbackQuiet) return UcobTanks.IsTank(role) && !CutOff(role, t) ? plan.TanksKnockbackStack : plan.KnockbackStack;
        var wave = t < P2Timeline.ThermionicBursts[0] + P2Timeline.BurstLandsAfterCast + BurstsMoveAfterLanding ? 0 : 1;
        var spots = wave == 0 ? plan.FirstBursts : plan.SecondBursts;
        return cutOff.GetValueOrDefault(role) ? NearestGap(role, t, wave, spots) : spots[role];
    }

    private bool CutOff(PartyRole role, float t)
    {
        if (!cutOff.TryGetValue(role, out var late))
            cutOff[role] = late = plan.TanksKnockbackStack != plan.KnockbackStack && Seat(role) is { } member
                && Vector2.Distance(Flat(world.Party.StratPosition(member)), plan.TanksKnockbackStack) > (P2Timeline.Heavensfall - KnockbackEarly - t) * AiManager.RunSpeed;
        return late;
    }

    private Vector2 NearestGap(PartyRole role, float t, int wave, IReadOnlyDictionary<PartyRole, Vector2> spots)
    {
        if (gaps.TryGetValue((wave, role), out var gap)) return gap;
        if (Seat(role) is not { } member) return spots[role];
        var reach = (P2Timeline.ThermionicBursts[wave] + P2Timeline.BurstLandsAfterCast - BurstSlack - t) * AiManager.RunSpeed;
        var taken = spots.Where(s => s.Key != role).Select(s => s.Value).Concat(gaps.Where(g => g.Key.Wave == wave).Select(g => g.Value)).ToList();
        return gaps[(wave, role)] = Enumerable.Range(0, 8).SelectMany(i => new[] { 8f, 18.5f }.Select(r => UcobSpots.Polar(i * 45f + (wave == 0 ? 22.5f : 0f), r)))
            .Where(c => taken.All(o => Vector2.Distance(c, o) >= MeteorClearance)).Prepend(spots[role])
            .Where(c => Vector2.Distance(Flat(world.Party.StratPosition(member)), c) <= reach).DefaultIfEmpty(spots[role]).MinBy(c => Vector2.Distance(c, spots[role]));
    }

    private Vector2 NaelAt()
    {
        if (Nael() is { } nael && Now() >= state.Origin + PickUp) return Flat(nael.Position);
        return plan.NaelHeldAt(Now());
    }

    private Vector2 PartySide() => plan.PartySideAt(Now());

    private Vector2 InSpot() => NaelAt() + PartySide() * InReach;

    private Vector2 InSpotToBe() => naelAwaitedSince is { } since && naelSeenAt - since <= NaelAwaited ? plan.NaelHeldAt(Now()) + PartySide() * InReach : InSpot();

    private bool EarsOut(float t) => ears.Keys.Any(k => t < P2Timeline.ChainLightnings[k.Chain] + P2Timeline.SplashAfterChain + QuoteDone);

    private Vector2 Anchor(float t)
    {
        for (var s = 0; s < P2Timeline.Wings.Length; s++)
        {
            var from = state.Moves[2 * s + 1].At + QuoteDone;
            var until = P2Timeline.Wings[s][^1] + P2Timeline.WingsLandsAfterCast + WingsSetLinger;
            if (t < from || t >= until) continue;
            var seen = P2Timeline.Wings[s].Count(c => t >= c + Reaction);
            if (plan.Wings == WingsDrops.Waymarks)
            {
                var route = routeOut[s] ? plan.WingsRouteOut : plan.WingsRouteIn;
                return route[Math.Min(seen, route.Count - 1)];
            }
            return WingsAnchor(s);
        }
        return InSpotToBe();
    }

    private Vector2 WingsAnchor(int set)
    {
        var turns = wingsTurns[set];
        if (turns == 0) return InSpot();
        var side = PartySide();
        var bearing = MathF.Atan2(side.X, -side.Y) + turns * WingsTurn;
        return wingsPivots[set] + UcobSpots.Bearing(bearing) * WingsReach;
    }

    private Vector2? WingsShown() => world.Children.OfType<SimEnemy>()
        .Where(e => e.IsCasting && e.CastActionId == ActionId.WingsOfSalvation && e.CastTargetLocation is not null).Select(e => (Vector2?)Flat(e.CastTargetLocation!.Value)).FirstOrDefault();

    private void TurnFromWings(int set, int index)
    {
        if (WingsShown() is { } shown) wingsSpots[(set, index)] = shown;
        if (plan.Wings != WingsDrops.Clockwise || !wingsSpots.TryGetValue((set, index), out var spot)) return;
        if (Vector2.Distance(spot, WingsAnchor(set)) >= WingsClearance + WingsTurnMargin) return;
        wingsTurns[set]++;
        wingsPivots[set] = NaelAt();
    }

    private bool InFireStack(float t)
    {
        for (var i = 0; i < P2Timeline.Fireballs.Length; i++)
            if (i != 1 && t >= P2Timeline.Fireballs[i] - P2Timeline.TetherBeforeFireball + Reaction && t < P2Timeline.Fireballs[i] + FireDone)
                return true;
        return false;
    }

    private static bool FireWindow(int fire, float t)
        => t >= P2Timeline.Fireballs[fire] - P2Timeline.TetherBeforeFireball + Reaction && t < P2Timeline.Fireballs[fire] + FireDone;

    private bool IcyBeforeFire(PartyRole role, float t, float strikes)
        => world.Party.Get(role) is { } member
            && Enumerable.Range(0, P2Timeline.Fireballs.Length).Any(f => f != UcobP2State.AloneFire && FireWindow(f, t) && P2Timeline.Fireballs[f] < strikes
                && (member.ShowsStatus(StatusId.Icebitten) || role == state.FireTarget(f) && t < P2Timeline.Fireballs[f] + HitAfterSnapshot));

    private bool SitsOutFire(PartyRole role, int fire)
        => fire == UcobP2State.AloneFire ? role == state.FireTarget(fire)
            : role != state.FireTarget(fire) && world.Party.Get(role) is { } member && member.ShowsStatus(StatusId.Firescorched);

    private Vector2? FireDuty(PartyRole role, float t)
    {
        for (var fire = 0; fire < P2Timeline.Fireballs.Length; fire++)
        {
            if (!FireWindow(fire, t)) continue;
            if (!SitsOutFire(role, fire))
            {
                fireOut.Remove((fire, role));
                return null;
            }
            if (fire != UcobP2State.AloneFire && role == state.HolderAt(t)) return AcrossNael(Anchor(t), HolderSitsOut);
            var stack = Anchor(t);
            if (fireOut.TryGetValue((fire, role), out var kept) && Vector2.Distance(kept, stack) >= FireClearance) return kept;
            var spot = Within(InSpot() + AwayFromStack(role) * FireOutReach);
            if (Vector2.Distance(spot, stack) < FireClearance) spot = Within(stack + AwayFrom(role, stack) * FireOutReach);
            fireOut[(fire, role)] = spot;
            return spot;
        }
        return null;
    }

    private Vector2 AcrossNael(Vector2 from, float reach)
    {
        var nael = NaelAt();
        var away = nael - from;
        return nael + (away.LengthSquared() < 0.01f ? -PartySide() : Vector2.Normalize(away)) * reach;
    }

    private Vector2 AwayFromStack(PartyRole role) => AwayFrom(role, InSpot());

    private Vector2 AwayFrom(PartyRole role, Vector2 stack)
    {
        var away = world.Party.Get(role) is { } member ? Flat(world.Party.StratPosition(member)) - stack : Vector2.Zero;
        return away.Length() >= FireClearance ? Vector2.Normalize(away) : PartySide();
    }

    private void PlaceEars(int chain)
    {
        var struck = state.Thunderstruck(chain).OrderBy(r => plan.ThunderPriority.ToList().IndexOf(r)).ToList();
        var away = NaelAt() - Anchor(Now());
        if (away.LengthSquared() < 0.01f) away = -PartySide();
        var bearing = MathF.Atan2(away.X, -away.Y);
        var holder = state.HolderAt(Now());
        var onHolder = struck.Contains(holder);
        for (var i = 0; i < struck.Count; i++)
        {
            var (spread, reach) = !onHolder ? (EarSpread, EarReach) : struck[i] == holder ? (HolderEarSpread, HolderEarReach) : (MathF.PI / 2f, BesideHolderEarReach);
            ears[(chain, struck[i])] = UcobSpots.Bearing(bearing + (i == 0 ? -spread : spread)) * reach;
        }
    }

    private Vector2? ThunderDuty(PartyRole role, float t)
    {
        for (var n = 0; n < P2Timeline.ChainLightnings.Length; n++)
        {
            var from = P2Timeline.ChainLightnings[n] + P2Timeline.ThunderstruckAfterChain + Reaction;
            var until = P2Timeline.ChainLightnings[n] + P2Timeline.SplashAfterChain + QuoteDone;
            var strikes = P2Timeline.ChainLightnings[n] + P2Timeline.SplashAfterChain;
            if (t < from || t >= until || IcyBeforeFire(role, t, strikes) || !ears.TryGetValue((n, role), out var behind)) continue;
            var ear = NaelAt() + behind;
            var circles = wingsSpots.Where(w => P2Timeline.Wings[w.Key.Set][w.Key.Index] + P2Timeline.WingsLandsAfterCast is var lands && lands >= t && lands <= strikes + Reaction).Select(w => w.Value).ToList();
            bool Dry(Vector2 c) => circles.All(w => Vector2.Distance(c, w) >= WingsClearance);
            bool Fits(Vector2 c) => Dry(c) && Vector2.Distance(c, Anchor(t)) >= SplashClearance && Vector2.Distance(c, Anchor(strikes)) >= SplashClearance
                && (strikes - t > MakesRoomFor || StandingStill().All(s => ears.ContainsKey((n, s.Role)) || Vector2.Distance(c, s.Spot) >= SplashMisses));
            if (earsOut.TryGetValue((n, role), out var kept) && Fits(kept)) return kept;
            if (world.Party.Get(role) is not { } member) return ear;
            var cleanses = CleansesNeededBefore(strikes, role, t);
            if (Vector2.Distance(Flat(world.Party.StratPosition(member)), ear) <= (strikes - t) * AiManager.RunSpeed - EarSlack && Fits(ear) && cleanses.All(c => Vector2.Distance(c, ear) >= SplashClearance)) return earsOut[(n, role)] = ear;
            var at = Flat(world.Party.StratPosition(member));
            var struck = ears.Keys.Where(k => k.Chain == n && k.Role != role).Select(k => earsOut.TryGetValue(k, out var o) ? o : NaelAt() + ears[k]);
            var others = Enum.GetValues<PartyRole>().Where(r => r != role && !ears.ContainsKey((n, r))).Select(Seat).OfType<SimCharacter>().Select(m => Flat(m.Position))
                .Concat(struck).Append(Anchor(t)).Append(Anchor(strikes)).ToList();
            var reach = (strikes - t) * AiManager.RunSpeed - EarSlack;
            var open = Enumerable.Range(1, 14).SelectMany(r => Enumerable.Range(0, 24).Select(i => at + UcobSpots.Bearing(i * MathF.Tau / 24f) * r))
                .Where(c => c.Length() <= ArenaReach && Vector2.Distance(at, c) <= reach && others.All(o => Vector2.Distance(c, o) >= SplashClearance + EarSlack) && Dry(c)).ToList();
            if (role == state.HolderAt(t))
            {
                var inHerReach = NearNael(HolderEarReach).Where(c => others.All(o => Vector2.Distance(c, o) >= SplashMisses) && Dry(c)).ToList();
                if (inHerReach.Count > 0) return earsOut[(n, role)] = inHerReach.MinBy(c => Vector2.Distance(at, c));
            }
            if (NextMove(role, t) == NaelMove.LunarDynamo)
            {
                var inside = NearNael(DynamoMisses).Where(c => others.All(o => Vector2.Distance(c, o) >= SplashMisses) && Dry(c) && Vector2.Distance(at, c) <= reach).ToList();
                if (inside.Count > 0) return earsOut[(n, role)] = inside.MinBy(c => Vector2.Distance(at, c));
            }
            var roomy = open.Where(c => cleanses.All(w => Vector2.Distance(c, w) >= SplashClearance + EarSlack)).ToList();
            var outside = (roomy.Count > 0 ? roomy : open).DefaultIfEmpty(ear).MinBy(c => Vector2.Distance(at, c));
            earsOut[(n, role)] = outside;
            return outside;
        }
        return null;
    }

    private IEnumerable<Vector2> NearNael(float furthest)
    {
        var nael = NaelAt();
        return Enumerable.Range(3, 4).SelectMany(r => Enumerable.Range(0, 24).Select(i => nael + UcobSpots.Bearing(i * MathF.Tau / 24f) * r * furthest / 6f)).Where(c => c.Length() <= ArenaReach);
    }

    private List<Vector2> CleansesNeededBefore(float strikes, PartyRole carrier, float t)
        => [.. wingsSpots.Where(w => P2Timeline.Wings[w.Key.Set][w.Key.Index] + P2Timeline.WingsLandsAfterCast is var lands
                && lands + CleanseWorksAfterLanding <= strikes && t < lands + P2Timeline.CleanseAfterLanding + P2Timeline.CleanseLasts
                && w.Key.Index < state.Doomed(w.Key.Set).Count && state.Doomed(w.Key.Set)[w.Key.Index] is var doomed && doomed != carrier
                && world.Party.Get(doomed) is { } holder && holder.ShowsStatus(StatusId.Doom))
            .Select(w => w.Value)];

    private Vector2? DoomDuty(PartyRole role, float t)
    {
        if (DoomCleanse(role, t) is not { } cleanse || Seat(role) is not { } member) return null;
        if (t >= cleanse.Lands + P2Timeline.CleanseAfterLanding) return cleanse.Spot;
        var away = Flat(world.Party.StratPosition(member)) - cleanse.Spot;
        return cleanse.Spot + (away.Length() < 0.1f ? PartySide() : Vector2.Normalize(away)) * (WingsClearance + EdgeWait);
    }

    private float? SplashOn(PartyRole role, float t)
    {
        for (var n = 0; n < P2Timeline.ChainLightnings.Length; n++)
        {
            var strikes = P2Timeline.ChainLightnings[n] + P2Timeline.SplashAfterChain;
            if (ears.ContainsKey((n, role)) && t < strikes + HitAfterSnapshot) return strikes;
        }
        return null;
    }

    private (Vector2 Spot, float Lands)? DoomCleanse(PartyRole role, float t)
    {
        if (world.Party.Get(role) is not { } member || !member.ShowsStatus(StatusId.Doom)) return null;
        for (var s = 0; s < P2Timeline.Deathstorms.Length; s++)
        {
            var doomed = state.Doomed(s);
            var order = doomed.ToList().IndexOf(role);
            if (order < 0 || order >= P2Timeline.Wings[s].Length) continue;
            var ends = P2Timeline.Deathstorms[s] + P2Timeline.DoomAfterDeathstorm + P2Timeline.DoomSeconds[s][order];
            if (t < P2Timeline.Deathstorms[s] || t > ends) continue;
            var lands = P2Timeline.Wings[s][order] + P2Timeline.WingsLandsAfterCast + WingsLandsSlack;
            if (JoinsFireAt(role, t) is { } fire && fire < lands) return null;
            if (SplashOn(role, t) is { } splash && ends - splash > DoomAfterSplash) return null;
            if (t >= P2Timeline.Wings[s][order] + Reaction && wingsSpots.TryGetValue((s, order), out var spot)) return (CleanseSeen(spot), lands);
        }
        return null;
    }

    private Vector2 CleanseSeen(Vector2 planned)
        => world.Children.OfType<SimEventObject>().Where(o => o.EObjRowId == EObjId.WingsCleanse).Select(o => Flat(o.Position))
            .Where(p => Vector2.Distance(p, planned) <= CleanseSnap).OrderBy(p => Vector2.Distance(p, planned)).Cast<Vector2?>().FirstOrDefault() ?? planned;

    private Vector2? QuoteStance(PartyRole role, float t)
    {
        var yells = state.Yells().ToList();
        for (var q = 0; q < yells.Count; q++)
        {
            if (q == state.Quotes.Count) continue;
            var (quote, yell) = yells[q];
            var first = state.Moves[2 * q];
            var second = state.Moves[2 * q + 1];
            if (t >= Reads(role, yell) && t < first.At + QuoteDone) return MoveSpot(role, quote.First, null, first.At);
            if (t >= first.At + QuoteDone && t < second.At + QuoteDone) return MoveSpot(role, quote.Second, quote.First, second.At);
        }
        return null;
    }

    private Vector2 ChariotOut(Vector2 nael, Vector2 from, float strikes)
    {
        var away = from - nael;
        var straight = OutOf(nael, away.LengthSquared() > 0.01f ? Vector2.Normalize(away) : PartySide());
        if (plan.OutSpot is not { } next) return straight;
        var budget = (strikes - Now()) * AiManager.RunSpeed - ChariotSlack;
        if (Vector2.Distance(next, nael) >= OutReach - 0.5f && Vector2.Distance(from, next) <= budget) return next;
        return Enumerable.Range(0, 48).Select(i => nael + UcobSpots.Bearing(i * MathF.Tau / 48f) * OutReach)
            .Where(c => c.Length() <= ArenaReach && Vector2.Distance(from, c) <= budget)
            .Append(straight).MinBy(c => Vector2.Distance(c, next));
    }

    private Vector2 MoveSpot(PartyRole role, NaelMove move, NaelMove? after, float strikes)
    {
        var nael = NaelAt();
        switch (move)
        {
            case NaelMove.IronChariot:
                if (after is NaelMove.RavenDive or NaelMove.ThermionicBeam && world.Party.Get(role) is { } member)
                    return ChariotOut(nael, Flat(world.Party.StratPosition(member)), strikes);
                if (plan.OutSpot is { } fixedOut && Vector2.Distance(fixedOut, nael) >= OutReach - 0.5f) return fixedOut;
                return OutOf(nael, PartySide());
            case NaelMove.RavenDive:
                if (Now() < strikes || !ravenFrom.ContainsKey(strikes)) ravenFrom[strikes] = nael;
                return RavenSpreadAround(ravenFrom[strikes], role);
            case NaelMove.ThermionicBeam:
                var stack = InSpotToBe();
                return Vector2.Distance(stack, nael) <= BeamStandsOff ? stack : nael + Vector2.Normalize(stack - nael) * BeamStandsOff;
            default:
                return InSpot();
        }
    }

    private float Reads(PartyRole role, float yell) => pace.Within(role, yell, yell + Reaction, yell + SlowestReader);

    private NaelMove? NextMove(PartyRole role, float t)
    {
        foreach (var ((quote, yell), q) in state.Yells().Select((y, q) => (y, q)))
        {
            if (q == state.Quotes.Count || t < Reads(role, yell) || t >= state.Moves[2 * q + 1].At + QuoteDone) continue;
            return t < state.Moves[2 * q].At + QuoteDone ? quote.First : quote.Second;
        }
        return null;
    }

    private static Vector2 Within(Vector2 p) => p.Length() <= ArenaReach ? p : Vector2.Normalize(p) * ArenaReach;

    private Vector2? BringNaelBack(PartyRole role, float t)
    {
        if (role != state.HolderAt(t) || Enumerable.Range(0, P2Timeline.Fireballs.Length).Any(f => FireWindow(f, t)) || InWingsSet(t)) return null;
        if (t >= P2Timeline.DivebombMarks[0]) return null;
        if (Nael() is not { } nael || Seat(role) is not { } tank) return null;
        var spot = plan.NaelHeldAt(t);
        var home = spot - NaelAt();
        if (home.Length() <= NaelHomeSlack) return null;
        return Within(spot + Vector2.Normalize(home) * (nael.HitboxRadius + tank.HitboxRadius));
    }

    private bool InWingsSet(float t)
        => Enumerable.Range(0, P2Timeline.Wings.Length).Any(s => t >= P2Timeline.Wings[s][0] && t < P2Timeline.Wings[s][^1] + P2Timeline.WingsLandsAfterCast + WingsSetLinger);

    private Vector2 RavenSpreadAround(Vector2 nael, PartyRole role)
    {
        var side = PartySide() == plan.PartySide ? 0f : MathF.PI;
        Vector2 Turned(Vector2 offset, float turn, float scale) => UcobSpots.Bearing(MathF.Atan2(offset.X, -offset.Y) + side + turn) * offset.Length() * scale;
        var turns = Enumerable.Range(0, 13).SelectMany(i => i == 0 ? [0] : new[] { i, -i }).Select(i => i * OutTurnStep).ToList();
        var offsets = plan.RavenSpread.Values.ToList();
        var closest = offsets.SelectMany((a, i) => offsets.Skip(i + 1).Select(b => Vector2.Distance(a, b))).DefaultIfEmpty(float.MaxValue).Min();
        foreach (var scale in RavenSqueeze.Where(scale => scale == 1f || closest * scale >= RavenSpacing))
            foreach (var turn in turns)
                if (plan.RavenSpread.Values.All(offset => (nael + Turned(offset, turn, scale)).Length() <= ArenaReach))
                    return nael + Turned(plan.RavenSpread[role], turn, scale);
        return Within(nael + Turned(plan.RavenSpread[role], 0f, 1f));
    }

    private static Vector2 OutOf(Vector2 nael, Vector2 way)
    {
        var bearing = MathF.Atan2(way.X, -way.Y);
        return Enumerable.Range(0, 13).SelectMany(i => i == 0 ? [0] : new[] { i, -i })
            .Select(i => nael + UcobSpots.Bearing(bearing + i * OutTurnStep) * OutReach)
            .FirstOrDefault(p => p.Length() <= ArenaReach, Within(nael + way * OutReach));
    }

    private IReadOnlyList<PartyRole> Marks() => state.Marks(state.HolderAt(P2Timeline.DivebombMarks[0]));

    private bool DivebombWindow(float t) => t >= P2Timeline.DivebombMarks[0] + Reaction && t < MathF.Max(DivebombQuoteEnd() + QuoteDone, LastBandLands);

    private static float LastBandLands => P2Timeline.Cauterizes[^1] + P2Timeline.CauterizeLandsAfterCast + WingsLandsSlack;

    private float DivebombQuoteEnd() => P2Timeline.DivebombQuoteSecondMove(state.DivebombQuote);

    private float? DiveAt()
    {
        var quote = state.DivebombQuote;
        if (quote.First == NaelMove.DalamudDive) return P2Timeline.DivebombQuoteFirstMove;
        if (quote.Second == NaelMove.DalamudDive) return DivebombQuoteEnd();
        return null;
    }

    private Vector2? DivebombStance(PartyRole role, float t)
    {
        if (!DivebombWindow(t)) return null;
        var holder = state.HolderAt(t);
        var spread = state.DivebombQuote.First == NaelMove.MeteorStream && !TakenTogether(P2Timeline.DivebombQuoteFirstMove, t);
        if (role == holder)
        {
            if (DiveAt() is { } dive && t < dive + RegroupAfterDive) return spread && t < P2Timeline.DivebombQuoteFirstMove + QuoteDone ? plan.DiveSpread[^1] : plan.DiveTank;
            return BeamStack(t);
        }
        if (!spread) return BeamStack(t);
        if (t >= MathF.Max(P2Timeline.DivebombQuoteFirstMove + QuoteDone, P2Timeline.Cauterizes[1] + P2Timeline.CauterizeLandsAfterCast + WingsLandsSlack)) return plan.DiveStack;
        var marks = Marks();
        return SpreadSlot(role, holder, marks) ?? plan.DiveStack;
    }

    private bool TakenTogether(float strikes, float t) => plan.LimitBreakForLastWave && (t < strikes - LimitBreakTrusted || LimitBreakUp());

    private Vector2 BeamStack(float t)
    {
        var stack = plan.DiveStack;
        if (plan.LimitBreakForLastWave || state.DivebombQuote.First == NaelMove.MeteorStream || baits[2] is not { } bait) return stack;
        var beam = DivebombQuoteEnd();
        if (t < P2Timeline.Cauterizes[2] - BeamShiftEarly || t >= beam + QuoteDone) return stack;
        return BeamStackFor(bait);
    }

    private float MarkRunToBeam() => (DivebombQuoteEnd() - P2Timeline.Cauterizes[2] - LockHold) * AiManager.RunSpeed;

    private Vector2 BeamStackFor(Vector2 bait) => BeamStackReach(bait).Stack;

    private (Vector2 Stack, bool Reached) BeamStackReach(Vector2 bait)
    {
        var stack = plan.DiveStack;
        var beam = DivebombQuoteEnd();
        var markReach = MarkRunToBeam() + BeamFit - BeamReachSlack;
        var holderReach = DiveAt() is { } dive ? (beam - dive - RegroupAfterDive) * AiManager.RunSpeed + BeamFit - BeamReachSlack : float.MaxValue;
        bool Reached(Vector2 c) => Vector2.Distance(c, bait) <= markReach && Vector2.Distance(c, DiveLanding()) <= holderReach && c.Length() <= ArenaReach;
        if (Reached(stack)) return (stack, true);
        var best = Enumerable.Range(1, (int)BeamShiftMax).SelectMany(r => Enumerable.Range(0, 36).Select(i => stack + UcobSpots.Bearing(i * MathF.Tau / 36f) * r))
            .Where(Reached).DefaultIfEmpty(stack).MinBy(c => Vector2.Distance(c, stack));
        return (best, Reached(best));
    }

    private Vector2? SpreadSlot(PartyRole role, PartyRole holder, IReadOnlyList<PartyRole> marks)
    {
        var free = plan.DiveSpread.Take(plan.DiveSpread.Count - 1).ToList();
        var target = UcobSpots.Polar(plan.MarkBearing, BaitRadius);
        var slots = new Dictionary<PartyRole, Vector2>();
        foreach (var w in new[] { 1, 0 })
        {
            if (marks[w] == holder || free.Count == 0) continue;
            var from = plan.MarkSpots[w] ?? baits[w] ?? target;
            var slot = free.MinBy(s => Vector2.Distance(s, from));
            slots[marks[w]] = slot;
            free.Remove(slot);
        }
        foreach (var other in Enum.GetValues<PartyRole>().Where(r => r != holder && r != marks[2] && !slots.ContainsKey(r)))
        {
            if (free.Count == 0) break;
            slots[other] = free[0];
            free.RemoveAt(0);
        }
        return slots.TryGetValue(role, out var mine) ? mine : null;
    }

    private Vector2 DiveLanding() => plan.DiveTank;

    private Vector2 DiveSpotNow() => Seat(state.HolderAt(Now())) is { } holder ? Flat(holder.Position) : DiveLanding();

    private IEnumerable<(Vector2 Spot, float Allowance)> WaitingPoints(int wave = 0)
    {
        if (wave == 2)
        {
            yield return (plan.DiveStack, StackAllowance);
            if (state.DivebombQuote.First == NaelMove.MeteorStream) yield return (DiveLanding(), SlotAllowance);
            yield break;
        }
        if (state.DivebombQuote.First == NaelMove.MeteorStream)
            foreach (var slot in plan.DiveSpread) yield return (slot, SlotAllowance);
        else
        {
            yield return (plan.DiveStack, StackAllowance);
            yield return (plan.DiveTank, SlotAllowance);
        }
    }

    private float? LeavesBy(PartyRole role, float t, Vector2 want)
    {
        if (DoomCleanse(role, t) is { } cleanse && cleanse.Spot == want && world.Party.Get(role) is { } doomed)
            return MathF.Max(t + Vector2.Distance(Flat(doomed.Position), want) / AiManager.RunSpeed, cleanse.Lands + CleanseWorksAfterLanding) + CleanseStay;
        if (MarkDuty(role, t) == want && HoldsMarkUntil(role, t) is { } held) return held + PuddleExit;
        if (want == Anchor(t) && JoinsFireAt(role, t) is { } fire) return fire + HitAfterSnapshot;
        var beamHits = DivebombQuoteEnd() + HitAfterSnapshot;
        if (state.DivebombQuote.First != NaelMove.MeteorStream && t < beamHits && DivebombStance(role, t) == want && want == BeamStack(t)) return beamHits;
        return null;
    }

    private float? JoinsFireAt(PartyRole role, float t)
    {
        for (var fire = 0; fire < P2Timeline.Fireballs.Length; fire++)
        {
            var snapshot = P2Timeline.Fireballs[fire];
            if (fire != UcobP2State.AloneFire && FireWindow(fire, t) && t < snapshot && !SitsOutFire(role, fire)) return snapshot;
        }
        return null;
    }

    private float? HoldsMarkUntil(PartyRole role, float t)
    {
        var marks = Marks();
        for (var w = 0; w < marks.Count; w++)
            if (marks[w] == role && t >= P2Timeline.DivebombMarks[w] + Reaction && t < P2Timeline.Cauterizes[w] + LockHold)
                return P2Timeline.Cauterizes[w] + LockHold;
        return null;
    }

    private Vector2? MarkDuty(PartyRole role, float t)
    {
        var marks = Marks();
        for (var w = 0; w < marks.Count; w++)
        {
            if (marks[w] != role || t < P2Timeline.DivebombMarks[w] + Reaction || t >= P2Timeline.Cauterizes[w] + LockHold) continue;
            if (baits[w] is not { } bait) return null;
            if (w < 2 && drops[w] is { } drop && t < P2Timeline.Hypernovas[2 * w] + 0.05f) return drop;
            return bait;
        }
        return null;
    }

    private Vector2? MeteorSpot(PartyRole role, float t)
    {
        var holder = state.HolderAt(t);
        if (role == holder) return plan.DiveSpread[^1];
        var marks = Marks();
        for (var w = 0; w < marks.Count; w++)
            if (marks[w] == role && AtBaitForMeteor(w)) return baits[w];
        return SpreadSlot(role, holder, marks);
    }

    private bool AtBaitForMeteor(int wave)
    {
        if (state.DivebombQuote.First != NaelMove.MeteorStream) return false;
        var meteor = P2Timeline.DivebombQuoteFirstMove;
        return meteor >= P2Timeline.DivebombMarks[wave] && meteor < P2Timeline.Cauterizes[wave] + LockHold;
    }

    private void ChooseBait(int wave)
    {
        var mark = Seat(Marks()[wave]);
        var from = mark is null ? Vector2.Zero : Flat(mark.Position);
        var lockAt = P2Timeline.Cauterizes[wave];
        var reach = MathF.Max(0f, lockAt - Now() - TravelSlack) * AiManager.RunSpeed;
        if (plan.LimitBreakForLastWave && wave == 2)
        {
            baits[wave] = plan.MarkSpots[wave] ?? plan.DiveStack;
            return;
        }
        var candidates = BaitCandidates(wave);
        var target = plan.MarkSpots[wave] ?? UcobSpots.Polar(plan.MarkBearing, BaitRadius);
        var works = candidates.Where(c => BaitWorks(wave, c)).ToList();
        if (works.Count == 0)
        {
            var open = candidates.Where(c => c.Length() <= ArenaReach && !WaitingPoints(wave).Any(p => Vector2.Distance(c, p.Spot) < DiveClearance)).ToList();
            if (open.Count > 0)
            {
                var catches = open.ToDictionary(c => c, c => Catch(wave, c));
                var fewest = catches.Values.Min();
                works = open.Where(c => catches[c] == fewest).ToList();
            }
        }
        var safe = works.Where(c => !CaughtOnTheWay(wave, from, c)).ToList();
        var reachable = safe.Where(c => Travel(wave, from, c) <= reach).ToList();
        if (reachable.Count == 0)
        {
            var viable = candidates.Where(c => c.Length() <= ArenaReach && !WaitingPoints(wave).Any(p => Vector2.Distance(c, p.Spot) < DiveClearance)
                && !CaughtOnTheWay(wave, from, c) && Travel(wave, from, c) <= reach).ToList();
            if (viable.Count > 0)
            {
                var catches = viable.ToDictionary(c => c, c => Catch(wave, c));
                var fewest = catches.Values.Min();
                reachable = viable.Where(c => catches[c] == fewest).ToList();
            }
        }
        var pool = reachable.Count > 0 ? reachable : safe.Count > 0 ? safe : works;
        if (wave == 1 && LeavesTheLastMarkRoom(pool) is { Count: > 0 } kind) pool = kind;
        Vector2? best = null;
        if (plan.MarkSpots[wave] is { } spot && pool.Contains(spot)) best = spot;
        else if (pool.Count > 0) best = pool.MinBy(c => Vector2.Distance(from, c) + MarkPreference * Vector2.Distance(c, target));
        baits[wave] = best ?? target;
        drops[wave] = wave < 2 ? DropFor(wave, baits[wave]!.Value) : null;
    }

    private HashSet<Vector2> BaitCandidates(int wave)
    {
        var candidates = new HashSet<Vector2>();
        if (plan.MarkSpots[wave] is { } preferred) candidates.Add(preferred);
        var radii = wave == 2 && state.DivebombQuote.First != NaelMove.MeteorStream ? BeamBaitRadii : BaitRadii;
        for (var i = 0; i < 72; i++)
        {
            var bearing = i * MathF.Tau / 72f;
            foreach (var radius in radii) candidates.Add(plan.DiveStack + UcobSpots.Bearing(bearing) * radius);
        }
        return candidates;
    }

    private List<Vector2> LeavesTheLastMarkRoom(IReadOnlyList<Vector2> spots)
    {
        if (plan.LimitBreakForLastWave) return [];
        var (bait, drop) = (baits[1], drops[1]);
        (baits[1], drops[1]) = (null, null);
        var last = BaitCandidates(2).Where(c => BaitWorks(2, c)).ToList();
        var room = spots.Where(spot =>
        {
            (baits[1], drops[1]) = (spot, DropFor(1, spot));
            return last.Any(c => BaitWorks(2, c));
        }).ToList();
        (baits[1], drops[1]) = (bait, drop);
        return room;
    }

    private int Catch(int wave, Vector2 bait)
        => BeamBeforeLastBands(wave) ? WayOut(wave, bait, BeamStackFor(bait))
            : BandsCatch(wave, bait) + (wave == 2 && state.DivebombQuote.First == NaelMove.MeteorStream ? Cornered * (plan.DiveSpread.Count(slot => !GetsOut(wave, bait, slot)) + (TankGetsOut(wave, bait) ? 0 : 1)) : 0);

    private bool TankGetsOut(int wave, Vector2 bait)
        => DiveAt() is not { } dive || WayOut(wave, bait, DiveLanding(), BandMisses) <= (P2Timeline.Cauterizes[wave] + P2Timeline.CauterizeLandsAfterCast - HitAfterSnapshot - dive) * AiManager.RunSpeed;

    private bool GetsOut(int wave, Vector2 bait, Vector2 slot)
    {
        bool Banded(Vector2 p) => state.Wave(wave).Any(d => BandCovers(d.Spot, bait, p, BandMisses));
        if (!Banded(slot)) return true;
        var leaves = P2Timeline.DivebombQuoteFirstMove + HitAfterSnapshot + Reaction;
        var strikes = P2Timeline.Cauterizes[wave] + P2Timeline.CauterizeLandsAfterCast - HitAfterSnapshot;
        var atDive = DiveAt() is { } dive ? (dive - leaves) * AiManager.RunSpeed : float.MaxValue;
        var puddles = PuddlesAt(strikes);
        for (var r = 2f; r <= (strikes - leaves) * AiManager.RunSpeed - ExitSlack; r += 2f)
            for (var i = 0; i < 18; i++)
            {
                var way = UcobSpots.Bearing(i * MathF.Tau / 18f);
                var p = slot + way * r;
                if (p.Length() <= ArenaReach && !Banded(p) && Vector2.Distance(slot + way * MathF.Min(r, atDive), DiveLanding()) >= DiveClearance
                    && puddles.All(q => Vector2.Distance(p, q) >= PuddleClearance)) return true;
            }
        return false;
    }

    private int WayOut(int wave, Vector2 bait, Vector2 from, float halfWidth = BandClearance)
    {
        bool Banded(Vector2 p) => state.Wave(wave).Any(d => BandCovers(d.Spot, bait, p, halfWidth));
        if (!Banded(from)) return 0;
        for (var r = 1; r <= (int)ArenaReach; r++)
            for (var i = 0; i < 36; i++)
                if (from + UcobSpots.Bearing(i * MathF.Tau / 36f) * r is var p && p.Length() <= ArenaReach && !Banded(p)) return r;
        return int.MaxValue;
    }

    private int BandsCatch(int wave, Vector2 bait)
        => WaitingPoints(wave).Count(p => state.Wave(wave).Any(d => BandCovers(d.Spot, bait, p.Spot, BandClearance)))
            + Enumerable.Range(0, 3).Count(j => j > wave && baits[j] is { } other && state.Wave(wave).Any(d => BandCovers(d.Spot, bait, other, BandClearance)));

    private bool CaughtOnTheWay(int wave, Vector2 from, Vector2 bait)
    {
        var now = Now();
        Vector2[] path = wave < 2 ? [from, DropFor(wave, bait), bait] : [from, bait];
        for (var j = 0; j < wave; j++)
        {
            if ((lockedOn[j] ?? baits[j]) is not { } aim || (plan.LimitBreakForLastWave && j == 2)) continue;
            var strikes = P2Timeline.Cauterizes[j] + P2Timeline.CauterizeLandsAfterCast - HitAfterSnapshot;
            if (strikes <= now) continue;
            var at = AlongPath(path, (strikes - now) * AiManager.RunSpeed);
            if (state.Wave(j).Any(d => BandCovers(d.Spot, aim, at, BandClearance))) return true;
        }
        return false;
    }

    private static Vector2 AlongPath(IReadOnlyList<Vector2> path, float distance)
    {
        for (var i = 1; i < path.Count; i++)
        {
            var leg = Vector2.Distance(path[i - 1], path[i]);
            if (distance <= leg) return leg < 0.01f ? path[i] : path[i - 1] + (path[i] - path[i - 1]) * (distance / leg);
            distance -= leg;
        }
        return path[^1];
    }

    private float Travel(int wave, Vector2 from, Vector2 bait)
        => wave < 2 ? Vector2.Distance(from, DropFor(wave, bait)) + Vector2.Distance(DropFor(wave, bait), bait) : Vector2.Distance(from, bait);

    private Vector2 DropFor(int wave, Vector2 bait)
    {
        var radius = bait.Length();
        var bearing = MathF.Atan2(bait.X, -bait.Y);
        var options = new[] { UcobSpots.Bearing(bearing + DropAside) * radius, UcobSpots.Bearing(bearing - DropAside) * radius };
        var centre = WaitingPoints().Select(p => p.Spot).Aggregate(Vector2.Zero, (a, b) => a + b) / WaitingPoints().Count();
        var open = options.Where(o => !OtherBandsCover(wave, o)).DefaultIfEmpty(options[0]).ToList();
        return open.Where(o => !BlocksBeamReturn(wave, bait, o)).DefaultIfEmpty(open[0]).MaxBy(o => Vector2.Distance(o, centre));
    }

    private bool ReturnsForBeam(int wave) => wave == 1 && state.DivebombQuote.First != NaelMove.MeteorStream;

    private bool BlocksBeamReturn(int wave, Vector2 bait, Vector2 puddle)
        => ReturnsForBeam(wave) && UcobSteering.SegmentDistance(bait, plan.DiveStack, puddle) < PuddleClearance;

    private bool ClearBeamReturn(int wave, Vector2 bait)
    {
        if (!ReturnsForBeam(wave)) return true;
        var puddles = Enumerable.Range(0, wave).SelectMany(j => new[] { drops[j], baits[j] }).OfType<Vector2>().Append(DropFor(wave, bait));
        if (puddles.Any(p => BlocksBeamReturn(wave, bait, p))) return false;
        return DiveAt() is not { } dive || dive < P2Timeline.Cauterizes[wave] + LockHold || UcobSteering.SegmentDistance(bait, plan.DiveStack, DiveLanding()) >= DiveClearance;
    }

    private bool BaitWorks(int wave, Vector2 bait)
    {
        if (bait.Length() > ArenaReach) return false;
        var beamFirst = BeamBeforeLastBands(wave);
        if (AtBaitForMeteor(wave) && plan.DiveSpread.Any(slot => Vector2.Distance(bait, slot) < MeteorSpacing)) return false;
        if (AtBaitForMeteor(wave) && Enumerable.Range(0, 3).Any(j => j != wave && AtBaitForMeteor(j) && baits[j] is { } other && Vector2.Distance(bait, other) < MeteorSpacing)) return false;
        if (WaitingPoints(wave).Any(p => Vector2.Distance(bait, p.Spot) < (beamFirst ? BeamBaitMin : DiveClearance))) return false;
        if (DiveAt() is { } dive && dive >= P2Timeline.DivebombMarks[wave] && dive <= P2Timeline.Cauterizes[wave] + LockHold && Vector2.Distance(bait, DiveLanding()) < DiveClearance) return false;
        if (!ClearBeamReturn(wave, bait)) return false;
        if (beamFirst && BeamStackReach(bait) is var beamStack && (!beamStack.Reached || !LeavesBandsInTime(wave, bait, beamStack.Stack))) return false;
        if (!beamFirst)
            foreach (var dragon in state.Wave(wave))
                foreach (var (spot, allowance) in WaitingPoints(wave))
                    if (BandCovers(dragon.Spot, bait, spot, BandClearance + allowance)) return false;
        for (var j = 0; j < 3; j++)
        {
            if (j == wave || baits[j] is not { } other) continue;
            foreach (var dragon in state.Wave(wave))
                if (j > wave && BandCovers(dragon.Spot, bait, other, BandClearance)) return false;
            if (Vector2.Distance(bait, other) < PuddleClearance) return false;
            if (drops[j] is { } drop && Vector2.Distance(bait, drop) < PuddleClearance) return false;
        }
        if (OtherBandsCover(wave, bait)) return false;
        return true;
    }

    private bool BeamBeforeLastBands(int wave)
        => wave == 2 && !plan.LimitBreakForLastWave && state.DivebombQuote.First != NaelMove.MeteorStream;

    private List<Vector2> PuddlesAt(float time)
    {
        var spots = novas.Where(n => n.Cast + PuddleGoneAfterCast > time).Select(n => n.Spot).ToList();
        for (var h = 0; h < P2Timeline.Hypernovas.Length; h++)
        {
            var cast = P2Timeline.Hypernovas[h];
            if (cast + PuddleGoneAfterCast <= time || novas.Any(n => MathF.Abs(n.Cast - cast) < 0.1f)) continue;
            if ((h % 2 == 0 ? drops[h / 2] : baits[h / 2]) is { } predicted) spots.Add(predicted);
        }
        return spots;
    }

    private bool LeavesBandsInTime(int wave, Vector2 bait, Vector2 spot)
    {
        bool Banded(Vector2 p) => state.Wave(wave).Any(d => BandCovers(d.Spot, bait, p, BandClearance));
        if (!Banded(spot)) return true;
        var leaveAt = DivebombQuoteEnd() + HitAfterSnapshot + Reaction;
        var strikes = P2Timeline.Cauterizes[2] + P2Timeline.CauterizeLandsAfterCast - HitAfterSnapshot;
        var puddles = PuddlesAt(strikes);
        var reach = (strikes - leaveAt) * AiManager.RunSpeed - ExitSlack;
        for (var r = 1f; r <= reach; r += 1f)
            for (var i = 0; i < 36; i++)
            {
                var p = spot + UcobSpots.Bearing(i * MathF.Tau / 36f) * r;
                if (p.Length() <= ArenaReach && !Banded(p) && puddles.All(q => Vector2.Distance(p, q) >= PuddleClearance)) return true;
            }
        return false;
    }

    private bool OtherBandsCover(int wave, Vector2 p)
    {
        for (var j = 0; j < wave; j++)
        {
            if ((lockedOn[j] ?? baits[j]) is not { } other) continue;
            if (plan.LimitBreakForLastWave && j == 2) continue;
            if (state.Wave(j).Any(d => BandCovers(d.Spot, other, p, BandClearance))) return true;
        }
        return false;
    }

    private static float OffBandLine(Vector2 from, Vector2 toward, Vector2 p)
    {
        var dir = toward - from;
        if (dir.LengthSquared() < 0.01f) return float.PositiveInfinity;
        dir = Vector2.Normalize(dir);
        var rel = p - from;
        return MathF.Abs(rel.X * dir.Y - rel.Y * dir.X);
    }

    private static bool BandCovers(Vector2 from, Vector2 toward, Vector2 p, float halfWidth)
    {
        var dir = toward - from;
        if (dir.LengthSquared() < 0.01f) return false;
        dir = Vector2.Normalize(dir);
        var rel = p - from;
        var along = Vector2.Dot(rel, dir);
        if (along < -halfWidth + BandHalfWidth - 1f || along > BandLength + 1f) return false;
        return MathF.Abs(rel.X * dir.Y - rel.Y * dir.X) <= halfWidth;
    }

    private bool LimitBreakUp() => world.Party.ActiveMembers().Any(m => m.IsAlive()
        && (m.ShowsStatus(StatusId.LastBastion) || m.ShowsStatus(StatusId.LandWaker) || m.ShowsStatus(StatusId.DarkForce) || m.ShowsStatus(StatusId.GunmetalSoul)));

    private IEnumerable<Hazard> Hazards(float t)
    {
        var until = t + Lookahead;
        foreach (var ((set, index), spot) in wingsSpots)
        {
            var cast = P2Timeline.Wings[set][index];
            if (t < cast + P2Timeline.WingsLandsAfterCast + WingsLandsSlack && t >= cast + Reaction)
                yield return new Hazard(p => Vector2.Distance(p, spot) < WingsClearance, null, cast + P2Timeline.WingsLandsAfterCast - HitAfterSnapshot, Until: cast + P2Timeline.WingsLandsAfterCast + WingsLandsSlack, Depth: p => -Vector2.Distance(p, spot), Lingers: 0f);
            if (t < cast + Reaction || index >= state.Doomed(set).Count) continue;
            var owner = state.Doomed(set)[index];
            if (world.Party.Get(owner) is not { } holder || !holder.ShowsStatus(StatusId.Doom)) continue;
            var shows = cast + P2Timeline.WingsLandsAfterCast + P2Timeline.CleanseAfterLanding;
            var works = shows + P2Timeline.CleanseWorksAfterShowing;
            if (t >= shows + P2Timeline.CleanseLasts) continue;
            foreach (var other in state.Doomed(set))
                if (other != owner && world.Party.Get(other) is { } doomed && doomed.ShowsStatus(StatusId.Doom))
                    yield return new Hazard(p => Vector2.Distance(p, spot) < OthersCleanseClearance, null, works, other, shows + P2Timeline.CleanseLasts, p => -Vector2.Distance(p, spot));
        }
        foreach (var stream in P2Timeline.MeteorStreams)
            if (t >= stream - MakesRoomFor && t < stream + HitAfterSnapshot)
                foreach (var (other, at) in StandingStill())
                    yield return new Hazard(p => Vector2.Distance(p, at) < MeteorClearance, other, stream, Depth: p => -Vector2.Distance(p, at), Lingers: HitAfterSnapshot);
        if (state.DivebombQuote.First == NaelMove.MeteorStream)
        {
            var meteor = P2Timeline.DivebombQuoteFirstMove;
            if (t >= P2Timeline.DivebombMarks[0] && t < meteor + QuoteDone && !TakenTogether(meteor, t))
                foreach (var other in Enum.GetValues<PartyRole>())
                {
                    if (Seat(other) is not { } member) continue;
                    var at = Flat(member.Position);
                    var look = meteor - t;
                    if (MeteorSpot(other, t) is { } planned)
                    {
                        yield return new Hazard(p => Vector2.Distance(p, planned) < MeteorClearance, other, meteor, Depth: p => -Vector2.Distance(p, planned));
                        if (Vector2.Distance(at, planned) <= MeteorDrift) continue;
                        look = MathF.Min(look, Vector2.Distance(at, planned) / AiManager.RunSpeed);
                    }
                    if (t < meteor - SplashWatch) continue;
                    var ahead = steering.Running(other) is { } run && look > 0f ? at + run * look : at;
                    yield return new Hazard(p => UcobSteering.SegmentDistance(at, ahead, p) < MeteorClearance, other, meteor, Depth: p => -UcobSteering.SegmentDistance(at, ahead, p));
                }
        }
        foreach (var ((chain, role), placed) in ears)
        {
            var ear = earsOut.TryGetValue((chain, role), out var moved) ? moved : NaelAt() + placed;
            var splash = P2Timeline.ChainLightnings[chain] + P2Timeline.SplashAfterChain;
            var snapshot = splash;
            if (t >= splash + QuoteDone || until < P2Timeline.ChainLightnings[chain] + P2Timeline.ThunderstruckAfterChain || IcyBeforeFire(role, t, snapshot)) continue;
            yield return new Hazard(p => Vector2.Distance(p, ear) < SplashClearance, role, snapshot, Depth: p => -Vector2.Distance(p, ear));
            var party = Anchor(t);
            yield return new Hazard(p => Vector2.Distance(p, party) < SplashClearance, null, snapshot, role, Depth: p => -Vector2.Distance(p, party));
            if (NextMove(role, t) == NaelMove.LunarDynamo && state.Moves.FirstOrDefault(m => m.Move == NaelMove.LunarDynamo && m.At > splash && m.At < splash + Reaction) is { } dynamo)
            {
                var nael = NaelAt();
                yield return new Hazard(p => Vector2.Distance(p, nael) > DynamoSafe, null, dynamo.At, Depth: p => Vector2.Distance(p, nael));
            }
            if (snapshot - t > CarrierWatch) continue;
            foreach (var other in Enum.GetValues<PartyRole>())
                if (other != role && Seat(other) is { } near)
                {
                    var at = Flat(near.Position);
                    yield return new Hazard(p => Vector2.Distance(p, at) < SplashClearance, null, snapshot, role, Depth: p => -Vector2.Distance(p, at));
                }
            if (world.Party.Get(role) is { } struck && struck.IsAlive())
            {
                var at = Flat(struck.Position);
                yield return new Hazard(p => Vector2.Distance(p, at) < SplashClearance, role, snapshot, Depth: p => -Vector2.Distance(p, at));
                if (steering.Running(role) is { } run && snapshot > t)
                {
                    var ahead = at + run * MathF.Min(snapshot - t, SplashLook);
                    foreach (var other in Enum.GetValues<PartyRole>().Except(state.Thunderstruck(chain)))
                        yield return new Hazard(p => UcobSteering.SegmentDistance(at, ahead, p) < SplashClearance, null, snapshot, other, Depth: p => -UcobSteering.SegmentDistance(at, ahead, p));
                }
            }
        }
        for (var fire = 0; fire < P2Timeline.Fireballs.Length; fire++)
        {
            if (!FireWindow(fire, t) || Seat(state.FireTarget(fire)) is not { } target) continue;
            var at = Flat(target.Position);
            var snapshot = P2Timeline.Fireballs[fire];
            var near = snapshot - t <= CarrierWatch;
            var ahead = steering.Running(state.FireTarget(fire)) is { } run && snapshot > t ? at + run * MathF.Min(snapshot - t, SplashLook) : at;
            if (fire == UcobP2State.AloneFire)
            {
                if (near) yield return new Hazard(p => UcobSteering.SegmentDistance(at, ahead, p) < FireClearance, state.FireTarget(fire), snapshot, Depth: p => -UcobSteering.SegmentDistance(at, ahead, p));
                var party = Anchor(t);
                yield return new Hazard(p => Vector2.Distance(p, party) < FireClearance, null, snapshot, state.FireTarget(fire), Depth: p => -Vector2.Distance(p, party));
            }
            else
            {
                var stack = Anchor(t);
                foreach (var role in Enum.GetValues<PartyRole>())
                    if (fireOut.ContainsKey((fire, role)) || SitsOutFire(role, fire) && QuoteStance(role, t) is null)
                    {
                        if (near) yield return new Hazard(p => UcobSteering.SegmentDistance(at, ahead, p) < FireClearance, null, snapshot, role, Depth: p => -UcobSteering.SegmentDistance(at, ahead, p));
                        yield return new Hazard(p => Vector2.Distance(p, stack) < FireClearance, null, snapshot, role, Depth: p => -Vector2.Distance(p, stack));
                    }
            }
        }
        foreach (var (spot, cast) in novas)
            if (until >= cast + PuddleBurnsAfterCast - PuddleSeenEarly && t < cast + PuddleGoneAfterCast)
                yield return new Hazard(p => Vector2.Distance(p, spot) < PuddleClearance, null, cast + PuddleBurnsAfterCast, Until: cast + PuddleGoneAfterCast, Depth: p => -Vector2.Distance(p, spot));
        for (var w = 0; w < 3; w++)
        {
            var lockAt = P2Timeline.Cauterizes[w];
            var hit = lockAt + P2Timeline.CauterizeLandsAfterCast + WingsLandsSlack;
            if (t >= hit || t < lockAt + Reaction) continue;
            if (w == 2 && TakenTogether(hit, t)) continue;
            if (lockedOn[w] is not { } aim) continue;
            var mark = Marks()[w];
            foreach (var dragon in state.Wave(w))
            {
                var from = dragon.Spot;
                yield return new Hazard(p => BandCovers(from, aim, p, BandClearance), mark, lockAt + P2Timeline.CauterizeLandsAfterCast - HitAfterSnapshot,
                    Depth: p => -OffBandLine(from, aim, p), Barely: p => BandCovers(from, aim, p, BandMisses));
            }
        }
        if (DiveAt() is { } dive && DivebombWindow(t) && until >= DivebombYell() && t < dive + QuoteDone && !TakenTogether(dive, t))
        {
            var holder = state.HolderAt(t);
            var left = dive - t;
            var spot = left > CarrierWatch ? DiveLanding() : DiveSpotNow();
            yield return new Hazard(p => Vector2.Distance(p, spot) < DiveClearance, holder, dive, Depth: p => -Vector2.Distance(p, spot), Lingers: DiveLingers);
            if (left is > 0f and <= CarrierWatch && steering.Running(holder) is { } run)
            {
                var home = DiveLanding() - spot;
                var look = Vector2.Dot(run, home) > HeadingHome * run.Length() * home.Length() ? MathF.Min(SplashLook, home.Length() / run.Length()) : SplashLook;
                var ahead = spot + run * MathF.Min(left, look);
                yield return new Hazard(p => UcobSteering.SegmentDistance(spot, ahead, p) < DiveClearance, holder, dive, Depth: p => -UcobSteering.SegmentDistance(spot, ahead, p), Lingers: DiveLingers);
            }
        }
    }

    private IEnumerable<(PartyRole Role, Vector2 Spot)> StandingStill()
        => Enum.GetValues<PartyRole>().Where(role => steering.Running(role) is null).Select(role => (role, Seat(role))).Where(s => s.Item2 is not null).Select(s => (s.role, Flat(s.Item2!.Position)));

    private float DivebombYell() => P2Timeline.DivebombQuote;

    private bool CleanseNotMine(PartyRole role, Vector2 p, float t)
    {
        if (world.Party.Get(role) is not { } member || !member.ShowsStatus(StatusId.Doom)) return false;
        var mine = DoomCleanse(role, t)?.Spot;
        foreach (var cleanse in world.Children.OfType<SimEventObject>().Where(o => o.EObjRowId == EObjId.WingsCleanse))
        {
            var at = Flat(cleanse.Position);
            if (mine is { } own && Vector2.Distance(own, at) < 0.5f) continue;
            if (Vector2.Distance(p, at) < CleanseClearance) return true;
        }
        return false;
    }

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private SimEnemy? Nael() => world.Children.OfType<SimEnemy>().FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.NaelDeusDarnus && !e.Dead);

    private static Vector2 Flat(System.Numerics.Vector3 v) => new(v.X, v.Z);
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Top.P6AlphaOmega;

public sealed class TopP6AlphaOmegaAi(bool lpdu = false) : IScenarioAi<TopP6AlphaOmegaState>
{
    public string Name => lpdu ? "LPDU" : "NAUR";
    public string Group => lpdu ? "EU" : "NA";
    public IReadOnlyList<PartyRole>? SeatOrder => lpdu ? TopZone.PhysRangedIsR1 : null;

    private const int FirstPuddleGather = 0;
    private const int SecondPuddleGather = 1;
    private const int HealerDrift = 2;
    private const int HealerGather = 3;
    private const int MeteorGather = 4;
    private const int MeteorSpread = 5;
    private const int Clump = 6;

    private static readonly float[] PuddleBearings = [0f, 0f, 0f, 23f, 55f, 88f];
    private static readonly float[] PuddleRadii = [0f, 5.5f, 15f, 17f, 16f, 15f];
    private const float ProteanRing = 11.5f;
    private const float ClockApproachRing = 8f;
    private const float DiveTankRing = 7f;
    private const float DivePartyRing = 12f;
    private const float NaFirstDivePartyBearing = 225f;
    private const float LpduFirstDivePartyBearing = 135f;
    private float FirstDivePartyBearing => lpdu ? LpduFirstDivePartyBearing : NaFirstDivePartyBearing;
    private float FirstDiveLeftTankBearing => FirstDivePartyBearing + (lpdu ? 180f : 135f);
    private float FirstDiveRightTankBearing => FirstDivePartyBearing + (lpdu ? 270f : 235f);
    private int FirstArrowCornerX => lpdu ? 1 : -1;
    private const float LaneOffset = 4f;
    private const float MeteorFlareRing = 18f;
    private const float HealerStepInRing = 8f;
    private const float MiddleHealerStepInRing = 5.6f;
    private const float SecondHealerStepInRing = 7f;
    private const float ClumpRadius = 2.5f;
    private const float AutoBaitRing = 15.5f;
    private const float OnTheSpot = 0.5f;
    private const float FlareLooks = 3f;
    private const float LookEvery = 0.6f;

    private static readonly float[] ArrowPulses = [7.70f, 10.06f, 12.07f, 14.07f, 16.08f, 18.08f, 20.09f, 22.10f];
    private const int PuddleWaves = 6;
    private const float FirstPuddle = 10.033f;
    private const float PuddleEvery = 2.005f;
    private const float PuddleLands = 2.70f;
    private const float LookAfterDrop = 0.05f;
    private const float LookAgainAfter = 1f;
    private const float MovePrompt = 0.3f;
    private const float SpotJitter = 0.15f;
    private const float LongHesitationChance = 0.15f;
    private const float ProteanLineUp = 3.1f;
    private const float DiveSettled = 3f;
    private static readonly float[] ExaflareStarts = [0f, 1.025f, 2.005f, 3.03f];
    private const int ExaflareBlasts = 7;
    private const float ExaflareFirstRadius = 24f;
    private const float ExaflareStep = 8f;
    private const float ExaflareFirstBlast = 11.70f;
    private const float ExaflareSecondBlast = 13.109f;
    private const float ExaflareEvery = 0.998f;

    private const float PuddleRadius = 6f;
    private const float ExaflareRadius = 8f;
    private const float HazardMargin = 0.5f;
    private const float WallReach = 19f;
    private const float EscapeShare = 0.4f;
    private const float LateCost = 4f;
    private const float DelayCost = 2f;
    private static readonly float[] Delays = [0f, 0.25f, 0.5f, 0.75f, 1f, 1.5f];
    private static readonly float[] Shifts = [0f, 1.5f, -1.5f, 3f, -3f, 4.5f, -4.5f];
    private static readonly float[] Hops = [2f, 3.5f, 5f];
    private const int HopBearings = 16;

    private static readonly Dictionary<PartyRole, float> NaClockSpots = new()
    {
        [PartyRole.MainTank] = 0f, [PartyRole.PhysRangedDps] = 45f, [PartyRole.ShieldHealer] = 90f, [PartyRole.MeleeDpsB] = 135f,
        [PartyRole.OffTank] = 180f, [PartyRole.MeleeDpsA] = 225f, [PartyRole.RegenHealer] = 270f, [PartyRole.CasterDps] = 315f,
    };
    private static readonly Dictionary<PartyRole, float> LpduClockSpots = new()
    {
        [PartyRole.MainTank] = 0f, [PartyRole.CasterDps] = 45f, [PartyRole.OffTank] = 90f, [PartyRole.MeleeDpsB] = 135f,
        [PartyRole.ShieldHealer] = 180f, [PartyRole.MeleeDpsA] = 225f, [PartyRole.RegenHealer] = 270f, [PartyRole.PhysRangedDps] = 315f,
    };
    private Dictionary<PartyRole, float> ClockSpots => lpdu ? LpduClockSpots : NaClockSpots;

    private static readonly PartyRole[] TankSeats = [PartyRole.MainTank, PartyRole.OffTank];
    private static readonly PartyRole[] HealerSeats = [PartyRole.RegenHealer, PartyRole.ShieldHealer];
    private static readonly PartyRole[] NonTanks =
    [
        PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps,
    ];

    private static readonly Dictionary<PartyRole, PartyRole> NaSupportPartnerOf = new()
    {
        [PartyRole.PhysRangedDps] = PartyRole.MainTank, [PartyRole.MeleeDpsB] = PartyRole.ShieldHealer,
        [PartyRole.MeleeDpsA] = PartyRole.OffTank, [PartyRole.CasterDps] = PartyRole.RegenHealer,
    };
    private static readonly Dictionary<PartyRole, PartyRole> LpduSupportPartnerOf = new()
    {
        [PartyRole.PhysRangedDps] = PartyRole.MainTank, [PartyRole.CasterDps] = PartyRole.OffTank,
        [PartyRole.MeleeDpsB] = PartyRole.ShieldHealer, [PartyRole.MeleeDpsA] = PartyRole.RegenHealer,
    };
    private Dictionary<PartyRole, PartyRole> SupportPartnerOf => lpdu ? LpduSupportPartnerOf : NaSupportPartnerOf;

    private TopP6AlphaOmegaState state = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;
    private Rng noise = null!;
    private P6Practice practice;
    private float practiceStart;
    private P6Practice[] sections = [];
    private readonly Dictionary<PartyRole, (float Time, Vector2 Spot)> startSpots = new();
    private readonly List<Hazard> hazards = [];
    private readonly Dictionary<PartyRole, Walk> plannedWalks = new();
    private readonly Dictionary<PartyRole, int> walkOrders = new();
    private readonly Dictionary<PartyRole, Vector2> stepGuides = new();
    private readonly Dictionary<PartyRole, float> flareCardinals = new();

    public void Run(TopP6AlphaOmegaState s, SimWorld simWorld)
    {
        state = s;
        world = simWorld;
        ai = new AiManager(world);
        noise = world.Stream("top-p6-alpha-omega-ai");
        practice = state.Practice;
        practiceStart = TopP6AlphaOmegaPractice.Of(practice).Start;
        sections = [practice];
        startSpots.Clear();
        hazards.Clear();
        plannedWalks.Clear();
        walkOrders.Clear();
        stepGuides.Clear();
        flareCardinals.Clear();
        if (practiceStart > 0f) world.Events.Add(practiceStart, PlaceBotsForPractice);

        Section(P6Practice.CosmoMemory);
        OpenUnderAlphaOmega();

        Section(P6Practice.CosmoArrowOne);
        BaitAutosBeforeCosmoArrowOne();
        DodgeCosmoArrowOne(21.57f, state.Arrows[0].InFirst);
        BaitAutosAfterCosmoDiveOne();

        Section(P6Practice.UnlimitedWaveCannonOne);
        var afterFirstPuddles = RunPuddlesAlongTheWall(55.70f, state.Exaflares[0], 56.9f, FirstPuddleGather, ClockApproach);

        Section(P6Practice.UnlimitedWaveCannonOne, P6Practice.WaveCannonOne);
        LeaveTheLastPuddleForWaveCannonOne(afterFirstPuddles);

        Section(P6Practice.WaveCannonOne);
        TakeWaveCannonOne(afterFirstPuddles);
        BaitAutosAfterWildCharge(91.0f);

        Section(P6Practice.CosmoArrowTwo);
        DodgeCosmoArrowTwo(98.57f, state.Arrows[1].InFirst);
        LineUpForWildCharge(118.8f, state.WaveCannonInvulns[1]);
        BaitAutosAfterWildCharge(125.0f);

        Section(P6Practice.UnlimitedWaveCannonTwo);
        var afterSecondPuddles = RunPuddlesAlongTheWall(132.37f, state.Exaflares[1], 133.4f, SecondPuddleGather, SecondDiveSpot);

        Section(P6Practice.UnlimitedWaveCannonTwo, P6Practice.CosmoDiveTwo);
        TakeCosmoDiveTwo(afterSecondPuddles);

        Section(P6Practice.CosmoDiveTwo);
        BaitAutosAfterCosmoDiveTwo();
        HealersDriftInAfterCosmoDiveTwo();

        Section(P6Practice.CosmoMeteor);
        HealersGatherForCosmoMeteor();
        TakeCosmoMeteor();
        ClumpUnderAlphaOmega(201.5f);

        TakeTheLimitBreakDuties();
        StartPracticeHere();
    }

    private void OpenUnderAlphaOmega()
    {
        Go(0.5f, PartyRole.MainTank, new Vector2(0.5f, -7.5f));
        Go(0.5f, PartyRole.OffTank, lpdu ? new Vector2(13.5f, 0f) : new Vector2(8.5f, 10.5f));
        var spread = SpreadAcross(NonTanks.Length);
        for (var i = 0; i < NonTanks.Length; i++)
            Go(0.5f, NonTanks[i], lpdu ? new Vector2(spread[i], 10f) : Diagonal(-1, 1, 7.5f, spread[i]));
    }

    private void BaitAutosBeforeCosmoArrowOne() => Go(16.0f, PartyRole.OffTank, lpdu ? new Vector2(AutoBaitRing, 0f) : new Vector2(11.2f, 10.6f));

    private void DodgeCosmoArrowOne(float cast, bool inFirst)
    {
        PartyRole[] corner = [state.LeftDiveTank, .. NonTanks, state.RightDiveTank];
        var spread = SpreadAcross(corner.Length, 0.14f);
        for (var i = 0; i < corner.Length; i++)
            DodgeExasquaresInCorner(cast, inFirst, corner[i], FirstArrowCornerX, 1, spread[i]);

        var diveAt = cast + ArrowPulses[inFirst ? 5 : 4] + 1.3f;
        Go(diveAt, state.LeftDiveTank, Compass.Point(DiveTankRing, FirstDiveLeftTankBearing));
        Go(diveAt, state.RightDiveTank, Compass.Point(DiveTankRing, FirstDiveRightTankBearing));
    }

    private void DodgeExasquaresInCorner(float cast, bool inFirst, PartyRole role, int sx, int sz, float spread)
    {
        if (inFirst)
        {
            Go(cast + 1.0f, role, Diagonal(sx, sz, 6.5f, spread));
            Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 3.5f, spread));
            Go(cast + ArrowPulses[2] + 0.05f, role, Diagonal(sx, sz, 11.5f, spread));
            Go(cast + ArrowPulses[5] + 0.1f, role, Diagonal(sx, sz, 8.5f, spread));
            return;
        }
        Go(cast + 1.0f, role, Diagonal(sx, sz, 8.5f, spread));
        Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 11.5f, spread));
        Go(cast + ArrowPulses[2] + 0.1f, role, Diagonal(sx, sz, 8.5f, spread));
        Go(cast + ArrowPulses[3] + 0.1f, role, Diagonal(sx, sz, 11.5f, spread));
        Go(cast + ArrowPulses[4] + 0.1f, role, Diagonal(sx, sz, 8.5f, spread));
    }

    private void BaitAutosAfterCosmoDiveOne()
    {
        Go(45.5f, PartyRole.MainTank, new Vector2(0f, -6.5f));
        var offTankDiveBearing = state.LeftDiveTank == PartyRole.OffTank ? FirstDiveLeftTankBearing : FirstDiveRightTankBearing;
        Go(45.5f, PartyRole.OffTank, Compass.Point(AutoBaitRing, offTankDiveBearing + 20f));
    }

    private float OffTankDiveBearing(float partyBearing)
        => partyBearing + (state.LeftDiveTank == PartyRole.OffTank ? 135f : 235f);

    private float RunPuddlesAlongTheWall(float cast, ExaflareSweep sweep, float gatherAt, int gatherMoment, Func<PartyRole, Vector2> afterwards)
    {
        var free = 45f * (sweep.StartOctant - sweep.Turn);
        var turn = sweep.Turn;
        At(cast, () => SeeTheExaflaresComing(cast, sweep));
        foreach (var role in PerRole.All)
            Go(gatherAt + Stagger(gatherMoment, role, 1.8f), role, Huddle(role, Vector2.Zero, 0.6f));
        for (var wave = 1; wave <= PuddleWaves; wave++)
        {
            var dropped = PuddleDrop(cast, wave);
            At(dropped, () => SeeThePuddlesDrop(dropped + PuddleLands));
            if (wave == PuddleWaves) break;
            var spot = Compass.Point(PuddleRadii[wave], free + turn * PuddleBearings[wave]);
            var nextWave = wave + 1;
            Func<PartyRole, Vector2> then = nextWave < PuddleWaves
                ? role => Huddle(role, Compass.Point(PuddleRadii[nextWave], free + turn * PuddleBearings[nextWave]), 0.6f)
                : afterwards;
            var nextDrop = PuddleDrop(cast, wave + 1);
            LookFirst(dropped + LookAfterDrop, PerRole.All, role => LooseHuddle(role, spot), role => Huddle(role, spot, 0.6f), nextDrop);
            LookAgain(dropped + LookAfterDrop + LookAgainAfter, PerRole.All, nextDrop, nextDrop + LookAfterDrop + MovePrompt, then);
        }
        return PuddleDrop(cast, PuddleWaves);
    }

    private static float PuddleDrop(float cast, int wave) => cast + FirstPuddle + PuddleEvery * (wave - 1);

    private Vector2 ClockApproach(PartyRole role) => Compass.Point(ClockApproachRing, ClockSpots[role]);

    private Vector2 SecondDiveSpot(PartyRole role)
    {
        var partyBearing = SecondDivePartyBearing();
        if (role == state.LeftDiveTank) return Compass.Point(DiveTankRing, partyBearing + 135f);
        if (role == state.RightDiveTank) return Compass.Point(DiveTankRing, partyBearing + 235f);
        return Huddle(role, Compass.Point(DivePartyRing, partyBearing), 0.7f);
    }

    private void LeaveTheLastPuddleForWaveCannonOne(float lastPuddle)
    {
        var protean = lastPuddle + ProteanLineUp;
        LookFirst(lastPuddle + LookAfterDrop, PerRole.All, ClockApproach, ClockApproach, protean);
        LookAgain(lastPuddle + LookAfterDrop + LookAgainAfter, PerRole.All, protean, protean + MovePrompt,
            role => Compass.Point(ProteanRing, ClockSpots[role]));
    }

    private void SeeTheExaflaresComing(float cast, ExaflareSweep sweep)
    {
        hazards.Clear();
        plannedWalks.Clear();
        stepGuides.Clear();
        for (var line = 0; line < ExaflareStarts.Length; line++)
            for (var blast = 0; blast < ExaflareBlasts; blast++)
                hazards.Add(new(Compass.Point(ExaflareFirstRadius - ExaflareStep * blast, 45f * sweep.Octant(line)), ExaflareRadius,
                    cast + ExaflareStarts[line] + (blast == 0 ? ExaflareFirstBlast : ExaflareSecondBlast + ExaflareEvery * (blast - 1))));
    }

    private void SeeThePuddlesDrop(float lands)
    {
        foreach (var role in PerRole.All)
            if (world.Party.Get(role) is { } member && member.IsAlive())
                hazards.Add(new(Live(role), PuddleRadius, lands));
    }

    private void LookFirst(float time, IReadOnlyList<PartyRole> roles, Func<PartyRole, Vector2> guide, Func<PartyRole, Vector2> nominal, float arriveBy)
    {
        if (!Covered)
        {
            foreach (var role in roles) Go(time, role, nominal(role));
            return;
        }
        world.Events.Add(time, () =>
        {
            foreach (var role in roles)
            {
                if (!Drives(role)) continue;
                var spot = stepGuides[role] = guide(role);
                ChooseAndWalk(role, spot, arriveBy, time + LookAgainAfter + MovePrompt, spot, Hesitation());
            }
        });
    }

    private void LookAgain(float time, IReadOnlyList<PartyRole> roles, float arriveBy, float nextDeparts, Func<PartyRole, Vector2> then)
    {
        At(time, () =>
        {
            var now = world.Events.Elapsed;
            hazards.RemoveAll(h => h.Lands <= now);
            foreach (var role in roles)
            {
                if (!Drives(role) || !stepGuides.TryGetValue(role, out var guide)) continue;
                var planned = PlannedWalk(role, now);
                var current = ActualWalk(role, now);
                var afterwards = then(role);
                var reaction = ReactionTime();
                var plan = Choose(current, now + reaction + MovePrompt, guide, arriveBy, nextDeparts, afterwards, hazards);
                var clear = StaysClear(planned, nextDeparts, afterwards, hazards);
                var closer = Vector2.Distance(plan.Spot, guide) < Vector2.Distance(planned.To, guide) - 1f;
                if (clear && (!plan.Safe || !closer)) continue;
                WalkTo(role, plan.Spot, reaction + plan.Delay, current, now);
            }
        });
    }

    private void ChooseAndWalk(PartyRole role, Vector2 guide, float arriveBy, float nextDeparts, Vector2 afterwards, float hesitation)
    {
        var now = world.Events.Elapsed;
        hazards.RemoveAll(h => h.Lands <= now);
        var current = ActualWalk(role, now);
        var plan = Choose(current, now + MovePrompt, guide, arriveBy, nextDeparts, afterwards, hazards);
        var hesitant = Choose(current, now + hesitation + MovePrompt, guide, arriveBy, nextDeparts, afterwards, hazards);
        if (hesitant.Safe && Vector2.Distance(hesitant.Spot, plan.Spot) <= 1f)
            plan = hesitant;
        else
            hesitation = 0f;
        WalkTo(role, plan.Spot, hesitation + plan.Delay, current, now);
    }

    private void WalkTo(PartyRole role, Vector2 spot, float after, Walk current, float now)
    {
        var order = walkOrders[role] = walkOrders.GetValueOrDefault(role) + 1;
        var departs = now + after + MovePrompt;
        plannedWalks[role] = new Walk(current.At(departs), departs, spot, AiManager.RunSpeed);
        world.Events.Add(after + MovePrompt, () =>
        {
            if (walkOrders[role] == order) StepTo(role, spot);
        });
    }

    private Walk PlannedWalk(PartyRole role, float now)
        => plannedWalks.TryGetValue(role, out var walk) && walk.Departs > now ? walk : ActualWalk(role, now);

    private Walk ActualWalk(PartyRole role, float now)
    {
        var here = Live(role);
        if (plannedWalks.TryGetValue(role, out var walk) && walk.Departs <= now && Vector2.Distance(walk.At(now), here) < 1f)
            return new Walk(here, now, walk.To, walk.Speed);
        return Walk.Standing(here, AiManager.RunSpeed);
    }

    private float Hesitation()
        => noise.NextSingle() < LongHesitationChance ? noise.NextSingle(0.25f, 0.6f) : noise.NextSingle(0f, 0.25f);

    private float ReactionTime() => noise.NextSingle(0f, 0.15f);

    private Vector2 LooseHuddle(PartyRole role, Vector2 centre)
        => centre + Compass.Point(noise.NextSingle(0.3f, 1.1f), (int)role * 45f + noise.NextSingle(-20f, 20f));

    private void TakeWaveCannonOne(float lastPuddle)
    {
        foreach (var role in PerRole.All)
            Go(lastPuddle + ProteanLineUp, role, Compass.Point(ProteanRing, ClockSpots[role]));
        LineUpForWildCharge(84.3f, state.WaveCannonInvulns[0]);
    }

    private float SecondDivePartyBearing()
    {
        var sweep = state.Exaflares[1];
        return 45f * (sweep.StartOctant - sweep.Turn) + sweep.Turn * 133f;
    }

    private void TakeCosmoDiveTwo(float lastPuddle)
    {
        var settled = lastPuddle + DiveSettled;
        LookFirst(lastPuddle + 0.07f, NonTanks, SecondDiveSpot, SecondDiveSpot, settled);
        LookAgain(lastPuddle + 0.07f + LookAgainAfter, NonTanks, settled, settled + MovePrompt, SecondDiveSpot);
        LookFirst(lastPuddle + 1.0f, TankSeats, SecondDiveSpot, SecondDiveSpot, settled);
        LookAgain(lastPuddle + 1.0f + LookAgainAfter, TankSeats, settled, settled + MovePrompt, SecondDiveSpot);
        WalkOnToTheSpotOnceTheyLand(settled, PerRole.All, SecondDiveSpot);
    }

    private void WalkOnToTheSpotOnceTheyLand(float time, IReadOnlyList<PartyRole> roles, Func<PartyRole, Vector2> spot)
        => At(time, () =>
        {
            var now = world.Events.Elapsed;
            foreach (var role in roles)
            {
                if (!Drives(role)) continue;
                var destination = spot(role);
                if (Vector2.Distance(PlannedWalk(role, now).To, destination) > OnTheSpot)
                    WalkTo(role, destination, 0f, ActualWalk(role, now), now);
            }
        });

    private void BaitAutosAfterCosmoDiveTwo()
    {
        var partyBearing = SecondDivePartyBearing();
        Go(159.3f, PartyRole.MainTank, Compass.Point(6.5f, partyBearing + 180f));
        Go(159.8f, PartyRole.OffTank, Compass.Point(AutoBaitRing, OffTankDiveBearing(partyBearing) + 20f));
    }

    private void HealersDriftInAfterCosmoDiveTwo()
    {
        var partyBearing = SecondDivePartyBearing();
        foreach (var healer in HealerSeats)
            Go(159.7f + Stagger(HealerDrift, healer, 1.5f), healer, Huddle(healer, Compass.Point(HealerStepInRing, partyBearing), 0.7f));
    }

    private void HealersGatherForCosmoMeteor()
    {
        foreach (var healer in HealerSeats)
            Go(171.2f + Stagger(HealerGather, healer, 0.8f), healer, Huddle(healer, Vector2.Zero, 0.7f));
    }

    private void TakeCosmoMeteor()
    {
        foreach (var role in PerRole.All.Except(HealerSeats))
            Go(173.0f + Stagger(MeteorGather, role, 1.2f), role, Huddle(role, Vector2.Zero, 0.7f));
        foreach (var role in PerRole.All)
            Go(177.8f + (role == PartyRole.CasterDps ? 0f : Stagger(MeteorSpread, role, 0.5f)), role, MeteorSpot(role));
        var middleHealer = state.MeteorMiddleHealer;
        Go(184.2f, middleHealer, Vector2.Normalize(MeteorSpot(middleHealer)) * MiddleHealerStepInRing);
        var otherHealer = middleHealer == PartyRole.RegenHealer ? PartyRole.ShieldHealer : PartyRole.RegenHealer;
        Go(190.8f, otherHealer, Vector2.Normalize(MeteorSpot(otherHealer)) * SecondHealerStepInRing);
        SplitFlaresFromStack(193.5f);
    }

    private Vector2 MeteorSpot(PartyRole role) => NaMeteorSpot(lpdu ? MainTankAndCasterSwapped(role) : role);

    private static PartyRole MainTankAndCasterSwapped(PartyRole role) => role switch
    {
        PartyRole.MainTank => PartyRole.CasterDps,
        PartyRole.CasterDps => PartyRole.MainTank,
        _ => role,
    };

    private static Vector2 NaMeteorSpot(PartyRole role) => role switch
    {
        PartyRole.PhysRangedDps => new Vector2(0f, -15.5f),
        PartyRole.MainTank => new Vector2(10f, -10f),
        PartyRole.ShieldHealer => new Vector2(14f, 0f),
        PartyRole.MeleeDpsB => new Vector2(10f, 10f),
        PartyRole.OffTank => new Vector2(0f, 14f),
        PartyRole.MeleeDpsA => new Vector2(-10.5f, 10.5f),
        PartyRole.RegenHealer => new Vector2(-12f, 0f),
        _ => new Vector2(-10.5f, -10.5f),
    };

    private void SplitFlaresFromStack(float time)
    {
        var flares = state.FlareTargets;
        var stackSouth = flares.Contains(PartyRole.PhysRangedDps);
        var stackBearing = stackSouth ? 180f : 0f;
        var stackSpot = Compass.Point(stackSouth ? 14.5f : 15f, stackBearing);
        var freeCardinals = new[] { 0f, 90f, 180f, 270f }.Where(c => c != stackBearing && !(stackSouth && c == 0f)).ToList();
        var movingFlares = flares.Where(f => !(stackSouth && f == PartyRole.PhysRangedDps)).ToList();
        for (var look = 0f; look <= FlareLooks + 0.01f; look += LookEvery)
            At(time + look, () => TakeTheNearestFreeCardinals(movingFlares, freeCardinals));
        foreach (var role in PerRole.All.Where(r => !flares.Contains(r) && r != PartyRole.PhysRangedDps))
            Go(time, role, Huddle(role, stackSpot, 0.8f));
    }

    private void TakeTheNearestFreeCardinals(IReadOnlyList<PartyRole> flares, IReadOnlyList<float> cardinals)
    {
        foreach (var (role, cardinal) in NearestCardinals(flares, cardinals))
        {
            if (!Drives(role) || flareCardinals.TryGetValue(role, out var taken) && taken == cardinal) continue;
            flareCardinals[role] = cardinal;
            StepTo(role, FlareSpot(cardinal), MovePrompt);
        }
    }

    private static Vector2 FlareSpot(float cardinal) => Compass.Point(MeteorFlareRing, cardinal);

    private List<(PartyRole Role, float Cardinal)> NearestCardinals(IReadOnlyList<PartyRole> flares, IReadOnlyList<float> cardinals)
    {
        var best = new List<(PartyRole, float)>();
        var bestCost = float.MaxValue;
        foreach (var order in Permutations(cardinals.ToList()))
        {
            var cost = 0f;
            var pairs = new List<(PartyRole, float)>();
            for (var i = 0; i < flares.Count && i < order.Count; i++)
            {
                cost += Vector2.Distance(Live(flares[i]), FlareSpot(order[i]));
                pairs.Add((flares[i], order[i]));
            }
            if (cost >= bestCost) continue;
            bestCost = cost;
            best = pairs;
        }
        return best;
    }

    private static IEnumerable<List<float>> Permutations(List<float> items)
    {
        if (items.Count <= 1)
        {
            yield return items;
            yield break;
        }
        for (var i = 0; i < items.Count; i++)
        {
            var rest = items.Where((_, j) => j != i).ToList();
            foreach (var tail in Permutations(rest))
                yield return [items[i], .. tail];
        }
    }

    private void ClumpUnderAlphaOmega(float time)
    {
        foreach (var role in PerRole.All)
            Go(time + Stagger(Clump, role, 2.5f), role, Huddle(role, Vector2.Zero, ClumpRadius));
    }

    private void LineUpForWildCharge(float time, PartyRole invulning)
    {
        Go(time, invulning, new Vector2(0f, 5.4f));
        Go(time, OtherTank(invulning), new Vector2(0f, 7.0f));
        Vector2[] slots = [new(0f, 9.3f), new(0.4f, 9.8f), new(-0.4f, 10.0f), new(0f, 10.5f), new(0.4f, 10.9f), new(-0.4f, 11.2f)];
        for (var i = 0; i < NonTanks.Length; i++)
            Go(time, NonTanks[i], slots[i]);
    }

    private static PartyRole OtherTank(PartyRole tank) => tank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;

    private void BaitAutosAfterWildCharge(float time)
    {
        Go(time, PartyRole.MainTank, new Vector2(0f, -6.5f));
        Go(time + 0.5f, PartyRole.OffTank, Compass.Point(AutoBaitRing, 138f));
    }

    private void DodgeCosmoArrowTwo(float cast, bool inFirst)
    {
        foreach (var (dps, support) in SupportPartnerOf)
        {
            var bearing = ClockSpots[dps];
            var sx = MathF.Sign(MathF.Sin(bearing * MathF.PI / 180f));
            var sz = -MathF.Sign(MathF.Cos(bearing * MathF.PI / 180f));
            if (lpdu)
            {
                DodgeExasquaresIntoLane(cast, inFirst, support, sx, sz, northSouthLane: true);
                DodgeExasquaresIntoLane(cast, inFirst, dps, sx, sz, northSouthLane: false);
                continue;
            }
            DodgeExasquaresAsDps(cast, inFirst, dps, sx, sz);
            DodgeExasquaresAsSupport(cast, inFirst, support, sx, sz, ClockSpots[support]);
        }
    }

    private void DodgeExasquaresIntoLane(float cast, bool inFirst, PartyRole role, int sx, int sz, bool northSouthLane)
    {
        var proteanOne = cast + 17.14f;
        Vector2 Beside(float along, float outward) => northSouthLane ? new(sx * along, sz * outward) : new(sx * outward, sz * along);
        if (inFirst)
        {
            Go(cast + 1.0f, role, Beside(6.5f, 7f));
            Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 3.5f, 0f));
            Go(cast + ArrowPulses[2] + 0.05f, role, Beside(6f, 12f));
            Go(cast + ArrowPulses[4] + 0.1f, role, Beside(LaneOffset, 13f));
            Go(cast + ArrowPulses[5] + 0.1f, role, Beside(LaneOffset, 8.5f));
            return;
        }
        Go(cast + 1.0f, role, Beside(7f, 8f));
        Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 11.5f, 0f));
        Go(cast + ArrowPulses[2] + 0.1f, role, Beside(5.5f, 9f));
        Go(cast + ArrowPulses[3] + 0.1f, role, Beside(LaneOffset, 12f));
        Go(proteanOne + 0.05f, role, Beside(LaneOffset, 8f));
    }

    private void DodgeExasquaresAsDps(float cast, bool inFirst, PartyRole role, int sx, int sz)
    {
        var proteanOne = cast + 17.14f;
        if (inFirst)
        {
            Go(cast + 1.0f, role, Diagonal(sx, sz, 6.5f, 0f));
            Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 3.5f, 0f));
            Go(cast + ArrowPulses[2] + 0.05f, role, Diagonal(sx, sz, 11.5f, 0f));
            Go(cast + ArrowPulses[5] + 0.1f, role, Diagonal(sx, sz, 8.5f, 0f));
            return;
        }
        Go(cast + 1.0f, role, Diagonal(sx, sz, 8.5f, 0f));
        Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 11.5f, 0f));
        Go(cast + ArrowPulses[2] + 0.1f, role, Diagonal(sx, sz, 8.5f, 0f));
        Go(cast + ArrowPulses[3] + 0.1f, role, Diagonal(sx, sz, 11f, 0f));
        Go(proteanOne + 0.05f, role, Diagonal(sx, sz, 8f, 0f));
    }

    private void DodgeExasquaresAsSupport(float cast, bool inFirst, PartyRole role, int sx, int sz, float cardinal)
    {
        var proteanOne = cast + 17.14f;
        var toCardinal = Compass.Point(1f, cardinal);
        var cx = (int)MathF.Round(toCardinal.X);
        var cz = (int)MathF.Round(toCardinal.Y);
        Vector2 Beside(float along, float outward) => cx != 0 ? new(cx * outward, sz * along) : new(sx * along, cz * outward);
        if (inFirst)
        {
            Go(cast + 1.0f, role, Beside(6.5f, 7f));
            Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 3.5f, 0f));
            Go(cast + ArrowPulses[2] + 0.05f, role, Beside(6f, 12f));
            Go(cast + ArrowPulses[4] + 0.1f, role, Compass.Point(13.5f, cardinal));
            Go(cast + ArrowPulses[5] + 0.1f, role, Compass.Point(8.5f, cardinal));
            return;
        }
        Go(cast + 1.0f, role, Beside(7f, 8f));
        Go(cast + ArrowPulses[0] + 0.1f, role, Diagonal(sx, sz, 11.5f, 0f));
        Go(cast + ArrowPulses[2] + 0.1f, role, Beside(5.5f, 9f));
        Go(cast + ArrowPulses[3] + 0.1f, role, Compass.Point(12f, cardinal));
        Go(proteanOne + 0.05f, role, Compass.Point(8f, cardinal));
    }

    private void TakeTheLimitBreakDuties()
    {
        foreach (var duty in state.LimitBreakDuties)
        {
            Section(TopP6AlphaOmegaPractice.MechanicAt(duty.At));
            At(duty.At, () => PressOnceTheGaugeIsFull(duty, 0f));
        }
    }

    private void PressOnceTheGaugeIsFull(LimitBreakDuty duty, float waited)
    {
        if (world.Party.Get(duty.Role) is not { } member || !member.IsAlive()) return;
        if (GaugeIsFull())
        {
            if (StillLockedAt(member, duty.DoneBy)) return;
            if (world.Party.UseLimitBreak(duty.Role, TargetOf(duty.Kind), mechanic: true)) return;
        }
        if (waited < LimitBreakDuty.Patience)
            world.Events.Add(LimitBreakDuty.RetryEvery, () => PressOnceTheGaugeIsFull(duty, waited + LimitBreakDuty.RetryEvery));
    }

    private static bool GaugeIsFull()
        => Natives.LimitBreak.Read() is { BarCount: > 0 } gauge && gauge.CurrentUnits >= gauge.BarCount * gauge.BarUnits;

    private bool StillLockedAt(SimCharacter member, float doneBy)
    {
        var actionId = member is ISimPartyMember seat ? LimitBreakHandler.ActionId(seat.ClassJob, 3) : 0u;
        if (actionId == 0) return false;
        var bar = Natives.Data.Action(actionId)?.CastSeconds ?? 0f;
        return world.Events.Elapsed + MathF.Max(0f, bar - LimitBreakHandler.EffectLead) + LimitBreakHandler.FinisherLock(actionId) > doneBy;
    }

    private CastTarget TargetOf(LimitBreakKind kind) => kind switch
    {
        LimitBreakKind.Melee or LimitBreakKind.PhysRanged => state.Objects.AlphaOmega,
        LimitBreakKind.Caster => Vector3.Zero,
        _ => default,
    };

    private static Vector2 Diagonal(int sx, int sz, float a, float spread)
        => new(sx * a + spread * sz / MathF.Sqrt(2f), sz * a - spread * sx / MathF.Sqrt(2f));

    private static Vector2 Huddle(PartyRole role, Vector2 centre, float radius) => centre + Compass.Point(radius, (int)role * 45f);

    private static float[] SpreadAcross(int count, float step = 0.4f)
        => Enumerable.Range(0, count).Select(i => (i - (count - 1) / 2f) * step).ToArray();

    private void Section(params P6Practice[] mechanics) => sections = mechanics;

    private bool Covered => practice == P6Practice.WholePhase || sections.Contains(practice) || state.KeepsGoing && sections.Any(s => s > practice);

    private void StartPracticeHere() => sections = [practice];

    private void PlaceBotsForPractice()
    {
        foreach (var (role, (_, spot)) in startSpots)
            if (Drives(role) && world.Party.Get(role) is { } bot)
                bot.SetPosition(new Placement(new Vector3(spot.X, 0f, spot.Y), bot.Rotation));
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (Covered) world.Events.Add(time, action, file, line);
    }

    private void Go(float time, PartyRole role, Vector2 spot, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (Covered) ai.Move(time + MovePrompt, () => AiMove.Single(role, spot), jitter: SpotJitter, file: file, line: line);
        else if (time < practiceStart && (!startSpots.TryGetValue(role, out var known) || time >= known.Time)) startSpots[role] = (time, spot);
    }

    private void StepTo(PartyRole role, Vector2 spot, float after = 0f)
    {
        if (after > 0f)
        {
            world.Events.Add(after, () => StepTo(role, spot));
            return;
        }
        if (world.Party.Get(role) is not { } member || !member.IsAlive()) return;
        var jitter = Compass.Point(SpotJitter * MathF.Sqrt(noise.NextSingle()), 360f * noise.NextSingle());
        member.MoveTo(new Vector3(spot.X + jitter.X, 0f, spot.Y + jitter.Y), AiManager.RunSpeed);
    }

    private float Stagger(int moment, PartyRole role, float spread) => spread * state.Reaction(moment, role);

    private bool Drives(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() && world.Party.IsDrivenHere(member);

    private Vector2 Live(PartyRole role)
        => world.Party.Get(role) is { } member ? new Vector2(member.Position.X, member.Position.Z) : Vector2.Zero;

    private readonly record struct Hazard(Vector2 Centre, float Radius, float Lands);

    private readonly record struct Walk(Vector2 From, float Departs, Vector2 To, float Speed)
    {
        public Vector2 At(float time)
        {
            var leg = To - From;
            var length = leg.Length();
            if (time <= Departs || length < 1e-4f) return time <= Departs ? From : To;
            return From + leg * MathF.Min(1f, Speed * (time - Departs) / length);
        }

        public float Arrival => Departs + Vector2.Distance(From, To) / Speed;

        public static Walk Standing(Vector2 at, float speed) => new(at, 0f, at, speed);
    }

    private static (Vector2 Spot, float Delay, bool Safe) Choose(Walk current, float departs, Vector2 guide, float arriveBy, float nextDeparts,
        Vector2 thenGuide, IReadOnlyList<Hazard> threats)
    {
        var from = current.At(departs);
        var along = guide - from;
        along = along.LengthSquared() > 0.01f ? Vector2.Normalize(along) : guide.LengthSquared() > 0.01f ? Vector2.Normalize(guide) : Vector2.UnitY;
        var side = new Vector2(-along.Y, along.X);
        var spots = new List<Vector2>();
        foreach (var forward in Shifts)
        foreach (var sideways in Shifts)
            spots.Add(InsideTheWall(guide + along * forward + side * sideways));
        foreach (var hop in Hops)
            for (var k = 0; k < HopBearings; k++)
                spots.Add(InsideTheWall(from + Compass.Point(hop, 360f * k / HopBearings)));
        var best = (Spot: guide, Delay: 0f, Safe: false, Slack: float.MinValue, Cost: float.MaxValue);
        foreach (var spot in spots)
        {
            var shift = Vector2.Distance(spot, guide);
            foreach (var delay in Delays)
            {
                var turn = departs + delay;
                var next = new Walk(current.At(turn), turn, spot, current.Speed);
                var then = new Walk(next.At(nextDeparts), nextDeparts, thenGuide, current.Speed);
                var slack = Slack(current, next, then, threats);
                var cost = shift + DelayCost * delay + LateCost * MathF.Max(0f, next.Arrival - arriveBy);
                var safe = slack >= 0f;
                if (safe && (!best.Safe || cost < best.Cost) || !safe && !best.Safe && slack > best.Slack)
                    best = (spot, delay, safe, slack, cost);
            }
        }
        return (best.Spot, best.Delay, best.Safe);
    }

    private static bool StaysClear(Walk current, float nextDeparts, Vector2 thenGuide, IReadOnlyList<Hazard> threats)
        => Slack(current, current, new Walk(current.At(nextDeparts), nextDeparts, thenGuide, current.Speed), threats) >= 0f;

    private static float Slack(Walk current, Walk next, Walk then, IReadOnlyList<Hazard> threats)
    {
        var slack = float.MaxValue;
        foreach (var hazard in threats)
        {
            var needed = hazard.Radius + HazardMargin;
            var room = Vector2.Distance(PositionAt(current, next, then, hazard.Lands), hazard.Centre) - needed;
            if (hazard.Lands > then.Departs)
                room = MathF.Max(room, Vector2.Distance(then.From, hazard.Centre) - needed + EscapeShare * then.Speed * (hazard.Lands - then.Departs));
            slack = MathF.Min(slack, room);
        }
        return slack;
    }

    private static Vector2 PositionAt(Walk current, Walk next, Walk then, float time)
        => time < next.Departs ? current.At(time) : time < then.Departs ? next.At(time) : then.At(time);

    private static Vector2 InsideTheWall(Vector2 spot) => spot.Length() > WallReach ? spot * (WallReach / spot.Length()) : spot;
}

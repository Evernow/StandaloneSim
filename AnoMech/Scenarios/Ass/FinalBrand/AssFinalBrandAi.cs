using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.AssConstants;
using static AnoMech.Scenarios.Ass.FinalBrand.AssFinalBrandRollsExtensions;
using static AnoMech.Scenarios.Ass.FinalBrand.AssFinalBrand;

namespace AnoMech.Scenarios.Ass.FinalBrand;

public sealed class AssFinalBrandAi
{
    private const float Poll = 0.05f;
    private const float BaitAside = 1.2f;
    private const float WireClearance = InfernLaser.BeamHalfWidth + 0.5f;
    private const float FanMarginDegrees = 7f;
    private const float RodConeMarginDegrees = 8f;
    private const float MinFanRadius = 2.5f;
    private const float RoomMargin = 1f;
    private const float ConeVulnerabilityShows = 2f;
    private const float RodTwoDeadline = 41.8f;
    private const float RodThreeDeadline = 51.5f;
    private const float RodFourDeadline = 62.1f;
    private const float FastFansLand = CastShadowAt + 5.8f;
    private const float SlowFansLand = CastShadowAt + 7.8f;
    private const float OuterPuddleSpot = 9.5f;
    private const float InnerPuddleEscape = 2.5f;

    private Rolls<AssFinalBrandRolls> rolls = null!;
    private SimWorld world = null!;
    private ZelessClock clock = null!;
    private AiManager ai = null!;
    private LastStep lastStep = null!;
    private Vector3 firstOut;
    private Vector3 thirdOut;
    private readonly int[] breaksSeen = new int[5];
    private readonly bool[] vulnerabilityShown = new bool[5];
    private readonly float[] secondsLeftShown = new float[5];
    private readonly float[] breakCountedAt = new float[5];

    public void Run(Rolls<AssFinalBrandRolls> rollsParam, SimWorld worldParam, ZelessClock clockParam)
    {
        rolls = rollsParam;
        world = worldParam;
        clock = clockParam;
        ai = new AiManager(world);
        lastStep = new LastStep(world, Walk);
        firstOut = rolls.FirstBeacon.Outward;
        thirdOut = rolls.ThirdBeaconSide.Outward;
        Array.Clear(breaksSeen);
        Array.Clear(vulnerabilityShown);
        Array.Clear(secondsLeftShown);
        Array.Fill(breakCountedAt, float.NegativeInfinity);
        clock.At(FlamesAt, WatchBreaks);

        ai.MoveOnceShown(clock.OnTheRunClock(BrandsAt + 0.6f), EveryoneShowsTheirBrand, () => ByRole(StartSpots()), jitter: 0f);

        Holder1(role =>
        {
            Once(FlamesAt + 0.07f, () => true, 0f, () => MoveOne(role, P(WireOffset(1), 0.6f)));
            Once(WaveAt[0] + 0.6f, () => BreaksSeen(3) >= 1, 5f, () => MoveOne(role, P(-1.6f, BaitAside)));
            Once(WaveAt[0] + 0.6f, () => BreaksSeen(4) >= 1, RodTwoDeadline - WaveAt[0] - 0.6f, () => MoveOne(role, P(-BeaconSide.Ring, BaitAside)));
            Once(PuddlesAt + 0.05f, () => true, 0f, () => MoveOne(role, P(0f, BaitAside)));
            Once(PuddlesAt + 0.1f, () => !Vulnerable(role) && BreaksSeen(4) >= 1, 5f, () =>
            {
                MoveOne(role, P(0f, WireOffset(1)));
                Once(clock.Now, () => BreaksSeen(1) >= 2, 4f, () => MoveOne(role, P(0f, BaitAside)));
            });
        });
        Holder2(role =>
        {
            Once(FlamesAt, () => BreaksSeen(1) >= 1, 6f, () => MoveOne(role, P(WireOffset(2), -0.6f)));
            Once(WaveAt[0] + 0.6f, () => BreaksSeen(3) >= 1, 5f, () => MoveOne(role, P(-1.6f, -BaitAside)));
            Once(WaveAt[0] + 0.6f, () => BreaksSeen(4) >= 1, RodTwoDeadline - WaveAt[0] - 0.6f, () => MoveOne(role, P(-BeaconSide.Ring, -BaitAside)));
            Once(PuddlesAt + 0.05f, () => true, 0f, () => MoveOne(role, P(-1f, 0.8f)));
            Once(PuddlesAt + 0.1f, () => !Vulnerable(role) && BreaksSeen(1) >= 2, 8f, () =>
            {
                MoveOne(role, P(-1f, WireOffset(2)));
                Once(clock.Now, () => BreaksSeen(2) >= 2, 4f, () => MoveOne(role, P(-1f, 0.8f)));
            });
        });
        Holder3(role => BaitThenBreakFarSide(role, 3, BaitAside));
        Holder4(role => BaitThenBreakFarSide(role, 4, -BaitAside));

        CastShadowAndLastRod();
        clock.At(WaveAt[3] + 0.6f, lastStep.Forget);
        ai.Move(clock.OnTheRunClock(WaveAt[3] + 0.6f), () => ByRole(AssZone.Instance.SeatOrder.ToDictionary(role => role, FractureSpot)));
    }

    private void BaitThenBreakFarSide(PartyRole role, int number, float side)
    {
        Once(WaveAt[0], () => Vulnerable(role) && BreaksSeen(2) >= 1, 8f, () =>
        {
            MoveOne(role, P(-1.4f, side));
            Once(clock.Now, () => !Vulnerable(role) && (number == 3 || BreaksSeen(3) >= 1), 6f, () =>
            {
                MoveOne(role, P(WireOffset(number), side));
                Once(clock.Now, () => BreaksSeen(number) >= 1, 4f, () => MoveOne(role, P(OuterPuddleSpot, side)));
            });
        });
        Once(PuddlesAt + 0.05f, () => true, 0f, () => MoveOne(role, P(InnerPuddleEscape, side)));
        Once(PuddlesAt + 0.1f, () => BreaksSeen(2) >= 2, RodThreeDeadline - PuddlesAt - 0.1f, () => MoveOne(role, P(side, BeaconSide.Ring)));
    }

    private void CastShadowAndLastRod()
    {
        var fans = rolls.Fans;
        var thirdBreak = OnLine(WireOffset(3), p => FanMargin(p, fans.SlowHeadings), P(BaitAside, BeaconSide.Ring));
        var fourthWait = Best(NearCentre(-1.75f).Where(p => FanMargin(p, fans.SlowHeadings) >= FanMarginDegrees), P(-BaitAside, BeaconSide.Ring));
        var fourthBreak = OnLine(WireOffset(4), p => FanMargin(p, fans.FastHeadings), fourthWait);
        var fourthFastWait = Best(NearCentre(-1.75f).Where(p => FanMargin(p, fans.FastHeadings) >= FanMarginDegrees), fourthWait);
        var thirdFast = Best(ZelessGeometry.Grid(RoomMargin)
            .Where(p => FanMargin(p, fans.FastHeadings) >= FanMarginDegrees && p.Length() >= MinFanRadius
                && C(p) >= WireOffset(4) + WireClearance && ClearOfLastRod(p)), thirdBreak);
        var oneSlow = Best(NearCentre(-1.75f).Where(p => FanMargin(p, fans.SlowHeadings) >= FanMarginDegrees && A(p) >= 0f), P(0f, BaitAside));
        var twoSlow = Best(NearCentre(-1.75f).Where(p => FanMargin(p, fans.SlowHeadings) >= FanMarginDegrees && A(p) <= 0f), P(-1f, 0.8f));
        var oneFast = Best(NearCentre(-1.75f).Where(p => FanMargin(p, fans.FastHeadings) >= FanMarginDegrees), oneSlow);
        var twoFast = Best(NearCentre(-1.75f).Where(p => FanMargin(p, fans.FastHeadings) >= FanMarginDegrees), twoSlow);

        Holder3(role =>
        {
            Once(WaveAt[2], () => Vulnerable(role), 3f, () =>
            {
                MoveOne(role, P(A(thirdBreak), -1.6f));
                Once(clock.Now, () => !Vulnerable(role) && BreaksSeen(2) >= 2, 5f, () => MoveOne(role, thirdBreak));
            });
            Once(FastFansLand + 0.1f, () => true, 0f, () => MoveOne(role, thirdFast));
            Once(SlowFansLand + 0.1f, () => true, 0f, () => MoveOne(role, P(BaitAside + 0.3f, 2f)));
        });
        Holder4(role =>
        {
            Once(WaveAt[2], () => Vulnerable(role), 3f, () => MoveOne(role, fourthWait));
            Once(FastFansLand + 0.1f, () => true, 0f, () =>
            {
                if (BreaksSeen(3) >= 2 && !Vulnerable(role)) MoveOne(role, fourthBreak);
                else
                {
                    MoveOne(role, fourthFastWait);
                    Once(SlowFansLand + 0.1f, () => BreaksSeen(3) >= 2 && !Vulnerable(role), 2f, () => MoveOne(role, P(A(fourthFastWait), WireOffset(4))));
                }
                Once(clock.Now, () => BreaksSeen(4) >= 2, 4f,
                    () => Once(SlowFansLand + 0.1f, () => true, 0f, () => MoveOne(role, P(-BaitAside - 0.3f, 2f))));
            });
        });
        Holder1(role => DodgeFansThenBaitLastRod(role, oneSlow, oneFast, BaitAside));
        Holder2(role => DodgeFansThenBaitLastRod(role, twoSlow, twoFast, -BaitAside));
    }

    private void DodgeFansThenBaitLastRod(PartyRole role, Vector3 slow, Vector3 fast, float side)
    {
        Once(WaveAt[2] + 0.6f, () => true, 0f, () => MoveOne(role, slow));
        Once(FastFansLand + 0.1f, () => true, 0f, () => MoveOne(role, fast));
        Once(SlowFansLand + 0.1f, () => BreaksSeen(4) >= 2, RodFourDeadline - SlowFansLand - 0.1f, () => MoveOne(role, P(side, -BeaconSide.Ring)));
    }

    private Vector3 P(float a, float c) => a * firstOut + c * thirdOut;

    private float A(Vector3 p) => Vector3.Dot(p, firstOut);

    private float C(Vector3 p) => Vector3.Dot(p, thirdOut);

    private Dictionary<PartyRole, Vector3> StartSpots()
    {
        var spots = new Dictionary<PartyRole, Vector3>();
        foreach (var role in AssZone.Instance.SeatOrder)
            if (rolls.Brands.TryGet(role, out var brand))
                spots[role] = brand.Number switch
                {
                    1 => P(1.2f, 0.6f),
                    2 => P(1.2f, -0.6f),
                    3 => P(BeaconSide.Ring, BaitAside),
                    _ => P(BeaconSide.Ring, -BaitAside),
                };
        return spots;
    }

    private IEnumerable<Vector3> NearCentre(float lowestC)
        => ZelessGeometry.Grid(RoomMargin).Where(p => p.Length() >= MinFanRadius && MathF.Abs(A(p)) <= 4.5f
            && C(p) >= lowestC && C(p) <= 2f && ClearOfLastRod(p));

    private Vector3 OnLine(float c, Func<Vector3, float> margin, Vector3 near)
    {
        var line = Enumerable.Range(-80, 161).Select(i => P(i * 0.25f, c))
            .Where(p => ZelessGeometry.InArena(p, RoomMargin) && p.Length() >= MinFanRadius && margin(p) >= FanMarginDegrees);
        return Best(line, near);
    }

    private static Vector3 Best(IEnumerable<Vector3> candidates, Vector3 near)
        => candidates.DefaultIfEmpty(near).MinBy(p => Vector3.DistanceSquared(p, near));

    private static float FanMargin(Vector3 p, IEnumerable<float> fans)
    {
        var heading = MathF.Atan2(p.X, p.Z);
        return fans.Max(fan => CastShadowFans.HalfAngle - ZelessGeometry.AngleBetween(heading, fan)) * 180f / MathF.PI;
    }

    private bool ClearOfLastRod(Vector3 p)
    {
        var fromRod = p - P(0f, -BeaconSide.Ring);
        var degrees = MathF.Atan2(MathF.Abs(C(fromRod)), MathF.Abs(A(fromRod))) * 180f / MathF.PI;
        return degrees >= 45f + RodConeMarginDegrees;
    }

    private void WatchBreaks()
    {
        var now = clock.Now;
        for (var number = 1; number <= 4; number++)
        {
            var member = Holder(number);
            var shown = member is not null && member.ShowsStatus(StatusId.MagicVulnerabilityUp);
            var left = member is not null && shown ? SecondsLeft(member, StatusId.MagicVulnerabilityUp) : 0f;
            var fresh = shown && !vulnerabilityShown[number] && !BaitingAt(number, now);
            var renewed = shown && vulnerabilityShown[number] && left > secondsLeftShown[number] + 3f && now - breakCountedAt[number] > 1f;
            if (fresh || renewed)
            {
                breaksSeen[number]++;
                breakCountedAt[number] = now;
            }
            vulnerabilityShown[number] = shown;
            secondsLeftShown[number] = left;
        }
        if (now < KilledAt) world.Events.Add(Poll, WatchBreaks);
    }

    private int BreaksSeen(int number) => breaksSeen[number];

    private static float SecondsLeft(SimCharacter member, ushort statusId)
        => member.Proxy is { Exists: true } chara && chara.FindStatus(statusId) is { } slot ? slot.RemainingTime : 0f;

    private static bool BaitingAt(int number, float time)
        => Enumerable.Range(0, 4).Any(k => (k % 2 == 0) == (number >= 3) && time >= WaveAt[k] && time <= WaveAt[k] + ConeVulnerabilityShows);

    private SimCharacter? Holder(int number)
        => rolls.Brands.Holders(BrandNumber.All[number - 1]) is [var role] && world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private bool Vulnerable(PartyRole role)
        => world.Party.Get(role) is { } member && member.ShowsStatus(StatusId.MagicVulnerabilityUp);

    private bool EveryoneShowsTheirBrand()
        => AssZone.Instance.SeatOrder.All(role => world.Party.Get(role) is not { } member || !member.IsAlive()
            || BrandNumber.All.Any(brand => member.ShowsStatus(StatusId.Brand(brand.Number))));

    private void Holder1(Action<PartyRole> plan) => ForHolder(1, plan);
    private void Holder2(Action<PartyRole> plan) => ForHolder(2, plan);
    private void Holder3(Action<PartyRole> plan) => ForHolder(3, plan);
    private void Holder4(Action<PartyRole> plan) => ForHolder(4, plan);

    private void ForHolder(int number, Action<PartyRole> plan)
    {
        if (rolls.Brands.Holders(BrandNumber.All[number - 1]) is [var role]) plan(role);
    }

    private void Once(float at, Func<bool> ready, float maxWait, Action then)
    {
        var waited = 0f;
        void Try()
        {
            if (!ready() && waited < maxWait)
            {
                waited += Poll;
                world.Events.Add(Poll, Try);
                return;
            }
            then();
        }
        world.Events.Add(Math.Max(0f, at - clock.Now), Try);
    }

    private static Vector3 FractureSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new Vector3(0f, 0f, -5f),
        PartyRole.RegenHealer => new Vector3(-2.5f, 0f, 5f),
        PartyRole.MeleeDpsA => new Vector3(0f, 0f, 4f),
        _ => new Vector3(2.5f, 0f, 5f),
    };

    private void MoveOne(PartyRole role, Vector3 spot) => lastStep.WalkTo(role, spot);

    private void Walk(PartyRole role, Vector3 spot) => ai.Move(0f, () => ByRole(new Dictionary<PartyRole, Vector3> { [role] = spot }), jitter: 0f);

    private static IAiMove ByRole(IReadOnlyDictionary<PartyRole, Vector3> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => spots.TryGetValue(role, out var p) ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

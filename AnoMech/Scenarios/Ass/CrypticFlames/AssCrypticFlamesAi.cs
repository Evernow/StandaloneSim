using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Ass.AssConstants;
using static AnoMech.Scenarios.Ass.CrypticFlames.AssCrypticFlamesScenario;

namespace AnoMech.Scenarios.Ass.CrypticFlames;

public sealed class AssCrypticFlamesAi : IScenarioAi<Rolls<AssCrypticFlamesRolls>>
{
    public string Name => "NA PF";
    public string Group => "NA";

    private const float BeamClearance = InfernLaser.BeamHalfWidth + 0.5f;
    private const float MirrorLineClearance = 5.6f;
    private const float RoomMargin = 1f;
    private const float FanMarginDegrees = 7f;
    private const float Poll = 0.05f;
    private static readonly float[] FirstWallTurns = [23.7f, 25.1f, 26.5f, 27.9f];
    private static readonly float[] SecondWallTurns = [37.6f, 38.9f, 40.2f, 41.5f];
    private const float LeaveForTheLaneFrom = 28.2f;
    private const float LastBreakerStepsBackFirst = 0.3f;
    private const float FastFanSpotAt = 35.6f;

    private Rolls<AssCrypticFlamesRolls> rolls = null!;
    private SimWorld world = null!;
    private AiManager ai = null!;

    public void Run(Rolls<AssCrypticFlamesRolls> rollsParam, SimWorld worldParam)
    {
        rolls = rollsParam;
        world = worldParam;
        ai = new AiManager(world);
        var southWest = FanSpots(southWest: true);
        var northEast = FanSpots(southWest: false);
        (Vector3 Slow, Vector3 Fast) Side(PartyRole role) => IsSouthWest(role) ? southWest : northEast;
        ai.MoveOnceShown(BrandsAt + 0.6f, EveryoneShowsTheirBrand, () => ByRole(IdleSpots()), jitter: 0f);
        foreach (var role in AssZone.Instance.SeatOrder)
        {
            if (!rolls.Brands.TryGet(role, out var brand)) continue;
            var number = brand.Number;
            StepIntoTheBeamInTurn(role, number, FirstWallTurns[number - 1], FirstWallSpot(role), IdleSpot(role));
            StepIntoTheBeamInTurn(role, number, SecondWallTurns[number - 1], () => SecondWallSpot(role, Side(role).Fast), null);
        }
        Once(LeaveForTheLaneFrom, () => HolderShowsVulnerability(4), 5f,
            () => world.Events.Add(LastBreakerStepsBackFirst, () => MoveEach(role => Side(role).Slow)));
        ai.Move(FastFanSpotAt, () => ByRole(AssZone.Instance.SeatOrder.ToDictionary(role => role, role => Side(role).Fast)), jitter: 0f);
        ai.Move(SecondMirrorsAt + 0.6f, () => ByRole(FractureSpots()));
    }

    private bool EveryoneShowsTheirBrand()
        => AssZone.Instance.SeatOrder.All(role => world.Party.Get(role) is not { } member || !member.IsAlive()
            || BrandNumber.All.Any(brand => member.ShowsStatus(StatusId.Brand(brand.Number))));

    private PartyRole? Holder(int number)
        => rolls.Brands.Holders(BrandNumber.All[number - 1]) is [var role] ? role : null;

    private bool HolderShowsVulnerability(int number)
        => Holder(number) is { } role && world.Party.Get(role) is { } member && (!member.IsAlive() || member.ShowsStatus(StatusId.MagicVulnerabilityUp));

    private bool ShowsFlame(PartyRole role)
        => world.Party.Get(role) is { } member && member.IsAlive() && BrandNumber.All.Any(brand => member.ShowsStatus(StatusId.Flame(brand.Number)));

    private void StepIntoTheBeamInTurn(PartyRole role, int number, float turn, Func<Vector3> beamSpot, Vector3? backTo)
    {
        Once(turn, () => number == 1 || HolderShowsVulnerability(number - 1), 6f, () =>
        {
            MoveOne(role, beamSpot());
            Once(world.Events.Elapsed + Poll, () => world.Party.Get(role) is not { } me || me.ShowsStatus(StatusId.MagicVulnerabilityUp), 4f, () =>
            {
                if (backTo is { } idle) MoveOne(role, idle);
                else Once(world.Events.Elapsed + Poll, () => !ShowsFlame(role), 2f, () => MoveOne(role, SecondLaneSpot(role)));
            });
        });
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
        world.Events.Add(Math.Max(0f, at - world.Events.Elapsed), Try);
    }

    private void MoveOne(PartyRole role, Vector3 spot) => ai.Move(0f, () => ByRole(new Dictionary<PartyRole, Vector3> { [role] = spot }), jitter: 0f);

    private void MoveEach(Func<PartyRole, Vector3> spot)
        => ai.Move(0f, () => ByRole(AssZone.Instance.SeatOrder.ToDictionary(role => role, spot)), jitter: 0f);

    private int WestToEastIndex(PartyRole role)
        => rolls.Brands.TryGet(role, out var brand) ? Array.IndexOf(rolls.Order.WestToEast, brand.Number) : 0;

    private bool IsSouthWest(PartyRole role) => WestToEastIndex(role) < 2;

    private bool IsOuter(PartyRole role) => WestToEastIndex(role) is 0 or 3;

    private Vector3 IdleSpot(PartyRole role)
    {
        var distance = IsOuter(role) ? 5.5f : 7.5f;
        return IsSouthWest(role) ? new Vector3(-distance, 0f, distance) : new Vector3(distance, 0f, -distance);
    }

    private Dictionary<PartyRole, Vector3> IdleSpots() => AssZone.Instance.SeatOrder.ToDictionary(role => role, IdleSpot);

    private bool EastWallFirst => rolls.First.West;

    private float SouthWallX(PartyRole role) => LaserOrder.Offsets[WestToEastIndex(role)];

    private Func<Vector3> FirstWallSpot(PartyRole role)
    {
        var idle = IdleSpot(role);
        return () => EastWallFirst ? new Vector3(idle.X, 0f, -SouthWallX(role)) : new Vector3(SouthWallX(role), 0f, idle.Z);
    }

    private Vector3 SecondWallSpot(PartyRole role, Vector3 from)
        => EastWallFirst ? new Vector3(SouthWallX(role), 0f, from.Z) : new Vector3(from.X, 0f, -SouthWallX(role));

    private bool OnOwnSideOfTheStandingBeams(Vector3 p, bool southWest)
        => EastWallFirst
            ? southWest ? p.X <= -(3f + BeamClearance) : p.X >= 3f + BeamClearance
            : southWest ? p.Z >= 3f + BeamClearance : p.Z <= -(3f + BeamClearance);

    private static bool ClearOfMirrorLines(Vector3 p, IEnumerable<Mirror> mirrors)
        => mirrors.All(m => (m.RunsEastWest ? MathF.Abs(p.Z - m.Position.Z) : MathF.Abs(p.X - m.Position.X)) >= MirrorLineClearance);

    private static float FanMargin(float heading, IEnumerable<float> fans)
        => fans.Max(fan => CastShadowFans.HalfAngle - ZelessGeometry.AngleBetween(heading, fan)) * 180f / MathF.PI;

    private (Vector3 Slow, Vector3 Fast) FanSpots(bool southWest)
    {
        var fans = rolls.Fans;
        var best = (Score: float.MinValue, Slow: Vector3.Zero, Fast: Vector3.Zero);
        foreach (var slow in ZelessGeometry.Grid(RoomMargin))
        {
            if (!ClearOfMirrorLines(slow, rolls.FirstSet) || !OnOwnSideOfTheStandingBeams(slow, southWest)) continue;
            var heading = MathF.Atan2(slow.X, slow.Z);
            var slowMargin = FanMargin(heading, fans.SlowHeadings);
            if (slowMargin < FanMarginDegrees) continue;
            foreach (var sign in new[] { 1f, -1f })
                for (var turn = slowMargin + FanMarginDegrees; turn <= slowMargin + 30f - FanMarginDegrees; turn += 1f)
                {
                    var fast = ZelessGeometry.Rotate(slow, -sign * turn * MathF.PI / 180f);
                    var fastMargin = FanMargin(MathF.Atan2(fast.X, fast.Z), fans.FastHeadings);
                    if (fastMargin < FanMarginDegrees || !ZelessGeometry.InArena(fast, RoomMargin) || !OnOwnSideOfTheStandingBeams(fast, southWest)) continue;
                    var score = MathF.Min(slowMargin, fastMargin) - 0.5f * Vector3.Distance(slow, fast);
                    if (score > best.Score) best = (score, slow, fast);
                }
        }
        return (best.Slow, best.Fast);
    }

    private static Vector3 FractureSpot(PartyRole role) => role switch
    {
        PartyRole.MainTank => new Vector3(0f, 0f, -5f),
        PartyRole.RegenHealer => new Vector3(-2.5f, 0f, 5f),
        PartyRole.MeleeDpsA => new Vector3(0f, 0f, 4f),
        _ => new Vector3(2.5f, 0f, 5f),
    };

    private Dictionary<PartyRole, Vector3> FractureSpots() => AssZone.Instance.SeatOrder.ToDictionary(role => role, FractureSpot);

    private Vector3 SecondLaneSpot(PartyRole role)
        => ZelessGeometry.Grid(RoomMargin).Where(p => ClearOfMirrorLines(p, rolls.SecondSet))
            .MinBy(p => Vector3.DistanceSquared(p, FractureSpot(role)));

    private static IAiMove ByRole(IReadOnlyDictionary<PartyRole, Vector3> spots)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => spots.TryGetValue(role, out var p) ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}

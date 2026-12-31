using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sIdyllicDreamWalks(M12sRegion region) : M12sDreamWalks
{
    private const float FromTheMiddle = 7f, FromTheLindschrat = 3f, SeesWhoHasIt = 321.6f, StepsOverFor = 2.5f;
    private static readonly Vector3 HoldsHimNorth = Spot(0f, -4.8f);

    private static readonly Vector3[] Quarters = [Spot(2.7f, -5.5f), Spot(5.3f, 3.6f), Spot(-3.8f, 5f), Spot(-5.3f, -3.7f)];

    private readonly Dictionary<PartyRole, float> cornerSide = [];
    private readonly HashSet<PartyRole> crosses = [];
    private float euStacksAt;
    private bool holderStaysNorth;

    public override void Prepare(Rng pace)
    {
        euStacksAt = pace.NextSingle(0.5f, 5f);
        foreach (var role in Enum.GetValues<PartyRole>())
            if (pace.NextSingle() < 0.33f) crosses.Add(role);
        holderStaysNorth = pace.NextSingle() < region switch { M12sRegion.Na => 0.35f, M12sRegion.Eu => 0.15f, _ => 0.1f };
        if (Plan == IdyllicDreamPlan.OneAce) M12sOneAceSigns.PressAll(World, State);
        At(M12sIdyllicDream.LocksAt + 0.1f, () =>
        {
            foreach (var role in Enum.GetValues<PartyRole>())
                if (PositionOf(role) is { } at) cornerSide[role] = MathF.Abs(at.X) < 1.5f || crosses.Contains(role) || at.X < 0f == IsWest(role) ? SideOf(role) : -SideOf(role);
        });
    }

    public override void Tick()
    {
        if (Now is > M12sIdyllicDream.LocksAt and < M12sIdyllicDream.FadesAt) SeeTethers();
        if (Now is > M12sIdyllicDream.ArcanumAt and < M12sIdyllicDream.IsWholeAt) M12sIdyllicTowersWalks.SeeLight(World, Dream);
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        var holds = role == State.Plans.DoubleSobat(2).Holder;
        walk.Leave(251.6f, 253.6f, () => holds ? HoldsHimNorth : Spot(0f, 3.6f), holds ? 0.8f : pace.Fork("strays").NextSingle() < 0.2f ? 4.5f : 1.9f);
        if (!holds || !holderStaysNorth) ToOnesCopy(walk, role);
        TakeATether(walk, role);
        Dodge(walk, role);
        OnThePlatform(walk, role);
        StacksAndBursts(walk, role);
    }

    private void ToOnesCopy(SeatWalk walk, PartyRole role)
    {
        if (CopyOf(role) is not { } copy) return;
        var quarter = M12sDreamPlans.QuarterOf(Plan, copy);
        var waits = Plan == IdyllicDreamPlan.OneAce ? M12sDreamPlans.AfterTheSwap(copy) : copy;
        var (from, to) = Plan switch { IdyllicDreamPlan.OneAce => (271.4f, 273.4f), _ => (271.6f, 274f) };
        walk.Leave(from, to, () => Towards(waits, 6.5f), 1.3f, notBefore: 270.95f);
        if (Plan == IdyllicDreamPlan.TrueNorth) walk.Leave(277f, 282.5f, () => Quarters[quarter], 1.8f);
    }

    private void TakeATether(SeatWalk walk, PartyRole role)
        => walk.Leave(317.1f, 319.3f, () => OnTheLine(role), 0.35f, notBefore: 316.95f);

    private Vector3 OnTheLine(PartyRole role)
    {
        if (LindschratFor(role) is not { } place) return PositionOf(role) ?? default;
        var rests = Towards(place, FromTheMiddle);
        return HolderOf(place) is { } holder && !ReferenceEquals(holder, Seat(role))
            ? M12sPassedTethers.InTheWay(Towards(place, M12sDream.RingRadius), holder.Position, FromTheLindschrat)
            : rests;
    }

    private int? LindschratFor(PartyRole role)
    {
        if (PlannedFor(role) is not { } mine || Now < SeesWhoHasIt) return PlannedFor(role);
        if (HolderOf(mine) is not ISimPartyMember taker || taker.Role == role || PlannedFor(taker.Role) is not { } theirs) return mine;
        return PositionOf(taker.Role) is { } at && M12sScript.Apart(at, Towards(mine, FromTheMiddle)) < M12sScript.Apart(at, Towards(theirs, FromTheMiddle)) ? theirs : mine;
    }

    private void Dodge(SeatWalk walk, PartyRole role)
    {
        var half = MathF.Sign(M12sDream.StraightStands(Rolls).Z);
        walk.Leave(324.9f, 326.6f, () => Spot(cornerSide.GetValueOrDefault(role, SideOf(role)) * 10.7f, half * 9.6f), 1.1f, inPlaceBy: 328.7f, notBefore: 324.85f);
    }

    private void OnThePlatform(SeatWalk walk, PartyRole role)
    {
        var side = SideOf(role);
        var fights = role switch
        {
            PartyRole.MainTank or PartyRole.MeleeDpsB => Spot(side * 6.6f, -2.5f),
            PartyRole.OffTank or PartyRole.MeleeDpsA => Spot(side * 6.6f, 2.5f),
            PartyRole.RegenHealer or PartyRole.ShieldHealer => Spot(side * 6.8f, 0f),
            _ => Spot(side * 8.5f, side * -1.5f),
        };
        walk.Leave(329.45f, 330.05f, () => fights, 0.9f, notBefore: 329.42f);

        var tower = M12sIdyllicTowersWalks.Own(role);
        var stands = M12sSplitStage.Towers[tower] + Spot(M12sIdyllicTowersWalks.IsInner(tower) ? side * -0.9f : 0f, 0f);
        if (role.IsTank() || role.IsMelee()) walk.Leave(337.6f, 340.4f, () => stands, 0.5f, inPlaceBy: 345.5f);
        else walk.Leave(337.4f, 339.9f, () => stands, 0.5f, inPlaceBy: 345.5f);

        var drifts = role switch
        {
            PartyRole.RegenHealer or PartyRole.ShieldHealer => Spot(side * 6.6f, 0f),
            PartyRole.PhysRangedDps or PartyRole.CasterDps => Spot(side * 9f, 0f),
            _ => Spot(side * 8.4f, MathF.Sign(M12sSplitStage.Towers[tower].Z) * 2f),
        };
        walk.Leave(347.4f, 350f, () => drifts, 0.9f);
    }

    private void StacksAndBursts(SeatWalk walk, PartyRole role)
    {
        for (var pair = 0; pair < 4; pair++)
        {
            var which = pair;
            var slams = M12sDream.Slams(Rolls, pair);
            var lands = slams ? M12sIdyllicDream.SlamsAt[pair] : M12sIdyllicDream.BurstsAt[pair];
            var (from, to, notBefore) = pair == 0 ? (355.1f, 356.4f, 354.95f)
                : slams ? After(M12sIdyllicDream.BurstsAt[pair - 1], 0.4f, 1.5f)
                : After(M12sIdyllicDream.SlamsAt[pair - 1], 0.7f, 2f);
            walk.Leave(from, to, () => slams ? InTheStack(role, which) : AtTheBursts(role, which), slams ? 0.9f : 1f, inPlaceBy: lands - 0.5f, notBefore: notBefore);
        }

        (float, float, float) After(float hit, float from, float to) => (hit + from, hit + to, hit + 0.3f);
    }

    private bool IsEast(PartyRole role) => TiedTo(role) is not { } place || place < 4;

    private (Vector3 Stack, Vector3 Burst, Vector3 Waits) PlacesOf(PartyRole role) => M12sDreamPlans.PlacesOf(State.Plans.IdyllicDream, IsEast(role), euStacksAt);

    private Vector3 AtTheBursts(PartyRole role, int pair) => TiedTo(role) is { } place && place % 4 == pair ? PlacesOf(role).Burst : PlacesOf(role).Waits;

    private Vector3 InTheStack(PartyRole role, int pair)
    {
        var (east, spot) = (IsEast(role), PlacesOf(role).Stack);
        if (Now < M12sIdyllicDream.SlamsAt[pair] - 1.5f || Dream.SeenAfter[east ? pair : pair + 4] is not { } on || on == role || PositionOf(on) is not { } holder) return spot;
        return M12sScript.Apart(holder, spot) is > StepsOverFor and < 9f ? holder : spot;
    }
}

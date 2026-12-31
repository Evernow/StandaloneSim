using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sAct1Walks(M12sRegion region) : M12sWalks
{
    private static readonly (float Share, float Seconds)[] GoesInvulnerable = [(0f, 82.4f), (0.1f, 82.6f), (0.5f, 83.6f), (0.9f, 85.1f), (1f, 85.8f)];

    private readonly bool isJp = region == M12sRegion.Jp;
    private M12sStanding standing = null!;
    private M12sAct1Places places = null!;

    private float Safe => places.Safe;
    private bool CornerIsSafe => places.CornerIsSafe;

    public override void Tick() => standing.Tick();

    public override void Prepare(Rng pace)
    {
        (standing, places) = (new M12sStanding(World), new M12sAct1Places(Rolls, region));
        foreach (var tank in new[] { PartyRole.MainTank, PartyRole.OffTank })
        {
            var goes = Drawn(pace, GoesInvulnerable);
            if (State.Plans.IsInvulnerableForAct1(tank)) At(goes, () => Tanks.GoInvulnerable(tank));
        }
    }

    public static Vector3 BeforeAct1(PartyRole role, M12sRegion region) => region == M12sRegion.Jp
        ? role switch
        {
            PartyRole.MainTank => Spot(-9.2f, -11.8f),
            PartyRole.OffTank => Spot(-9.4f, -10.4f),
            PartyRole.RegenHealer => Spot(-14f, -9.5f),
            PartyRole.ShieldHealer => Spot(-13.6f, -8.8f),
            PartyRole.MeleeDpsA => Spot(-11.4f, -9.7f),
            PartyRole.MeleeDpsB => Spot(-9.5f, -8.9f),
            PartyRole.PhysRangedDps => Spot(-14.8f, -8.1f),
            _ => Spot(-13.1f, -11.4f),
        }
        : role switch
        {
            PartyRole.MainTank => Spot(-13.3f, -11.9f),
            PartyRole.OffTank => Spot(-13.3f, -10.5f),
            PartyRole.RegenHealer => Spot(-15f, -10.6f),
            PartyRole.ShieldHealer => Spot(-15f, -10.2f),
            PartyRole.MeleeDpsA => Spot(-14.3f, -11.2f),
            PartyRole.MeleeDpsB => Spot(-13.6f, -9.5f),
            PartyRole.PhysRangedDps => Spot(-15.8f, -10.1f),
            _ => Spot(-14.7f, -10.6f),
        };

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        if (State.Part == M12sPart.Act1) walk.Leave(53.2f, 55f, () => BeforeAct1(role, region), 1.5f);
        ThroughTheSpotlights(walk);
        ToItsPlace(walk, role);
        if (role.IsTank()) AwayWithTheBusters(walk, role);
        else ToTheStack(walk, role);
        Back(walk, role);
    }

    private void ThroughTheSpotlights(SeatWalk walk)
    {
        var times = M12sAct1.Spotlights;
        walk.Leave(61.5f, 64.5f, () => places.Bait(0), 0.4f, inPlaceBy: 65.6f);
        for (var i = 1; i < times.Length; i++)
        {
            var (at, before) = (places.Bait(i), times[i - 1]);
            walk.Leave(before + (i == 1 ? 0.4f : 0.1f), before + (i == 1 ? 1.4f : 0.8f), () => at, 0.4f, inPlaceBy: times[i] - 0.15f, notBefore: before + 0.1f);
        }
    }

    private void ToItsPlace(SeatWalk walk, PartyRole role)
    {
        var goesNorthFirst = NorthOnes.Contains(role);
        var (from, to) = (isJp, goesNorthFirst) switch
        {
            (true, true) => (72.35f, 72.75f),
            (true, false) => (72.6f, 73f),
            _ => (72.03f, 72.6f),
        };
        if (goesNorthFirst)
        {
            walk.Leave(from, to, () => isJp ? places.Toward(2.8f, -6.6f) : places.Toward(5.5f, -5.4f), 0.4f);
            walk.Then(() => places.Place(Spreads(role), NthFromTheNorth(role)), Scatter(role));
        }
        else walk.Leave(from, to, () => places.Place(Spreads(role), NthFromTheNorth(role)), Scatter(role));
    }

    private static readonly PartyRole[] NorthOnes = [PartyRole.MainTank, PartyRole.OffTank, PartyRole.MeleeDpsA, PartyRole.MeleeDpsB];

    private bool Spreads(PartyRole role) => places.Spreads(role);
    private float Scatter(PartyRole role) => Spreads(role) ? 0.8f : 0.3f;

    private int NthFromTheNorth(PartyRole role)
        => Spreads(role) && standing.IsTaken(places.Place(true, M12sAct1Places.AsAgreed(role)), role.Partner(), role) ? M12sAct1Places.AsAgreed(role.Partner()) : M12sAct1Places.AsAgreed(role);

    public override float? Faces(PartyRole role)
    {
        if (Now is < 75.4f or > M12sAct1.Explodes + 0.3f) return null;
        return places.ConeFrom(Spreads(role), NthFromTheNorth(role)) - M12sAct1.TurnOf(Rolls.ConeFacing(role));
    }

    private void ToTheStack(SeatWalk walk, PartyRole role)
    {
        walk.Leave(78.5f, 80.7f, () => places.Toward(role.IsMelee() ? 13f : 16f, -6.8f), 1.5f, notBefore: 78.1f);
        var (from, to) = role.IsMelee() && !CornerIsSafe ? (83.8f, 84.8f) : (81f, 84f);
        walk.Leave(from, to, () => places.LastStack, 0.4f, inPlaceBy: 85.9f, notBefore: 80.8f);
    }

    private void AwayWithTheBusters(SeatWalk walk, PartyRole role)
    {
        walk.Leave(78.2f, 78.9f, () => Spot(0f, -7.5f), 1f, notBefore: 78.1f);
        walk.Then(() => places.Toward(-10f, -6f), 1f);
        walk.Leave(CornerIsSafe ? 83.6f : 81.8f, CornerIsSafe ? 84.9f : 83.6f, () => Buster(State, (role == PartyRole.MainTank) != standing.IsTaken(Buster(State, role == PartyRole.MainTank), role.Partner(), role)), 0.3f, inPlaceBy: 86.2f, notBefore: 81.5f);
    }

    // Which half the others share the last stack on, and whether it's in that half's corner.
    private static (bool IsEast, bool IsCorner) StackIsIn(M12sState state)
    {
        var isEast = state.Rolls.RavenousReachSafe != Direction.W;
        return (isEast, (state.Rolls.BurstsLeave == Direction.NE) == isEast);
    }

    public static bool AreApart(M12sState state) => state.Plans.Act1Busters == Act1BusterPlan.Apart && !StackIsIn(state).IsCorner;

    public static Vector3 Buster(M12sState state, bool north)
    {
        var (isEast, isCorner) = StackIsIn(state);
        return (isCorner, isEast, AreApart(state), north) switch
        {
            (true, true, _, _) => Spot(-17.8f, 0.2f),
            (true, false, _, _) => Spot(18f, 0.2f),
            (false, false, false, _) => Spot(18.4f, -13.4f),
            (false, false, true, true) => Spot(18.5f, -13.7f),
            (false, false, true, false) => Spot(19.3f, -6.6f),
            (false, true, false, _) => Spot(-16.6f, -13.1f),
            (false, true, true, true) => Spot(-16f, -13.9f),
            (false, true, true, false) => Spot(-19.3f, -8.2f),
        };
    }

    private void Back(SeatWalk walk, PartyRole role)
    {
        var (latest, spot) = role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => (87.9f, Spot(0f, -3f)),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => (87.9f, Spot(-0.5f, -1.2f)),
            PartyRole.PhysRangedDps => (89.3f, Spot(-0.6f, 0.1f)),
            PartyRole.CasterDps => (90.3f, Spot(-0.8f, -0.1f)),
            _ => (89.6f, Spot(-0.8f, -0.4f)),
        };
        walk.Leave(87.3f, latest, () => spot, 1.4f, notBefore: 87.3f);
    }
}

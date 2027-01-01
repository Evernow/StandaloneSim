using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sMutatingCellsWalks(M12sRegion region) : M12sWalks
{
    private readonly bool tanksAndMeleesNorth = region != M12sRegion.Jp;
    private const float BesideTheHole = 3f, SecondSobat = 230.3f, Shirks = 0.7f, WaitsUntil = 191.4f, WithinTheBurst = 4.6f, StopsShort = 4.5f;

    private static readonly (float Share, float Seconds)[]
        TakesItForTheFirstRound = [(0f, 175.4f), (0.1f, 175.6f), (0.5f, 176.1f), (0.9f, 177f), (1f, 178.5f)],
        TakesItForTheSecondRound = [(0f, 191.6f), (0.1f, 192f), (0.5f, 193f), (0.9f, 194.5f), (1f, 195.3f)],
        ShirksAfterwards = [(0f, 1f), (0.5f, 1.2f), (0.9f, 2.7f), (1f, 4f)],
        TakesItForTheKick = [(0f, 220.4f), (0.1f, 220.8f), (0.5f, 222.9f), (0.9f, 225.3f), (1f, 226.5f)],
        TakesItBack = [(0f, 242.95f), (0.1f, 243.1f), (0.5f, 246f), (0.9f, 249.5f), (1f, 250.5f)];

    private M12sHole close = null!, far = null!;
    private M12sDoubleSobatWalks sobat = null!;
    private bool closeHoleIsSafeFirst;
    private float toTheHoles, betaHasHim, alphaHasHim;
    private float? wentInAt;

    private Vector3 FirstHole => (closeHoleIsSafeFirst ? close : far).At;
    private Vector3 SecondHole => (closeHoleIsSafeFirst ? far : close).At;
    private Vector3 BossStands => Boss is { } boss ? boss.Position with { Y = 0f } : default;

    public override void Prepare(Rng pace)
    {
        (close, far) = M12sSpheres.Lay(Rolls) is [var first, var second] ? (first, second) : throw new InvalidOperationException();
        closeHoleIsSafeFirst = Rolls.CloseKinds == CloseSpheres.WindAndFire;
        toTheHoles = closeHoleIsSafeFirst ? 0f : 1.8f;

        var (betaTank, alphaTank) = Rolls.Mutation(PartyRole.MainTank) == Mutation.Beta ? (PartyRole.MainTank, PartyRole.OffTank) : (PartyRole.OffTank, PartyRole.MainTank);
        var second1 = Drawn(pace, TakesItForTheSecondRound);
        var first1 = Drawn(pace, TakesItForTheFirstRound);
        (betaHasHim, alphaHasHim) = (first1 + 1.2f, second1 + 1.2f);
        var alphaHadHim = false;
        At(175.1f, () => alphaHadHim = Tanks.Has(alphaTank));
        At(first1, () => Tanks.Provoke(betaTank));
        if (pace.NextSingle() < Shirks) At(first1 + Drawn(pace, ShirksAfterwards), () =>
        {
            if (alphaHadHim) Tanks.Shirk(alphaTank);
        });
        At(second1, () => Tanks.Provoke(alphaTank));
        if (pace.NextSingle() < Shirks) At(second1 + Drawn(pace, ShirksAfterwards), () => Tanks.Shirk(betaTank));

        var taker = State.Plans.DoubleSobat(1).Holder;
        At(Drawn(pace, TakesItForTheKick), () => Tanks.Provoke(taker));
        At(Drawn(pace, TakesItBack), () => Tanks.Provoke(State.Plans.DoubleSobat(2).Holder));
        sobat = new M12sDoubleSobatWalks(State, () => Boss, Tanks, 1, SecondSobat, region);
        sobat.Prepare(At, times => Drawn(pace, times));
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        var isBeta = Rolls.Mutation(role) == Mutation.Beta;
        walk.Leave(167.9f, 169.2f, () => AroundTheBoss(role), 0.8f);
        if (!role.IsTank())
        {
            if (!isBeta) walk.Leave(177f, 182f, () => Spot(0f, role.IsMelee() ? 3.1f : 3.6f), 0.8f, notBefore: 176f);
        }
        else if (isBeta) walk.Leave(betaHasHim - 1.4f, betaHasHim - 0.2f, () => InFrontOfHim, 0.6f, notBefore: 175.5f);
        else walk.Leave(betaHasHim, betaHasHim + 1.4f, () => BesideTheOtherTank, 0.8f, notBefore: betaHasHim);
        if (isBeta) Soak(walk, role, pace);
        else walk.Leave(188f, 191f, () => role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => Spot(0.7f, North(role) ? -1.4f : 0.6f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(0.9f, 0.4f),
            _ => Spot(0f, 2.2f),
        }, 0.8f);
        ToTheHoles(walk, role, isBeta, pace);
        AtNetherworld(walk, role, isBetaNow: !isBeta);
        sobat.LayOut(walk, role, pace, -3.5f, -0.5f);
        sobat.ComesBack(walk, role, () => role.IsTank()
            ? BossStands + Spot(0f, role == State.Plans.DoubleSobat(1).Holder ? 3.5f : -5.2f)
            : BossStands + Spot(0f, role.IsMelee() ? 4f : 5f), 0.8f);
    }

    private bool North(PartyRole role) => tanksAndMeleesNorth && (role.IsTank() || role.IsMelee());

    private static Vector3 InFrontOfHim => Spot(0f, -5.2f);
    private Vector3 BesideTheOtherTank => Spot(0f, tanksAndMeleesNorth ? -2.8f : 2.8f);

    private Vector3 AroundTheBoss(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => Tanks.Has(role) ? InFrontOfHim : BesideTheOtherTank,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(0f, 4f),
        _ => Spot(-0.1f, 4.7f),
    };

    private void Soak(SeatWalk walk, PartyRole role, Rng pace)
    {
        var (north, side) = (role.IsTank(), MathF.Sign(far.At.X));
        var ahead = north ? -1f : 1f;
        var sphere = far.Spheres.Single(s => (s.Kind == Rolls.CloseKinds.North || s.Kind == Rolls.CloseKinds.South) && s.Place.Z < 0f == north);
        var outer = MathF.Abs(sphere.Place.X) > MathF.Abs(far.At.X);

        var waits = outer ? Spot(side * 12f, ahead * 7f) : Spot(side * 4.5f, ahead * 6.4f);
        var towardThem = Vector3.Normalize(waits - sphere.Place);
        var reaches = sphere.Place + towardThem * (north ? 1.3f : 1.9f);
        walk.Leave(184.9f, 187.4f, () => waits, 0.6f, inPlaceBy: 189.2f, notBefore: 184.6f);
        walk.Leave(189.2f, 190.1f, () => north || TheyGoIn(reaches) ? reaches : sphere.Place + towardThem * 3.6f, north ? 0.2f : 0.5f, inPlaceBy: 190.55f, notBefore: 189f);

        var rests = north ? Spot(side * 1.5f, -6f) : Spot(0f, North(role) ? 0.5f : 4.6f);
        if (!outer)
        {
            walk.Once(IsOver, 0.2f, 1.1f, () => rests, 0.8f, notBefore: 191.1f);
            return;
        }
        // The other one still on its way to this hole is between him and the middle: ahead of it, or round behind it.
        var cutsInside = role.IsMelee() && pace.NextSingle() < region switch { M12sRegion.Na => 0.6f, M12sRegion.Eu => 0.7f, _ => 0.5f };
        walk.Once(IsOver, 0.2f, cutsInside ? 0.7f : 0.9f, () => cutsInside ? Spot(side * 8.5f, ahead * 3f) : Spot(side * 8.5f, ahead * 11.7f), 0.3f, notBefore: 191.1f);
        if (role.IsMelee()) walk.Then(() => rests, 0.8f);
        else
        {
            walk.Leave(192.9f, 193.8f, () => Spot(side * 3f, ahead * 10.3f), 0.8f);
            walk.Leave(194.3f, 196.3f, () => rests, 0.8f);
        }

        bool IsOver() => north || Now > wentInAt + 0.6f;
    }

    // Two can't take it, so they wait for the third for as long as their letters let them.
    private bool TheyGoIn(Vector3 sphere)
    {
        if (Now > WaitsUntil || World.Party.ActiveMembers().Count(m => m.IsAlive() && Vector3.Distance(m.Position with { Y = 0f }, sphere) < WithinTheBurst) >= 3) wentInAt ??= Now;
        return wentInAt is not null;
    }

    private void ToTheHoles(SeatWalk walk, PartyRole role, bool isBeta, Rng pace)
    {
        var beside = Spot(0f, North(role) ? -BesideTheHole : BesideTheHole);
        var hasHim = role.IsTank() && !isBeta;
        var staysClose = hasHim && pace.NextSingle() < (tanksAndMeleesNorth ? 0.3f : 0.5f);
        if (hasHim && !tanksAndMeleesNorth)
        {
            var inward = -MathF.Sign(FirstHole.X);
            var nearTheMiddle = Spot(inward * 7.5f, 3.6f);
            walk.Leave(MathF.Max(195f, alphaHasHim), MathF.Max(198f, alphaHasHim + 1f), () => FirstHole + (closeHoleIsSafeFirst ? Spot(inward, 6f) : nearTheMiddle), 0.8f, notBefore: MathF.Max(194.8f, alphaHasHim));
            if (staysClose) walk.Leave(199.8f, 201.2f, () => FirstHole + nearTheMiddle, 1f);
            walk.Leave(staysClose ? 203.95f : 200f, staysClose ? 204.8f : 201.6f, () => FirstHole + beside, 0.35f, inPlaceBy: 207.6f);
        }
        else if (staysClose) walk.Leave(203.95f, 204.6f, () => FirstHole + beside, 0.35f, inPlaceBy: 207.6f, notBefore: 203.8f);
        else if (hasHim) walk.Leave(MathF.Max(196f + toTheHoles * 0.8f, alphaHasHim), MathF.Max(199.6f + toTheHoles * 0.6f, alphaHasHim + 1f), () => OnceItsClear(beside), 0.35f, notBefore: 195.8f);
        else walk.Leave(196.8f + toTheHoles, 200.4f + toTheHoles * 0.6f, () => OnceItsClear(beside), 0.35f, notBefore: 196.4f);
        walk.Leave(208.7f, 209.5f, () => SecondHole + beside, 0.35f, inPlaceBy: 213.2f, notBefore: 208.65f);
    }

    // A sphere that was soaked goes in 3 s after the others, right past where they line up, so until then they stop short.
    private Vector3 OnceItsClear(Vector3 beside)
        => FirstHole + beside + (!closeHoleIsSafeFirst && Now < M12sMutatingCells.Swallows(close: false, touched: true) ? Spot(-MathF.Sign(FirstHole.X) * StopsShort, 0f) : Vector3.Zero);

    private void AtNetherworld(SeatWalk walk, PartyRole role, bool isBetaNow)
    {
        var goesIn = isBetaNow == (Rolls.Netherworld == Reach.Near);
        if (goesIn) walk.Leave(214f, 215.7f, () => BossStands, 0.6f, inPlaceBy: 218.4f, notBefore: 213.75f);
        else walk.Leave(214.3f, 216f, () => SecondHole + Spot(MathF.Sign(SecondHole.X) * 0.4f, tanksAndMeleesNorth ? 0.3f : 3.1f), 0.6f, inPlaceBy: 218.4f, notBefore: 213.75f);
        walk.Leave(219.7f, 222.6f, () => role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => BossStands + Spot(0f, role == State.Plans.DoubleSobat(1).Holder ? -5.2f : -2f),
            _ when region == M12sRegion.Jp => BossStands + Spot(-0.6f, 1.8f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => BossStands + Spot(-1.3f, 4f),
            _ => BossStands + Spot(-0.6f, 5f),
        }, 0.8f, notBefore: 219.4f);
    }
}

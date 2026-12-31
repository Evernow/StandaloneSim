using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios.Fru;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sReplication1Walks(M12sRegion region) : M12sWalks
{
    private const float Sobat = 54.02f, DebuffsShow = 31f, PlacesTaken = 47.2f, PlacesHeld = 50f;

    private static readonly (float Share, float Seconds)[] ProvokesAtThePull = [(0f, -9.7f), (0.5f, -9.4f), (0.75f, -8.8f), (1f, -7.7f)];

    private readonly Dictionary<PartyRole, Vector3> next = [];
    private readonly Dictionary<PartyRole, bool> hitByDark = [];
    private readonly Dictionary<PartyRole, (Vector3 At, float Since)> stays = [];
    private readonly Dictionary<PartyRole, Vector3> behindHim = [];
    private readonly HashSet<PartyRole> isInFrontOfHim = [];
    private readonly Dictionary<PartyRole, float> clearance = [], leaves = [];
    private readonly Dictionary<PartyRole, Vector3> outOfTheCones = [], corners = [];
    private M12sDoubleSobatWalks sobat = null!;

    private Replication1Plan Plan => State.Plans.Replication1;
    private PartyRole Pulls => State.Plans.DoubleSobat(0).Holder;
    private Vector3 BossStands => Boss is { } boss ? boss.Position with { Y = 0f } : default;

    public override void Prepare(Rng pace)
    {
        var hands = new AiManager(World);
        if (pace.NextSingle() < region switch { M12sRegion.Na => 0.41f, M12sRegion.Eu => 0.44f, _ => 0.72f })
            At(Drawn(pace, ProvokesAtThePull), () => hands.UseAction(0f, Pulls, JobActions.Provoke, () => Boss));
        foreach (var role in PerRole.All) clearance[role] = pace.NextSingle(0.15f, 0.7f);
        At(28.35f, SeeTheCones);
        At(30.35f, SeeTheKick);
        sobat = new M12sDoubleSobatWalks(State, () => Boss, Tanks, 0, Sobat, region, aheadFor: SobatGoes);
        sobat.Prepare(At, times => Drawn(pace, times));
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        ThePull(walk, role);
        ToTheCorners(walk, role, pace);
        walk.Leave(28.4f, 29.2f, () => outOfTheCones.TryGetValue(role, out var clear) ? clear : Seat(role)!.Position, 0f, inPlaceBy: 29.6f, notBefore: 28.4f);

        var (soonest, latest) = region == M12sRegion.Jp ? (30.4f, 32f) : (30.7f, 32.3f);
        walk.Leave(soonest, latest - 0.5f, () => isInFrontOfHim.Contains(role) ? behindHim[role] : Seat(role)!.Position, notBefore: 30.4f);
        walk.Leave(soonest, latest, () => behindHim.GetValueOrDefault(role, BossStands), 0.9f, inPlaceBy: 34.1f, notBefore: 30.4f);
        var (degrees, away) = Rests(role, pace);
        walk.Leave(35.5f, 37.6f, () => BossStands + At(degrees, away), 0.5f, notBefore: 35.2f);

        walk.Leave(43.9f, 46.2f, () => next.TryGetValue(role, out var place) ? place : StandsNext(role), 0.25f, inPlaceBy: M12sCloneSets.IsInner(role) ? 48.4f : 49.7f, notBefore: 43.8f);
        sobat.LayOut(walk, role, pace, -1.75f, -0.6f);
        if (role.IsTank()) walk.Leave(66.9f, 67.4f, () => BossStands + (role == Pulls ? HoldsHim : -HoldsHim) * (role == Pulls ? 4.6f : 2.5f), 0.7f, notBefore: 66.85f);
        else walk.Leave(role.IsMelee() ? 67.7f : 68.1f, role.IsMelee() ? 68.9f : 69.4f, () => BossStands + Vector3.Normalize(Seat(role)!.Position - BossStands) * (role.IsMelee() ? 5f : 6.4f), 0.5f, notBefore: 67.2f);
    }

    public override void Tick()
    {
        if (Now is < DebuffsShow or > PlacesHeld) return;
        foreach (var role in PerRole.All) hitByDark[role] = Seat(role)?.ShowsStatus(StatusId.DarkResistanceDown) == true;
        foreach (var role in PerRole.All)
            if (Seat(role) is { } member && (!stays.TryGetValue(role, out var stay) || M12sScript.Apart(member.Position, stay.At) > 1f)) stays[role] = (member.Position, Now);
        foreach (var role in PerRole.All) next[role] = StandsNext(role);
    }

    private void ThePull(SeatWalk walk, PartyRole role)
    {
        if (role == Pulls)
        {
            var (south, north) = region switch { M12sRegion.Na => (7.4f, -4.9f), M12sRegion.Eu => (6.7f, -6.6f), _ => (7.6f, -4.7f) };
            walk.Leave(-10.05f, -9.9f, () => Spot(0f, south), 0.3f);
            walk.Leave(-9.1f, -8.5f, () => Spot(0f, north), 0.4f, notBefore: -9.1f);
            return;
        }
        var (goesIn, stays, scatter) = AtThePull(role.IsTank() ? OffTank : role);
        walk.Leave(-10.05f, -9.6f, () => goesIn, scatter * 0.6f);
        walk.Leave(-8.3f, -4.5f, () => stays, scatter);
    }

    private (Vector3 GoesIn, Vector3 Stays, float Scatter) AtThePull(PartyRole role) => (region, role) switch
    {
        (M12sRegion.Na, OffTank) => (Spot(0f, 0.4f), Spot(-0.3f, 2.7f), 1.2f),
        (M12sRegion.Na, MeleeDpsA or MeleeDpsB) => (Spot(0f, 0.2f), Spot(-0.2f, 4.1f), 1f),
        (M12sRegion.Na, RegenHealer) => (Spot(-2.6f, 4.8f), Spot(-3.2f, 1.6f), 2f),
        (M12sRegion.Na, ShieldHealer) => (Spot(3f, 6.4f), Spot(3.6f, 6.2f), 1.6f),
        (M12sRegion.Na, PhysRangedDps) => (Spot(-1f, 5f), Spot(-2.2f, 3f), 2f),
        (M12sRegion.Na, _) => (Spot(6f, 4.7f), Spot(6.2f, 4.5f), 1.6f),
        (M12sRegion.Eu, OffTank) => (Spot(0f, 0f), Spot(-0.2f, -3f), 1.2f),
        (M12sRegion.Eu, MeleeDpsA or MeleeDpsB) => (Spot(0.4f, 0.2f), Spot(1.2f, 2.1f), 1f),
        (M12sRegion.Eu, RegenHealer) => (Spot(-1.6f, 5.8f), Spot(-1.2f, 4.1f), 1.6f),
        (M12sRegion.Eu, ShieldHealer) => (Spot(-0.1f, 5.6f), Spot(-0.4f, 4.2f), 1.6f),
        (M12sRegion.Eu, PhysRangedDps) => (Spot(0.3f, 4.3f), Spot(0.5f, 3.2f), 2f),
        (M12sRegion.Eu, _) => (Spot(4.3f, 3f), Spot(4.9f, 0.2f), 2.2f),
        (_, OffTank) => (Spot(0.1f, 0.3f), Spot(0.1f, 2.4f), 1.2f),
        (_, MeleeDpsA or MeleeDpsB) => (Spot(0f, 0.2f), Spot(0.2f, 3.9f), 1f),
        (_, RegenHealer) => (Spot(-0.8f, 5.2f), Spot(-0.5f, 4.8f), 1.4f),
        (_, ShieldHealer) => (Spot(0.1f, 5f), Spot(0.4f, 3.8f), 1.4f),
        (_, PhysRangedDps) => (Spot(-0.4f, 5.2f), Spot(-0.4f, 5.3f), 1.4f),
        _ => (Spot(0.8f, 4.8f), Spot(0.5f, 4.5f), 1.4f),
    };

    private static float Goes(Rng pace, float first, float quarter, float half, float threeQuarters, float last)
        => Drawn(pace, [(0f, first), (0.25f, quarter), (0.5f, half), (0.75f, threeQuarters), (1f, last)]);

    private void ToTheCorners(SeatWalk walk, PartyRole role, Rng pace)
    {
        var corner = M12sCloneSets.FirstPlace(Plan, role);
        var goes = Plan switch
        {
            Replication1Plan.Static or Replication1Plan.Zenith => role switch
            {
                MainTank => Goes(pace, 13f, 13.8f, 14.2f, 17f, 23.5f),
                OffTank => Goes(pace, 6.4f, 10.2f, 13.8f, 16f, 19.5f),
                RegenHealer => Goes(pace, 8f, 11.5f, 14.9f, 22f, 24f),
                ShieldHealer => Goes(pace, 9f, 13f, 17.2f, 22.4f, 24.5f),
                MeleeDpsA => Goes(pace, 12.1f, 14.9f, 19.8f, 22f, 25f),
                MeleeDpsB => Goes(pace, 13f, 16.8f, 20.6f, 23.2f, 25f),
                PhysRangedDps => Goes(pace, 4f, 7.2f, 10.2f, 14.6f, 22f),
                _ => Goes(pace, 4.5f, 7.6f, 10.6f, 15f, 22f),
            },
            Replication1Plan.Fixed => role switch
            {
                MainTank => Goes(pace, 13.8f, 17f, 25f, 26.7f, 27.7f),
                OffTank => Goes(pace, 13f, 16f, 24.5f, 26.7f, 27.7f),
                RegenHealer => Goes(pace, 8.4f, 10.5f, 14.8f, 19.8f, 23.8f),
                ShieldHealer => Goes(pace, 9f, 12.6f, 17.6f, 22f, 24.5f),
                MeleeDpsA => Goes(pace, 13.1f, 18.7f, 23.2f, 26.2f, 27.4f),
                MeleeDpsB => Goes(pace, 18.2f, 22f, 25.4f, 27f, 27.7f),
                PhysRangedDps => Goes(pace, 7.5f, 10.2f, 12.8f, 16.8f, 22.2f),
                _ => Goes(pace, 8f, 10f, 14.4f, 18.4f, 23.1f),
            },
            _ => role switch
            {
                MainTank => Goes(pace, 13.4f, 14.2f, 16.5f, 22f, 25f),
                OffTank => Goes(pace, -4f, 0.1f, 11f, 14.6f, 19.9f),
                RegenHealer => Goes(pace, -4.5f, -3f, 5.5f, 14.4f, 22.4f),
                ShieldHealer => Goes(pace, -4.5f, -3f, -1f, 14.1f, 21.2f),
                MeleeDpsA => Goes(pace, 12.8f, 15.5f, 20.2f, 22.5f, 25f),
                MeleeDpsB => Goes(pace, 1.2f, 12f, 17.2f, 22.8f, 25f),
                PhysRangedDps => Goes(pace, -4.5f, -3f, 6.8f, 12f, 18.3f),
                _ => Goes(pace, -4.5f, -3.5f, -2f, 9.2f, 19.3f),
            },
        };
        if (Plan == Replication1Plan.Fixed && role.IsTank())
            walk.Leave(role == MainTank ? 13.8f : 11f, role == MainTank ? 20f : 15f, () => role == MainTank ? Spot(-3f, -5.4f) : Spot(3.6f, 4.8f), 0.8f);
        walk.Leave(goes, goes, () => corner, 0.6f);
        (corners[role], leaves[role]) = (corner, goes);
    }

    private static readonly float ConeSlope = MathF.Tan(MathF.PI / 12f);
    private const float ThereByNow = 26.7f, OnTheEdge = 0.12f, OffTheCorner = 0.6f;

    private void SeeTheCones()
    {
        var alongX = Rolls.WingedScourges == Direction.E;
        if (M12sCloneSets.ElementOf(Rolls, Rolls.WingedScourges) != CloneElement.Wings) return;
        foreach (var role in PerRole.All)
        {
            if (Seat(role) is not { } member) continue;
            var onTheWay = leaves.GetValueOrDefault(role) > ThereByNow || M12sScript.Apart(member.Position, corners[role]) > 1f;
            var stands = onTheWay ? corners[role] : member.Position;
            var (aside, along) = alongX ? (stands.Z, stands.X) : (stands.X, stands.Z);
            var edge = ConeSlope * (14f + MathF.Abs(along));
            if (MathF.Abs(aside) > edge + OnTheEdge + (onTheWay ? OffTheCorner : 0f)) continue;
            aside = (aside < 0f ? -1f : 1f) * MathF.Max(edge + clearance[role], MathF.Abs(aside) + 0.35f);
            outOfTheCones[role] = alongX ? Spot(along, aside) : Spot(aside, along);
        }
    }

    private void SeeTheKick()
    {
        if (Boss is not { } boss) return;
        var (sin, cos) = MathF.SinCos(boss.IsCasting ? boss.CastRotation : boss.Rotation);
        var (ahead, left) = (new Vector3(sin, 0f, cos), new Vector3(cos, 0f, -sin));
        var (across, close, far) = region switch { M12sRegion.Na => (2.9f, 2.8f, 4.5f), M12sRegion.Eu => (4.2f, 3f, 5f), _ => (2.4f, 3f, 4.7f) };
        foreach (var role in PerRole.All)
        {
            if (Seat(role) is not { } member) continue;
            var from = member.Position - boss.Position;
            var (forward, aside) = (Vector3.Dot(from, ahead), Vector3.Dot(from, left));
            if (forward > MathF.Abs(aside)) isInFrontOfHim.Add(role);
            behindHim[role] = BossStands + (MathF.Abs(aside) >= MathF.Abs(forward) ? left * MathF.Sign(aside) * across - ahead * close : ahead * -(forward > 0f ? close : far));
        }
    }

    private (float Degrees, float Away) Rests(PartyRole role, Rng pace)
    {
        var off = pace.NextSingle(-1f, 1f);
        var side = pace.NextBool() ? 1f : -1f;
        return (role == Pulls ? MainTank : role.IsTank() ? OffTank : role) switch
        {
            MainTank => region switch { M12sRegion.Na => (35f * off, 4.5f), M12sRegion.Eu => (-20f + 35f * off, 5.4f), _ => (-5f + 35f * off, 5f) },
            OffTank => region switch { M12sRegion.Na => (180f + 60f * off, 2.9f), M12sRegion.Eu => (-20f + 65f * off, 4.7f), _ => (180f + 60f * off, 3.7f) },
            MeleeDpsA or MeleeDpsB => (180f + 65f * off, region == M12sRegion.Na ? 3.3f : 4.1f),
            _ => (side * (100f + 60f * off), role.IsHealer() ? 4.2f : 4.9f),
        };
    }

    private bool TookDark(PartyRole role) => hitByDark.GetValueOrDefault(role);

    private Vector3 StandsNext(PartyRole role)
    {
        var tookDark = TookDark(role);
        var places = M12sCloneSets.SecondPlaces(Plan, Rolls, role, tookDark);
        if (places is not [var mine, var theirs]) return places[0];
        var partner = Partner(role, tookDark);
        if (tookDark) return Now > PlacesTaken && StandsSince(partner, theirs) is not null ? theirs : mine;
        if (partner is { } other && M12sCloneSets.SecondPlaces(Plan, Rolls, other, tookDark)[0] == mine && (other.IsFirstOfItsPair() == role.IsFirstOfItsPair() ? role > other : !role.IsFirstOfItsPair())) (mine, theirs) = (theirs, mine);
        return Now > PlacesTaken && StandsSince(partner, mine) is { } since && !(StandsSince(role, mine) <= since) ? theirs : mine;
    }

    private PartyRole? Partner(PartyRole role, bool tookDark)
        => PerRole.All.Where(other => other != role && M12sCloneSets.IsInner(other) == M12sCloneSets.IsInner(role) && TookDark(other) == tookDark && Seat(other).IsAlive()).Select(other => (PartyRole?)other).FirstOrDefault();

    // Not for whoever only runs past.
    private float? StandsSince(PartyRole? role, Vector3 place)
        => role is { } someone && Seat(someone) is { } member && M12sScript.Apart(member.Position, place) < 2.5f && stays.TryGetValue(someone, out var stay) && Now > stay.Since + 0.4f ? stay.Since : null;

    private Vector3 SobatGoes(PartyRole role)
    {
        var taker = State.Plans.DoubleSobat(0).Holder;
        var planned = region == M12sRegion.Jp && next.TryGetValue(taker, out var was) ? Vector3.Normalize(was) : -Vector3.UnitZ;
        if (role == taker || Now < Sobat + 2.8f || Seat(taker) is not { } tank || !tank.IsAlive()) return planned;
        var stands = (tank.Position - BossStands) with { Y = 0f };
        return stands.Length() > 1.5f && Vector3.Dot(Vector3.Normalize(stands), planned) < 0.5f ? Vector3.Normalize(stands) : planned;
    }

    private Vector3 HoldsHim => State.Plans.Replication2 switch
    {
        Replication2Plan.BananaCodex => -Vector3.UnitX,
        Replication2Plan.Ushiko => Vector3.UnitX,
        _ => -Vector3.UnitZ,
    };
}

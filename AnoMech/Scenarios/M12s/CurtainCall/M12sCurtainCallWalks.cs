using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sCurtainCallWalks(M12sRegion region) : M12sWalks
{
    private static readonly float[] Clumps = [0.5f, 0.5f, 0.45f, 0.5f, 1f];
    private const float PuddleLasts = 3.05f, PuddleSize = 5f, KeepsOffPuddles = 0.3f, LeavesAPuddle = 1.9f, OnItsWayOut = 2f, OutInTime = 0.45f, HitsAfterTheBar = 0.35f, OnMyHalf = 1.4f, BesideAChain = 10f, OnTheWay = 6.5f, FansOut = 4f, SameClump = 3.5f, WellClear = 5.6f, FannedBy = 5.5f, InPlaceOnTheHalves = 255f, CloseInTheMiddle = 7.5f;

    private readonly bool jp = region == M12sRegion.Jp;
    private M12sPairPlaces pairs = null!;
    private float agreed;

    private readonly List<(Vector3 Middle, float Size, float Until)> puddles = [];
    private readonly List<(uint By, Vector3 At, float Until)> circles = [];
    private readonly Dictionary<PartyRole, Func<Vector3>> half = [];

    public override void Prepare(Rng pace)
    {
        pairs = new M12sPairPlaces(World);
        agreed = pace.NextSingle();
        puddles.Clear();
        circles.Clear();
    }

    public override void Tick()
    {
        pairs.Tick();
        if (Now > M12sCurtainCall.Spotlights[0] && Now < M12sCurtainCall.Spotlights[^1] + PuddleLasts) SeeTheCircles();
    }

    private void SeeTheCircles()
    {
        var known = circles.Count;
        foreach (var helper in World.Children.OfType<SimEnemy>())
        {
            if (!helper.IsCasting || helper.CastActionId != ActionId.PhagocyteSpotlight) continue;
            var until = Now + helper.CastTotalSeconds * (1f - helper.CastProgress) + HitsAfterTheBar;
            if (!circles.Any(circle => circle.By == helper.EntityId && MathF.Abs(circle.Until - until) < 1f)) circles.Add((helper.EntityId, helper.Position with { Y = 0f }, until));
        }
        if (circles.Count == known) return;
        puddles.Clear();
        foreach (var wave in circles.GroupBy(circle => M12sCurtainCall.Spotlights.MinBy(drop => MathF.Abs(circle.Until - PuddleLasts - drop))))
        {
            var clumps = new List<List<Vector3>>();
            foreach (var (_, at, _) in wave)
            {
                if (clumps.FirstOrDefault(clump => M12sScript.Apart(clump[0], at) < 3f) is { } near) near.Add(at);
                else clumps.Add([at]);
            }
            foreach (var clump in clumps)
            {
                var middle = clump.Aggregate((a, b) => a + b) / clump.Count;
                puddles.Add((middle, PuddleSize + KeepsOffPuddles + clump.Max(at => M12sScript.Apart(at, middle)), wave.Max(circle => circle.Until)));
            }
        }
    }

    private Vector3 PastThePuddles(PartyRole role, Vector3 at, Vector3 spot)
    {
        var toTheHalves = Now > M12sCurtainCall.Spotlights[^1] + 0.15f;
        if (toTheHalves)
        {
            foreach (var (middle, size, until) in puddles)
                if (Now < until && M12sScript.Apart(at, middle) < size && (Now > until - LeavesAPuddle || M12sScript.Apart(at, middle) > OnItsWayOut) && M12sScript.Apart(spot, middle) < size)
                    spot = OutOf(middle, size, at, half[role](), until);
        }
        else
        {
            foreach (var (_, circle, ends) in circles)
                if (Now < ends && M12sScript.Apart(spot, circle) is > SameClump and < WellClear and var near) spot = circle + (spot - circle) / near * WellClear;
        }
        var leg = Now < M12sCurtainCall.FloorIsWhole ? M12sPlatforms.RoundTheHoles(at, spot, Rolls.CardinalsStay) : spot;
        var toGo = M12sScript.Apart(at, leg);
        if (toGo < 0.1f) return leg;
        var ahead = (leg - at) / toGo;
        foreach (var (middle, size, until) in puddles)
        {
            var (along, away) = (Vector3.Dot(middle - at, ahead), M12sScript.Apart(at, middle));
            var beside = away * away - along * along;
            if (Now >= until || beside >= size * size) continue;
            var (enters, leaves) = (along - MathF.Sqrt(size * size - beside), along + MathF.Sqrt(size * size - beside));
            if (away >= size && enters > 0f && enters < toGo && Now + enters / SeatWalk.RunSpeed < until) (leg, toGo) = (at + ahead * enters, enters);
            else if (away < size && toTheHalves && Now + leaves / SeatWalk.RunSpeed > until - OutInTime) return M12sPlatforms.RoundTheHoles(at, OutOf(middle, size, at, spot, until), Rolls.CardinalsStay);
        }
        return leg;
    }

    private Vector3 FannedOut(PartyRole role, Vector3 at, Vector3 spot)
    {
        if (Now < M12sCurtainCall.ChainsForm || M12sScript.Apart(at, Spot(0f, 0f)) < FansOut || Seat(role)?.ShowsStatus(StatusId.UnbreakableFleshAlpha) != true) return spot;
        // Whoever's partner is dead keeps the chain, and is on the way to the corner with it.
        if (M12sScript.Apart(spot, M12sCurtainCallPlaces.PullsTo(role)) > 1f) return spot;
        var side = RoleGroup.Supports.Contains(role) ? RoleGroup.Supports : RoleGroup.Dps;
        var next = side.Roles.Where(other => other != role).Select(Seat).OfType<SimCharacter>().Where(other => other.IsAlive()).MinBy(other => M12sScript.Apart(other.Position, at));
        if (next is null || M12sScript.Apart(next.Position, at) is var apart && (apart >= FannedBy || apart < 0.1f)) return spot;
        var pushed = spot + (at - next.Position) with { Y = 0f } / apart * (FannedBy - apart) * 1.5f;
        return new Vector3(Math.Clamp(pushed.X, Spot(-18.8f, 0f).X, Spot(18.8f, 0f).X), pushed.Y, Math.Clamp(pushed.Z, Spot(0f, -13.8f).Z, Spot(0f, 13.8f).Z));
    }

    private Vector3 OutOf(Vector3 middle, float size, Vector3 at, Vector3 spot, float until)
    {
        var (floor, reaches) = (M12sPlatforms.WithHoles(Rolls.CardinalsStay), (until - OutInTime - Now) * SeatWalk.RunSpeed);
        return Enumerable.Range(0, 24).Select(i => middle + new Vector3(MathF.Sin(i * MathF.Tau / 24f), 0f, MathF.Cos(i * MathF.Tau / 24f)) * (size + 0.4f)).Where(way => !floor.IsOutside(way)).DefaultIfEmpty(Spot(0f, 0f))
            .MinBy(way => Length(at, way) + (Length(at, way) <= reaches ? Length(way, spot) : 100f));

        float Length(Vector3 from, Vector3 to) => M12sPlatforms.WayRoundTheHoles(from, to, Rolls.CardinalsStay).Length;
    }

    private float TheHitHalf => M12sCurtainCallPlaces.ReachesEast(Rolls) ? 1f : -1f;

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        walk.From(State.OnTheRunClock(0f), pace, (at, spot) => PastThePuddles(role, at, FannedOut(role, at, spot)));
        ThroughTheSpotlights(walk, pace);
        ToTheHalves(walk, role, pace);
        AtTheChains(walk, role, pace);
        var leaves = Spread(pace, 270.7f, 271.2f, 272.2f);
        walk.Leave(leaves, leaves, () => role.IsTank() ? Spot(0f, -2f) : role.IsMelee() ? Spot(0f, -1f) : Spot(0f, 0.4f), 0.9f, notBefore: M12sCurtainCall.BurstsHit + 0.1f);
    }

    private void ThroughTheSpotlights(SeatWalk walk, Rng pace)
    {
        var (cardinals, way) = (Rolls.CardinalsStay, M12sCurtainCallPlaces.Puddles(Rolls.CardinalsStay, jp));
        var sets = jp ? Spread(pace, 232f, 232.9f, 234.2f) : Spread(pace, 231.9f, 233.2f, 235.1f);
        if (jp && !cardinals)
        {
            walk.Leave(sets, sets, () => Spot(-15.5f, -12.7f), 1.2f, notBefore: 231.6f);
            var outwards = Spread(pace, 237f, 241f, 242.5f);
            walk.Leave(outwards, outwards, () => way[0], Clumps[0], notBefore: 236f);
        }
        else walk.Leave(sets, sets, () => way[0], Clumps[0], notBefore: 231.6f);
        for (var drop = 1; drop < M12sCurtainCall.Spotlights.Length; drop++)
        {
            var (next, after) = (drop, M12sCurtainCall.Spotlights[drop - 1] + (drop == 1 ? Spread(pace, 0.4f, 0.9f, 1.2f, 0.1f) : Spread(pace, 0.2f, 0.4f, 0.75f, 0.05f)));
            walk.Leave(after, after, () => way[next], Clumps[next]);
        }
    }

    private void ToTheHalves(SeatWalk walk, PartyRole role, Rng pace)
    {
        var (partner, place) = (role.Partner(), role);
        Vector3 Half(PartyRole of) => StaysInTheMiddle(of) ? InTheMiddle(role, of) : OnTheHalf(of);
        half[role] = () => Half(place);
        bool Swaps()
        {
            if (place == partner || !pairs.IsTaken(role, partner, Half, OnMyHalf)) return false;
            place = partner;
            return true;
        }

        var inTheMiddleFirst = !jp && !Rolls.CardinalsStay;
        if (inTheMiddleFirst)
        {
            var steps = M12sCurtainCall.Spotlights[^1] + Spread(pace, 0.2f, 0.4f, 0.8f, 0.1f);
            walk.Leave(steps, steps, () => Spot(0f, -1.3f), 1.5f);
        }
        var leaves = inTheMiddleFirst ? Spread(pace, 252.6f, 253.2f, 254.1f) : Spread(pace, 251.8f, 252.2f, 252.9f, 0.1f);
        walk.Leave(leaves, leaves, () => Half(role), 0.5f, inPlaceBy: 256.8f, notBefore: M12sCurtainCall.Spotlights[^1] + 0.15f);
        walk.Once(Swaps, 0.2f, 0.5f, () => Half(place), 0.5f, notBefore: 255.4f);
        var returns = Spread(pace, 258f, 258.6f, 259.5f);
        walk.Leave(returns, returns, () => Spot(0f, -0.2f), 0.7f, notBefore: M12sCurtainCall.FloorIsWhole);
    }

    // Agreed on beforehand: the second, the third, both or neither.
    private bool StaysInTheMiddle(PartyRole role) => Rolls.Rotting.Contains(role) && M12sCurtainCallPlaces.NumberOf(role) switch
    {
        2 => agreed < (jp ? 0.07f : 0.49f),
        3 => jp ? agreed is >= 0.07f and < 0.12f : agreed is >= 0.41f and < 0.71f,
        _ => false,
    };

    // Further apart when somebody else has stayed in too.
    private Vector3 InTheMiddle(PartyRole me, PartyRole place)
    {
        var second = M12sCurtainCallPlaces.NumberOf(place) == 2;
        var (x, z) = second ? (1.2f, -2f) : (0.4f, 2.7f);
        var spot = Spot(x * TheHitHalf, z);
        return Now > InPlaceOnTheHalves && PerRole.All.Any(other => other != me && Seat(other) is { } member && member.IsAlive() && M12sScript.Apart(member.Position, spot) < CloseInTheMiddle) ? Spot(x * TheHitHalf, second ? -3.6f : 3.9f) : spot;
    }

    private Vector3 OnTheHalf(PartyRole role)
    {
        var (number, rots, cardinals) = (M12sCurtainCallPlaces.NumberOf(role), Rolls.Rotting.Contains(role), Rolls.CardinalsStay);
        var (x, z) = (number, rots) switch
        {
            (1, _) => jp ? (8.5f, -13.3f) : rots ? (7.9f, -12.8f) : (7.7f, -13.4f),
            (2, _) => jp ? (9f, -4.1f) : !rots ? (9.3f, -4.8f) : (8.2f, -3.4f),
            (3, _) => jp ? (9f, 4.5f) : rots ? cardinals ? (14.9f, 2.1f) : (8.8f, 4.6f) : cardinals ? (17.2f, 3.7f) : (16f, 6.7f),
            _ => jp ? (8.4f, 13.3f) : rots ? (7.5f, 12.4f) : (8.3f, 13.1f),
        };
        return Spot(x * (rots ? TheHitHalf : -TheHitHalf), z);
    }

    private void AtTheChains(SeatWalk walk, PartyRole role, Rng pace)
    {
        var (number, side) = (M12sCurtainCallPlaces.NumberOf(role), RoleGroup.Supports.Contains(role) ? -1f : 1f);
        var sets = Spread(pace, M12sCurtainCall.ChainsForm + 0.1f, 263.1f, 263.7f);
        walk.Leave(sets, sets, () => M12sCurtainCallPlaces.PullsTo(role), 0.6f, notBefore: M12sCurtainCall.ChainsForm);

        var southIsSafe = Rolls.SecondBurstsLeave == Direction.NW == side > 0f;
        var south = number switch
        {
            1 or 2 => false,
            3 => southIsSafe || pace.NextSingle() < 0.11f,
            _ => southIsSafe || pace.NextSingle() < (jp ? 0.59f : 0.37f),
        };
        var east = Rolls.SecondBurstsLeave == Direction.NW == south ? 1f : -1f;
        var corner = Spot(east * (south ? 8.2f : 7.7f), south ? 12.8f : -12.7f);
        walk.Once(() => IsClearOfTheChains(role, corner), 0.25f, 0.9f, () => corner, 0.8f, notBefore: 263.6f, hurriesFrom: 266.2f, atTheLatest: 267f, inPlaceBy: 269.6f);
    }

    private bool IsClearOfTheChains(PartyRole role, Vector3 corner)
        => Seat(role) is { } me && !PerRole.All.Any(other => Seat(other) is { } member && member.IsAlive() && member.ShowsStatus(StatusId.UnbreakableFleshAlpha)
            && (other == role || M12sScript.Apart(member, me) < BesideAChain || ComesNear(member.Position, M12sCurtainCallPlaces.PullsTo(other), me.Position, corner)));

    private static bool ComesNear(Vector3 at, Vector3 pullsTo, Vector3 from, Vector3 to)
        => Enumerable.Range(0, 5).Any(step => FromTheWay(Vector3.Lerp(at, pullsTo, step / 4f), from, to) < OnTheWay);

    private static float FromTheWay(Vector3 at, Vector3 from, Vector3 to)
    {
        var (way, there) = (new Vector2(to.X - from.X, to.Z - from.Z), new Vector2(at.X - from.X, at.Z - from.Z));
        return (there - way * Math.Clamp(Vector2.Dot(there, way) / MathF.Max(way.LengthSquared(), 0.01f), 0f, 1f)).Length();
    }

    private static float Spread(Rng pace, float early, float usual, float late, float later = 0.4f)
        => Drawn(pace, [(0f, early - 0.1f), (0.1f, early), (0.5f, usual), (0.9f, late), (1f, late + later)]);
}

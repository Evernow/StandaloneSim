using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sAct3Walks(M12sRegion region) : M12sWalks
{
    private const float OutOfTheMiddle = 3.9f;
    private const float SeesSnakes = 0.35f, KeepsOffSnakes = 2.6f, SmallestTurn = 0.7f;
    private const float FloorIsBack = 209.92f, LinesHit = 218.68f, CirclesHit = 221.15f;

    private readonly bool jp = region == M12sRegion.Jp;
    private M12sPairPlaces pairs = null!;
    private bool runsIn;

    public override void Prepare(Rng pace)
    {
        pairs = new M12sPairPlaces(World);
        runsIn = State.Plans.Heads != HeadsPlan.StayOutInvulnerable;
        foreach (var tank in GoInvulnerable) At(jp ? Spread(pace, 213.6f, 215.4f, 216.3f) : Spread(pace, 213.3f, 215.2f, 216f), () => Tanks.GoInvulnerable(tank));
    }

    private IEnumerable<PartyRole> GoInvulnerable => new[] { PartyRole.MainTank, PartyRole.OffTank }.Where(tank => M12sPlans.IsInvulnerableForTheHeads(State.Plans.Heads, tank));

    public override void Tick() => pairs.Tick();

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        walk.From(State.OnTheRunClock(0f), pace, (at, spot) => Now < FloorIsBack ? RoundTheSnakes(at, spot) : M12sPlatforms.RoundTheHoles(at, spot, Rolls.CardinalsStay));
        walk.Leave(187.2f, 189.5f, () => role switch
        {
            PartyRole.MainTank => Spot(-0.6f, -4.4f),
            PartyRole.OffTank => Spot(0.6f, -4.4f),
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(0.3f, -2.2f),
            _ => Spot(0f, 0.5f),
        } + Spot(0f, jp ? 1f : 0f), 1.5f);
        ToThePlatform(walk, role, pace);
        AtTheHeads(walk, role, pace);
    }

    private void ToThePlatform(SeatWalk walk, PartyRole role, Rng pace)
    {
        var arrow = Rolls.Arrow(role);
        var partner = Enum.GetValues<PartyRole>().First(other => other != role && Rolls.Arrow(other) == arrow);
        Vector3 Corner(PartyRole of, bool cardinal) => M12sPlatforms.ThrownFrom(arrow, cardinal) + OnThePlatform(of, cardinal && arrow.Index() % 4 == 0);

        var setsOff = jp ? Spread(pace, 197.7f, 198.5f, 200.3f) : Spread(pace, 197.8f, 198.7f, 200.5f);
        var turns = MathF.Max(Spread(pace, 199.5f, 200.2f, 201.3f), setsOff);
        var stays = Rolls.CardinalsStay;
        if (stays || turns > setsOff) walk.Leave(setsOff, setsOff, () => Corner(role, true), 0.45f, inPlaceBy: stays ? 205.2f : null, notBefore: 197.4f);
        if (!stays) walk.Leave(turns, turns, () => Corner(role, false), 0.45f, inPlaceBy: 205.2f, notBefore: 199.4f);
        walk.Once(() => pairs.IsTaken(role, partner, of => Corner(of, stays)), 0.2f, 0.5f, () => Corner(partner, stays), 0.45f, notBefore: 203f);
    }

    private Vector3 BesideTheSnakes(Vector3 spot)
        => SnakesShowing.Where(circle => M12sScript.Apart(circle, spot) < KeepsOffSnakes).Select(circle => (Vector3?)(circle + Vector3.Normalize(spot - circle) * KeepsOffSnakes)).FirstOrDefault() ?? spot;

    private Vector3 RoundTheSnakes(Vector3 at, Vector3 wanted)
    {
        var spot = BesideTheSnakes(wanted);
        var toGo = M12sScript.Apart(at, spot);
        if (toGo < 0.1f) return spot;
        var ahead = (spot - at) / toGo;
        var next = SnakesShowing.Select(circle => (Circle: circle, Along: Vector3.Dot(circle - at, ahead), Beside: Vector3.Dot(circle - at, Spot(-ahead.Z, ahead.X))))
            .Where(circle => MathF.Abs(circle.Beside) < KeepsOffSnakes && circle.Along > 0f && circle.Along < toGo + KeepsOffSnakes)
            .OrderBy(circle => circle.Along).Select(circle => ((Vector3, float)?)(circle.Circle, circle.Beside)).FirstOrDefault();
        if (next is not var (centre, beside)) return spot;
        var toTheRight = Spot(-ahead.Z, ahead.X) * (KeepsOffSnakes + 0.3f);
        var (shorter, longer) = beside > 0f ? (centre - toTheRight, centre + toTheRight) : (centre + toTheRight, centre - toTheRight);
        return Around(at, centre, (IsNearTheEdge(shorter) ? longer : shorter) - centre);
    }

    private static Vector3 Around(Vector3 at, Vector3 centre, Vector3 side)
    {
        var from = at - centre;
        var turn = MathF.Max(MathF.Acos(MathF.Min(1f, KeepsOffSnakes / from.Length())), SmallestTurn);
        return new[] { turn, -turn }.Select(angle => centre + Vector3.Transform(Vector3.Normalize(from), Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle)) * (KeepsOffSnakes + 0.3f))
            .MaxBy(past => Vector3.Dot(past - centre, side));
    }

    private static bool IsNearTheEdge(Vector3 at) => MathF.Abs(at.X) > M12sConstants.Geometry.FloorHalfWidth - 0.6f || MathF.Abs(at.Z) > M12sConstants.Geometry.FloorHalfDepth - 0.6f;

    private IEnumerable<Vector3> SnakesShowing => M12sPlatforms.Dives(Rolls.CardinalsStay).Where(dive => Now > dive.At + SeesSnakes)
        .SelectMany(dive => new[] { (Place: dive.In, Until: dive.At + FloorSnakeDive.GoesIn), (Place: dive.Out, Until: dive.At + FloorSnakeDive.ComesOut) })
        .Where(circle => Now < circle.Until + 0.05f).Select(circle => circle.Place);

    private Vector3 OnThePlatform(PartyRole role, bool northOrSouth)
    {
        var support = RoleGroup.Supports.Contains(role);
        var (x, z) = !northOrSouth ? (-1f, 1f) : jp ? (1f, 1f) : (-1f, -1f);
        return Spot(x, z) * (support ? OutOfTheMiddle : -OutOfTheMiddle);
    }

    private void AtTheHeads(SeatWalk walk, PartyRole role, Rng pace)
    {
        var (partner, place, cardinals) = (role.Partner(), role, Rolls.CardinalsStay);
        bool Swaps(Func<PartyRole, Vector3> places)
        {
            if (place == partner || !pairs.IsTaken(role, partner, places, cameAfter: State.OnTheRunClock(210.5f))) return false;
            place = partner;
            return true;
        }
        var early = role switch
        {
            PartyRole.MainTank or PartyRole.OffTank => 0f,
            _ when !runsIn => 0f,
            PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => cardinals ? 0f : 0.42f,
            PartyRole.RegenHealer or PartyRole.ShieldHealer => cardinals ? 0.45f : 0f,
            _ => 0.43f,
        } > pace.NextSingle();
        Vector3 Waiting(PartyRole of) => early ? AtTheCircles(of) + (role.IsMelee() ? Spot(West(of) * 0.4f, -0.7f) : default) : Waits(of);

        var back = Spread(pace, 210.2f, 211.1f, 212.2f);
        walk.Leave(back, back, () => Waiting(role), role.IsTank() ? 0.35f : 0.6f, inPlaceBy: 216.6f, notBefore: 210.05f);
        if (role.IsTank() || early) walk.Once(() => Swaps(Waiting), 0.3f, 0.6f, () => Waiting(place), 0.35f, notBefore: 212.5f);

        if (!role.IsTank())
        {
            var leaves = role.IsHealer() ? Spread(pace, 218.5f, 219.2f, 220f) : jp ? Spread(pace, 218.3f, 218.9f, 219.4f) : Spread(pace, 218.2f, 218.7f, 219.6f);
            walk.Leave(leaves, leaves, () => AtTheCircles(place), 0.6f, inPlaceBy: 220.8f, notBefore: early ? LinesHit + 0.05f : role.IsMelee() && !cardinals ? 218.4f : 218f);
        }
        else if (runsIn || !cardinals)
        {
            var leaves = Spread(pace, LinesHit + 0.05f, 219f, 219.5f);
            walk.Leave(leaves, leaves, () => AtTheCircles(place), 0.6f, inPlaceBy: 220.9f, notBefore: LinesHit + 0.05f);
        }
        if (!role.IsTank()) walk.Once(() => Swaps(AtTheCircles), 0.15f, 0.3f, () => AtTheCircles(place), 0.5f, notBefore: 218.8f);

        var returns = jp ? Spread(pace, 221.7f, 222.1f, 223.1f) : Spread(pace, 221.4f, 222.2f, 223.4f);
        walk.Leave(returns, returns, () => jp ? Spot(0f, role.IsTank() || role.IsMelee() ? -1.8f : -0.4f)
            : !cardinals ? Spot(-2.4f, -1.3f) + (role.IsTank() ? Spot(0.6f, -1.2f) : default)
            : role.IsTank() ? Spot(-0.6f, -3.4f) : Spot(-1f, -1.6f), 0.9f, notBefore: CirclesHit + 0.1f);
    }

    private static float West(PartyRole role) => role.IsFirstOfItsPair() ? -1f : 1f;

    private Vector3 Waits(PartyRole role)
    {
        var (side, cardinals) = (West(role), Rolls.CardinalsStay);
        if (role.IsTank()) return cardinals ? Spot(side * 9.2f, -14f) : runsIn ? Spot(side * 9.3f, -5.5f) : Spot(side * 12.3f, -6.4f);
        if (!runsIn) return Spot(side * 0.2f, role.IsMelee() ? -0.3f : 0.4f);
        if (role.IsMelee()) return Spot(side * 1.1f, -1.9f);
        if (role.IsHealer()) return cardinals ? Spot(side * 2.8f, 1.4f) : Spot(side * 1.2f, 2f);
        return cardinals ? Spot(side * 5.6f, 2.4f) : Spot(side * 4f, 4f);
    }

    private Vector3 AtTheCircles(PartyRole role)
    {
        var (side, cardinals) = (West(role), Rolls.CardinalsStay);
        if (!runsIn)
            return role.IsTank() ? cardinals ? Spot(side * 9f, -13.8f) : side < 0f ? Spot(-9f, -13.5f) : Spot(12.2f, -13.2f)
                : role.IsHealer() ? Spot(side * 0.2f, 0.3f)
                : role.IsMelee() ? Spot(side * 8.9f, -3.2f)
                : Spot(side * 7.6f, 8.3f);
        if (role.IsTank()) return cardinals ? Spot(side * 0.7f, -5f) : Spot(side * 0.6f, -0.7f);
        if (role.IsMelee()) return cardinals ? Spot(side * 8.6f, -13f) : Spot(side * 12.5f, -10.1f);
        if (role.IsHealer()) return Spot(side * (cardinals ? 7.6f : 8.4f), 1f);
        return cardinals ? Spot(side * 16f, 2.1f) : Spot(side * 12.7f, 10.1f);
    }

    private static float Spread(Rng pace, float early, float usual, float late)
        => Drawn(pace, [(0f, early - 0.25f), (0.1f, early), (0.5f, usual), (0.9f, late), (1f, late + 0.4f)]);
}

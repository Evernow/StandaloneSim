using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sSlaughtershedWalks(M12sRegion region) : M12sWalks
{
    private enum Immune { No, Both, First, Second }

    private const float LooksFrom = 10.5f, StandsAfter = 0.4f, OnMyPlace = 3.5f, Thrown = 20.55f, ThrownAgain = 25.15f;

    private static readonly (float Share, float Seconds)[]
        SetsOff = [(0f, 7.5f), (0.1f, 7.75f), (0.5f, 8.4f), (0.9f, 9.3f), (1f, 9.7f)],
        SetsOffJp = [(0f, 7.5f), (0.1f, 7.8f), (0.5f, 8.45f), (0.9f, 9.15f), (1f, 9.5f)],
        LeavesTheCorner = [(0f, 14.6f), (0.1f, 14.7f), (0.5f, 15.1f), (0.9f, 15.7f), (1f, 16f)],
        Crosses = [(0f, 20.8f), (0.1f, 20.85f), (0.5f, 21.05f), (0.9f, 21.6f), (1f, 21.9f)],
        GoesBack = [(0f, 25.4f), (0.1f, 25.6f), (0.5f, 26f), (0.9f, 27.2f), (1f, 27.5f)],
        LandsAndGoesBack = [(0f, 25.8f), (0.1f, 25.95f), (0.5f, 26.35f), (0.9f, 27.3f), (1f, 27.8f)],
        PressesForBoth = [(0f, 19.47f), (0.5f, 19.6f), (1f, 19.95f)],
        PressesForTheFirst = [(0f, 16.6f), (0.5f, 17.7f), (1f, 18.3f)],
        PressesForTheSecond = [(0f, 21.3f), (0.5f, 22.1f), (1f, 23.5f)];

    private readonly bool isJp = region == M12sRegion.Jp;
    private readonly SlaughtershedMarks?[] marked = new SlaughtershedMarks?[3];
    private readonly Dictionary<PartyRole, int>[] places = [[], [], []];
    private readonly Dictionary<PartyRole, (Vector3 At, float Since)> stands = [];

    private readonly float[] savesArmsLength = region switch { M12sRegion.Na => [0.22f, 0.35f, 0.53f], M12sRegion.Eu => [0.21f, 0.32f, 0.56f], _ => [0.17f, 0.38f, 0.67f] };

    private bool inOneGroup;
    private float looseness;

    private float RestsWithin(int round) => (inOneGroup && round < 3 ? 2.6f : round == 3 ? 1.6f : isJp ? 1.1f : 2f) * looseness;

    private static float At(int round) => M12sSlaughtershed.Rounds[round];
    private float OrbSide(int round) => Rolls.SlaughtershedOrb(round) == Direction.W ? -1f : 1f;

    public override void Prepare(Rng pace)
    {
        inOneGroup = pace.NextSingle() < region switch { M12sRegion.Eu => 0.56f, M12sRegion.Na => 0.19f, _ => 0.02f };
        looseness = pace.NextSingle(0.6f, 1.6f);
    }

    public override void Tick()
    {
        foreach (var member in World.Party.ActiveMembers())
            if (member is ISimPartyMember { Role: var role } && (!stands.TryGetValue(role, out var last) || M12sScript.Apart(last.At, member.Position) > 0.15f)) stands[role] = (member.Position, Now);
        for (var round = 0; round < 3; round++)
            if (Now >= At(round) + LooksFrom && Now < At(round) + M12sSlaughtershed.Hits) MakeRoom(round);
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        walk.Leave(318.1f, 319.1f, () => Rests(role, 0), RestsWithin(0));
        var pressed = false;
        for (var round = 0; round < 3; round++)
        {
            var corner = Drawn(pace, LeavesTheCorner);
            ToTheCorners(walk, role, round, pace);
            if (!Rolls.SlaughtershedArms(round).FistsFirst)
            {
                AtTheSnakes(walk, role, round, corner, pace);
                continue;
            }
            var immune = pressed ? Immune.No : Presses(role, round, pace);
            pressed |= immune != Immune.No;
            AtTheFists(walk, role, round, corner, immune, pace);
        }
        AfterHeIsBeaten(walk, role, pace);
    }

    private void AfterHeIsBeaten(SeatWalk walk, PartyRole role, Rng pace)
    {
        const float From = M12sSlaughtershed.Overkill + 13f, Over = M12sSlaughtershed.IsOver + 2.5f;
        var restless = pace.NextSingle();
        if (restless < 0.4f) return;
        if (restless < 0.75f)
        {
            walk.Leave(From, pace.NextSingle(From + 4f, From + 25f), () => Rests(role, 3), 2.6f);
            return;
        }
        for (var at = pace.NextSingle(From, From + 10f); at < Over; at += pace.NextSingle(3f, 9f))
        {
            var spot = SeatWalk.Somewhere(pace, 1f);
            walk.Leave(at, at, () => new Vector3(spot.X * 13f, 0f, spot.Z * 9f));
        }
    }

    private Vector3 Rests(PartyRole role, int round)
    {
        if (inOneGroup && round < 3) return role.IsTank() ? Spot(0f, -2.3f) : role.IsHealer() ? Spot(0f, -0.6f) : role.IsMelee() ? Spot(0.5f, -1.6f) : Spot(0f, 0f);
        if (round == 3) return Spot(0f, role.IsTank() ? -5f : role.IsHealer() ? -3f : role.IsMelee() ? -2.3f : -0.6f);
        return Spot(0f, (region, role.IsTank(), role.IsHealer(), role.IsMelee()) switch
        {
            (M12sRegion.Jp, true, _, _) => -7.7f,
            (M12sRegion.Jp, _, true, _) => -7.3f,
            (M12sRegion.Jp, _, _, true) => -0.2f,
            (M12sRegion.Jp, _, _, _) => 0.1f,
            (_, true, _, _) => -6.2f,
            (_, _, true, _) => -5.9f,
            (_, _, _, true) => -0.2f,
            _ => 0.6f,
        });
    }

    private void ToTheCorners(SeatWalk walk, PartyRole role, int round, Rng pace)
    {
        var at = At(round);
        var off = at + Drawn(pace, isJp ? SetsOffJp : SetsOff);
        var scatter = SeatWalk.Somewhere(pace, 1f);
        var inner = role.IsTank() || role.IsMelee();
        var inTwoSteps = inner && pace.NextSingle() < 0.55f;
        walk.Leave(off, off, () => Corner(role, round, scatter, short_: inTwoSteps), inPlaceBy: at + 13.6f, notBefore: at + 7.25f);
        if (inTwoSteps) walk.Leave(at + 12.1f, at + 13.1f, () => Corner(role, round, scatter, short_: false), inPlaceBy: at + 13.7f, notBefore: at + 11.9f);
    }

    private Vector3 Corner(PartyRole role, int round, Vector3 scatter, bool short_)
    {
        var side = OrbSide(round);
        if (!MarksOf(round).Spread.Contains(role)) return short_ ? Spot(side * 15f, -12.4f) + scatter * 0.4f : Spot(side * 18.65f, -13.75f) + scatter * 0.35f;
        var place = PlaceOf(role, round);
        var spot = PlaceAt(place, side);
        return place == 1
            ? (short_ ? spot + Spot(side * 1.6f, 0.2f) : spot) + scatter * 0.15f
            : spot + scatter * 0.25f;
    }

    private static Vector3 PlaceAt(int place, float orbSide) => (place, orbSide) switch
    {
        (0, < 0f) => Spot(12.05f, -14f),
        (1, < 0f) => Spot(12.95f, -5.85f),
        (2, < 0f) => Spot(19.2f, -14.1f),
        (3, < 0f) => Spot(19.45f, -7f),
        (0, _) => Spot(-11.7f, -13.9f),
        (1, _) => Spot(-12f, -6.7f),
        (2, _) => Spot(-19.2f, -14.1f),
        _ => Spot(-19.2f, -6.7f),
    };

    private SlaughtershedMarks MarksOf(int round)
    {
        if (marked[round] is { } known) return known;
        var marks = SlaughtershedMarks.Among(Rolls, round, World.Party.ActiveMembers().OfType<ISimPartyMember>().Select(m => m.Role).ToList());
        if (Now >= At(round) + M12sSlaughtershed.Marks) marked[round] = marks;
        return marks;
    }

    private int PlaceOf(PartyRole role, int round)
    {
        if (places[round].TryGetValue(role, out var place)) return place;
        var free = new List<int> { 0, 1, 2, 3 };
        Dictionary<PartyRole, int> theirs = [];
        foreach (var each in MarksOf(round).Spread)
        {
            var usual = (each.IsTank() || each.IsMelee() ? 0 : 2) + (each.IsFirstOfItsPair() ? 0 : 1);
            theirs[each] = free.Contains(usual) ? usual : free[0];
            free.Remove(theirs[each]);
        }
        if (marked[round] is not null) foreach (var (each, its) in theirs) places[round][each] = its;
        return theirs.GetValueOrDefault(role);
    }

    private void MakeRoom(int round)
    {
        var side = OrbSide(round);
        foreach (var role in MarksOf(round).Spread)
        {
            if (Seat(role) is not { } me || !World.Party.StratMoves(me)) continue;
            var mine = PlaceOf(role, round);
            if (StandsOn(mine, role) is not { } there || !places[round].TryGetValue(there, out var its) || its == mine || StandsOn(its, role) is not null) continue;
            (places[round][role], places[round][there]) = (its, mine);
        }

        PartyRole? StandsOn(int place, PartyRole but)
        {
            foreach (var (role, (at, since)) in stands)
                if (role != but && Now - since >= StandsAfter && M12sScript.Apart(at, PlaceAt(place, side)) < OnMyPlace && Seat(role)?.IsAlive() == true) return role;
            return null;
        }
    }

    private void AtTheSnakes(SeatWalk walk, PartyRole role, int round, float corner, Rng pace)
    {
        var at = At(round);
        var first = Rolls.SlaughtershedArms(round).WestFirst ? -1f : 1f;
        var z = (isJp, role) switch
        {
            (true, PartyRole.MainTank) => -6.5f,
            (true, PartyRole.OffTank or PartyRole.RegenHealer or PartyRole.ShieldHealer) => -5.1f,
            (true, PartyRole.MeleeDpsA) => -3.4f,
            (true, PartyRole.MeleeDpsB) => -2.6f,
            (true, PartyRole.PhysRangedDps) => -2.9f,
            (true, _) => -1.6f,
            (_, PartyRole.MainTank) => -4.5f,
            (_, PartyRole.OffTank) => -5.1f,
            (_, PartyRole.RegenHealer) => -4.3f,
            (_, PartyRole.ShieldHealer) => -3.7f,
            (_, PartyRole.MeleeDpsA) => -2.6f,
            (_, PartyRole.MeleeDpsB) => -2.1f,
            _ => -1.7f,
        };
        var (crosses, back) = (at + Drawn(pace, Crosses), at + Drawn(pace, GoesBack));
        walk.Leave(at + corner, at + corner, () => Spot(-first * 2.8f, z), 1.5f, inPlaceBy: at + 19.8f, notBefore: at + 14.55f);
        walk.Leave(crosses, crosses, () => Spot(first * 2.5f, z), 1.5f);
        walk.Leave(back, back, () => Rests(role, round + 1), RestsWithin(round + 1));
    }

    private void AtTheFists(SeatWalk walk, PartyRole role, int round, float corner, Immune immune, Rng pace)
    {
        var at = At(round);
        var first = Rolls.SlaughtershedArms(round).WestFirst ? -1f : 1f;
        var apart = isJp ? 1.4f : 1.1f;
        var toTheFirst = (region switch { M12sRegion.Na => Spot(13.2f, -10.1f), M12sRegion.Eu => Spot(12.8f, -9.9f), _ => Spot(11.9f, -8.7f) }) + SeatWalk.Somewhere(pace, apart);
        var toTheSecond = (region switch { M12sRegion.Na => Spot(13.5f, -10f), M12sRegion.Eu => Spot(13.1f, -9.9f), _ => Spot(12.7f, -9f) }) + SeatWalk.Somewhere(pace, apart);
        var bend = Spot(0f, -7.6f) + SeatWalk.Somewhere(pace, 0.7f);
        Vector3 OnSide(float side, Vector3 spot) => spot with { X = side * spot.X };

        bool ComesFromTheOther() => (MarksOf(round).Spread.Contains(role) ? -OrbSide(round) : OrbSide(round)) != first;

        switch (immune)
        {
            case Immune.Both:
                Press(PressesForBoth);
                walk.Leave(at + corner, at + corner, () => Spot(first * 9.4f, -8.1f), 1.5f, inPlaceBy: at + 20f, notBefore: at + 14.55f);
                walk.Leave(at + 21f, at + 23f, () => Spot(first * -8.9f, -7.5f), 1.5f);
                break;
            case Immune.First:
                Press(PressesForTheFirst);
                walk.Leave(at + corner, at + corner, () => Spot(first * 4f, -8f), 1.8f, notBefore: at + 14.55f);
                walk.Leave(at + 20.9f, at + 21.9f, () => OnSide(-first, toTheSecond), inPlaceBy: at + 24.1f, notBefore: at + 20.6f);
                break;
            default:
                walk.Leave(at + corner, at + corner, () => ComesFromTheOther() ? bend : OnSide(first, toTheFirst), inPlaceBy: at + 17.8f, notBefore: at + 14.55f, sprints: true);
                walk.Then(() => OnSide(first, toTheFirst));
                walk.Rest(at + Thrown);
                if (immune == Immune.Second) Press(PressesForTheSecond);
                walk.Leave(at + 21.3f, at + 22.3f, () => immune == Immune.Second ? Spot(first * -10.4f, -8.3f) : OnSide(-first, toTheSecond), inPlaceBy: at + 24.1f, notBefore: at + 21.1f);
                break;
        }
        walk.Rest(at + ThrownAgain);
        var back = at + (immune is Immune.Both or Immune.Second ? pace.NextSingle(25.5f, 26.6f) : Drawn(pace, LandsAndGoesBack) - (isJp ? 0.15f : 0f));
        walk.Leave(back, back, () => Rests(role, round + 1), RestsWithin(round + 1));

        void Press((float Share, float Seconds)[] times) => At(at + Drawn(pace, times), () => new AiManager(World).Kbi(0f, [role]));
    }

    private Immune Presses(PartyRole role, int round, Rng pace)
    {
        if (pace.NextSingle() >= savesArmsLength[round] * (role == PartyRole.PhysRangedDps ? 0.75f : 1.04f)) return Immune.No;
        var (both, first) = region switch { M12sRegion.Na => (0.47f, 0.36f), M12sRegion.Eu => (0.43f, 0.42f), _ => (0.52f, 0.27f) };
        var share = pace.NextSingle();
        return share < both ? Immune.Both : share < both + first ? Immune.First : Immune.Second;
    }
}

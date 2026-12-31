using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sReplication2Walks : M12sWalks
{
    private const int FromTheBoss = 6;
    private const float InReach = 4.7f, FromRange = 5.9f, Edge = 19.4f, Shown = 111.5f, Splash = 117.2f;

    private sealed record Way(M12sTetherPlan Tethers, Vector3[] AtTheSplash, Vector3[] AtTheSlams, Vector3[] AtNetherwrath, Vector3[] AtTheWall)
    {
        public Direction Front => Tethers.Front;
    }

    private static readonly Vector3 BehindHimWest = Spot(-16.3f, 0f), InFrontOfHimEast = Spot(7.8f, -0.1f);

    private static readonly Way
        BananaCodex = new(M12sTetherPlan.Of(Replication2Plan.BananaCodex),
            [Spot(-17.6f, -6.7f), Spot(3.8f, -18.4f), Spot(18.9f, 0f), Spot(3.1f, 18.4f), Spot(-17.8f, 6.4f), Spot(-18.6f, 2.8f), Spot(-11.1f, 0f), Spot(-18.7f, -2.9f)],
            [Spot(-8.4f, -3.8f), Spot(-7.3f, -5.2f), Spot(-7.1f, 4.7f), Spot(-7.1f, 5.2f), Spot(-8.9f, 4.4f), Spot(-7.8f, 5.4f), Spot(-7.8f, -4.9f), Spot(-7.4f, -5.2f)],
            [Spot(-10.6f, -7.2f), BehindHimWest, BehindHimWest, BehindHimWest, Spot(-10.4f, 7.1f), Spot(-10f, 3.6f), BehindHimWest, Spot(-10f, -3.5f)],
            [Spot(-17.9f, -6.3f), default, default, default, Spot(-17.9f, 5.9f), Spot(-18.6f, 3.1f), default, Spot(-18.7f, -2.7f)]),
        Ushiko = new(M12sTetherPlan.Of(Replication2Plan.Ushiko),
            [Spot(17.8f, -6.3f), Spot(18.7f, -2.7f), Spot(12.9f, 0f), Spot(18.8f, 2.7f), Spot(17.8f, 6.4f), Spot(-0.7f, 18.7f), Spot(-18.7f, 0f), Spot(-0.4f, -19f)],
            [Spot(9.9f, -3.7f), Spot(8.5f, -4.8f), Spot(8.4f, 4.8f), Spot(8.7f, 4.8f), Spot(9.9f, 3.5f), Spot(8f, 4.8f), Spot(8f, -4.9f), Spot(8.1f, -5.1f)],
            [Spot(17.2f, -5.9f), Spot(15.1f, -3.4f), InFrontOfHimEast, Spot(15.1f, 3.4f), Spot(17.2f, 5.9f), InFrontOfHimEast, InFrontOfHimEast, InFrontOfHimEast],
            [Spot(18f, -6.3f), Spot(19f, -2.5f), default, Spot(18.9f, 2.8f), Spot(17.8f, 6.4f), default, default, default]),
        TrueNorth = new(M12sTetherPlan.Of(Replication2Plan.TrueNorth),
            [Spot(0f, -11.2f), Spot(3.2f, -18.7f), Spot(6.1f, -17.8f), Spot(18.2f, 4.2f), Spot(0f, 18.9f), Spot(-18.1f, 5.3f), Spot(-5.9f, -17.9f), Spot(-3.3f, -18.6f)],
            [Spot(5.3f, -8.2f), Spot(4.5f, -9.3f), Spot(5.5f, -8.2f), Spot(5.5f, -7.8f), Spot(-5.6f, -7.3f), Spot(-5.9f, -7.7f), Spot(-5.7f, -7.9f), Spot(-4.7f, -9.3f)],
            [Spot(6.6f, -9.2f), Spot(2.6f, -19.1f), Spot(5.9f, -18.3f), Spot(6.2f, -9.5f), Spot(-6.4f, -9.3f), Spot(-6.7f, -9.3f), Spot(-5.4f, -18.3f), Spot(-2.5f, -19f)],
            [default, default, default, default, default, default, default, default]);

    private static readonly (float Share, float Seconds)[]
        ToTheirOwn = [(0f, 88.95f), (0.1f, 89.4f), (0.5f, 90.2f), (0.9f, 92f), (1f, 93f)],
        ToTheTethers = [(0f, 104f), (0.1f, 104.3f), (0.5f, 105f), (0.9f, 106.9f), (1f, 107.2f)],
        ToTheSplash = [(0f, 111.8f), (0.1f, 112f), (0.5f, 112.7f), (0.9f, 113.8f), (1f, 114.2f)],
        ToTheSlams = [(0f, 119.75f), (0.1f, 119.9f), (0.5f, 120.5f), (0.9f, 121.3f), (1f, 121.6f)],
        ToTheSlamsFromFarOff = [(0f, 119.75f), (0.5f, 120.1f), (1f, 120.3f)],
        BehindHim = [(0f, 127.1f), (0.1f, 127.3f), (0.5f, 127.9f), (0.9f, 128.7f), (1f, 129f)],
        ToNetherwrath = [(0f, 131f), (0.1f, 131.2f), (0.5f, 132.4f), (0.9f, 134.3f), (1f, 135.5f)],
        OnceItIsCast = [(0f, 144.5f), (0.1f, 144.9f), (0.5f, 146f), (0.9f, 147.4f), (1f, 148f)],
        ToTheWall = [(0f, 150.8f), (0.1f, 150.9f), (0.5f, 151.45f), (0.9f, 152.25f), (1f, 152.5f)],
        ToTheFirstSlam = [(0f, 150.8f), (0.1f, 150.97f), (0.5f, 151.4f), (0.9f, 152.3f), (1f, 152.5f)],
        ToTheSecondSlam = [(0f, 154.55f), (0.1f, 154.7f), (0.5f, 155f), (0.9f, 155.5f), (1f, 155.7f)],
        ToEastAndWest = [(0f, 154.74f), (0.1f, 154.77f), (0.5f, 154.9f), (0.9f, 155.4f), (1f, 155.6f)],
        BackNorth = [(0f, 158.5f), (0.1f, 158.6f), (0.5f, 158.9f), (0.9f, 159.4f), (1f, 159.6f)],
        Home = [(0f, 162.9f), (0.1f, 163f), (0.5f, 163.6f), (0.9f, 165.6f), (1f, 166.2f)];

    private readonly Dictionary<PartyRole, Direction> jobs = [];
    private readonly Dictionary<PartyRole, (Vector3 At, float Since)> stands = [];

    private Way way = null!;
    private float? kicksTo;

    public override void Prepare(Rng pace)
    {
        kicksTo = null;
        way = State.Plans.Replication2 switch
        {
            Replication2Plan.BananaCodex => BananaCodex,
            Replication2Plan.Ushiko => Ushiko,
            _ => TrueNorth,
        };
    }

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        float When((float Share, float Seconds)[] times) => Drawn(pace, times);
        void Go(float at, Func<Vector3> spot, float scatter, float? inPlaceBy = null, float? notBefore = null) => walk.Leave(at, at, spot, scatter, inPlaceBy, notBefore);

        var front = Degrees(way.Front);
        var around = role == State.Plans.DoubleSobat(0).Holder ? front + pace.NextSingle(-12f, 12f) : front + 180f + pace.NextSingle(-75f, 75f);
        var away = role.IsTank() || role.IsMelee() ? InReach : FromRange;
        walk.Leave(69.1f, 71f, () => At(around, away), 0.5f);

        var (own, forward) = (OwnPlace(role), pace.NextSingle(-0.7f, 0.7f));
        Go(When(ToTheirOwn), () => InFrontOf(own, forward), 0.5f);
        var fromTheClone = pace.NextSingle(2.6f, 4.6f);
        Go(When(ToTheTethers), () => WhereToPass(role, own, forward, fromTheClone), 0f);

        Go(When(ToTheSplash) + (Task(own) switch { null => 1f, CloneAttack.Burst => 0.4f, _ => 0f }), () => OnTheFloor(way.AtTheSplash[Job(role).Index()]), 0.3f, inPlaceBy: Splash, notBefore: 111.7f);
        Go(Task(own) switch { null or CloneAttack.Burst => When(ToTheSlamsFromFarOff), CloneAttack.Splash => When(ToTheSlams) + 1.3f, _ => When(ToTheSlams) + 0.4f }, () => FromHim(way.AtTheSlams[Job(role).Index()]), Task(own) == CloneAttack.Projection ? 0.2f : 0.5f, inPlaceBy: 124.6f, notBefore: 119.7f);
        var (aside, behind) = (pace.NextSingle(-1.4f, 1.4f), pace.NextSingle(2.8f, 4f));
        Go(When(BehindHim), () => AwayFromTheKick(aside, behind), 0f, inPlaceBy: 129.8f, notBefore: 127f);
        Go(When(ToNetherwrath), () => ForNetherwrath(role), 0.25f, notBefore: 130.7f);

        if (way == TrueNorth) LayOutTrueNorth(walk, role, pace);
        else LayOutOneSide(walk, role, pace);

        var home = Degrees(way.Front) + pace.NextSingle(-100f, 100f);
        Go(When(Home), () => At(home, away), 0.5f, notBefore: 162.8f);
    }

    private void LayOutOneSide(SeatWalk walk, PartyRole role, Rng pace)
    {
        var (toWall, toFirst, toSecond) = (Drawn(pace, ToTheWall), Drawn(pace, ToTheFirstSlam), Drawn(pace, ToTheSecondSlam));
        var east = way == Ushiko;
        var (first, between, second) = east ? (Spot(9.4f, -7.2f), Spot(7.4f, 1.6f), Spot(9f, 6.9f)) : (Spot(-9.7f, 7.9f), Spot(-7f, -1.8f), Spot(-9.4f, -7.8f));
        walk.Leave(toFirst, toFirst, () => IsLinedUp(role) ? way.AtTheWall[Job(role).Index()] : first, 0.25f, inPlaceBy: 153.7f, notBefore: 150.75f);
        walk.Leave(toSecond, toSecond, () => IsLinedUp(role) ? way.AtTheWall[Job(role).Index()] : between, 0.25f, notBefore: 154.45f);
        walk.Then(() => IsLinedUp(role) ? way.AtTheWall[Job(role).Index()] : second, 0.25f);
    }

    private void LayOutTrueNorth(SeatWalk walk, PartyRole role, Rng pace)
    {
        var goesEast = role.IsTank() || role.IsMelee();
        var (cast, toFirst, toSides, back) = (Drawn(pace, OnceItIsCast), Drawn(pace, ToTheFirstSlam) + 0.7f, Drawn(pace, ToEastAndWest), Drawn(pace, BackNorth));
        walk.Leave(cast, cast, () => ForNetherwrathOnceSeen(role), 0.25f, inPlaceBy: 149.4f, notBefore: 144.3f);
        walk.Leave(toFirst, toFirst, () => goesEast ? Spot(7.6f, -13.5f) : Spot(-6.6f, -14.8f), 1.5f, inPlaceBy: 153.7f, notBefore: 150.75f);
        walk.Leave(toSides, toSides, () => goesEast ? Spot(13.8f, -2.3f) : Spot(-13.8f, -1.3f), 0.8f, inPlaceBy: 158f, notBefore: 154.74f);
        var staysWest = !goesEast && pace.NextSingle() < 0.77f;
        walk.Leave(back, back, () => goesEast ? Spot(5.5f, -14.2f) : staysWest ? Spot(-13.3f, -4.4f) : Spot(-4.5f, -14.5f), 0.8f, inPlaceBy: 161.6f, notBefore: 158.45f);
    }

    public override void Tick()
    {
        if (Now is > 103f and < Shown) WatchWhoStands();
        else if (Now is > Shown and < 117f) SeeWhoHasWhat();
    }

    public override float? Faces(PartyRole role)
    {
        if (Now is < 124.6f or > 127.1f || Task(Job(role)) != CloneAttack.Projection || Seat(role) is not { } me || Boss is not { } boss) return null;
        var others = World.Party.ActiveMembers().Where(m => m != me && m.IsAlive()).Select(m => me.Placement().Face(m.Position).Rotation).ToList();
        var atHim = me.Placement().Face(boss.Position).Rotation;
        var ways = Enumerable.Range(0, 24).Select(i => atHim + (i % 2 == 0 ? 1f : -1f) * ((i + 1) / 2) * MathF.PI / 12f).ToList();
        foreach (var clear in ways.Where(w => Clearance(w) > 0.7f)) return clear;
        return ways.MaxBy(Clearance);

        float Clearance(float facing) => others.Count == 0 ? MathF.PI : others.Min(o => MathF.Abs(MathF.IEEERemainder(o - facing, MathF.Tau)));
    }

    private static float Degrees(Direction place) => float.RadiansToDegrees(place.RadiansFromNorth);

    private Direction OwnPlace(PartyRole role) => Rolls.UnderstudyPlaces.TryGet(role, out var place) ? place : Direction.N;

    private CloneAttack? Task(Direction place) => way.Tethers.Of(place);

    private int? SourceFor(Direction place) => Task(place) == CloneAttack.Splash ? FromTheBoss : way.Tethers.CloneFor(place, Rolls.CloneRing);

    private static int SourceOf(SimEnemy from) => from.BNpcBaseId == BNpcBaseId.LindwurmII ? FromTheBoss
        : (int)MathF.Round((MathF.Atan2(from.Position.X, -from.Position.Z) / MathF.Tau + 1f) * 6f) % 6;

    private Direction Job(PartyRole role) => jobs.TryGetValue(role, out var job) ? job : OwnPlace(role);

    private bool IsLinedUp(PartyRole role) => Task(Job(role)) is CloneAttack.Projection or CloneAttack.Slam;

    private static Vector3 OnTheFloor(Vector3 spot) => spot.Length() > Edge ? Vector3.Normalize(spot) * Edge : spot;

    private Vector3 InFrontOf(Direction place, float forward) => At(Degrees(place), Task(place) switch
    {
        CloneAttack.Splash => 2.9f,
        null => 7.2f,
        _ => 6.4f,
    } + forward);

    private Vector3 WhereToPass(PartyRole role, Direction own, float forward, float fromTheClone)
    {
        var tethers = M12sPassedTethers.On(World);
        if ((SourceFor(own) ?? LeftOver(tethers)) is not { } wanted) return InFrontOf(own, forward);
        var tether = tethers.FirstOrDefault(t => SourceOf(t.From) == wanted);
        if (tether.From is null || Seat(role) is not { } me) return InFrontOf(own, forward);
        var away = wanted == FromTheBoss ? fromTheClone - 2.2f : fromTheClone;
        if (tether.To != me) return M12sPassedTethers.InTheWay(tether.From.Position, tether.To.Position, away);
        var stands = World.Party.StratPosition(me);
        if (M12sScript.Apart(stands, tether.From.Position) < away + 1f) return stands;
        return wanted == FromTheBoss ? At(Degrees(own), away) : tether.From.Position with { Y = 0f } - Vector3.Normalize(tether.From.Position with { Y = 0f }) * away;
    }

    private int? LeftOver(IReadOnlyList<(SimEnemy From, SimCharacter To, ushort Id)> tethers)
    {
        if (Now < 107f) return null;
        foreach (var place in Direction.All)
        {
            if (SourceFor(place) is not { } source || tethers.FirstOrDefault(t => SourceOf(t.From) == source) is not { To: { } holder }) continue;
            if (Rolls.UnderstudyPlaces.Holders(place) is not [var due, ..] || Seat(due) == holder) continue;
            if (!Seat(due).IsAlive() || (stands.TryGetValue(due, out var stood) && Now - stood.Since > 1.5f)) return source;
        }
        return null;
    }

    private void WatchWhoStands()
    {
        foreach (var role in Enum.GetValues<PartyRole>())
            if (Seat(role) is { } member && (!stands.TryGetValue(role, out var stood) || M12sScript.Apart(stood.At, member.Position) > 0.5f))
                stands[role] = (member.Position, Now);
    }

    private void SeeWhoHasWhat()
    {
        var tethers = M12sPassedTethers.On(World).Where(t => t.Id == TetherId.Locked).ToList();
        if (tethers.Count == 0) return;
        foreach (var role in Enum.GetValues<PartyRole>())
        {
            var held = tethers.Where(t => t.To == Seat(role)).Select(t => (int?)SourceOf(t.From)).ToList();
            if (held.Count == 0) held.Add(null);
            if (!held.Contains(SourceFor(OwnPlace(role)))) jobs[role] = Direction.All.First(place => SourceFor(place) == held[0]);
            else jobs[role] = OwnPlace(role);
        }
    }

    private Vector3 BossStands => Boss is { } boss ? boss.Position with { Y = 0f } : default;

    private Vector3 FromHim(Vector3 spot)
    {
        var off = BossStands - way.AtTheSplash[way.Front.Index()];
        return OnTheFloor(spot + (off.Length() > 3f ? Vector3.Normalize(off) * 3f : off));
    }

    private Vector3 AwayFromTheKick(float aside, float behind)
    {
        if (Boss is { IsCasting: true } boss) kicksTo = boss.CastRotation;
        var (sin, cos) = MathF.SinCos(kicksTo ?? Boss?.Rotation ?? 0f);
        return OnTheFloor(BossStands - new Vector3(sin, 0f, cos) * behind + new Vector3(cos, 0f, -sin) * aside);
    }

    private Vector3 ForNetherwrath(PartyRole role)
    {
        var spot = way.AtNetherwrath[Job(role).Index()];
        return way == TrueNorth && IsLinedUp(role) ? OnTheFloor(spot) : FromHim(spot);
    }

    private Vector3 ForNetherwrathOnceSeen(PartyRole role)
    {
        var job = Job(role);
        if (IsLinedUp(role)) return ForNetherwrath(role);
        var far = Rolls.Netherwrath == Reach.Far;
        return FromHim(way.Front.ClockwiseSteps(job) switch
        {
            0 => far ? Spot(8.5f, -9.6f) : Spot(7.3f, -9.7f),
            3 => far ? Spot(10.7f, -9.3f) : Spot(4.7f, -9.6f),
            4 => far ? Spot(-8.7f, -9.6f) : Spot(-6.8f, -9.4f),
            _ => far ? Spot(-11.2f, -9.6f) : Spot(-4.9f, -9.7f),
        });
    }
}

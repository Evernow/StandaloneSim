using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.Ass;

public sealed class BlessedBeaconAi(SimWorld world, AiManager ai, PartyRole firstTarget, PartyRole secondTarget)
{
    private const float BetweenLooks = 0.5f;
    private const float StillPerLook = 0.5f;
    private const float InFrontOfThem = 3f;
    private const float BesideTheirLine = 1.2f;
    private const float NearestCover = 2.5f;
    private const float WorthAStep = 0.75f;
    private const int LooksBeforeGivingWayFromTheSpot = 2;

    private readonly PartyRole[] covers = AssZone.Instance.SeatOrder.Where(role => role != firstTarget && role != secondTarget).ToArray();
    private readonly Dictionary<PartyRole, PartyRole> covering = [];
    private readonly Dictionary<PartyRole, Vector3> coverSpots = [];
    private readonly Dictionary<PartyRole, Vector3> lastSeen = [];
    private readonly Dictionary<PartyRole, Vector3> sentTo = [];
    private readonly Dictionary<PartyRole, int> looksWithSomeoneOnMine = [];
    private Vector3 boss;
    private BlessedBeaconLineup lineup;
    private float over;

    public void LineUp(Vector3 bossLanding, float seconds)
    {
        boss = bossLanding;
        over = world.Events.Elapsed + seconds;
        foreach (var role in AssZone.Instance.SeatOrder) lastSeen[role] = At(role);
        PlanAround(At(firstTarget));
        SendTheTargets();
        world.Events.Add(BetweenLooks, () =>
        {
            PairUpWithTheShortestWalks();
            SendTheCovers();
            LookAgainSoon();
        });
    }

    private void LookAgainSoon()
    {
        foreach (var role in AssZone.Instance.SeatOrder) lastSeen[role] = At(role);
        if (world.Events.Elapsed + BetweenLooks < over) world.Events.Add(BetweenLooks, Look);
    }

    private void Look()
    {
        if (FirstTargetStandsWhereTheSecondLineCrossesTheirs())
        {
            PlanAround(At(firstTarget));
            SendTheTargets();
        }
        FollowATargetWhoStandsSomewhereElse(firstTarget);
        FollowATargetWhoStandsSomewhereElse(secondTarget);
        foreach (var me in covers.Where(GivesWay).ToList())
        {
            covering[me] = OtherTarget(covering[me]);
            looksWithSomeoneOnMine[me] = 0;
        }
        SendTheCovers();
        LookAgainSoon();
    }

    private void PlanAround(Vector3 first)
    {
        lineup = BlessedBeaconLineup.Of(boss, first);
        coverSpots[firstTarget] = lineup.FirstCover;
        coverSpots[secondTarget] = lineup.SecondCover;
    }

    private void PairUpWithTheShortestWalks()
    {
        if (covers is not [var one, var other]) return;
        float Walk(PartyRole cover, PartyRole target) => Flat(At(cover), At(target));
        var crossed = Walk(one, secondTarget) + Walk(other, firstTarget) < Walk(one, firstTarget) + Walk(other, secondTarget);
        covering[one] = crossed ? secondTarget : firstTarget;
        covering[other] = OtherTarget(covering[one]);
    }

    private bool FirstTargetStandsWhereTheSecondLineCrossesTheirs()
        => StoodStill(firstTarget) && Flat(At(firstTarget), boss) > NearestCover && !lineup.StaysClearOf(boss, At(firstTarget));

    private void FollowATargetWhoStandsSomewhereElse(PartyRole target)
    {
        var away = At(target) - boss;
        if (!StoodStill(target) || away.Length() <= NearestCover) return;
        var line = Vector3.Normalize(away);
        var spot = coverSpots[target] - boss;
        var beside = MathF.Abs(spot.X * line.Z - spot.Z * line.X) > BesideTheirLine || Vector3.Dot(spot, line) < 0f;
        if (beside || spot.Length() > away.Length() - 1f)
            coverSpots[target] = boss + Math.Clamp(away.Length() - BlessedBeaconLineup.TargetBehindCover, NearestCover, BlessedBeaconLineup.FarthestCover) * line;
    }

    private bool GivesWay(PartyRole me)
    {
        if (!covering.TryGetValue(me, out var mine)) return false;
        var other = covers.Single(role => role != me);
        if (!PlainlyCovers(other, mine))
        {
            looksWithSomeoneOnMine[me] = 0;
            return false;
        }
        var looks = looksWithSomeoneOnMine[me] = looksWithSomeoneOnMine.GetValueOrDefault(me) + 1;
        return looks >= LooksBeforeGivingWayFromTheSpot || Flat(At(other), coverSpots[mine]) < Flat(At(me), coverSpots[mine]);
    }

    private bool PlainlyCovers(PartyRole who, PartyRole target)
    {
        if (world.Party.Get(who) is not { } member || !member.IsAlive()) return false;
        var (spot, otherSpot) = (coverSpots[target], coverSpots[OtherTarget(target)]);
        var (now, before) = (At(who), lastSeen[who]);
        if (Flat(now, spot) >= Flat(now, otherSpot)) return false;
        if (StoodStill(who)) return Flat(now, spot) < InFrontOfThem;
        var walked = Flat(now, before);
        var nearer = Flat(before, spot) - Flat(now, spot);
        return nearer > 0.6f * walked && nearer - (Flat(before, otherSpot) - Flat(now, otherSpot)) > 0.3f * walked;
    }

    private PartyRole OtherTarget(PartyRole target) => target == firstTarget ? secondTarget : firstTarget;

    private bool StoodStill(PartyRole role) => Flat(At(role), lastSeen[role]) < StillPerLook;

    private Vector3 At(PartyRole role) => world.Party.Get(role)?.Position ?? Vector3.Zero;

    private void SendTheTargets()
    {
        Send(firstTarget, lineup.FirstTarget);
        Send(secondTarget, lineup.SecondTarget);
    }

    private void SendTheCovers()
    {
        foreach (var (cover, target) in covering) Send(cover, coverSpots[target]);
    }

    private void Send(PartyRole role, Vector3 spot)
    {
        if (sentTo.TryGetValue(role, out var going) && Flat(going, spot) < WorthAStep) return;
        sentTo[role] = spot;
        ai.Move(0f, () => AiMove.Create(PerRole.All.Select(r => r == role ? new Vector2(spot.X, spot.Z) : (Vector2?)null).ToArray()).NaturalOrder(), jitter: 0f);
    }

    private static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(ZelessGeometry.Xz(a), ZelessGeometry.Xz(b));
}

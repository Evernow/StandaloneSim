using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru;
using Turn = AnoMech.Scenarios.M12s.M12sOrbPlan.Turn;

namespace AnoMech.Scenarios.M12s;

internal sealed class M12sMortalSlayerWalks(M12sRegion region, bool second) : M12sWalks
{
    private readonly float later = second ? M12sMortalSlayer.SecondAfter : 0f;
    private readonly bool isJp = region == M12sRegion.Jp;
    private M12sOrbPlan plan = null!;
    private M12sStanding standing = null!;

    private bool HasHomes => State.Plans.MortalSlayer == MortalSlayerPlan.Priority;

    private static readonly (float Share, float Seconds)[] ProvokesAtThePull = [(0f, -10.05f), (0.5f, -9.8f), (0.9f, -7.5f), (1f, -7f)];

    public override void Prepare(Rng pace)
    {
        (plan, standing) = (new M12sOrbPlan(Rolls.Orbs(second), State.Plans.MortalSlayer, region), new M12sStanding(World));
        if (!second && pace.NextSingle() < region switch { M12sRegion.Na => 0.25f, M12sRegion.Eu => 0.29f, _ => 0.53f }) At(Drawn(pace, ProvokesAtThePull), () => Tanks.Provoke(PartyRole.MainTank));
    }

    public override void Tick() => standing.Tick();

    public override void LayOut(SeatWalk walk, PartyRole role, Rng pace)
    {
        var turn = plan.Of(role);
        if (second) walk.Leave(284.5f, 287f, () => InTheMiddle(role), 1.5f);
        else walk.Leave(-9.5f, -7.5f, () => AtThePull(role), 2f);
        if (HomeOf(role) is { } home) walk.Leave(12f + later, 18f + later, () => home, 1f);
        ToItsSide(walk, role, turn);
        TakesItsOrb(walk, role, turn, pace);
        if (!second) ToTheCorner(walk, role);
        else walk.Leave(314.9f, 316f, () => Spot(0f, role.IsTank() ? -2f : -0.7f), 1.5f);
    }

    private static Vector3 AtThePull(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => Spot(0f, -1.3f),
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(0f, -0.4f),
        PartyRole.RegenHealer => Spot(-0.5f, 1f),
        PartyRole.ShieldHealer => Spot(0.5f, 1.1f),
        PartyRole.PhysRangedDps => Spot(-0.4f, 1.9f),
        _ => Spot(0.2f, 1.8f),
    };

    private static Vector3 InTheMiddle(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => Spot(0f, -1.5f),
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => Spot(0f, -0.5f),
        PartyRole.RegenHealer => Spot(-0.5f, 0f),
        PartyRole.ShieldHealer => Spot(0.5f, 0f),
        _ => Spot(0f, 1.3f),
    };

    private Vector3? HomeOf(PartyRole role) => !HasHomes ? null : role switch
    {
        PartyRole.MainTank when isJp => Spot(-2.2f, -1.3f),
        PartyRole.OffTank when isJp => Spot(2.2f, -1.3f),
        PartyRole.RegenHealer => isJp ? Spot(-4.5f, -1.2f) : Spot(-3.6f, -0.4f),
        PartyRole.ShieldHealer => isJp ? Spot(3f, -1.6f) : Spot(1.8f, -0.4f),
        PartyRole.MeleeDpsA => Spot(-3f, -1.2f),
        PartyRole.MeleeDpsB => Spot(3f, -1.2f),
        _ => null,
    };

    private bool LivesThere(PartyRole role) => HasHomes && (role.IsHealer() || role.IsMelee());

    private (float From, float To) Reacts(PartyRole role, Turn turn) => role switch
    {
        PartyRole.PhysRangedDps when HasHomes && !turn.IsWest => isJp ? (1.5f, 2.8f) : (2f, 5f),
        PartyRole.CasterDps when HasHomes && turn.IsWest => isJp ? (1.5f, 2.8f) : (2f, 5f),
        PartyRole.PhysRangedDps => (0.9f, 2f),
        PartyRole.CasterDps => (1.6f, 3f),
        PartyRole.RegenHealer or PartyRole.ShieldHealer => (1.2f, 2.6f),
        _ => (0.6f, 1.6f),
    };

    private void ToItsSide(SeatWalk walk, PartyRole role, Turn turn)
    {
        if (LivesThere(role)) return;
        var (from, to) = Reacts(role, turn);
        var known = Shown(plan.GivenAwayBy);
        walk.Leave(known + from, known + to, () => On(turn, region == M12sRegion.Na ? 5.6f : 4.8f, plan.FirstOn(turn.IsWest).IsPaired && !isJp ? 1.6f : -0.3f), plan.FirstOn(turn.IsWest).IsPaired ? 0.4f : 1.2f);
    }

    private void TakesItsOrb(SeatWalk walk, PartyRole role, Turn turn, Rng pace)
    {
        var (from, to) = LivesThere(role) ? (0.6f, 1.8f) : Reacts(role, turn);
        var seen = LivesThere(role) ? Shown(turn.Pair) : Shown(Math.Max(turn.Pair, plan.GivenAwayBy));
        var hit = Hit(turn.Pair);
        var scatter = Soaks(turn).Scatter;
        var partner = plan.PartnerOf(role);
        var canSwap = turn.IsPaired && partner.IsTank() == role.IsTank();
        Vector3 Soak() => Soaks(canSwap && standing.IsTaken(Soaks(turn).At, partner, role, isLate: Now > hit - 1.9f) ? turn with { IsNearest = !turn.IsNearest } : turn).At;
        var before = plan.Before(turn);
        if (isJp && turn is { IsPaired: true, IsNearest: true, Pair: > 0 } && plan.IsPairedOn(!turn.IsWest, turn.Pair - 1)) walk.Leave(Hit(turn.Pair - 1) + 0.3f, Hit(turn.Pair - 1) + 1.4f, Soak, scatter, inPlaceBy: hit - 0.8f, notBefore: Hit(turn.Pair - 1) + 0.1f);
        else if (before.Count == 0) walk.Leave(seen + from, region == M12sRegion.Na ? seen + to : turn.Pair == 0 ? seen + from + 2.5f : MathF.Max(hit - 4f, seen + from + 0.4f), Soak, scatter, inPlaceBy: hit - 1.2f, notBefore: seen + from);
        else
        {
            walk.Leave(seen + from, seen + to, () => Waits(turn, before.Count, before[0], before.Count), before[0].IsPaired ? 0.4f : 0.8f);
            foreach (var pair in before.Select(other => other.Pair).Distinct().SkipLast(1))
            {
                var next = before.First(other => other.Pair > pair);
                walk.Leave(Hit(pair) + 0.4f, Hit(pair) + 1.6f, () => Waits(turn, before.Count(other => other.Pair > pair), next, before.Count), next.IsPaired ? 0.4f : 0.8f);
            }
            var last = Hit(before[^1].Pair);
            walk.Leave(last + 0.7f, last + 2.3f, Soak, scatter, inPlaceBy: hit - pace.NextSingle(0.1f, 0.6f), notBefore: last + 0.5f);
        }
        if (turn.Pair == 3) return;
        if (isJp)
        {
            walk.Leave(hit + 0.4f, hit + 1.3f, () => On(turn, 15.3f, -7.6f), 0.5f, inPlaceBy: hit + 2.7f, notBefore: hit + 0.3f);
            walk.Then(() => On(turn, 14.7f, -3.4f), 0.6f);
            walk.Then(() => On(turn, 12f, -1.6f), 0.8f);
            walk.Then(() => On(turn, 8f, 0.7f), 1.2f);
        }
        else walk.Leave(hit + 0.4f, hit + (region == M12sRegion.Na ? 1.5f : 1.3f), () => On(turn, 15.8f, -12.3f), 1.3f, inPlaceBy: hit + 2.7f, notBefore: hit + 0.3f);
    }

    private (Vector3 At, float Scatter) Soaks(Turn turn) => (turn.IsPaired, turn.IsNearest, isJp) switch
    {
        (true, true, true) => (On(turn, 3.2f, -8.8f), 0.6f),
        (true, false, true) => (On(turn, 10.1f, -13.2f), 0.6f),
        (true, true, false) => (On(turn, 6.3f, -13.7f), 0.5f),
        (true, false, false) => (On(turn, 5.7f, -5.5f), 0.5f),
        _ => (region switch
        {
            M12sRegion.Na => On(turn, 6.1f, -13.1f),
            M12sRegion.Eu => On(turn, 6.2f, -12.9f),
            _ => plan.Before(turn).Count == 0 ? On(turn, 8.9f, -13.1f) : On(turn, 6f, -11.8f),
        }, 0.9f),
    };

    private Vector3 Waits(Turn turn, int ahead, Turn next, int startedBehind)
    {
        var (x, z) = (region, ahead) switch
        {
            (M12sRegion.Na, 1) when startedBehind == 1 => (5.8f, -4.5f),
            (M12sRegion.Na, 1) => (5.6f, startedBehind == 2 ? -2.5f : -1.5f),
            (M12sRegion.Na, 2) when startedBehind == 3 => (5.2f, 1.5f),
            (M12sRegion.Na, 2) => (5.7f, -0.5f),
            (M12sRegion.Na, _) => (5.2f, 1f),
            (M12sRegion.Eu, 1) when startedBehind == 1 => (5.5f, -2.3f),
            (M12sRegion.Eu, 1) => (4.8f, 0f),
            (M12sRegion.Eu, 2) => (4.6f, 0.3f),
            (M12sRegion.Eu, _) => (4f, 1f),
            (M12sRegion.Jp, 1) when startedBehind > 1 => (4.8f, 0.4f),
            (_, 1) => (4.9f, -0.5f),
            (_, 2) => (5f, 0.3f),
            _ => (4.8f, 1f),
        };
        return On(turn, x, next.IsPaired && !isJp ? 1.6f : z);
    }

    private void ToTheCorner(SeatWalk walk, PartyRole role)
    {
        if (isJp && role == PartyRole.ShieldHealer)
        {
            walk.Leave(40f, 42.5f, () => Spot(-3.6f, -2f), 1.5f);
            walk.Leave(45.5f, 48.5f, () => M12sAct1Walks.BeforeAct1(role, region), 1.5f);
        }
        else walk.Leave(40.2f, role.IsHealer() || role == PartyRole.CasterDps ? 44f : 42.8f, () => M12sAct1Walks.BeforeAct1(role, region), 1.5f);
    }

    private float Shown(int pair) => M12sMortalSlayer.Shows[pair] + later;
    private float Hit(int pair) => M12sMortalSlayer.Hits[pair] + later;
    private static Vector3 On(Turn turn, float x, float z) => Spot(turn.IsWest ? -x : x, z);
}

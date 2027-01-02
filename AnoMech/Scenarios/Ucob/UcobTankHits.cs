using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob;

// Which tank takes each of a run's tankbusters, on the clock of the whole phase.
internal static class UcobTankHits
{
    private static readonly MitButton[] Everything = [MitButton.BigMitigation, MitButton.Rampart, MitButton.ExtraMitigation, MitButton.ShortMitigation];
    // What is back in time where they share one right after the other.
    private static readonly MitButton[] Half = [MitButton.Rampart, MitButton.ExtraMitigation, MitButton.ShortMitigation], OtherHalf = [MitButton.BigMitigation, MitButton.ShortMitigation];
    private static readonly MitButton[] Invulnerable = [MitButton.Invulnerability], ForTheBiggest = [MitButton.ShortMitigation, MitButton.ExtraMitigation];
    private static readonly PartyRole[] BothTanks = [PartyRole.MainTank, PartyRole.OffTank];

    // These are on whoever has the boss as the cast starts: tanks swap during it.
    private static readonly uint[] Casts = [ActionId.DeathSentence, ActionId.Ravensbeak, ActionId.FlareBreath, ActionId.Flatten];
    private const float CastSeconds = 3.9f;

    // Holder: who has the boss that deals it at a moment of this clock. First: the ones that need the most.
    public static IReadOnlyList<TankHit> Of(IReadOnlyList<KnownHit> known, IReadOnlyList<uint> busters, Func<float, PartyRole> holder, uint first = 0)
    {
        var hits = known.Where(h => busters.Contains(h.ActionId)).Select(h => new TankHit(h.ActionId, h.At, holder(Casts.Contains(h.ActionId) ? h.Decided - CastSeconds : h.Decided), First: h.ActionId == first)).ToList();
        if (first == 0 || hits.Select(h => h.Seat).Distinct().Count() > 1) return hits;
        // One tank for all of them: the sheet has the other one's for some. The first is taken invulnerable.
        var invulnerable = hits.First(h => h.First);
        return [.. hits.Select(h => h.First && h != invulnerable ? h with { Also = ForTheBiggest } : h)];
    }

    // Each of them taken by one tank, invulnerable, or shared. Which: its number in the run.
    public static IReadOnlyList<TankHit> Of(IReadOnlyList<KnownHit> known, IReadOnlyList<uint> busters, IReadOnlyList<TankWay> ways, Func<KnownHit, int> which)
        => [.. known.Where(h => busters.Contains(h.ActionId)).SelectMany(h => which(h) is var n && ways[n] == TankWay.Together
            ? BothTanks.Select(tank => new TankHit(h.ActionId, h.At, tank, Shared(ways, n, tank), Shared(ways, n, tank), Only: n + 1 < ways.Count && ways[n + 1] == TankWay.Together ? Shared(ways, n, tank) : null))
            : [new TankHit(h.ActionId, h.At, ways[n] == TankWay.MainTank ? PartyRole.MainTank : PartyRole.OffTank, Also: Invulnerable)])];

    private static MitButton[] Shared(IReadOnlyList<TankWay> ways, int n, PartyRole tank)
    {
        bool IsShared(int i) => i >= 0 && i < ways.Count && ways[i] == TankWay.Together;
        if (!IsShared(n - 1) && !IsShared(n + 1)) return Everything;
        // Whoever took none alone still has their invulnerability for the longest one.
        if (n == ways.Count - 1 && !ways.Contains(tank == PartyRole.MainTank ? TankWay.MainTank : TankWay.OffTank)) return Invulnerable;
        return n % 2 == 0 ? Half : OtherHalf;
    }
}

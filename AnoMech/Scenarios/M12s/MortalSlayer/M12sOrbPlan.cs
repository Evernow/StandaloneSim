using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.M12s;

// Who takes which of the eight orbs, and what the group can tell of it when.
internal sealed class M12sOrbPlan
{
    // IsPaired: both of that pair's orbs go off on this side. IsNearest: the first of the two is this one's.
    public sealed record Turn(int Pair, bool IsWest, bool IsPaired, bool IsNearest);

    private readonly Dictionary<PartyRole, Turn> turns = [];

    // The pair that gives away which side the purples are on: the first purple, or a side's third green.
    public int GivenAwayBy { get; }

    public M12sOrbPlan(OrbOrder orbs, MortalSlayerPlan plan, M12sRegion region)
    {
        var purplesWest = orbs.Pairs.Any(pair => On(pair, true).Contains('T'));
        GivenAwayBy = Enumerable.Range(0, orbs.Pairs.Length).First(i => orbs.Pairs[i].Contains('T') || new[] { true, false }.Any(west => orbs.Pairs.Take(i + 1).Sum(pair => On(pair, west).Length) >= 3));
        foreach (var isWest in new[] { true, false })
        {
            var tanks = new Queue<PartyRole>(plan == MortalSlayerPlan.Priority && region == M12sRegion.Jp && !isWest ? [OffTank, MainTank] : [MainTank, OffTank]);
            var others = new Queue<PartyRole>(plan == MortalSlayerPlan.Roles ? InRoles(isWest == purplesWest) : FromHome(isWest, isWest == purplesWest));
            for (var pair = 0; pair < orbs.Pairs.Length; pair++)
            {
                var side = On(orbs.Pairs[pair], isWest);
                var takers = side.Select(orb => orb == 'T' ? tanks.Dequeue() : others.Dequeue()).ToList();
                // In Japan the earlier one of two stands outside, so the later one is nearest.
                if (region == M12sRegion.Jp && side is ("TT" or "oo")) takers.Reverse();
                for (var nth = 0; nth < takers.Count; nth++) turns[takers[nth]] = new Turn(pair, isWest, takers.Count == 2, nth == 0);
            }
        }
    }

    public Turn Of(PartyRole role) => turns[role];

    // Who has the pair's other orb.
    public PartyRole PartnerOf(PartyRole role) => turns.Single(other => other.Key != role && other.Value.Pair == turns[role].Pair).Key;

    // Those on the same side who go before it, first to last.
    public IReadOnlyList<Turn> Before(Turn turn) => turns.Values.Where(other => other.IsWest == turn.IsWest && other.Pair < turn.Pair).OrderBy(other => other.Pair).ToList();

    // The first to go on that side.
    public Turn FirstOn(bool west) => turns.Values.Where(turn => turn.IsWest == west).MinBy(turn => turn.Pair)!;

    // Whether both orbs of a pair go off on that side.
    public bool IsPairedOn(bool west, int pair) => turns.Values.Any(turn => turn.IsWest == west && turn.Pair == pair && turn.IsPaired);

    private static string On(string pair, bool west) => pair.Split('|')[west ? 0 : 1];

    private static PartyRole[] InRoles(bool withThePurples) => withThePurples ? [RegenHealer, ShieldHealer] : [MeleeDpsA, MeleeDpsB, PhysRangedDps, CasterDps];

    // The ranged player of the purple side takes the other side's last one.
    private static PartyRole[] FromHome(bool isWest, bool withThePurples) => (isWest, withThePurples) switch
    {
        (true, true) => [RegenHealer, MeleeDpsA],
        (true, false) => [RegenHealer, MeleeDpsA, PhysRangedDps, CasterDps],
        (false, true) => [ShieldHealer, MeleeDpsB],
        (false, false) => [ShieldHealer, MeleeDpsB, CasterDps, PhysRangedDps],
    };
}

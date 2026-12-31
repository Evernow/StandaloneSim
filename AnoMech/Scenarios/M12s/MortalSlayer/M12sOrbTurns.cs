using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.M12s;

// Whose mistake it is when an orb kills somebody it wasn't meant for. The fight has no such rule: it goes by the order
// the strat's group agreed on.
internal sealed class M12sOrbTurns(M12sOrbPlan plan)
{
    // How far from him people stand who take theirs, the outer one of two too; whoever waits stands further back.
    private const float UpThere = 11f, UpThereAsTwo = 14f;

    private readonly HashSet<PartyRole> had = [], late = [], tooSoon = [];

    public bool HasHad(PartyRole role) => had.Contains(role);

    // Once a side's orbs of that pair have gone off, with everyone alive and how far from him they stood, if on that side.
    public void WentOff(int pair, bool west, IReadOnlyDictionary<PartyRole, float?> alive, IReadOnlyCollection<PartyRole> hit)
    {
        bool IsTheirs(PartyRole role) => plan.Of(role) is var turn && turn.Pair == pair && turn.IsWest == west;
        var theirs = PerRole.All.Where(IsTheirs).ToList();
        late.UnionWith(theirs.Where(role => alive.TryGetValue(role, out var away) && !hit.Contains(role) && !(away <= (plan.Of(role).IsPaired ? UpThereAsTwo : UpThere))));
        var isSomebodyMissing = theirs.Any(role => !alive.ContainsKey(role) || !hit.Contains(role) && (late.Contains(role) || had.Contains(role)));
        foreach (var other in hit.Where(role => !IsTheirs(role) && !had.Contains(role)))
        {
            if (!isSomebodyMissing) tooSoon.Add(other);
            // One each again.
            else if (plan.Of(other) is var turn && turn.Pair < pair) tooSoon.RemoveWhere(role => plan.Of(role).IsWest == turn.IsWest);
        }
        had.UnionWith(hit);
    }

    // Who has wronged that side: didn't come for their orb and hasn't had one since, or took somebody else's.
    public string? MistakeOn(bool west, PartyRole role) => plan.Of(role).IsWest != west ? null
        : late.Contains(role) && !had.Contains(role) ? "wasn't there for their own orb"
        : tooSoon.Contains(role) ? "took an orb before it was their turn"
        : null;
}

using System.Collections.Generic;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.SimObjects;

namespace AnoMech.Scenarios.M12s;

internal static class M12sActions
{
    // Only to be seen: what it does, if anything, comes from another action.
    public static EnemyAction Shows(uint actionId, float animationLock = 3.1f) => new(actionId) { Cast = new() { AnimationLock = animationLock } };
}

// Three live through it, and of two only a tank does. Alone, everyone takes `Alone` (Lethal by default).
internal sealed record SharedByThree(Hit? Alone = null) : Distribution
{
    internal override (Hit? Hit, string? Reason) Assign(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits, int index, SimCharacter target)
        => hits.Count >= 3 ? (null, null) : (hits.Count == 2 ? Severity.TankBuster : Alone ?? Severity.Lethal, $"{hits.Count}/3 players in stack");
}

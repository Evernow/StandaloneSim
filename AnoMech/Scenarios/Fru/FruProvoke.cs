using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Scenarios.Fru;

// The bot tanks' Provoke, going by whom each client shows the boss on.
internal sealed class FruProvoke(SimWorld world, Func<SimEnemy?> boss)
{
    private const float Recast = 30f;

    private readonly AiManager ai = new(world);
    private readonly Dictionary<PartyRole, float> pressedAt = [];

    public bool Has(PartyRole role) => boss()?.ShownTarget is ISimPartyMember seat && seat.Role == role;

    // How long until it's off its recast.
    public float ReadyIn(PartyRole role) => pressedAt.TryGetValue(role, out var last) ? MathF.Max(0f, last + Recast - world.Events.Elapsed) : 0f;

    public void Press(PartyRole role)
    {
        if (Has(role) || ReadyIn(role) > 0f) return;
        pressedAt[role] = world.Events.Elapsed;
        ai.UseAction(0f, role, JobActions.Provoke, boss);
    }

    // One time out of a measured spread, given as the share of players who had gone by each.
    public static float Drawn(Rng noise, (float Share, float Seconds)[] times)
    {
        var share = noise.NextSingle();
        var next = Math.Max(1, Array.FindIndex(times, t => t.Share >= share));
        var (before, after) = (times[next - 1], times[next]);
        return float.Lerp(before.Seconds, after.Seconds, (share - before.Share) / (after.Share - before.Share));
    }
}

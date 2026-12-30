using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Exaflares;

// Two diagonal walls of fire roll across the arena, then a final spread.
//
// Rolling hits are animation-based (no per-tile marker, just the ExaflareOmen lane arrow): each
// eruption snapshots position as it goes off. Lingering fire is safe - only the snapshot instant kills.
internal sealed class UmadP5Exaflares(SimWorld world, UmadP5ExaflaresState state, UmadP5KefkaObjects objects)
{
    private const float ExaflareFirstHitDelay = 4.582f; // first rolling hit, after the line launch
    private const float ExaflareHitInterval   = 0.513f; // between rolling hits
    private const int   ExaflareHitCount      = 6;
    private const float SpreadT = 25.09f;
    private const float KefkaAnimationLock = 3.1f;
    private const float HelperAnimationLock = 1.1f;

    private SimEnemy? Kefka => objects.Kefka;

    public void Schedule()
    {
        At(2.89f, () => objects.Talk(world, 0x25));
        At(3.0f, () => Kefka?.Cast(ActionId.ChaosEnd1, animationLock: KefkaAnimationLock));

        // Rolling exaflares: left/right pairs every 2.5s, columns from the chosen order.
        var rollingHits = new List<(float T, Vector3 Position)>();
        rollingHits.AddRange(LaunchExaflareLine(3.0f,  state.LeftOrder[0],  isLeft: true));
        rollingHits.AddRange(LaunchExaflareLine(3.0f,  state.LeftOrder[1],  isLeft: true));
        rollingHits.AddRange(LaunchExaflareLine(5.5f,  state.RightOrder[0], isLeft: false));
        rollingHits.AddRange(LaunchExaflareLine(5.5f,  state.RightOrder[1], isLeft: false));
        rollingHits.AddRange(LaunchExaflareLine(8.0f,  state.LeftOrder[2],  isLeft: true));
        rollingHits.AddRange(LaunchExaflareLine(8.0f,  state.LeftOrder[3],  isLeft: true));
        rollingHits.AddRange(LaunchExaflareLine(10.5f, state.RightOrder[2], isLeft: false));
        rollingHits.AddRange(LaunchExaflareLine(10.5f, state.RightOrder[3], isLeft: false));
        rollingHits.AddRange(LaunchExaflareLine(13.0f, state.LeftOrder[4],  isLeft: true));
        rollingHits.AddRange(LaunchExaflareLine(13.0f, state.LeftOrder[5],  isLeft: true));
        rollingHits.AddRange(LaunchExaflareLine(15.5f, state.RightOrder[4], isLeft: false));
        rollingHits.AddRange(LaunchExaflareLine(15.5f, state.RightOrder[5], isLeft: false));

        At(19.10f, () => Kefka?.VoiceLine(8206500));
        At(19.2f, () => Kefka?.Cast(ActionId.ChaosEnd2, animationLock: KefkaAnimationLock));
        var spreadSpots = LastRollingHitSpots(rollingHits, 8);
        At(SpreadT, () => ResolveSpread(spreadSpots));
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(state.StartsAt + time, action, file, line);

    // One rolling line of fire. `lineIdx` 1-6 faces the source; `isLeft` = top-left wall. The arrow
    // telegraph appears at launch and its release is the origin eruption; the rolling hits follow.
    private IEnumerable<(float T, Vector3 Position)> LaunchExaflareLine(float startT, int lineIdx, bool isLeft)
    {
        var initPos = isLeft
            ? new Vector3(-35f + 5f * lineIdx, 0f, -5f * lineIdx)
            : new Vector3(5f * lineIdx, 0f, -35f + 5f * lineIdx);
        var dPos = isLeft ? new Vector3(5f, 0f, 5f) : new Vector3(-5f, 0f, 5f);
        var heading = MathF.PI * (isLeft ? 1f : -1f) / 4f;

        At(startT, () =>
            Kefka?.CastFromHelper(ActionId.ExaflareOmen, at: new Placement(initPos, heading), animationLock: HelperAnimationLock));

        var hits = new List<(float T, Vector3 Position)>();
        for (var i = 0; i < ExaflareHitCount; i++)
        {
            var pos = initPos + dPos * (i + 1);
            var tErupt = startT + ExaflareFirstHitDelay + ExaflareHitInterval * i;
            hits.Add((tErupt, pos));
            At(tErupt, () => Kefka?.CastFromHelper(UmadActions.ExaflareHit, at: new Placement(pos, 0f)));
        }
        return hits;
    }

    // Final spread: every alive member is the target of their own spread, so a member is caught by
    // their own plus any overlapping one. All spreads resolve in this one event, so the vuln-up the
    // first covering leaves makes the second lethal.
    private void ResolveSpread(Vector3[] spreadSpots)
    {
        for (int i = 0; i < 8; i++)
        {
            var member = world.Party.Get(i);
            if (member is null || !member.IsAlive()) continue;
            Kefka?.CastFromHelper(UmadActions.ExaflareSpread, member, at: new Placement(spreadSpots[i], 0f));
        }
    }

    // Each spread fires from one of the last exaflare tiles.
    private static Vector3[] LastRollingHitSpots(IEnumerable<(float T, Vector3 Position)> rollingHits, int count) =>
        rollingHits.OrderByDescending(h => h.T).Select(h => h.Position).Distinct().Take(count).ToArray();
}

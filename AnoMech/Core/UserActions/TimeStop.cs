using System;
using System.Collections.Generic;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Implementations.Pointers;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.UserActions;

// Temporal Displacement stops more than its holder's statuses: every recast and every timer of the job gauge
// stands still with them. The combo's time and the MP ticks run on.
internal sealed class TimeStop
{
    public const ushort TemporalDisplacement = 1119;
    private const int RecastGroups = UpdateRecastTimesPacket.Capacity;

    private readonly Dictionary<int, float> recasts = [];
    private ActorGaugePacket? gauge;

    // A multiplayer guest knows it only from what its client shows.
    private static bool On => Plugin.Game?.Player is { Dead: false } player
        && (player.HasStatus(TemporalDisplacement) || player.ShowsStatus(TemporalDisplacement));

    // Before the handlers' tick: whether time stands still.
    public bool HoldRecasts()
    {
        if (!On)
        {
            recasts.Clear();
            gauge = null;
            return false;
        }
        var state = Natives.PlayerActionState;
        for (var group = 0; group < RecastGroups; group++)
        {
            var (elapsed, total) = state.Recast(group);
            if (total <= 0f || elapsed >= total) recasts.Remove(group);
            else if (!recasts.TryAdd(group, elapsed) && elapsed > recasts[group]) state.AdvanceRecast(group, recasts[group] - elapsed);
        }
        return true;
    }

    // After it: the client counts the gauge's timers down itself.
    public unsafe void HoldGauge()
    {
        if (JobGaugeEdit.Capture() is not { } now) return;
        if (gauge is not { } held || held.ClassJobId != now.ClassJobId) gauge = now;
        else if (!new ReadOnlySpan<byte>(held.Values, ActorGaugePacket.ValuesLength).SequenceEqual(new ReadOnlySpan<byte>(now.Values, ActorGaugePacket.ValuesLength)))
            JobGaugeEdit.Restore(held);
    }
}

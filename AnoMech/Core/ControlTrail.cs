using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core;

// The last ActorControls each character was sent, whoever sent them, for the log to say what a
// body that went missing was told last.
internal static class ControlTrail
{
    private const int Kept = 16;
    // Status gains and losses and their ticks: many, and none hides anybody.
    private static readonly HashSet<uint> Skipped = [0x14, 0x15, 0x604, 0x605];

    private static readonly Dictionary<uint, Queue<(DateTime At, uint Category, uint Arg1, uint Arg2)>> sent = [];

    public static void Note(uint entityId, uint category, uint arg1, uint arg2)
    {
        if (Skipped.Contains(category)) return;
        if (!sent.TryGetValue(entityId, out var trail)) sent[entityId] = trail = [];
        if (trail.Count == Kept) trail.Dequeue();
        trail.Enqueue((DiagnosticLog.Clock(), category, arg1, arg2));
    }

    public static string Of(uint entityId)
    {
        if (!sent.TryGetValue(entityId, out var trail)) return "nothing";
        var now = DiagnosticLog.Clock();
        return string.Join(", ", trail.Reverse().Select(c => $"0x{c.Category:X}({c.Arg1},{c.Arg2}) {(now - c.At).TotalSeconds:F1} s ago"));
    }

    public static void Clear() => sent.Clear();
}

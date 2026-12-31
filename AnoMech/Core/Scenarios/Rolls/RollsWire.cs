using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core.Scenarios.Rolls;

// A run's rolls as numbers, for the message that has a peer play the same bots.
internal static class RollsWire
{
    public static int[][] Write(IReadOnlyList<Roll> all, IDrawnRolls drawn) => all.Select(roll => roll.ToWire(drawn.Value(roll))).ToArray();

    // Null: not what this build rolls.
    public static IReadOnlyDictionary<Roll, object>? Read(IReadOnlyList<Roll> all, int[][]? wire)
    {
        if (wire is null || wire.Length != all.Count) return null;
        var values = new Dictionary<Roll, object>();
        for (var i = 0; i < wire.Length; i++)
        {
            if (wire[i] is null || all[i].FromWire(wire[i]) is not { } value) return null;
            values[all[i]] = value;
        }
        return values;
    }
}

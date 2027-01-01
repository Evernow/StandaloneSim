using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core.Scenarios;

// Settings saved for scenarios that are now starts of one, and for starts that now go by another name.
public static class RenamedScenarios
{
    private const string Zone = "Another Sil'dihn Subterrane";
    private const string Zeless = $"{Zone} — Boss 3 Zeless Gah";

    // Whose run still begins at the same moment: a pick made for it still fits.
    private static readonly string[] StartWhereTheyDid = ["Cryptic Flames", "Mirror Portals", "Final Brand"];
    private static readonly string[] StartEarlier = ["Cryptic Portal", "Banishment"];

    public static void Update(Configuration config)
    {
        if (StartWhereTheyDid.Concat(StartEarlier).Any(part => config.LastSelectedScenario == $"{Zone} — B3 {part}")) config.LastSelectedScenario = Zeless;
        foreach (var part in StartWhereTheyDid) Rename(config, $"{Zone}|{part}|", $"{Zone}|Zeless Gah: {part}|");

        // Once only: both names are still in use, for starts after the tankbusters these began with.
        if (config.Version >= 1) return;
        const string prime = "The Epic of Alexander|Alexander Prime: ";
        Rename(config, $"{prime}Inception|", $"{prime}Chastening Heat 1|");
        Rename(config, $"{prime}Wormhole|", $"{prime}Chastening Heat 2|");
        config.Version = 1;
    }

    private static void Rename(Configuration config, string from, string to)
    {
        Rename(config.RotationPicks, from, to);
        Rename(config.SavedRotationStarts, from, to);
    }

    private static void Rename<T>(Dictionary<string, T> byMechanic, string from, string to)
    {
        foreach (var key in byMechanic.Keys.Where(k => k.StartsWith(from)).ToList())
            if (byMechanic.Remove(key, out var saved)) byMechanic.TryAdd(to + key[from.Length..], saved);
    }
}

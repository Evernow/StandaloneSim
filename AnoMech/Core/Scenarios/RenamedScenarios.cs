using System.Linq;

namespace AnoMech.Core.Scenarios;

// Settings saved for scenarios that are now starts of one.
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
        foreach (var part in StartWhereTheyDid)
        {
            foreach (var key in config.RotationPicks.Keys.Where(k => k.StartsWith(Key(part))).ToList())
                if (config.RotationPicks.Remove(key, out var pick)) config.RotationPicks.TryAdd(Renamed(key, part), pick);
            foreach (var key in config.SavedRotationStarts.Keys.Where(k => k.StartsWith(Key(part))).ToList())
                if (config.SavedRotationStarts.Remove(key, out var saved)) config.SavedRotationStarts.TryAdd(Renamed(key, part), saved);
        }
    }

    private static string Key(string part) => $"{Zone}|{part}|";

    private static string Renamed(string key, string part) => $"{Zone}|Zeless Gah: {part}|{key[Key(part).Length..]}";
}

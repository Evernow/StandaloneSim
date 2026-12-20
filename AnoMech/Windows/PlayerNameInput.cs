using AnoMech.Multiplayer;

namespace AnoMech.Windows;

// The name others see in a session: the one typed on the Multiplayer screen, else the character's.
internal static class PlayerNameInput
{
    // The game's name fields (nameplates, party list) hold 31 bytes of UTF-8; longer is cut off there.
    internal const int MaxBytes = 31;

    // In the offline world the box renames the character itself, so the name over its head and the
    // one the others see stay one name; a multiplayer name saved in the real game doesn't apply.
    internal static string Effective(string saved, string? character, string fallback, bool offlineWorld = false)
        => offlineWorld && character is { Length: > 0 } ? character
            : saved.Trim() is { Length: > 0 } custom ? custom
            : character is { Length: > 0 } ? character
            : fallback;

    // Blank, or the character's own name, saves nothing, so another character shows its own.
    internal static string ToSave(string typed, string? character)
    {
        var name = NetGuard.Clean(typed).Trim();
        return name.Length == 0 || name == character ? "" : name;
    }
}

using System.Diagnostics;

namespace AnoMech.OfflineApp;

// Steam gives a controller it handles the layout of the game whose window is in front, but only for games
// it started; any other window gets its desktop layout, which turns the controller into a mouse and keys
// on top of the pad the game reads. The game here is FFXIV's own client, Steam's app 39210, so while its
// window is in front Steam is asked for that app's layout, as for retail started from Steam, and given
// its own choice back once it isn't.
internal sealed class SteamInputLayout
{
    public const int FinalFantasyXiv = 39210;
    public const int Desktop = 413080;
    public static readonly string GameLayout = Force(FinalFantasyXiv);
    public static readonly string DesktopLayout = Force(Desktop);
    public static readonly string SteamsChoice = Force(0);

    // Steam's own choice only takes over at the next change of window, so the window now in front is
    // first given the layout Steam picks for one that isn't a game's.
    private static readonly string[] HandBack = [DesktopLayout, SteamsChoice];

    // The Steam that was asked for the game's layout; one started since knows nothing of it.
    private int? askedOf;

    public bool Asked => askedOf != null;

    // The links to open, in order, after a look at Steam (its process id, null when it isn't running) and
    // at the game's window. A Steam that isn't running is never sent one: opening a steam:// link starts it.
    public IReadOnlyList<string> Next(int? steam, bool gameInFront)
    {
        if (askedOf != steam) askedOf = null;
        if (steam == null || gameInFront == Asked) return [];
        askedOf = gameInFront ? steam : null;
        return gameInFront ? [GameLayout] : HandBack;
    }

    // Once the game has closed.
    public IReadOnlyList<string> Finish(int? steam) => Next(steam, false);

    private static string Force(int app) => $"steam://forceinputappid/{app}";

    // The Steam client's process: steam.exe, or the client binary on Linux, whose native and Flatpak
    // installs both run it under that name.
    public static int? RunningSteam()
    {
        var found = Process.GetProcessesByName("steam");
        try
        {
            return found.Length == 0 ? null : found.Min(p => p.Id);
        }
        finally
        {
            foreach (var process in found) process.Dispose();
        }
    }

    // Steam started this app itself, so its own layout already follows the game.
    public static bool StartedBySteam(Func<string, string?> variable) => !string.IsNullOrEmpty(variable("SteamGameId"));
}

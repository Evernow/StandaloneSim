using System;
using System.IO;
using AnoMech.PlayerPlugins;

namespace AnoMech.Offline;

internal static class OfflineApp
{
    // Set by AnoMech.OfflineApp on the game it starts without a login, to the settings folder it gave
    // that game. Such a game goes straight to the inn, and has no normal game to restart into.
    private static readonly string? ownUserFolder = Environment.GetEnvironmentVariable("ANOMECH_OFFLINE_APP");

    public static bool Active => !string.IsNullOrEmpty(ownUserFolder);

    // The release the player has, which the plugin's own version doesn't follow; 0.0.0 for a test build.
    public static string? Version => FromLauncher("ANOMECH_OFFLINE_APP_VERSION");

    // What the PC runs, which Wine keeps from the game.
    public static string? OsName => FromLauncher("ANOMECH_OFFLINE_APP_SYSTEM");

    private static string? FromLauncher(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;

    // The plugins and plugin settings of the player's normal game, which the app only copies from.
    public static string[] PlayerFiles => !Active ? [] :
        [.. (Environment.GetEnvironmentVariable("ANOMECH_OFFLINE_KEEP") ?? "").Split('|', StringSplitOptions.RemoveEmptyEntries), SharedPluginFolder.Real];

    private static LoadingProgress? loading = Active ? LoadingProgress.Open() : null;

    // The launcher's loading screen stands over the game until this reaches Done.
    public static LoadingState? Loading => loading?.Read();

    public static void ReachLoading(LoadingStep step, string detail) => loading?.Reach(step, detail);

    public static void CloseLoading()
    {
        loading?.Dispose();
        loading = null;
    }

    // A game that ignored the folder it was given is using the real one.
    public static bool UsesOwnFolder(string gameUserFolder) => Normalized(gameUserFolder) == Normalized(ownUserFolder!);

    private static string Normalized(string folder)
        => Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)).ToUpperInvariant();
}

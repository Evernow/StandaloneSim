using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace AnoMech.PlayerPlugins;

// What the launcher and the game tell each other about the plugins in the player's normal game, in
// AnoMech's config folder of the app. The launcher compiles this file too.
internal static class PlayerPluginFiles
{
    public const string Found = "player-plugins.json";
    public const string Picked = "player-plugins-picked.json";
    // There while the launcher waits for the game to close, empty until the game asks to be started again.
    public const string Restart = "restart";

    // Tried with every mechanic. Anything else is the player's own risk.
    public static readonly string[] Tested = ["Splatoon", "BossMod", "BossModReborn", "ChibiChaos"];

    // Never run without a server. Each logs in, travels or keeps records of the character on its own.
    public static readonly string[] OnlineOnly = ["AutoRetainer", "Lifestream", "Altoholic", "vsatisfy"];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static T Read<T>(string folder, string file) where T : new()
    {
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(folder, file))) ?? new T();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new T();
        }
    }

    public static bool CanRestart(string folder) => File.Exists(Path.Combine(folder, Restart));

    public static bool AskForRestart(string folder)
    {
        try
        {
            File.WriteAllText(Path.Combine(folder, Restart), "wanted");
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void OfferRestart(string folder)
    {
        try { File.WriteAllText(Path.Combine(folder, Restart), ""); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    // Whether the game asked, and the end of the offer.
    public static bool EndRestartOffer(string folder)
    {
        var file = new FileInfo(Path.Combine(folder, Restart));
        try
        {
            var wanted = file is { Exists: true, Length: > 0 };
            file.Delete();
            return wanted;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static void Write<T>(string folder, string file, T value)
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, file);
        File.WriteAllText(path + ".new", JsonSerializer.Serialize(value, Json));
        File.Move(path + ".new", path, overwrite: true);
    }
}

// Written by the launcher at every start.
internal sealed class FoundPlugins
{
    public List<FoundPlugin> Plugins { get; set; } = [];
    public string? Problem { get; set; }
}

internal sealed class FoundPlugin
{
    public string InternalName { get; set; } = "";
    public string Name { get; set; } = "";
    public string Version { get; set; } = "";
    public bool OnInNormalGame { get; set; }
    // In the app's plugin folder for this start.
    public bool Brought { get; set; }
    public DateTime? SettingsCopied { get; set; }
    // Newer settings in the normal game that didn't come along, and whether the player has yet to hear of it.
    public SettingsLeft SettingsLeft { get; set; }
    public bool SettingsLeftIsNew { get; set; }
    // Why it can't be brought.
    public string? Problem { get; set; }
}

// Written by the game as the player picks.
internal sealed class PickedPlugins
{
    public bool On { get; set; }
    // Null until the player first turns this on.
    public List<string>? Names { get; set; }
    // Whose settings to take from the normal game again at the next start.
    public List<string> CopySettings { get; set; } = [];
    // Set while that plugin loads. Still set at the next start, the game closed meanwhile.
    public string? Loading { get; set; }
}

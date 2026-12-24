using System.Text.Json;
using System.Text.Json.Nodes;

namespace AnoMech.OfflineApp;

// A Dalamud configuration of the app's own that knows only the app's plugins and those the player
// brings along. Rewritten at every launch, so nothing added in an earlier session carries into the next.
internal sealed record DalamudProfile(string ConfigurationPath, string PluginDirectory)
{
    private static readonly Guid PluginId = new("6f1f5b0e-3c1b-4a53-9a55-0a3f6a1d4c11");
    private static readonly Guid BootPluginId = new("9b0d6a52-8c4f-4f0e-9d1e-5f2c7a3b8e44");

    public static DalamudProfile Write(string folder, string plugin, string bootPlugin, IReadOnlyList<BroughtPlugin> brought, string dalamudVersion, string playersConfig)
    {
        (string Name, string Path, Guid Id)[] plugins =
            [("AnoMech", plugin, PluginId), ("AnoMechOfflineBoot", bootPlugin, BootPluginId)];

        var installed = Directory.CreateDirectory(Path.Combine(folder, "installedPlugins")).FullName;

        var version = Version.Parse(dalamudVersion);
        var config = new JsonObject
        {
            ["$type"] = "Dalamud.Configuration.Internal.DalamudConfiguration, Dalamud",
            ["LastVersion"] = dalamudVersion,
            ["LastChangelogMajorMinor"] = $"{version.Major}.{version.Minor}.",
            ["DevMode"] = true,
            ["AutoUpdatePlugins"] = false,
            ["ShowTsm"] = false,
            ["DoButtonsSystemMenu"] = false,
            ["IsDisableViewport"] = !WindowsLeaveTheGame(playersConfig),
            // Holds the game until the startup plugin, which asks to load before it, is in place.
            ["IsResumeGameAfterPluginLoad"] = true,
            ["DevPluginLoadLocations"] = new JsonArray([.. plugins.Select(p => new JsonObject
            {
                ["$type"] = "Dalamud.Configuration.DevPluginLocationSettings, Dalamud",
                ["Path"] = p.Path,
                ["IsEnabled"] = true,
            })]),
            ["DevPluginSettings"] = new JsonObject(plugins.Select(p => KeyValuePair.Create<string, JsonNode?>(p.Path, new JsonObject
            {
                ["$type"] = "Dalamud.Configuration.Internal.DevPluginSettings, Dalamud",
                ["StartOnBoot"] = true,
                ["AutomaticReloading"] = false,
                ["WorkingPluginId"] = p.Id,
            }))),
            // Dalamud refuses a plugin whose repository it doesn't know.
            ["ThirdRepoList"] = new JsonArray([.. brought.Select(b => b.Repository).OfType<string>().Distinct().Select(url => new JsonObject
            {
                ["$type"] = "Dalamud.Configuration.ThirdPartyRepoSettings, Dalamud",
                ["Url"] = url,
                ["IsEnabled"] = true,
            })]),
            // A dev plugin no profile names yet is added turned off. The player's own stay off until
            // AnoMech, with its guards up and the player in the inn, turns them on.
            ["DefaultProfile"] = new JsonObject
            {
                ["$type"] = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1, Dalamud",
                ["Plugins"] = new JsonArray([.. plugins.Select(p => Entry(p.Name, p.Id, true)), .. brought.Select(b => Entry(b.InternalName, b.WorkingId, false))]),
                ["e"] = true,
                ["n"] = "DEFAULT",
            },
        };

        var path = Path.Combine(folder, "dalamudConfig.json");
        File.WriteAllText(path, config.ToJsonString(new() { WriteIndented = true }));
        return new DalamudProfile(path, installed);
    }

    // Whether the player's own Dalamud lets its windows out onto other monitors; off unless turned on.
    private static bool WindowsLeaveTheGame(string playersConfig)
    {
        try
        {
            using var config = JsonDocument.Parse(File.ReadAllText(playersConfig));
            return config.RootElement.TryGetProperty("IsDisableViewport", out var kept) && kept.ValueKind == JsonValueKind.False;
        }
        catch (Exception)
        {
            return false;
        }
    }

    private static JsonObject Entry(string internalName, Guid id, bool on) => new()
    {
        ["$type"] = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud",
        ["InternalName"] = internalName,
        ["WorkingPluginId"] = id,
        ["IsEnabled"] = on,
    };
}

using System.Text.Json.Nodes;

namespace AnoMech.OfflineApp;

// A Dalamud configuration of the app's own that knows only the app's plugins. Rewritten at every
// launch, so nothing added in an earlier session carries into the next.
internal sealed record DalamudProfile(string ConfigurationPath, string PluginDirectory)
{
    private static readonly Guid PluginId = new("6f1f5b0e-3c1b-4a53-9a55-0a3f6a1d4c11");
    private static readonly Guid BootPluginId = new("9b0d6a52-8c4f-4f0e-9d1e-5f2c7a3b8e44");

    public static DalamudProfile Write(string folder, string plugin, string bootPlugin, string dalamudVersion)
    {
        (string Name, string Path, Guid Id)[] plugins =
            [("AnoMech", plugin, PluginId), ("AnoMechOfflineBoot", bootPlugin, BootPluginId)];

        var installed = Path.Combine(folder, "installedPlugins");
        if (Directory.Exists(installed)) Directory.Delete(installed, recursive: true);
        Directory.CreateDirectory(installed);

        var version = Version.Parse(dalamudVersion);
        var config = new JsonObject
        {
            ["$type"] = "Dalamud.Configuration.Internal.DalamudConfiguration, Dalamud",
            ["LastVersion"] = dalamudVersion,
            ["LastChangelogMajorMinor"] = $"{version.Major}.{version.Minor}.",
            ["DevMode"] = true,
            ["AutoUpdatePlugins"] = false,
            ["ShowTsm"] = false,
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
            // A dev plugin no profile names yet is added turned off.
            ["DefaultProfile"] = new JsonObject
            {
                ["$type"] = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1, Dalamud",
                ["Plugins"] = new JsonArray([.. plugins.Select(p => new JsonObject
                {
                    ["$type"] = "Dalamud.Plugin.Internal.Profiles.ProfileModelV1+ProfileModelV1Plugin, Dalamud",
                    ["InternalName"] = p.Name,
                    ["WorkingPluginId"] = p.Id,
                    ["IsEnabled"] = true,
                })]),
                ["e"] = true,
                ["n"] = "DEFAULT",
            },
        };

        var path = Path.Combine(folder, "dalamudConfig.json");
        File.WriteAllText(path, config.ToJsonString(new() { WriteIndented = true }));
        return new DalamudProfile(path, installed);
    }
}

using AnoMech.PlayerPlugins;

namespace AnoMech.Tests;

// Plugins the launcher brought from a player's normal game, one in each state Settings can show.
internal sealed class BroughtPlugins : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("brought-plugins").FullName;

    public PlayerPluginLoader Loader { get; }

    public BroughtPlugins()
    {
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Found, new FoundPlugins
        {
            Plugins =
            [
                new FoundPlugin { InternalName = "Splatoon", Name = "Splatoon", Version = "1.0", Brought = true, SettingsCopied = DateTime.UnixEpoch, SettingsLeft = SettingsLeft.ChangedHereToo },
                new FoundPlugin { InternalName = "BossMod", Name = "BossMod", Version = "1.0", Brought = true, SettingsCopied = DateTime.UnixEpoch },
                new FoundPlugin { InternalName = "BossModReborn", Name = "BossMod Reborn", Version = "1.0", Problem = "too old" },
                new FoundPlugin { InternalName = "Other", Name = "Other", Version = "1.0", Brought = true, SettingsCopied = DateTime.UnixEpoch, SettingsLeft = SettingsLeft.TooLarge },
            ],
        });
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Picked, new PickedPlugins { On = true, Names = ["Splatoon", "Other"] });
        Loader = new PlayerPluginLoader(folder, _ => true, _ => { }, _ => { });
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);
}

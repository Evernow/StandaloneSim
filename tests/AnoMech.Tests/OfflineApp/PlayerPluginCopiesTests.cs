using System.Text.Json;
using System.Text.Json.Nodes;
using AnoMech.OfflineApp;
using AnoMech.PlayerPlugins;

namespace AnoMech.Tests;

// The launcher brings the picked plugins from the player's normal game as copies, whatever state
// that game's folder is in, and never changes it.
public class PlayerPluginCopiesTests
{
    private const int ApiLevel = 15;
    private const string Repository = "https://example.com/repo.json";
    private string root = null!, real = null!, app = null!, own = null!;

    [SetUp]
    public void Folders()
    {
        root = Directory.CreateTempSubdirectory("player-plugins").FullName;
        real = Directory.CreateDirectory(Path.Combine(root, "XIVLauncher")).FullName;
        app = Directory.CreateDirectory(Path.Combine(root, "app")).FullName;
        own = Path.Combine(app, "pluginConfigs", "AnoMech");
    }

    [TearDown]
    public void Remove() => Directory.Delete(root, recursive: true);

    [Test]
    public void NothingComesAlongUntilThePlayerTurnsItOn()
    {
        Install("Splatoon", "1.0.0.0", on: true);
        Assert.That(Bring(), Is.Empty);
        Assert.Multiple(() =>
        {
            Assert.That(Found("Splatoon").OnInNormalGame, "listed, and on in the normal game");
            Assert.That(Directory.Exists(AppPlugin("Splatoon")), Is.False);
        });
    }

    [Test]
    public void APickedPluginComesWithItsNewestVersionAndItsSettingsButNotItsRecords()
    {
        Install("Splatoon", "3.9.2.9");
        Install("Splatoon", "3.9.2.34");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon.json"), "layouts");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon", "Scripts", "a.cs"), "script");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon", "Backups", "old.zip"), "backup");
        Pick("Splatoon");
        var brought = Bring().Single();
        Assert.Multiple(() =>
        {
            Assert.That(brought.InternalName, Is.EqualTo("Splatoon"));
            Assert.That(brought.WorkingId, Is.EqualTo(IdOf("Splatoon")));
            Assert.That(brought.Repository, Is.EqualTo(Repository), "Dalamud won't load a plugin whose repository it doesn't know");
            Assert.That(Directory.GetDirectories(AppPlugin("Splatoon")).Select(Path.GetFileName), Is.EqualTo(new[] { "3.9.2.34" }));
            Assert.That(File.Exists(Path.Combine(AppPlugin("Splatoon"), "3.9.2.34", "lib", "part.dll")), "files in inner folders");
            Assert.That(File.ReadAllText(AppSettings("Splatoon.json")), Is.EqualTo("layouts"));
            Assert.That(File.Exists(AppSettings("Splatoon", "Scripts", "a.cs")));
            Assert.That(Directory.Exists(AppSettings("Splatoon", "Backups")), Is.False);
            Assert.That(Found("Splatoon").SettingsCopied, Is.Not.Null);
        });
    }

    [Test]
    public void SettingsChangedInTheAppStayUntilTheyAreAskedForAgain()
    {
        Install("Splatoon", "1.0.0.0");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon.json"), "from the game");
        Pick("Splatoon");
        Bring();
        Write(AppSettings("Splatoon.json"), "changed in the app");
        Write(AppSettings("Splatoon", "extra.json"), "made in the app");
        Bring();
        Assert.That(File.ReadAllText(AppSettings("Splatoon.json")), Is.EqualTo("changed in the app"));

        var picked = PlayerPluginFiles.Read<PickedPlugins>(own, PlayerPluginFiles.Picked);
        picked.CopySettings = ["Splatoon"];
        PlayerPluginFiles.Write(own, PlayerPluginFiles.Picked, picked);
        Bring();
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(AppSettings("Splatoon.json")), Is.EqualTo("from the game"));
            Assert.That(File.Exists(AppSettings("Splatoon", "extra.json")), Is.False);
            Assert.That(PlayerPluginFiles.Read<PickedPlugins>(own, PlayerPluginFiles.Picked).CopySettings, Is.Empty, "asked for once");
        });
    }

    // As BossMod Reborn's settings name its replay folder.
    [Test]
    public void AFolderNamedInTheSettingsIsTheAppsOwn()
    {
        Install("BossModReborn", "1.0.0.0");
        var settings = Path.Combine(real, "pluginConfigs");
        Write(Path.Combine(settings, "BossModReborn.json"), Json(settings.ToUpperInvariant()));
        Write(Path.Combine(settings, "BossModReborn", "more.json"), Json(settings));
        Pick("BossModReborn");
        Bring();
        Assert.Multiple(() =>
        {
            Assert.That(Folder("BossModReborn.json"), Is.EqualTo(AppSettings("BossModReborn", "replays")).IgnoreCase);
            Assert.That(Folder("BossModReborn", "more.json"), Is.EqualTo(AppSettings("BossModReborn", "replays")));
        });

        string Json(string folder) => new JsonObject { ["ReplayFolder"] = Path.Combine(folder, "BossModReborn", "replays"), ["Else"] = root }.ToJsonString();
        string? Folder(params string[] path) => (string?)JsonNode.Parse(File.ReadAllText(AppSettings(path)))!["ReplayFolder"];
    }

    [Test]
    public void AFailedCopyOfTheSettingsLeavesTheAppsOwn()
    {
        Install("Splatoon", "1.0.0.0");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon", "a.json"), "from the game");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon", "b.json"), "from the game");
        Pick("Splatoon");
        Bring();
        Write(AppSettings("Splatoon", "a.json"), "changed in the app");
        var picked = PlayerPluginFiles.Read<PickedPlugins>(own, PlayerPluginFiles.Picked);
        picked.CopySettings = ["Splatoon"];
        PlayerPluginFiles.Write(own, PlayerPluginFiles.Picked, picked);
        using (new FileStream(Path.Combine(real, "pluginConfigs", "Splatoon", "b.json"), FileMode.Open, FileAccess.Read, FileShare.None)) Bring();
        Assert.That(Found("Splatoon").Problem, Does.StartWith("couldn't be copied"));
        Assert.Multiple(() =>
        {
            Assert.That(Bring().Select(b => b.InternalName), Is.EqualTo(new[] { "Splatoon" }));
            Assert.That(File.ReadAllText(AppSettings("Splatoon", "a.json")), Is.EqualTo("changed in the app"));
            Assert.That(File.ReadAllText(AppSettings("Splatoon", "b.json")), Is.EqualTo("from the game"));
        });
    }

    [Test]
    public void AnUpdateOrARemovalInTheNormalGameReachesTheApp()
    {
        Install("Splatoon", "1.0.0.0");
        Install("ChibiChaos", "1.0.0.0");
        Pick("Splatoon", "ChibiChaos");
        Bring();
        Install("Splatoon", "1.1.0.0");
        Directory.Delete(Path.Combine(real, "installedPlugins", "ChibiChaos"), recursive: true);
        Assert.That(Bring().Select(b => b.InternalName), Is.EqualTo(new[] { "Splatoon" }));
        Assert.Multiple(() =>
        {
            Assert.That(Directory.GetDirectories(AppPlugin("Splatoon")).Select(Path.GetFileName), Is.EqualTo(new[] { "1.1.0.0" }));
            Assert.That(Directory.Exists(AppPlugin("ChibiChaos")), Is.False);
        });
    }

    [Test]
    public void OneThatCantLoadIsNamedAndTheOthersStillCome()
    {
        Install("Splatoon", "1.0.0.0");
        Install("Old", "1.0.0.0", apiLevel: ApiLevel - 1);
        Install("Lifestream", "1.0.0.0");
        Write(Path.Combine(real, "installedPlugins", "Broken", "1.0.0.0", "Broken.dll"), "");
        Write(Path.Combine(real, "installedPlugins", "Broken", "1.0.0.0", "Broken.json"), "{ not json");
        Write(Path.Combine(real, "installedPlugins", "Odd", "1.0.0.0", "Odd.dll"), "");
        Write(Path.Combine(real, "installedPlugins", "Odd", "1.0.0.0", "Odd.json"), "[]");
        Write(Path.Combine(real, "dalamudConfig.json"), "[]");
        Directory.CreateDirectory(Path.Combine(real, "installedPlugins", "Empty"));
        Pick("Splatoon", "Old", "Lifestream", "Broken", "Odd", "Empty", "Gone");
        Assert.That(Bring().Select(b => b.InternalName), Is.EqualTo(new[] { "Splatoon" }));
        Assert.Multiple(() =>
        {
            Assert.That(Found("Old").Problem, Does.Contain("updated"));
            Assert.That(Found("Lifestream").Problem, Does.Contain("servers"));
        });
    }

    [Test]
    public void ANormalGameWithNoPluginsStillStartsTheApp()
    {
        Pick("Splatoon");
        Assert.That(Bring(), Is.Empty);
        Directory.Delete(real, recursive: true);
        Assert.That(Bring(), Is.Empty);
    }

    [Test]
    public void TheNormalGamesFolderIsNeverChanged()
    {
        Install("Splatoon", "1.0.0.0", on: true);
        Install("BossMod", "1.0.0.0");
        Write(Path.Combine(real, "pluginConfigs", "Splatoon.json"), "layouts");
        Write(Path.Combine(real, "pluginConfigs", "BossMod", "replays", "a.log"), "replay");
        var before = Contents(real);
        Bring();
        Pick("Splatoon", "BossMod");
        Bring();
        Pick("BossMod");
        Bring();
        Assert.That(Contents(real), Is.EqualTo(before));
    }

    [Test]
    public void DalamudKnowsEachBroughtPluginAndLeavesItOffAtTheStart()
    {
        Install("Splatoon", "1.0.0.0");
        Pick("Splatoon");
        var profile = DalamudProfile.Write(app, @"C:\plugin.dll", @"C:\boot.dll", Bring(), "15.0.4.2", Path.Combine(real, "dalamudConfig.json"));
        var config = JsonNode.Parse(File.ReadAllText(profile.ConfigurationPath))!;
        var plugins = config["DefaultProfile"]!["Plugins"]!.AsArray();
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(profile.PluginDirectory, "Splatoon", "1.0.0.0", "Splatoon.dll")), "still there after the profile is written");
            Assert.That(config["ThirdRepoList"]!.AsArray().Select(r => (string?)r!["Url"]), Is.EqualTo(new[] { Repository }));
            Assert.That(plugins.Select(p => ((string?)p!["InternalName"], (bool)p["IsEnabled"]!)),
                Is.EqualTo(new[] { ("AnoMech", true), ("AnoMechOfflineBoot", true), ("Splatoon", false) }));
        });
    }

    [TestCase("""{ "IsDisableViewport": false }""", true)]
    [TestCase("""{ "IsDisableViewport": true }""", false)]
    [TestCase("{ }", false)]
    [TestCase("not json", false)]
    [TestCase(null, false)]
    public void DalamudsWindowsLeaveTheGameOnlyIfTheyDoInThePlayersNormalGame(string? playersConfig, bool leave)
    {
        var path = Path.Combine(real, "dalamudConfig.json");
        if (playersConfig is not null) Write(path, playersConfig);
        var profile = DalamudProfile.Write(app, @"C:\plugin.dll", @"C:\boot.dll", [], "15.0.4.2", path);
        var config = JsonNode.Parse(File.ReadAllText(profile.ConfigurationPath))!;
        Assert.That((bool)config["IsDisableViewport"]!, Is.EqualTo(!leave));
        Assert.That((bool)config["DoButtonsSystemMenu"]!, Is.False, "Dalamud's own entries in the Esc menu");
    }

    private IReadOnlyList<BroughtPlugin> Bring() => new PlayerPluginCopies(real, app, ApiLevel, path => path).Bring();

    private void Pick(params string[] names) => PlayerPluginFiles.Write(own, PlayerPluginFiles.Picked, new PickedPlugins { On = true, Names = [.. names] });

    private FoundPlugin Found(string name) => PlayerPluginFiles.Read<FoundPlugins>(own, PlayerPluginFiles.Found).Plugins.Single(p => p.InternalName == name);

    private string AppPlugin(string name) => Path.Combine(app, "installedPlugins", name);

    private string AppSettings(params string[] path) => Path.Combine([app, "pluginConfigs", .. path]);

    private static Guid IdOf(string name) => new(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(name)));

    private void Install(string name, string version, bool on = false, int apiLevel = ApiLevel)
    {
        var folder = Path.Combine(real, "installedPlugins", name, version);
        Write(Path.Combine(folder, name + ".dll"), version);
        Write(Path.Combine(folder, "lib", "part.dll"), version);
        Write(Path.Combine(folder, name + ".json"), JsonSerializer.Serialize(new
            { Name = name, InternalName = name, AssemblyVersion = version, DalamudApiLevel = apiLevel, WorkingPluginId = IdOf(name), InstalledFromUrl = Repository }));
        if (!on) return;
        // As Dalamud's serializer writes a list.
        Write(Path.Combine(real, "dalamudConfig.json"), new JsonObject
        {
            ["DefaultProfile"] = new JsonObject
            {
                ["Plugins"] = new JsonObject { ["$type"] = "List", ["$values"] = new JsonArray(new JsonObject { ["InternalName"] = name, ["WorkingPluginId"] = IdOf(name), ["IsEnabled"] = true }) },
            },
        }.ToJsonString());
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    // Times asked of each entry itself: a folder listing's can lag behind.
    private static List<string> Contents(string folder)
        => [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => $"{path} {File.GetLastWriteTimeUtc(path):O} {(File.Exists(path) ? File.ReadAllText(path) : "")}")];
}

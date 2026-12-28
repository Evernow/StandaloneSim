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

        CopyAgain("Splatoon");
        Bring();
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(AppSettings("Splatoon.json")), Is.EqualTo("from the game"));
            Assert.That(File.Exists(AppSettings("Splatoon", "extra.json")), Is.False);
            Assert.That(PlayerPluginFiles.Read<PickedPlugins>(own, PlayerPluginFiles.Picked).CopySettings, Is.Empty, "asked for once");
        });
    }

    // Plugins write their settings out again as they are, in either game, so a newer file isn't a change.
    [TestCase("Splatoon")]
    [TestCase("AnyOtherPlugin")]
    public void WhatThePlayerChangesInTheNormalGameLaterComesAlongByItself(string name)
    {
        Install(name, "1.0.0.0");
        Write(Setting(name + ".json"), "presets");
        Write(Setting(name, "DefaultConfig.json"), "presets");
        Write(Setting(name, "Scripts", "old.cs"), "script");
        Write(Setting(name, "Scripts", "removed.cs"), "script");
        Pick(name);
        Bring();
        Write(AppSettings(name + ".json"), "presets");
        Write(AppSettings(name, "DefaultConfig.json"), "presets");
        Write(AppSettings(name, "Scripts", "old.cs"), "script");
        Write(AppSettings(name, "made in the app.json"), "app");

        Write(Setting(name + ".json"), "presets, and one more");
        Write(Setting(name, "DefaultConfig.json"), "presets, and one more");
        Write(Setting(name, "Scripts", "New fight", "P4.cs"), "new script");
        Write(Setting(name, "Backups", "old.zip"), "backup");
        File.Delete(Setting(name, "Scripts", "removed.cs"));
        Assert.That(Bring().Select(b => b.InternalName), Is.EqualTo(new[] { name }));
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(AppSettings(name + ".json")), Is.EqualTo("presets, and one more"));
            Assert.That(File.ReadAllText(AppSettings(name, "DefaultConfig.json")), Is.EqualTo("presets, and one more"));
            Assert.That(File.Exists(AppSettings(name, "Scripts", "New fight", "P4.cs")));
            Assert.That(File.Exists(AppSettings(name, "Scripts", "old.cs")));
            Assert.That(File.Exists(AppSettings(name, "Scripts", "removed.cs")), Is.False);
            Assert.That(File.Exists(AppSettings(name, "made in the app.json")));
            Assert.That(Directory.Exists(AppSettings(name, "Backups")), Is.False);
            Assert.That(Found(name).SettingsLeft, Is.EqualTo(SettingsLeft.None));
        });
    }

    [Test]
    public void AFileChangedOnBothSidesStaysAsItIsInTheAppAndThePlayerIsTold()
    {
        Install("Splatoon", "1.0.0.0");
        Write(Setting("Splatoon", "both.json"), "1");
        Write(Setting("Splatoon", "deleted here.json"), "1");
        Pick("Splatoon");
        Bring();
        Write(AppSettings("Splatoon", "both.json"), "app");
        File.Delete(AppSettings("Splatoon", "deleted here.json"));
        Write(Setting("Splatoon", "both.json"), "1");
        Write(Setting("Splatoon", "deleted here.json"), "1");
        Bring();
        Assert.That(File.ReadAllText(AppSettings("Splatoon", "both.json")), Is.EqualTo("app"));
        Assert.That(Found("Splatoon").SettingsLeft, Is.EqualTo(SettingsLeft.None), "only written again in the normal game");
        Assert.That(File.Exists(AppSettings("Splatoon", "deleted here.json")), Is.False);

        Write(Setting("Splatoon", "both.json"), "game");
        Write(Setting("Splatoon", "new.cs"), "script");
        Bring();
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(AppSettings("Splatoon", "both.json")), Is.EqualTo("app"));
            Assert.That(File.Exists(AppSettings("Splatoon", "new.cs")), "the rest still comes along");
            Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.ChangedHereToo, true)));
        });
        Bring();
        Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.ChangedHereToo, false)), "still so, but not news");
        CopyAgain("Splatoon");
        Bring();
        Assert.That(File.ReadAllText(AppSettings("Splatoon", "both.json")), Is.EqualTo("game"));
        Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.None, false)));
        Bring();
        Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.None, false)));
    }

    // Splatoon has all its layouts in one file, and adds a role list to it for each fight in the app.
    [Test]
    public void ANewPresetComesAlongThoughTheAppWroteToTheSameFile()
    {
        Install("Splatoon", "1.0.0.0");
        Pick("Splatoon");
        Game("""{"$type":"Config","Layouts":[{"N":"a"},{"N":"b"},{"N":"c"}],"Roles":[{"T":1}],"Off":["x"],"Size":1,"Color":[0.1,0.2]}""");
        Bring();
        App("""{"$type":"Config","Layouts":[{"N":"a"},{"N":"c"}],"Roles":[{"T":1},{"T":1363}],"Off":["x","y"],"Size":2,"Color":[0.1,0.3],"Mine":{"A":1}}""");
        Game("""{"$type":"Config","Layouts":[{"N":"a"},{"N":"b"},{"N":"c"},{"N":"Crystallize Time"}],"Roles":[{"T":1},{"T":9}],"Off":["x","z"],"Size":3,"Color":[0.4,0.2],"New":true}""");
        for (var start = 0; start < 2; start++)
        {
            Bring();
            Expect("""{"$type":"Config","Layouts":[{"N":"a"},{"N":"c"},{"N":"Crystallize Time"}],"Roles":[{"T":1},{"T":1363},{"T":9}],"Off":["x","y","z"],"Size":2,"Color":[0.1,0.3],"New":true,"Mine":{"A":1}}""");
        }

        // The plugin writes it out again in its own way, and there's one more.
        App(File.ReadAllText(AppSettings("Splatoon", "Default.json")).Replace(",", ", "));
        Game("""{"$type":"Config","Layouts":[{"N":"b"},{"N":"c"},{"N":"Crystallize Time"},{"N":"Darklit"}],"Roles":[{"T":1},{"T":9}],"Off":["x","z"],"Size":3,"Color":[0.4,0.2],"New":false}""");
        Bring();
        Expect("""{"$type":"Config","Layouts":[{"N":"c"},{"N":"Crystallize Time"},{"N":"Darklit"}],"Roles":[{"T":1},{"T":1363},{"T":9}],"Off":["x","y","z"],"Size":2,"Color":[0.1,0.3],"New":false,"Mine":{"A":1}}""");

        void Game(string json) => Write(Setting("Splatoon", "Default.json"), json);
        void App(string json) => Write(AppSettings("Splatoon", "Default.json"), json);
        void Expect(string json)
        {
            var file = File.ReadAllText(AppSettings("Splatoon", "Default.json"));
            Assert.That(JsonNode.DeepEquals(JsonNode.Parse(file), JsonNode.Parse(json)), file);
            Assert.That(file, Does.StartWith("{\"$type\""), "a type's name has to come first");
            Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.None, false)));
        }
    }

    [TestCase("""{"P":[{"N":"a","Size":1}]}""", """{"P":[{"N":"a","Size":2}]}""", """{"P":[{"N":"a","Size":3}]}""", TestName = "The same preset changed on both sides")]
    [TestCase("""{"P":"L"}""", """{"P":"LL"}""", """{"P":"LLL"}""", TestName = "All the presets in one text")]
    [TestCase("""{"P":[1]}""", """{"P":[1,2]}""", """{"P":[1,2,3]}""", TestName = "Lists of numbers")]
    [TestCase("""{"Version":1,"P":[{}]}""", """{"Version":1,"P":[{},{"A":1}]}""", """{"Version":2,"Q":[{}]}""", TestName = "A newer version of the settings")]
    [TestCase("""{"P":[{"$id":"1"},{"$ref":"1"}]}""", """{"P":[{"$id":"1"},{"$ref":"1"},{"A":1}]}""", """{"P":[{"$id":"1"},{"$ref":"1"},{"A":2}]}""", TestName = "Objects that point at each other")]
    public void WhatCantBePutTogetherStaysTheAppsAndThePlayerIsTold(string before, string ours, string theirs)
    {
        (before, ours, theirs) = (Long(before), Long(ours), Long(theirs));
        Install("Splatoon", "1.0.0.0");
        Write(Setting("Splatoon.json"), before);
        Pick("Splatoon");
        Bring();
        Write(AppSettings("Splatoon.json"), ours);
        Write(Setting("Splatoon.json"), theirs);
        Bring();
        Assert.That(File.ReadAllText(AppSettings("Splatoon.json")), Is.EqualTo(ours));
        Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.ChangedHereToo, true)));

        static string Long(string json) => json.Replace("L", new string('L', 60));
    }

    // v0.0.11 and before kept nothing but the date of the copy.
    [Test]
    public void ACopyFromAnEarlierVersionFollowsTheNormalGameToo()
    {
        Install("Splatoon", "1.0.0.0");
        foreach (var file in new[] { "same", "changed there", "changed here", "both" }) Write(Setting("Splatoon", file + ".json"), "1");
        Write(Setting("Splatoon", "deleted here.json"), "1");
        foreach (var file in Directory.GetFiles(Setting("Splatoon"))) Age(file, days: 9);
        Pick("Splatoon");
        Bring();
        CopiedByAnEarlierVersion(daysAgo: 5);

        foreach (var file in new[] { "changed here", "both" }) Write(AppSettings("Splatoon", file + ".json"), "app");
        File.Delete(AppSettings("Splatoon", "deleted here.json"));
        foreach (var file in new[] { "changed there", "both" }) Write(Setting("Splatoon", file + ".json"), "game");
        Write(Setting("Splatoon", "Scripts", "P4_Crystallize_Time.cs"), "script");
        for (var start = 0; start < 2; start++)
        {
            Bring();
            Assert.Multiple(() =>
            {
                Assert.That(new[] { "same", "changed there", "changed here", "both" }.Select(f => File.ReadAllText(AppSettings("Splatoon", f + ".json"))),
                    Is.EqualTo(new[] { "1", "game", "app", "app" }));
                Assert.That(File.Exists(AppSettings("Splatoon", "Scripts", "P4_Crystallize_Time.cs")));
                Assert.That(File.Exists(AppSettings("Splatoon", "deleted here.json")), Is.False);
                Assert.That(Left("Splatoon"), Is.EqualTo((SettingsLeft.ChangedHereToo, start == 0)));
            });
        }
    }

    // As in every app that Splatoon has run in: the role list is the app's, the layouts are new.
    [TestCase("""{"L":[{"N":"a"}],"R":[{"T":1},{"T":1363}]}""", """{"L":[{"N":"a"},{"N":"b"}],"R":[{"T":1}]}""", """{"L":[{"N":"a"},{"N":"b"}],"R":[{"T":1},{"T":1363}]}""")]
    [TestCase("""{"L":[{"N":"a","On":false}]}""", """{"L":[{"N":"a","On":true},{"N":"b"}]}""", null)]
    [TestCase("""{"L":[{"N":"a"}],"Size":1}""", """{"L":[{"N":"a"},{"N":"b"}],"Size":2}""", null)]
    public void ACopyFromAnEarlierVersionGetsTheNewPresetsUnlessTheAppsMayBeLost(string ours, string theirs, string? together)
    {
        Install("Splatoon", "1.0.0.0");
        Write(Setting("Splatoon.json"), ours);
        Age(Setting("Splatoon.json"), days: 9);
        Pick("Splatoon");
        Bring();
        CopiedByAnEarlierVersion(daysAgo: 5);
        Write(AppSettings("Splatoon.json"), ours);
        Write(Setting("Splatoon.json"), theirs);
        Bring();
        Assert.That(File.ReadAllText(AppSettings("Splatoon.json")), Is.EqualTo(together ?? ours));
        Assert.That(Left("Splatoon"), Is.EqualTo(together is null ? (SettingsLeft.ChangedHereToo, true) : (SettingsLeft.None, false)));
    }

    // Copied at every start, they would have the player waiting.
    [Test]
    public void ALargeNewFileWaitsForThePlayerAndTheSmallOnesDont()
    {
        Install("Splatoon", "1.0.0.0");
        Write(Setting("Splatoon", "a.json"), "1");
        Pick("Splatoon");
        Bring();
        using (var cache = File.Create(Setting("Splatoon", "a cache"))) cache.SetLength(201L << 20);
        Write(Setting("Splatoon", "new.cs"), "script");
        Bring();
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(AppSettings("Splatoon", "new.cs")));
            Assert.That(File.Exists(AppSettings("Splatoon", "a cache")), Is.False);
            Assert.That(Found("Splatoon").SettingsLeft, Is.EqualTo(SettingsLeft.TooLarge));
        });
    }

    // The normal game may be open, with a plugin holding one of its files.
    [Test]
    public void AFileTheNormalGameHoldsComesAtALaterStart()
    {
        Install("Splatoon", "1.0.0.0");
        Write(Setting("Splatoon", "a.db"), "1");
        Pick("Splatoon");
        Bring();
        Write(Setting("Splatoon", "a.db"), "22");
        Write(Setting("Splatoon", "new.cs"), "script");
        using (new FileStream(Setting("Splatoon", "a.db"), FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.That(Bring().Select(b => b.InternalName), Is.EqualTo(new[] { "Splatoon" }));
        Assert.That(File.Exists(AppSettings("Splatoon", "new.cs")));
        Assert.That(File.ReadAllText(AppSettings("Splatoon", "a.db")), Is.EqualTo("1"));
        Bring();
        Assert.That(File.ReadAllText(AppSettings("Splatoon", "a.db")), Is.EqualTo("22"));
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
        Write(Path.Combine(settings, "BossModReborn", "more.json"), Json(settings).Replace("Else", "New"));
        Bring();
        Assert.That(Folder("BossModReborn", "more.json"), Is.EqualTo(AppSettings("BossModReborn", "replays")), "changed later");
        Assert.That(File.ReadAllText(AppSettings("BossModReborn", "more.json")), Does.Contain("New"));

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
        CopyAgain("Splatoon");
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
        Write(AppSettings("Splatoon.json"), "changed in the app");
        Write(AppSettings("Splatoon", "made in the app.json"), "app");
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

    private void CopiedByAnEarlierVersion(int daysAgo)
    {
        Directory.Delete(Path.Combine(own, "player-plugins-copied"), recursive: true);
        var found = PlayerPluginFiles.Read<FoundPlugins>(own, PlayerPluginFiles.Found);
        found.Plugins.Single().SettingsCopied = DateTime.Now.AddDays(-daysAgo);
        PlayerPluginFiles.Write(own, PlayerPluginFiles.Found, found);
    }

    private (SettingsLeft, bool) Left(string name) => (Found(name).SettingsLeft, Found(name).SettingsLeftIsNew);

    private void CopyAgain(string name)
    {
        var picked = PlayerPluginFiles.Read<PickedPlugins>(own, PlayerPluginFiles.Picked);
        picked.CopySettings = [name];
        PlayerPluginFiles.Write(own, PlayerPluginFiles.Picked, picked);
    }

    private string Setting(params string[] path) => Path.Combine([real, "pluginConfigs", .. path]);

    private static void Age(string file, int days)
    {
        File.SetCreationTime(file, DateTime.Now.AddDays(-days));
        File.SetLastWriteTime(file, DateTime.Now.AddDays(-days));
    }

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

    // Two writes within one tick of the clock would leave a file with the same date.
    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var before = File.Exists(path) ? File.GetLastWriteTimeUtc(path) : default;
        File.WriteAllText(path, text);
        if (File.GetLastWriteTimeUtc(path) <= before) File.SetLastWriteTimeUtc(path, before.AddTicks(1));
    }

    // Times asked of each entry itself: a folder listing's can lag behind.
    private static List<string> Contents(string folder)
        => [.. Directory.EnumerateFileSystemEntries(folder, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
            .Select(path => $"{path} {File.GetLastWriteTimeUtc(path):O} {(File.Exists(path) ? File.ReadAllText(path) : "")}")];
}

using AnoMech.PlayerPlugins;

namespace AnoMech.Tests;

// The app turns the brought plugins on in the inn, one at a time. One that fails or takes the game
// down with it costs the player that plugin, not the app. The loading screen hides the stutter.
public class PlayerPluginLoaderTests
{
    private string folder = null!;
    private readonly HashSet<string> loaded = [];
    private readonly List<string> turnedOn = [];
    private readonly List<string> said = [];
    private TimeSpan now;

    [SetUp]
    public void Folder()
    {
        folder = Directory.CreateTempSubdirectory("player-plugins").FullName;
        loaded.Clear();
        turnedOn.Clear();
        said.Clear();
        now = TimeSpan.Zero;
    }

    [TearDown]
    public void Remove() => Directory.Delete(folder, recursive: true);

    [Test]
    public void EachPluginWaitsForTheOneBefore()
    {
        var loader = Start("Splatoon", "ChibiChaos");
        loader.Tick(inWorld: false, screenUp: true);
        Assert.That(turnedOn, Is.Empty, "not before the inn");
        Tick(loader, 3);
        Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon" }));
        loaded.Add("Splatoon");
        Tick(loader, 3);
        Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon", "ChibiChaos" }));
        loaded.Add("ChibiChaos");
        Tick(loader, 10);
        Assert.Multiple(() =>
        {
            Assert.That(said, Is.Empty);
            Assert.That(Picked().Loading, Is.Null);
        });
    }

    [Test]
    public void ThePlayerHearsOnceOfNewerSettingsThatDidntComeAlong()
    {
        Start("Splatoon", "ChibiChaos");
        loaded.UnionWith(["Splatoon", "ChibiChaos"]);
        var found = PlayerPluginFiles.Read<FoundPlugins>(folder, PlayerPluginFiles.Found);
        var splatoon = found.Plugins.Single(p => p.InternalName == "Splatoon");
        (splatoon.SettingsLeft, splatoon.SettingsLeftIsNew) = (SettingsLeft.ChangedHereToo, true);
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Found, found);
        Tick(Load(), 10);
        Assert.That(said, Has.Count.EqualTo(1).And.Exactly(1).Contains("Splatoon has newer settings"));

        said.Clear();
        splatoon.SettingsLeftIsNew = false;
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Found, found);
        Tick(Load(), 10);
        Assert.That(said, Is.Empty);
    }

    [Test]
    public void TheOneTheGameWentDownWithStaysOffAndIsNamed()
    {
        var loader = Start("Splatoon", "ChibiChaos");
        loaded.Add("Splatoon");
        Tick(loader, 1);
        loaded.Clear();
        turnedOn.Clear();

        var next = Load();
        Tick(next, 1);
        Assert.That(said, Is.Empty, "nobody reads the chat behind the loading screen");
        loaded.Add("Splatoon");
        Tick(next, 5);
        Assert.Multiple(() =>
        {
            Assert.That(said.Single(), Does.Contain("ChibiChaos"));
            Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon" }));
            Assert.That(next.StateOf("ChibiChaos"), Is.Not.EqualTo(PlayerPluginState.On));
        });
    }

    [Test]
    public void TheLoadingScreenStaysUpUntilEveryPluginIsInAndTheGameRunsSmoothly()
    {
        var loader = Start("Splatoon", "ChibiChaos");
        Assert.That(loader.HoldsScreen, "from the first frame in the inn");
        Tick(loader, 3);
        Assert.That(loader.Loading, Is.EqualTo("Splatoon"), "named on the loading screen");
        loaded.Add("Splatoon");
        Tick(loader, 3);
        Assert.That(loader.Loading, Is.EqualTo("ChibiChaos"));
        loaded.Add("ChibiChaos");
        Frame(loader, 1.0 / 60);
        Assert.That(loader.HoldsScreen, "the game hasn't settled yet");
        // A plugin's own start, and then its scripts one after another.
        Frame(loader, 2);
        for (var script = 0; script < 3; script++)
        {
            for (var i = 0; i < 40; i++) Frame(loader, 1.0 / 60);
            Assert.That(loader.HoldsScreen, $"before script {script}");
            Frame(loader, 0.2);
        }
        Assert.That(loader.HoldsScreen, "right after a stutter");
        Assert.That(SecondsUntilShown(loader, _ => 1.0 / 60), Is.InRange(1, 2));
    }

    [Test]
    public void OnceAwayTheLoadingScreenNeverComesBack()
    {
        var loader = Start("Splatoon");
        loaded.Add("Splatoon");
        SecondsUntilShown(loader, _ => 1.0 / 60);
        Frame(loader, 3);
        Tick(loader, 60);
        Assert.That(loader.HoldsScreen, Is.False);
    }

    [Test]
    public void WithNothingToLoadTheLoadingScreenIsAsShortAsEver()
    {
        Write(new PickedPlugins(), ("Splatoon", true));
        Assert.That(Load().HoldsScreen, Is.False, "plugins are off");
        Assert.That(Start().HoldsScreen, Is.False, "none picked");
        var again = Start("Splatoon");
        loaded.Add("Splatoon");
        Assert.That(SecondsUntilShown(again, _ => 1.0 / 60), Is.LessThan(0.1), "already loaded");
    }

    [TestCase(1.0 / 60, 1.0 / 60, 2)]
    [TestCase(1.0 / 15, 1.0 / 15, 2, TestName = "ALowFrameRateIsNoStutter")]
    [TestCase(1.0 / 60, 0.2, 11, TestName = "AGameThatNeverRunsSmoothlyIsShownAnyway")]
    public void HowTheGameRunsDecidesWhenItIsShown(double usual, double everyThirtieth, double most)
    {
        var loader = Start("Splatoon");
        Frame(loader, usual);
        loaded.Add("Splatoon");
        Assert.That(SecondsUntilShown(loader, i => i % 30 == 29 ? everyThirtieth : usual), Is.LessThan(most));
    }

    [Test]
    public void APluginThatHangsHoldsTheLoadingScreenForHalfAMinuteAtMost()
    {
        var loader = Start("Splatoon", "ChibiChaos");
        Assert.That(SecondsUntilShown(loader, _ => 1.0 / 60), Is.InRange(29, 31));
        Assert.That(loader.Loading, Is.EqualTo("Splatoon"), "goes on loading behind the game");
        Tick(loader, 40);
        Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon", "ChibiChaos" }));
    }

    [Test]
    public void ClosingTheAppWhileAPluginLoadsBlamesNobody()
    {
        var loader = Start("Splatoon");
        Tick(loader, 1);
        loader.Closing();
        Tick(Load(), 1);
        Assert.Multiple(() =>
        {
            Assert.That(said, Is.Empty);
            Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon", "Splatoon" }));
        });
    }

    [Test]
    public void OneThatNeverLoadsIsNamedAndTheNextStillComes()
    {
        var loader = Start("Splatoon", "ChibiChaos");
        Tick(loader, 90);
        Assert.Multiple(() =>
        {
            Assert.That(said.First(), Does.Contain("Splatoon"));
            Assert.That(loader.StateOf("Splatoon"), Is.EqualTo(PlayerPluginState.Failed));
            Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon", "ChibiChaos" }));
        });
    }

    [Test]
    public void TurningItOnPicksTheTestedPluginsThePlayerPlaysWith()
    {
        Write(new PickedPlugins(), ("Splatoon", true), ("BossMod", false), ("Other", true));
        var loader = Load();
        loader.On = true;
        Assert.Multiple(() =>
        {
            Assert.That(Picked().Names, Is.EqualTo(new[] { "Splatoon" }));
            Assert.That(loader.StateOf("Splatoon"), Is.EqualTo(PlayerPluginState.NextStart));
            Assert.That(loader.ChangesWait);
        });
    }

    [Test]
    public void OnlyWhatTheNextStartChangesAsksForOne()
    {
        var loader = Start("Splatoon");
        Assert.That(loader.ChangesWait, Is.False);
        loader.Pick("Splatoon", false);
        Assert.That(loader.ChangesWait, Is.True);

        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Found, new FoundPlugins { Plugins = [new FoundPlugin { InternalName = "Splatoon", Name = "Splatoon", Problem = "hasn't been updated" }] });
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Picked, new PickedPlugins { On = true, Names = ["Splatoon"] });
        Assert.That(Load().ChangesWait, Is.False, "a new start changes nothing for one that can't load");
    }

    // The launcher that started the game waits for it and starts it again if it asked.
    [Test]
    public void TheGameIsStartedAgainOnlyWhenItAsked()
    {
        var loader = Start("Splatoon");
        Assert.That(loader.CanRestart, Is.False, "no launcher waits");
        PlayerPluginFiles.OfferRestart(folder);
        Assert.That(loader.CanRestart);
        Assert.That(PlayerPluginFiles.EndRestartOffer(folder), Is.False, "closed some other way");
        Assert.That(loader.CanRestart, Is.False);

        PlayerPluginFiles.OfferRestart(folder);
        Assert.That(loader.AskForRestart());
        Assert.That(PlayerPluginFiles.EndRestartOffer(folder));
        Assert.That(PlayerPluginFiles.EndRestartOffer(folder), Is.False, "once");
    }

    private PlayerPluginLoader Start(params string[] names)
    {
        Write(new PickedPlugins { On = true, Names = [.. names] }, [.. names.Select(n => (n, true))]);
        return Load();
    }

    private PlayerPluginLoader Load() => new(folder, loaded.Contains, turnedOn.Add, said.Add, () => now);

    private void Tick(PlayerPluginLoader loader, int seconds)
    {
        for (var i = 0; i < seconds * 10; i++) Frame(loader, 0.1);
    }

    private void Frame(PlayerPluginLoader loader, double seconds)
    {
        now += TimeSpan.FromSeconds(seconds);
        loader.Tick(inWorld: true, screenUp: loader.HoldsScreen);
    }

    // Runs until the loading screen is away: how long that took.
    private double SecondsUntilShown(PlayerPluginLoader loader, Func<int, double> frame)
    {
        var from = now;
        for (var i = 0; loader.HoldsScreen && now - from < TimeSpan.FromMinutes(2); i++) Frame(loader, frame(i));
        return (now - from).TotalSeconds;
    }

    private void Write(PickedPlugins picked, params (string Name, bool On)[] found)
    {
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Picked, picked);
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Found, new FoundPlugins
            { Plugins = [.. found.Select(f => new FoundPlugin { InternalName = f.Name, Name = f.Name, OnInNormalGame = f.On, Brought = picked.On })] });
    }

    private PickedPlugins Picked() => PlayerPluginFiles.Read<PickedPlugins>(folder, PlayerPluginFiles.Picked);
}

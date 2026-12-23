using AnoMech.PlayerPlugins;

namespace AnoMech.Tests;

// The app turns the brought plugins on in the inn, one at a time. One that fails or takes the game
// down with it costs the player that plugin, not the app.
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
        loader.Tick(inWorld: false);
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
    public void TheOneTheGameWentDownWithStaysOffAndIsNamed()
    {
        var loader = Start("Splatoon", "ChibiChaos");
        loaded.Add("Splatoon");
        Tick(loader, 1);
        loaded.Clear();
        turnedOn.Clear();

        var next = Load();
        Tick(next, 1);
        Assert.Multiple(() =>
        {
            Assert.That(said.Single(), Does.Contain("ChibiChaos"));
            Assert.That(turnedOn, Is.EqualTo(new[] { "Splatoon" }));
            Assert.That(next.StateOf("ChibiChaos"), Is.Not.EqualTo(PlayerPluginState.On));
        });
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
        for (var i = 0; i < seconds * 10; i++)
        {
            now += TimeSpan.FromSeconds(0.1);
            loader.Tick(inWorld: true);
        }
    }

    private void Write(PickedPlugins picked, params (string Name, bool On)[] found)
    {
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Picked, picked);
        PlayerPluginFiles.Write(folder, PlayerPluginFiles.Found, new FoundPlugins
            { Plugins = [.. found.Select(f => new FoundPlugin { InternalName = f.Name, Name = f.Name, OnInNormalGame = f.On, Brought = picked.On })] });
    }

    private PickedPlugins Picked() => PlayerPluginFiles.Read<PickedPlugins>(folder, PlayerPluginFiles.Picked);
}

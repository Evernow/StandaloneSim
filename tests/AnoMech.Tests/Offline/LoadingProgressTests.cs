using AnoMech.Offline;

namespace AnoMech.Tests;

// The app's loading screen: the launcher draws what the game last wrote about its start.
[NonParallelizable]
public class LoadingProgressTests
{
    private string path = null!;

    [SetUp]
    public void PointTheGameAtItsFile()
    {
        path = Path.Combine(Path.GetTempPath(), $"progress-{Guid.NewGuid()}");
        Environment.SetEnvironmentVariable(LoadingProgress.Variable, path);
    }

    [TearDown]
    public void Forget() => Environment.SetEnvironmentVariable(LoadingProgress.Variable, null);

    [Test]
    public void ThePluginLoadingNowIsNamed()
    {
        using var launcher = LoadingProgress.Create(path, plugins: true);
        using var game = LoadingProgress.Open()!;
        game.Reach(LoadingStep.Arriving);
        Assert.That(Line(launcher), Is.EqualTo("Arriving…  7 of 8"));
        game.Reach(LoadingStep.LoadingPlugins, "BossMod Reborn");
        Assert.That(Line(launcher), Is.EqualTo("Loading your plugins: BossMod Reborn…  8 of 8"));
        game.Reach(LoadingStep.LoadingPlugins, "Splatoon");
        Assert.That(Line(launcher), Is.EqualTo("Loading your plugins: Splatoon…  8 of 8"));
        game.Reach(LoadingStep.LoadingPlugins);
        Assert.That(Line(launcher), Is.EqualTo("Loading your plugins…  8 of 8"));
        game.Reach(LoadingStep.EnteringInn);
        Assert.That(launcher.Read().Step, Is.EqualTo(LoadingStep.LoadingPlugins), "never back a step");
        game.Reach(LoadingStep.LoadingPlugins, new string('é', 500));
        Assert.That(launcher.Read().Detail, Does.StartWith("ééé").And.Not.Contain("\uFFFD"), "a name too long is cut");
    }

    [Test]
    public void WithoutPluginsTheirStepIsntCounted()
    {
        using var launcher = LoadingProgress.Create(path, plugins: false);
        using var game = LoadingProgress.Open()!;
        Assert.That(Line(launcher), Is.EqualTo("Copying your settings…  1 of 7"));
        game.Reach(LoadingStep.Arriving);
        Assert.That(Line(launcher), Is.EqualTo("Arriving…  7 of 7"));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void TheBarFillsStepByStepAndIsFullOnlyAtTheEnd(bool plugins)
    {
        var last = -1f;
        foreach (var step in Enum.GetValues<LoadingStep>().Where(s => s < LoadingStep.Done && (plugins || s != LoadingStep.LoadingPlugins)))
            foreach (var seconds in new[] { 0.0, 1, 5, 60 })
            {
                var now = LoadingProgress.Fraction(step, seconds, plugins);
                Assert.That(now, Is.GreaterThanOrEqualTo(last).And.LessThanOrEqualTo(1), $"{step} after {seconds} s");
                if (seconds == 0) Assert.That(now, Is.LessThan(0.98), $"{step} has some of the bar left to fill");
                last = now;
            }
        Assert.That(LoadingProgress.Fraction(LoadingStep.Done, 0, plugins), Is.EqualTo(1));
    }

    private static string Line(LoadingProgress progress)
    {
        var display = new LoadingDisplay();
        display.Update(progress.Read());
        return display.Line;
    }
}

using System.Diagnostics;
using AnoMech.PlayerPlugins;

namespace AnoMech.Tests;

// BossMod works on a copy of the folder it shares between games, and only BossMod is sent there.
public class SharedPluginFolderTests
{
    private string root = null!, real = null!, own = null!;

    [SetUp]
    public void Folders()
    {
        root = Directory.CreateTempSubdirectory("shared-plugin-folder").FullName;
        real = Path.Combine(root, "vbm");
        own = Path.Combine(root, "app", "vbm");
    }

    [TearDown]
    public void Remove() => Directory.Delete(root, recursive: true);

    [Test]
    public void TheCopyIsTakenOnceAndThenTheApps()
    {
        Write(Path.Combine(real, "autorot", "presets.db.json"), "from the game");
        SharedPluginFolder.CopyOnce(real, own);
        var preset = Path.Combine(own, "autorot", "presets.db.json");
        Assert.That(File.ReadAllText(preset), Is.EqualTo("from the game"));
        File.WriteAllText(preset, "changed in the app");
        SharedPluginFolder.CopyOnce(real, own);
        Assert.Multiple(() =>
        {
            Assert.That(File.ReadAllText(preset), Is.EqualTo("changed in the app"));
            Assert.That(File.ReadAllText(Path.Combine(real, "autorot", "presets.db.json")), Is.EqualTo("from the game"));
        });
    }

    [Test]
    public void OneInterruptedHalfwayStartsOver()
    {
        Write(Path.Combine(real, "modules", "BossMod.Ultimate.dll"), "module");
        Write(Path.Combine(own + ".new", "half.dll"), "left over");
        SharedPluginFolder.CopyOnce(real, own);
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(own, "modules", "BossMod.Ultimate.dll")));
            Assert.That(File.Exists(Path.Combine(own, "half.dll")), Is.False);
        });
    }

    [Test]
    public void APlayerWhoNeverUsedItGetsAnEmptyOne()
    {
        SharedPluginFolder.CopyOnce(real, own);
        Assert.That(Directory.Exists(own));
    }

    [Test]
    public void OnlyThePluginItselfIsSentThere()
    {
        Assert.Multiple(() =>
        {
            Assert.That(SharedPluginFolder.AskedBy(new StackTrace(), typeof(SharedPluginFolderTests).Assembly.GetName().Name!));
            Assert.That(SharedPluginFolder.AskedBy(new StackTrace(), "BossMod"), Is.False);
        });
    }

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}

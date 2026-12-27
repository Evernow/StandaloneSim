using System.Diagnostics;
using AnoMech.PlayerPlugins;

namespace AnoMech.Tests;

// BossMod works on a copy of the folder it shares between games, and only BossMod is sent there.
public class SharedPluginFolderTests
{
    private string root = null!, real = null!, app = null!, own = null!;

    [SetUp]
    public void Folders()
    {
        root = Directory.CreateTempSubdirectory("shared-plugin-folder").FullName;
        real = Path.Combine(root, "vbm");
        app = Path.Combine(root, "app");
        own = Path.Combine(app, "vbm");
    }

    [TearDown]
    public void Remove() => Directory.Delete(root, recursive: true);

    [Test]
    public void TheCopyFollowsTheGameAndKeepsWhatTheAppChanged()
    {
        Write(Path.Combine(real, "autorot", "presets.db.json"), "from the game");
        Copy();
        var preset = Path.Combine(own, "autorot", "presets.db.json");
        Assert.That(File.ReadAllText(preset), Is.EqualTo("from the game"));
        File.WriteAllText(preset, "changed in the app");
        Write(Path.Combine(real, "modules", "BossMod.Ultimate.dll"), "new in the game");
        Copy();
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(own, "modules", "BossMod.Ultimate.dll")));
            Assert.That(File.ReadAllText(preset), Is.EqualTo("changed in the app"));
            Assert.That(File.ReadAllText(Path.Combine(real, "autorot", "presets.db.json")), Is.EqualTo("from the game"));
        });
    }

    [Test]
    public void OneInterruptedHalfwayStartsOver()
    {
        Write(Path.Combine(real, "modules", "BossMod.Ultimate.dll"), "module");
        Write(Path.Combine(own + ".new", "half.dll"), "left over");
        Copy();
        Assert.Multiple(() =>
        {
            Assert.That(File.Exists(Path.Combine(own, "modules", "BossMod.Ultimate.dll")));
            Assert.That(File.Exists(Path.Combine(own, "half.dll")), Is.False);
        });
    }

    [Test]
    public void APlayerWhoNeverUsedItGetsAnEmptyOne()
    {
        Copy();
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

    private void Copy() => SharedPluginFolder.Copy(real, app, Path.Combine(root, "AnoMech"), DateTime.Now);

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}

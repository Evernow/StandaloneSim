using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// The menu's Rotation row: it says where the picked job starts, opens the panel, and each run starts there.
#if DEBUG
[Ignore("A debug build's menu brings tools that need the game. Run these with -c Release.")]
#endif
public class RotationMenuTests
{
    private MenuScreen screen = null!;

    [SetUp]
    public void OpenMenu()
    {
        screen = new MenuScreen(offlineApp: true) { Job = JobId.Samurai };
        Natives.UserActions.Enable();
    }

    [TearDown]
    public void CloseScreen() => screen.Dispose();

    private IScenario Mechanic(string name) => screen.Game.Catalog.Scenarios.Single(s => s.Name == name);

    private ShownText Row(IScenario scenario, JobId job)
    {
        var said = AnoMech.Windows.RotationStarts.RotationStartWindow.InWords(scenario, job);
        return screen.Contents.FirstOrDefault(t => t.Text.Trim() == said) ?? throw new AssertionException($"\"{said}\" is not on the menu: {string.Join(" / ", screen.Contents.Select(t => t.Text))}");
    }

    [Test]
    public void TheRowSaysWhereThePickedJobStarts()
    {
        var apocalypse = Mechanic("Apocalypse");
        screen.Select(apocalypse);
        foreach (var job in EveryUsualStart.Jobs)
        {
            screen.Job = job;
            screen.Frames();
            Assert.That(Row(apocalypse, job).Text, Is.Not.Empty.And.Not.EqualTo("Fresh pull"), $"{job}");
        }
        RotationPicks.Set(apocalypse, JobId.Samurai, new RotationPick { Card = RotationCard.Fresh });
        screen.Job = JobId.Samurai;
        screen.Frames();
        Assert.That(Row(apocalypse, JobId.Samurai).Text, Is.EqualTo("Fresh pull"));
    }

    [Test]
    public void AClickOpensThePanelAndAnotherClosesIt()
    {
        var apocalypse = Mechanic("Apocalypse");
        screen.Select(apocalypse);
        screen.Click(Row(apocalypse, JobId.Samurai));
        Assert.That(screen.RotationWindowOpen, Is.True);
        screen.Click(Row(apocalypse, JobId.Samurai));
        Assert.That(screen.RotationWindowOpen, Is.False);
    }

    [Test]
    public void AFightWithoutStartsHasNoRow()
    {
        screen.Select(screen.Game.Catalog.Scenarios.First(s => s.Phase.Zone.Name.Contains("Unending Coil") || s.Phase.Zone.Name.Contains("Dragonsong")));
        Assert.That(screen.Contents.Select(t => t.Text), Has.None.Contains("Rotation"));
    }

    [Test]
    public void EveryRunStartsWhereThePickStandsRestartsIncluded()
    {
        var apocalypse = Mechanic("Apocalypse");
        var usual = CommonStarts.Of(apocalypse, JobId.Samurai)!.Starts;
        screen.Select(apocalypse);
        screen.EnterArena();
        screen.Click(screen.Contents.First(t => t.Text.Trim() == "Start"));
        screen.Play(1f);
        Again();
        RotationPicks.Set(apocalypse, JobId.Samurai, new RotationPick { Usual = 1 });
        Again();
        RotationPicks.Set(apocalypse, JobId.Samurai, new RotationPick { Card = RotationCard.Fresh });
        Again();
        Assert.That(screen.RotationStarts, Is.EqualTo(new[] { usual[0].Start, usual[0].Start, usual[1].Start, null }));

        void Again()
        {
            screen.Click(screen.Contents.First(t => t.Text.Trim() == "Restart"));
            screen.Play(1f);
        }
    }
}

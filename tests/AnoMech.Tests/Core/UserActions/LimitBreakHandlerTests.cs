using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

public class LimitBreakHandlerTests
{
    private const uint Meteor = 205;
    private const uint LandWaker = 4240;
    private const uint Rampart = 7531;

    [SetUp]
    public void InstallGame() => FakeGame.Install();

    // Mechanics are built on limit breaks: they resolve with the UserActions module off, and their
    // cast still breaks on movement. The rest waits for the module.
    [Test]
    public void LimitBreaksResolveWithTheModuleOff()
    {
        IUserActionHandler limitBreak = new LimitBreakHandler(), job = new JobActionHandler(), interrupt = new CastInterruptHandler();

        Assert.That(limitBreak.RunsWhenDisabledFor(ActionType.Action, Meteor), Is.True);
        Assert.That(job.RunsWhenDisabledFor(ActionType.Action, LandWaker), Is.True);
        Assert.That(interrupt.RunsWhenDisabledFor(ActionType.Action, Meteor), Is.True);
        Assert.That(job.RunsWhenDisabledFor(ActionType.Action, Rampart), Is.False);
        Assert.That(interrupt.RunsWhenDisabledFor(ActionType.Action, Rampart), Is.False);
    }

    [TestCase(4240u, 3.86f)]
    [TestCase(205u, 8.1f)]
    [TestCase(208u, 8.1f)]
    [TestCase(4242u, 3.7f)]
    [TestCase(4244u, 3.7f)]
    public void FinisherLockGoesByTheKindOfLimitBreak(uint actionId, float seconds)
        => Assert.That(LimitBreakHandler.FinisherLock(actionId), Is.EqualTo(seconds));

    [TestCase(21u, 197u, 1)]
    [TestCase(21u, 198u, 2)]
    [TestCase(21u, 4240u, 3)]
    [TestCase(21u, 199u, 0)]
    public void LevelIsOneOfTheJobsOwn(uint classJob, uint actionId, int level)
        => Assert.That(LimitBreakHandler.LevelOf(classJob, actionId), Is.EqualTo(level));
}

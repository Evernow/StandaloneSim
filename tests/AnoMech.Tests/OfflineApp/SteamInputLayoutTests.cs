using AnoMech.OfflineApp;

namespace AnoMech.Tests;

// Which steam:// links the launcher opens, in order, as the game's window comes and goes and Steam starts
// and stops.
public class SteamInputLayoutTests
{
    private const int Steam = 4242;
    private static readonly string[] HandBack = ["steam://forceinputappid/413080", "steam://forceinputappid/0"];
    private static readonly string[] Game = ["steam://forceinputappid/39210"];

    [Test]
    public void TheGameComingToTheFrontAsksForFfxivsLayoutOnce()
    {
        var layout = new SteamInputLayout();
        Assert.That(layout.Next(Steam, false), Is.Empty);
        Assert.That(layout.Next(Steam, true), Is.EqualTo(Game));
        Assert.That(layout.Next(Steam, true), Is.Empty);
    }

    [Test]
    public void LeavingTheFrontGivesTheDesktopLayoutThenSteamsChoiceAndReturningAsksAgain()
    {
        var layout = new SteamInputLayout();
        layout.Next(Steam, true);
        Assert.That(layout.Next(Steam, false), Is.EqualTo(HandBack));
        Assert.That(layout.Next(Steam, false), Is.Empty);
        Assert.That(layout.Next(Steam, true), Is.EqualTo(Game));
    }

    [Test]
    public void TheGameClosingInFrontHandsBack()
    {
        var layout = new SteamInputLayout();
        layout.Next(Steam, true);
        Assert.That(layout.Finish(Steam), Is.EqualTo(HandBack));
    }

    [Test]
    public void TheGameClosingBehindOtherWindowsOpensNothing()
    {
        var layout = new SteamInputLayout();
        layout.Next(Steam, true);
        layout.Next(Steam, false);
        Assert.That(layout.Finish(Steam), Is.Empty);
    }

    [Test]
    public void ASteamThatIsntRunningIsNeverSentALink()
    {
        var layout = new SteamInputLayout();
        Assert.That(layout.Next(null, true), Is.Empty);
        Assert.That(layout.Next(null, false), Is.Empty);
        Assert.That(layout.Finish(null), Is.Empty);
    }

    [Test]
    public void SteamClosingWhileAskedIsNotStartedAgain()
    {
        var layout = new SteamInputLayout();
        layout.Next(Steam, true);
        Assert.That(layout.Next(null, true), Is.Empty);
        Assert.That(layout.Next(null, false), Is.Empty);
        Assert.That(layout.Finish(null), Is.Empty);
    }

    [Test]
    public void ASteamStartedSinceIsAskedAgain()
    {
        var layout = new SteamInputLayout();
        layout.Next(Steam, true);
        Assert.That(layout.Next(Steam + 1, true), Is.EqualTo(Game));
        Assert.That(layout.Next(Steam + 1, true), Is.Empty);
    }

    [Test]
    public void ASteamRestartedWhileTheGameWasBehindHasNothingToHandBack()
    {
        var layout = new SteamInputLayout();
        layout.Next(Steam, true);
        Assert.That(layout.Next(Steam + 1, false), Is.Empty);
        Assert.That(layout.Finish(Steam + 1), Is.Empty);
    }

    [Test]
    public void SteamStartedMidGameIsAskedOnceTheGameIsInFront()
    {
        var layout = new SteamInputLayout();
        layout.Next(null, true);
        Assert.That(layout.Next(Steam, true), Is.EqualTo(Game));
    }

    [TestCase("1234567", true)]
    [TestCase("", false)]
    [TestCase(null, false)]
    public void AppStartedBySteamIsToldBySteamGameId(string? value, bool started)
    {
        Assert.That(SteamInputLayout.StartedBySteam(name => name == "SteamGameId" ? value : null), Is.EqualTo(started));
    }
}

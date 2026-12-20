using AnoMech.Windows;

namespace AnoMech.Tests;

public class SessionCodeInputTests
{
    [TestCase("K", true)]
    [TestCase("0", true)]
    [TestCase("join me", true)]
    [TestCase("", false)]
    [TestCase("   ", false)]
    [TestCase("\t\n", false)]
    public void JoinCanBePressedAsSoonAsAnythingIsTyped(string typed, bool enabled)
        => Assert.That(SessionCodeInput.CanPressJoin(typed), Is.EqualTo(enabled));

    [TestCase("K7MPQX", "K7MPQX")]
    [TestCase("k7mpqx", "K7MPQX")]
    [TestCase("  K7MPQX \n", "K7MPQX")]
    [TestCase("K7M-PQX", "K7MPQX")]
    [TestCase("K7M PQX", "K7MPQX")]
    [TestCase("join me: K7MPQX", "K7MPQX")]
    [TestCase("Session code: k7mpqx!", "K7MPQX")]
    [TestCase("the code is \"K7MPQX\", see you there", "K7MPQX")]
    [TestCase("please join K7MPQX", "K7MPQX")]
    public void PastedOrTypedCodeIsFound(string typed, string code)
    {
        var (found, problem) = SessionCodeInput.Read(typed);
        Assert.That(problem, Is.Null);
        Assert.That(found, Is.EqualTo(code));
    }

    [TestCase("", SessionCodeInput.Empty)]
    [TestCase(" - ", SessionCodeInput.Empty)]
    [TestCase("K7MPQ", "A session code is 6 characters.")]
    [TestCase("K7MPQXZ", "A session code is 6 characters.")]
    [TestCase("K7MP0X", SessionCodeInput.Typo)]
    [TestCase("KIMPQX", SessionCodeInput.Typo)]
    [TestCase("K7M 1QX", SessionCodeInput.Typo)]
    [TestCase("join me later", SessionCodeInput.NotOneCode)]
    [TestCase("K7MPQX or ABCD23", SessionCodeInput.NotOneCode)]
    public void WhatIsWrongWithTheCodeIsSaid(string typed, string message)
    {
        var (found, problem) = SessionCodeInput.Read(typed);
        Assert.That(found, Is.Null);
        Assert.That(problem, Is.EqualTo(message));
    }

    [Test]
    public void PressingJoinWithAGoodCodeJoinsThatCode()
    {
        var press = SessionCodeInput.OnJoin("join me: k7mpqx", serverUsable: true, _ => true);
        Assert.That(press, Is.EqualTo(new SessionCodeInput.JoinPress("K7MPQX", null, false)));
    }

    [Test]
    public void PressingJoinWithABadCodeSaysWhyAndJoinsNothing()
    {
        var press = SessionCodeInput.OnJoin("K7MP0X", serverUsable: false, _ => true);
        Assert.That(press, Is.EqualTo(new SessionCodeInput.JoinPress(null, SessionCodeInput.Typo, false)));
    }

    [Test]
    public void PressingJoinWhileTheServerCantBeUsedJoinsNothing()
    {
        var press = SessionCodeInput.OnJoin("K7MPQX", serverUsable: false, _ => true);
        Assert.That(press, Is.EqualTo(new SessionCodeInput.JoinPress(null, null, true)));
    }

    [Test]
    public void PressingJoinWithACodeNoServerIssuesSaysSo()
    {
        var press = SessionCodeInput.OnJoin("K7MPQX", serverUsable: true, _ => false);
        Assert.That(press.Code, Is.Null);
        Assert.That(press.BlockedByServer, Is.False);
        Assert.That(press.Problem, Is.EqualTo("No server has a session K7MPQX. Check the code for typos."));
    }
}

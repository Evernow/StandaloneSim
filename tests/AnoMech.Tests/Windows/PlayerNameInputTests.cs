using AnoMech.Windows;

namespace AnoMech.Tests;

public class PlayerNameInputTests
{
    private const string Character = "Daniel Suarez";

    [TestCase("", Character, Character)]
    [TestCase("   ", Character, Character)]
    [TestCase("Danny", Character, "Danny")]
    [TestCase(" Danny ", Character, "Danny")]
    [TestCase("Danny", null, "Danny")]
    [TestCase("", null, "Player")]
    [TestCase("", "", "Player")]
    public void OthersSeeTheTypedNameElseTheCharacters(string saved, string? character, string shown)
        => Assert.That(PlayerNameInput.Effective(saved, character, "Player"), Is.EqualTo(shown));

    [TestCase("", "Adventurer", "Adventurer")]
    [TestCase("Danny", "Adventurer", "Adventurer")]
    [TestCase("Danny", "Sora", "Sora")]
    public void OfflineTheNameOverYourHeadIsTheOneOthersSee(string savedInRealGame, string offlineCharacter, string shown)
        => Assert.That(PlayerNameInput.Effective(savedInRealGame, offlineCharacter, "Player", offlineWorld: true), Is.EqualTo(shown));

    [TestCase("Danny", "Danny")]
    [TestCase("  Danny  ", "Danny")]
    [TestCase("Dan\tny\n", "Danny")]
    [TestCase("", "")]
    [TestCase("   ", "")]
    [TestCase(Character, "")]
    [TestCase(" Daniel Suarez ", "")]
    public void OnlyANameOtherThanTheCharactersIsSaved(string typed, string saved)
        => Assert.That(PlayerNameInput.ToSave(typed, Character), Is.EqualTo(saved));

    [Test]
    public void AChangedNameStaysUntilClearedAndThenTheCharactersReturns()
    {
        var config = new Configuration();
        config.MultiplayerName = PlayerNameInput.ToSave("Danny", Character);
        Assert.That(PlayerNameInput.Effective(config.MultiplayerName, Character, "Player"), Is.EqualTo("Danny"));
        Assert.That(PlayerNameInput.Effective(config.MultiplayerName, "Another Character", "Player"), Is.EqualTo("Danny"));

        config.MultiplayerName = PlayerNameInput.ToSave("", Character);
        Assert.That(config.MultiplayerName, Is.Empty);
        Assert.That(PlayerNameInput.Effective(config.MultiplayerName, "Another Character", "Player"), Is.EqualTo("Another Character"));
    }
}

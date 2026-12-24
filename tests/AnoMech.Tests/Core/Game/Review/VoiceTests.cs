using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Core.Game.Review.Voice;

namespace AnoMech.Tests;

public class VoiceTests
{
    private static readonly PullSeat?[] Seats = PerRole.All.Select(r => new PullSeat(r, r == MeleeDpsA ? "Dragoon" : r == OffTank ? "Paladin" : null)).ToArray();

    private static string For(PartyRole viewer, string template) => Render(template, viewer, Seats);

    [Test]
    public void ASentenceSpeaksToTheOneItIsAboutAndNamesThemToTheRest()
    {
        var text = $"{You(MeleeDpsA)} set {Their(MeleeDpsA)} Return too close to {You(OffTank)}. {They(MeleeDpsA)} {Verb(MeleeDpsA, "were", "was")} early.";
        Assert.That(For(MeleeDpsA, text), Is.EqualTo("You set your Return too close to the Off Tank (Paladin). You were early."));
        Assert.That(For(OffTank, text), Does.StartWith("Melee 1 (Dragoon) set their Return too close to you."));
        Assert.That(For(RegenHealer, text), Does.StartWith("Melee 1 (Dragoon) set their Return too close to the Off Tank (Paladin)."));
    }

    [Test]
    public void SeveralPeopleReadAsAListWithTheViewerFirst()
    {
        PartyRole[] two = [MeleeDpsA, CasterDps];
        var text = $"{You(two)} {Was(two)} hit by {Your(OffTank)} cone.";
        Assert.That(For(CasterDps, text), Is.EqualTo("You and Melee 1 (Dragoon) were hit by the Off Tank (Paladin)'s cone."));
        Assert.That(For(OffTank, text), Is.EqualTo("Melee 1 (Dragoon) and Ranged 2 were hit by your cone."));
        Assert.That(For(CasterDps, $"{Your(two)} circles met."), Is.EqualTo("Melee 1 (Dragoon) and your circles met."));
    }

    [Test]
    public void NumbersKeepTheirDecimals()
        => Assert.That(For(MeleeDpsA, "stand 9.4 yalms out. it reaches 6."), Is.EqualTo("Stand 9.4 yalms out. It reaches 6."));
}

using AnoMech.Core.Game.Party;

namespace AnoMech.Tests;

// Two statuses on a seated party's bot that run out in the same frame, the first one's handler
// broken.
public class StatusRanOutTests
{
    private const PartyRole Bot = PartyRole.OffTank;
    private const ushort WellFed = 48;
    private const ushort Medicated = 49;
    private const float Duration = 1f;
    private const string Broken = "a broken RanOut handler";

    [Test]
    public void AHandlerThatThrowsCostsOnlyItself()
    {
        using var party = new SeatedParty();
        var ran = new List<ushort>();
        party[Bot].AddStatus(WellFed, Duration)!.RanOut = () => throw new InvalidOperationException(Broken);
        party[Bot].AddStatus(Medicated, Duration)!.RanOut = () => ran.Add(Medicated);

        Assert.DoesNotThrow(() => party.RunFor(Duration + 0.5f));
        Assert.That(ran, Is.EqualTo(new[] { Medicated }));
        Assert.That(party.Log.Warnings.Count(w => w.Contains(Broken)), Is.EqualTo(1));
    }
}

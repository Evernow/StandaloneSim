using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// The server's conditions (PlayerStateFlags) the local player's statuses raise, as the client gets
// them a tick later.
public class PlayerAfflictionTests
{
    private const ushort MemoryLoss = 1626;
    private const ushort Stun = 2;
    private const ushort Confused = 11;

    [Test]
    public void MemoryLossLetsTheClientWalkThePlayerInsteadOfHoldingThem()
    {
        using var party = new SeatedParty();
        var player = party[SeatedParty.PlayerRole];
        player.AddStatus(MemoryLoss, 15f);
        party.Frame();
        Assert.That(Afflictions(party), Is.EqualTo((Status: false, Control: false, Walk: true)));

        player.RemoveStatus(MemoryLoss);
        party.Frame();
        Assert.That(Afflictions(party), Is.EqualTo((Status: false, Control: false, Walk: false)));
    }

    [Test]
    public void LocksComeFromTheStatusSheet()
    {
        using var party = new SeatedParty();
        var player = party[SeatedParty.PlayerRole];
        player.AddStatus(Stun, 5f);
        player.AddStatus(Confused, 5f);
        player.AddStatus(MemoryLoss, 5f);
        party.Frame();
        Assert.That(Afflictions(party), Is.EqualTo((Status: true, Control: true, Walk: true)));
    }

    [Test]
    public void NothingIsLeftOnThePlayerOnceTheyLeave()
    {
        var party = new SeatedParty();
        party[SeatedParty.PlayerRole].AddStatus(MemoryLoss, 15f);
        party.Frame();
        party.Dispose();
        Assert.That(Afflictions(party), Is.EqualTo((Status: false, Control: false, Walk: false)));
    }

    private static (bool Status, bool Control, bool Walk) Afflictions(SeatedParty party)
        => (party.Fake.PlayerConditions.StatusAffliction, party.Fake.PlayerConditions.ControlAffliction, party.Fake.PlayerConditions.WalkAffliction);
}

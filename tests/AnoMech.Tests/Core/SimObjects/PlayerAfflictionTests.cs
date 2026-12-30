using System.Reflection;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru;
using AnoMech.Scenarios.Umad;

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

    // Dancing Mad's arrows carry whoever has it for as long as it lasts.
    private static readonly ushort[] CarriedAllTheWhile = [UmadConstants.StatusId.Bind];

    public static IEnumerable<TestCaseData> StatusesThatHoldInPlace()
        => typeof(FruConstants).Assembly.GetTypes().Where(t => t.Name == "StatusId" && t.Namespace?.StartsWith("AnoMech.Scenarios") == true)
            .SelectMany(t => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static).Where(f => f is { IsLiteral: true } && f.FieldType == typeof(ushort))
                .Select(f => (Name: $"{t.DeclaringType?.Name}.{f.Name}", Id: (ushort)f.GetRawConstantValue()!)))
            .Where(s => !CarriedAllTheWhile.Contains(s.Id) && DataminingGameData.StatusText(s.Id) is var says && says.Contains("nable to move") && !says.Contains("unable to move without"))
            .Select(s => new TestCaseData(s.Id).SetArgDisplayNames(s.Name));

    // In every fight: what the game says keeps its holder from moving does.
    [TestCaseSource(nameof(StatusesThatHoldInPlace))]
    public void WhoeverCannotMoveIsHeld(ushort statusId)
    {
        using var party = new SeatedParty();
        var player = party[SeatedParty.PlayerRole];
        player.AddStatus(statusId, 5f);
        party.Frame();
        Assert.That(party.Fake.PlayerConditions is { StatusAffliction: true } or { ControlAffliction: true } or { MovementAffliction: true }, "the player's own steps");
        Assert.That(player.MovementLocked, "an order to walk");

        player.RemoveStatus(statusId);
        party.Frame();
        Assert.That(Afflictions(party), Is.EqualTo((Status: false, Control: false, Walk: false)));
        Assert.That(party.Fake.PlayerInput.MovementHeld, Is.False);
    }

    [Test]
    public void FloatingFettersLeaveTheActionsFree()
    {
        using var party = new SeatedParty();
        party[SeatedParty.PlayerRole].AddStatus(FruConstants.StatusId.FloatingFetters, 5f);
        party.Frame();
        Assert.Multiple(() =>
        {
            Assert.That(party[SeatedParty.PlayerRole].ActionsLocked, Is.False);
            Assert.That(party.Fake.PlayerInput.MovementHeld);
            Assert.That(Afflictions(party), Is.EqualTo((Status: false, Control: false, Walk: false)), "what the client takes no action under");
        });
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

using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// A four-player duty seats a tank, a healer and two DPS, whatever job the player brings, and
// deals its cards only to them.
public class LightPartyTests
{
    private static readonly PartyRole[] Seats = [PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps];

    private static IReadOnlyList<PartySlot?> Local(PartyRole player)
        => new LocalPartyProvider { RoleOverride = player }.Roster(0);

    [TestCase(PartyRole.OffTank, PartyRole.MainTank)]
    [TestCase(PartyRole.ShieldHealer, PartyRole.RegenHealer)]
    [TestCase(PartyRole.MeleeDpsB, PartyRole.MeleeDpsA)]
    [TestCase(PartyRole.CasterDps, PartyRole.PhysRangedDps)]
    [TestCase(PartyRole.PhysRangedDps, PartyRole.PhysRangedDps)]
    public void APlayerTakesTheSeatOfTheirKind(PartyRole job, PartyRole seat)
    {
        var roster = LightParty.Fit(Local(job), Seats);

        Assert.That(roster[(int)seat], Is.TypeOf<PlayerSlot>());
        Assert.That(Enum.GetValues<PartyRole>().Where(role => roster[(int)role] is not null), Is.EquivalentTo(Seats));
        Assert.That(roster.OfType<PlayerSlot>().Count(), Is.EqualTo(1));
    }

    [Test]
    public void AFullPartyIsLeftAsItIs()
    {
        var roster = Local(PartyRole.CasterDps);
        Assert.That(LightParty.Fit(roster, PerRole.All), Is.SameAs(roster));
        Assert.That(LightParty.ClaimOutside(roster, PerRole.All), Is.Null);
    }

    [Test]
    public void AClaimedSeatOutsideTheLightPartyIsReported()
    {
        PartySlot?[] lobby = [.. Enum.GetValues<PartyRole>().Select(role => role == PartyRole.OffTank ? new PuppetSlot(PartyPresets.Standard[1]) : (PartySlot?)null)];
        Assert.That(LightParty.ClaimOutside(lobby, Seats), Is.EqualTo(PartyRole.OffTank));
    }

    private sealed class Numbers : RollsDefinition<Numbers>
    {
        public static readonly Assignment<int> Number = Roll.Assign(1, 2, 3, 4);
    }

    [Test]
    public void EveryLightPartySeatGetsACardAndNoEmptySeatDoes()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var assigned = Numbers.Draw(new Rng(seed), new RollPins(), PartyRole.MainTank, Seats).Get(Numbers.Number);
            Assert.That(assigned.Holders(), Is.EquivalentTo(Seats), $"seed {seed}");
        }
    }

    [Test]
    public void AFullPartyIsDealtAsBefore()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var before = Numbers.Draw(new Rng(seed), new RollPins(), PartyRole.MainTank).Get(Numbers.Number);
            var after = Numbers.Draw(new Rng(seed), new RollPins(), PartyRole.MainTank, PerRole.All).Get(Numbers.Number);
            Assert.That(after.ToString(), Is.EqualTo(before.ToString()), $"seed {seed}");
        }
    }
}

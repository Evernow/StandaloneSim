using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Windows.ScenarioSettings;

namespace AnoMech.Tests;

// Seats are named in the selected fight's order. A fight whose strats call the caster R1 lists it
// before the physical ranged, and the lobby summary and the conflict warnings name it R1; every
// other fight keeps R1 on the physical ranged.
public class SeatOrderTests
{
    private static readonly FakeZone CasterFirst = new()
    {
        SeatOrder =
        [
            PartyRole.MainTank, PartyRole.OffTank, PartyRole.RegenHealer, PartyRole.ShieldHealer,
            PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.CasterDps, PartyRole.PhysRangedDps,
        ],
    };

    private sealed class Overrides
    {
        public PartyRole? Bait { get; set; }
        public PerRoleSetting<int> Number { get; set; } = new();
    }

    [TearDown]
    public void SelectNothing()
    {
        SettingsGrid.Zone = null;
        PerRole.ForceSeats = false;
    }

    [Test]
    public void EveryZoneNamesEachSeatOnce()
    {
        foreach (var zone in ScenarioCatalog.Create().Zones)
            Assert.That(zone.SeatOrder, Is.EquivalentTo(Enum.GetValues<PartyRole>()), zone.Name);
    }

    [Test]
    public void AFightWithoutItsOwnOrderKeepsR1OnThePhysicalRanged()
    {
        Assert.That(Labels(), Is.EqualTo("MT OT H1 H2 M1 M2 R1 R2"), "nothing selected");
        SettingsGrid.Zone = new FakeZone();
        Assert.That(Labels(), Is.EqualTo("MT OT H1 H2 M1 M2 R1 R2"));
    }

    [Test]
    public void EverySeatIsNamedInTheSelectedFightsOrder()
    {
        SettingsGrid.Zone = CasterFirst;
        PerRole.ForceSeats = true;
        var overrides = new Overrides { Bait = PartyRole.CasterDps };
        overrides.Number[PartyRole.PhysRangedDps] = 2;
        overrides.Number[PartyRole.CasterDps] = 1;

        Assert.That(Labels(), Is.EqualTo("MT OT H1 H2 M1 M2 R2 R1"));
        Assert.That(SettingsGrid.Seats, Is.EqualTo(CasterFirst.SeatOrder));
        Assert.That(ScenarioSettingsSummary.Describe(overrides), Is.EqualTo(new[] { "Bait: R1", "Number: R1 1, R2 2" }));
        Assert.That(SettingsConflicts.Seats([PartyRole.PhysRangedDps, PartyRole.MainTank, PartyRole.CasterDps]), Is.EqualTo("MT, R1, R2"));
    }

    // In PartyRole order.
    private static string Labels() => string.Join(" ", Enum.GetValues<PartyRole>().Select(SettingsGrid.RoleLabel));
}

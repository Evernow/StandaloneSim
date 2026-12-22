using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Top;
using AnoMech.Scenarios.Top.P4BlueScreen;
using AnoMech.Windows.ScenarioSettings;

namespace AnoMech.Tests;

// Seats are named in the selected fight's order. A fight whose strats call the caster R1 lists it
// before the physical ranged, and the lobby summary and the conflict warnings name it R1; every
// other fight keeps R1 on the physical ranged. In TOP the picked strat's party has the last word.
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
        SettingsGrid.NamingStrat = null;
        PerRole.ForceSeats = false;
    }

    private static IEnumerable<(IScenario Scenario, IScenarioAi Strat)> EveryStrat()
        => ScenarioCatalog.Create().Scenarios.SelectMany(scenario => scenario.AiStrats.Select(strat => (scenario, strat)));

    // Auto in the role picker names the seat a run on Auto gives the player's job, as each fight names it.
    [Test]
    public void AutoNamesTheSeatItGives()
    {
        foreach (var (scenario, strat) in EveryStrat())
        {
            var zone = SettingsGrid.Zone = scenario.Phase.Zone;
            SettingsGrid.NamingStrat = strat;
            foreach (var job in Enum.GetValues<JobId>())
            {
                var roster = LightParty.Fit(new LocalPartyProvider().Roster((uint)job), zone.SeatOrder);
                var seat = (PartyRole)roster.ToList().FindIndex(slot => slot is PlayerSlot);
                Assert.That(SettingsGrid.AutoLabel((uint)job), Is.EqualTo($"Auto ({SettingsGrid.RoleLabel(seat)})"), $"{scenario.Name} {strat.Name} {job}");
            }
        }
    }

    // LPDU's R1 is the physical ranged, and JP's D3 is too; NA's R1 is the caster.
    [Test]
    public void TopNamesTheRangedSeatsAsThePickedStratsPartyDoes()
    {
        var regions = new HashSet<string?>();
        foreach (var (scenario, strat) in EveryStrat().Where(s => s.Scenario.Phase.Zone is TopZone))
        {
            SettingsGrid.Zone = scenario.Phase.Zone;
            SettingsGrid.NamingStrat = strat;
            regions.Add(strat.Group);
            Assert.That(Labels(), Is.EqualTo(strat.Group is "EU" or "JP" ? "MT OT H1 H2 M1 M2 R1 R2" : "MT OT H1 H2 M1 M2 R2 R1"), $"{scenario.Name} {strat.Name}");
            Assert.That(SettingsGrid.Seats.Select(SettingsGrid.RoleLabel), Is.EqualTo(new[] { "MT", "OT", "H1", "H2", "M1", "M2", "R1", "R2" }), $"{scenario.Name} {strat.Name}");
        }
        Assert.That(regions, Is.SupersetOf(new[] { "NA", "EU", "JP" }));
    }

    [Test]
    public void NoOtherFightsLettersFollowTheStrat()
    {
        var zones = new HashSet<string>();
        foreach (var (scenario, strat) in EveryStrat().Where(s => s.Scenario.Phase.Zone is not TopZone))
        {
            var zone = SettingsGrid.Zone = scenario.Phase.Zone;
            zones.Add(zone.Name);
            SettingsGrid.NamingStrat = strat;
            Assert.That(Labels(), Is.EqualTo(LightParty.IsLight(zone.SeatOrder) ? "T T H H D1 D1 D2 D2" : "MT OT H1 H2 M1 M2 R1 R2"), $"{scenario.Name} {strat.Name}");
            Assert.That(SettingsGrid.Seats, Is.EqualTo(zone.SeatOrder), $"{scenario.Name} {strat.Name}");
        }
        Assert.That(zones, Has.Count.EqualTo(ScenarioCatalog.Create().Zones.Count(zone => zone is not TopZone)));
    }

    // Picking another strat rewords the seats: what each seat was given stays with it.
    [Test]
    public void AnotherTopStratKeepsEverySeatsSettings()
    {
        PerRole.ForceSeats = true;
        var overrides = new Overrides { Bait = PartyRole.CasterDps };
        overrides.Number[PartyRole.PhysRangedDps] = 2;
        overrides.Number[PartyRole.CasterDps] = 1;
        var scenario = ScenarioCatalog.Create().Scenarios.OfType<TopP4BlueScreenScenario>().Single();
        SettingsGrid.Zone = scenario.Phase.Zone;
        string[] Shown(string region)
        {
            SettingsGrid.NamingStrat = scenario.AiStrats.Single(strat => strat.Group == region);
            return [.. ScenarioSettingsSummary.Describe(overrides), SettingsConflicts.Seats([PartyRole.PhysRangedDps, PartyRole.CasterDps, PartyRole.MainTank])];
        }

        Assert.That(Shown("NA"), Is.EqualTo(new[] { "Bait: R1", "Number: R1 1, R2 2", "MT, R1, R2" }));
        Assert.That(Shown("EU"), Is.EqualTo(new[] { "Bait: R2", "Number: R1 2, R2 1", "MT, R1, R2" }));
        Assert.That(Shown("JP"), Is.EqualTo(new[] { "Bait: R2", "Number: R1 2, R2 1", "MT, R1, R2" }));
        foreach (var region in new[] { "NA", "EU", "JP" })
        {
            Shown(region);
            foreach (var role in PerRole.All)
                Assert.That(SettingsGrid.Seats[SettingsGrid.SeatIndex(role)], Is.EqualTo(role), $"{role} picked, {region} strat");
        }
    }

    // Or, for a four-player duty, a tank, a healer, a melee and a ranged seat.
    [Test]
    public void EveryZoneNamesEachSeatOnce()
    {
        PartyRole[][] lightPartyKinds =
        [
            [PartyRole.MainTank, PartyRole.OffTank], [PartyRole.RegenHealer, PartyRole.ShieldHealer],
            [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB], [PartyRole.PhysRangedDps, PartyRole.CasterDps],
        ];
        foreach (var zone in ScenarioCatalog.Create().Zones)
        {
            if (zone.SeatOrder.Count == 4)
                Assert.That(lightPartyKinds.Select(kind => zone.SeatOrder.Count(kind.Contains)), Is.All.EqualTo(1), zone.Name);
            else
                Assert.That(zone.SeatOrder, Is.EquivalentTo(Enum.GetValues<PartyRole>()), zone.Name);
        }
    }

    [Test]
    public void ALightPartyNamesItsSeatsTankHealerAndTwoDps()
    {
        SettingsGrid.Zone = LightPartyZone;
        Assert.That(SettingsGrid.Seats.Select(SettingsGrid.RoleLabel), Is.EqualTo(new[] { "T", "H", "D1", "D2" }));
        Assert.That(Labels(), Is.EqualTo("T T H H D1 D1 D2 D2"));
    }

    private static readonly FakeZone LightPartyZone = new()
    {
        SeatOrder = [PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps],
    };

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

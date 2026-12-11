using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A 3y tower in a seated party's zone, away from the spawn ring, showing 8 empty and 16 occupied;
// one bot walks onto it.
public class SimTowerTests
{
    private const uint TowerSolo = 2013245;
    private const uint StateUnk = 0x800503FE;
    private const ushort Looper = 3456;
    private const PartyRole Bot = PartyRole.OffTank;
    private static readonly ushort[] States = [8, 16];
    private static readonly Vector3 Spot = new(10f, 0f, 10f);

    [Test]
    public void AnyoneInsideLightsATowerWithoutAFilter()
    {
        using var party = new SeatedParty();
        Spawn(party, occupant: null);
        party[Bot].SetPosition(Spot);
        party.RunFor(0.2f);

        Assert.That(StatesShown(party), Is.EqualTo(new[] { "0x10,0x800503FE" }));
    }

    [Test]
    public void OnlyThoseTheFilterAcceptsLightIt()
    {
        using var party = new SeatedParty();
        Spawn(party, occupant: member => member.HasStatus(Looper));
        party[Bot].SetPosition(Spot);
        party.RunFor(0.2f);
        Assert.That(StatesShown(party), Is.Empty, "inside, but not one the filter counts");

        party[Bot].AddStatus(Looper, 30f);
        party.RunFor(0.2f);
        party[Bot].RemoveStatus(Looper);
        party.RunFor(0.2f);
        Assert.That(StatesShown(party), Is.EqualTo(new[] { "0x10,0x800503FE", "0x8,0x800503FE" }));
    }

    private static void Spawn(SeatedParty party, Func<SimCharacter, bool>? occupant)
        => Assert.That(party.World.SpawnTower(new EventObjectSpawnConfig { EObjId = TowerSolo, Placement = new Placement(Spot, 0f) },
            States, StateUnk, 3f, occupant), Is.Not.Null);

    private static List<string> StatesShown(SeatedParty party)
        => party.Fake.Timeline.Rows
            .Where(r => r["kind"] == "ac" && r["id"] == "0x199" && r["actor_name"] == $"EObj{TowerSolo}")
            .Select(r => r["p"]).ToList();
}

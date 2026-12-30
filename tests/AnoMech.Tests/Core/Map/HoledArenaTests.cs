using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;

namespace AnoMech.Tests;

// A 20y floor with an 8y hole in the middle and one at the north wall.
public class HoledArenaTests
{
    private static readonly HoledArena Floor = new(20f, [Vector3.Zero, new Vector3(0f, 0f, -13.5f)], 8f);

    [TestCase(0f, 0f, true)]
    [TestCase(7.9f, 0f, true)]
    [TestCase(8.1f, 0f, false)]
    [TestCase(0f, -13.5f, true)]
    [TestCase(0f, 13.5f, false)]
    [TestCase(0f, 20.1f, true)]
    [TestCase(9.5f, -9.5f, false)]
    public void OverAHoleOrPastTheWallIsOutside(float x, float z, bool outside)
        => Assert.That(Floor.IsOutside(new Vector3(x, 0f, z)), Is.EqualTo(outside));

    [Test]
    public void AHoleTakesWhoeverStandsOnItAndNobodyElse()
    {
        using var party = new SeatedParty();
        foreach (var role in Enum.GetValues<PartyRole>()) party[role].SetPosition(new Vector3(10f, 0f, 10f));
        party[PartyRole.OffTank].SetPosition(new Vector3(0f, 0f, 1f));
        party.World.EnforceArenaBoundary(Floor);
        party.RunFor(0.5f);
        Assert.That(party.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (PartyRole.OffTank, (uint?)NegativeRun.TheEnvironment) }));
        Assert.That(party.World.ArenaRingRadius, Is.EqualTo(20f));
    }
}

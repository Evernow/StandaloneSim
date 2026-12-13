using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;

namespace AnoMech.Tests;

// A 10y arena ring around a seated party, a death wall standing or lowered, the player in the
// middle, and a bot put outside it.
public class SimArenaBoundaryTests
{
    private const float Radius = 10f;
    private const PartyRole Bot = PartyRole.OffTank;
    private static readonly Vector3 Outside = new(0f, 0f, Radius + 2f);

    [Test]
    public void TheWallKillsWhoeverIsOutsideIt()
    {
        using var party = WalledIn();
        party[Bot].SetPosition(Outside);
        party.Frame();
        Assert.That(party.Deaths.Select(d => (d.Role, d.ActionId)), Is.EqualTo(new[] { (Bot, (uint?)NegativeRun.TheEnvironment) }));
    }

    [Test]
    public void ALoweredWallKillsNoOneButStillTellsOutsideFromIn()
    {
        using var party = WalledIn();
        party.World.LowerArenaBoundary();
        party[Bot].SetPosition(Outside);
        party.RunFor(1f);
        Assert.That(party.Deaths, Is.Empty);
        Assert.That(party.World.IsOutsideArena(Outside), Is.True);
        Assert.That(party.World.IsOutsideArena(Vector3.Zero), Is.False);
    }

    [Test]
    public void TheRingsRadiusReadsBackFencingOrLowered()
    {
        using var party = new SeatedParty();
        Assert.That(party.World.ArenaRingRadius, Is.Null);
        party.World.EnforceArenaBoundary(new CircleArena(Radius));
        Assert.That(party.World.ArenaRingRadius, Is.EqualTo(Radius));
        party.World.LowerArenaBoundary();
        Assert.That(party.World.ArenaRingRadius, Is.EqualTo(Radius));
    }

    private static SeatedParty WalledIn()
    {
        var party = new SeatedParty();
        party[SeatedParty.PlayerRole].SetPosition(Vector3.Zero);
        party.World.EnforceArenaBoundary(new CircleArena(Radius));
        party.Frame();
        return party;
    }
}

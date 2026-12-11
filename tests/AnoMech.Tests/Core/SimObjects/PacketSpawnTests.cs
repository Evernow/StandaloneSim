using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// An enemy spawned in a seated party's zone, whose actor the engine creates a few frames after the
// spawn packet, as in game; a status put on it at once goes out in a status list while the actor
// is still on its way.
public class PacketSpawnTests
{
    private const uint OmegaHelper = 9020;
    private const ushort Medicated = 49;
    private const int ArrivalFrames = 5;

    [Test]
    public void AStatusAddedBeforeTheActorArrivesShowsOnceItHas()
    {
        using var party = new SeatedParty();
        party.Fake.BattleCharas.PacketSpawnFrames = (ArrivalFrames, ArrivalFrames);
        var enemy = party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper))
                    ?? throw new InvalidOperationException("The enemy didn't spawn.");
        enemy.AddStatus(Medicated, 30f);
        party.Frame();
        Assume.That(enemy.PacketSpawnPending, Is.True);

        party.RunFor(0.2f);
        Assert.That(enemy.PacketSpawnPending, Is.False);
        Assert.That(enemy.ShowsStatus(Medicated), Is.True);
    }
}

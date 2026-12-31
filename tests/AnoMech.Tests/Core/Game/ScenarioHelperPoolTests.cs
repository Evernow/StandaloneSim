using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A pool of four of TOP's 9020 helpers in a seated party's zone, each handed out at a spot of its own.
public class ScenarioHelperPoolTests
{
    private const uint OmegaHelper = 9020;
    private const uint BeetleNameId = 7695;
    private const uint AnyAction = 32373;
    private const int Count = 4;

    // Longer than SimNpc waits for a packet actor to arrive.
    private const int DroppedFrames = 130;

    [Test]
    public void ItsHelpersAreSpawnedAtOnceAsInvisibleHelpers()
    {
        using var party = new SeatedParty();
        var pool = new ScenarioHelperPool(party.World, OmegaHelper, BeetleNameId, Count);

        var helpers = party.World.Children.OfType<SimEnemy>().ToList();
        Assert.That(pool.Count, Is.EqualTo(Count));
        Assert.That(helpers, Has.Count.EqualTo(Count));
        Assert.That(helpers.Select(h => h.SpawnConfig), Is.All.EqualTo(new EnemySpawnConfig(OmegaHelper, BeetleNameId, Level: 1,
            Targetable: false, EnemyList: EnemyListMode.Never, Visibility: SpawnVisibility.InvisibleHelper)));
    }

    [Test]
    public void NextTakesEachInTurnAtItsSpot()
    {
        using var party = new SeatedParty();
        var pool = new ScenarioHelperPool(party.World, OmegaHelper, BeetleNameId, Count);

        var taken = new List<(SimEnemy? Helper, Placement? At)>();
        for (var i = 0; i <= Count; i++)
        {
            var helper = pool.Next(Spot(i));
            taken.Add((helper, helper?.Placement()));
        }
        Assert.That(taken.Take(Count).Select(t => t.Helper).Distinct().Count(), Is.EqualTo(Count));
        Assert.That(taken[Count].Helper, Is.SameAs(taken[0].Helper));
        Assert.That(taken.Select(t => t.At), Is.EqualTo(Enumerable.Range(0, Count + 1).Select(i => (Placement?)Spot(i))));
    }

    [Test]
    public void NextPassesOverOneStillPlayingItsAction()
    {
        using var party = new SeatedParty();
        var pool = new ScenarioHelperPool(party.World, OmegaHelper, BeetleNameId, Count);
        var busy = pool.Next(Spot(0))!;
        busy.PlayAction(AnyAction, animationLock: 2f);
        for (var i = 1; i < Count; i++) pool.Next(Spot(i));

        Assert.That(pool.Next(Spot(Count)), Is.Not.SameAs(busy));
        party.RunFor(2.5f);
        var taken = new List<SimEnemy?>();
        for (var i = 1; i < Count; i++) taken.Add(pool.Next(Spot(i)));
        Assert.That(taken[^1], Is.SameAs(busy), "its turn again once the action is over");
    }

    [Test]
    public void OneStillArrivingIsNotHandedOut()
    {
        using var party = new SeatedParty();
        party.Fake.BattleCharas.PacketSpawnFrames = (5, 5);
        var pool = new ScenarioHelperPool(party.World, OmegaHelper, BeetleNameId, Count);

        Assert.That(pool.Next(Spot(0)), Is.Null);
        Assert.That(party.Log.Warnings.Any(w => w.Contains("[HelperPool]")), Is.True);
        party.RunFor(0.2f);
        Assert.That(pool.Next(Spot(0)), Is.Not.Null);
    }

    [Test]
    public void OneTheEngineDroppedIsSpawnedAgainAtItsSpot()
    {
        using var party = new SeatedParty();
        party.Fake.BattleCharas.PacketSpawnFrames = (DroppedFrames, DroppedFrames);
        var pool = new ScenarioHelperPool(party.World, OmegaHelper, BeetleNameId, Count);
        var dropped = party.World.Children.OfType<SimEnemy>().ToList();
        for (var frame = 0; frame < DroppedFrames - 5; frame++) party.Frame();
        Assert.That(dropped.Select(h => h.PacketSpawnFailed), Is.All.True);

        party.Fake.BattleCharas.PacketSpawnFrames = (0, 0);
        var respawned = pool.At(2, Spot(2));
        Assert.That(respawned, Is.Not.Null);
        Assert.That(dropped, Has.No.Member(respawned));
        Assert.That(respawned!.Placement(), Is.EqualTo(Spot(2)));
    }

    [Test]
    public void OneThatWentAwayIsSpawnedAgainAtItsLastSpot()
    {
        using var party = new SeatedParty();
        var pool = new ScenarioHelperPool(party.World, OmegaHelper, BeetleNameId, Count);
        var gone = pool.At(1, Spot(1))!;
        gone.Despawn();
        party.Frame();

        var respawned = pool.At(1);
        Assert.That(respawned, Is.Not.Null.And.Not.SameAs(gone));
        Assert.That(respawned!.Placement(), Is.EqualTo(Spot(1)));
    }

    private static Placement Spot(int i) => new(new Vector3(i * 2f, 0f, -i), i * 0.5f);
}

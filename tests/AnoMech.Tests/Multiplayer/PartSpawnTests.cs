using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Fru.P4DarklitDragonsong;
using BNpcBaseId = AnoMech.Scenarios.Fru.FruConstants.BNpcBaseId;

namespace AnoMech.Tests;

// Retail spawns FRU's Great Wyrm as a part of the Usurper of Frost (SubKind 1, ObjectType = the
// Usurper). Its model has no body: as a combatant of its own, the client drew a bare human in the
// middle of the arena. Every client gets it as a part of its own copy of the Usurper.
public class PartSpawnTests
{
    private const byte RetailCharacterDataFlags = 0;

    [Test]
    public void TheGreatWyrmIsAPartOfTheUsurperOnEveryClient()
    {
        var seen = new (byte SubKind, uint Whole, uint Usurper)?[2];
        Action<TestClient> Look(int index) => client =>
        {
            var fake = client.Fake.BattleCharas;
            var actors = fake.LiveEntityIds.Select(fake.Find).OfType<FakeCharacter>().ToList();
            if (actors.FirstOrDefault(a => a.BaseId == BNpcBaseId.GreatWyrm) is { } wyrm
                && actors.FirstOrDefault(a => a.BaseId == BNpcBaseId.UsurperP4) is { } usurper)
                seen[index] = (wyrm.SubKind, wyrm.ObjectType, usurper.EntityId);
        };
        var run = MultiplayerRun.Play(typeof(FruP4DarklitDragonsongScenario), 0, 1, new PlayerSeat(PartyRole.MainTank),
            [new PlayerSeat(PartyRole.CasterDps)], immortal: true, timeout: 6, inputs: [(4, 0, Look(0)), (4, 1, Look(1))]);
        Assert.That(run.Failure, Is.Null.Or.Contains("the fight to end"));
        Assert.Multiple(() =>
        {
            foreach (var (client, index) in new[] { ("host", 0), ("peer", 1) })
            {
                Assert.That(seen[index], Is.Not.Null, $"the {client} never had both the Great Wyrm and the Usurper");
                if (seen[index] is not { } s) continue;
                Assert.That(s.SubKind, Is.EqualTo(1), $"the {client}'s Great Wyrm is not a part");
                Assert.That(s.Whole, Is.EqualTo(s.Usurper), $"the {client}'s Great Wyrm is not the Usurper's part");
                var given = (index == 0 ? run.Host : run.Peers[0]).Fake.Timeline.Given.Select(g => g.Data).OfType<SpawnData>()
                    .Select(d => d.Config).OfType<EnemySpawnConfig>().Where(c => c.BNpcBaseId == BNpcBaseId.GreatWyrm)
                    .Select(c => c.Part?.CharacterDataFlags).FirstOrDefault();
                Assert.That(given, Is.EqualTo(RetailCharacterDataFlags), $"the {client}'s Great Wyrm spawn");
            }
        });
    }
}

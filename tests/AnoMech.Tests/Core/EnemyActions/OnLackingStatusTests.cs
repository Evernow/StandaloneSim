using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;

namespace AnoMech.Tests;

// A raidwide from a helper whose lethal part spares whoever carries a status, as a Hello World rot
// burst spares its holder while they carry that colour's tower debuff.
public class OnLackingStatusTests
{
    private const uint Raidwide = 31587;
    private const ushort Spares = 3528;
    private const uint OmegaHelper = 9020;
    private const PartyRole Carrier = PartyRole.OffTank;

    [Test]
    public void OnlyThoseWithoutTheStatusTakeTheEffect()
    {
        using var party = new SeatedParty();
        party[Carrier].AddStatus(Spares, 30f);
        var helper = party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper))
                     ?? throw new InvalidOperationException("The helper didn't spawn.");
        helper.Cast(new EnemyAction(Raidwide)
        {
            Effects = [OnLackingStatus(Spares, Damage(Severity.Lethal))],
            Timing = new() { DamageDelay = 0.5f },
        });
        party.RunFor(1f);
        Assert.That(party.Deaths.Select(d => d.Role), Is.EquivalentTo(PerRole.All.Where(r => r != Carrier)));
    }
}

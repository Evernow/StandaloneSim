using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;

namespace AnoMech.Tests;

// A helper's 3y circle over two bots of a seated party, standing on its centre away from the rest;
// one of them holds a status.
public class EnemyActionEffectTests
{
    private const ushort Looper = 3456;
    private const uint StorageViolation = 31492;
    private const uint OmegaHelper = 9020;
    private const PartyRole Holder = PartyRole.OffTank;
    private const PartyRole Other = PartyRole.RegenHealer;
    private static readonly Vector3 Centre = new(10f, 0f, 10f);

    [Test]
    public void OnLackingStatusSparesWhoeverHoldsIt()
    {
        using var party = TwoInTheCircle();
        Helper(party).Cast(Hit(OnLackingStatus(Looper, Damage(Severity.Lethal))));
        party.RunFor(1f);

        Assert.That(party.Deaths.Select(d => d.Role), Is.EqualTo(new[] { Other }));
    }

    [Test]
    public void ADodgeIsListedAsAMissAndHarmsNoOne()
    {
        using var party = TwoInTheCircle();
        Helper(party).Cast(Hit(OnLackingStatus(Looper, Dodge()), OnHavingStatus(Looper, Damage())));
        party.RunFor(1f);

        var effect = party.Fake.Timeline.Given.Select(g => g.Data).OfType<ActionEffectData>().Single(e => e.ActionId == StorageViolation);
        var missed = effect.Targets!.Single(t => t.Id == party[Other].GameObjectId);
        Assert.That(missed.Effects!.Select(e => e.Type), Does.Contain(ActionEffectEntry.Dodge().Type));
        Assert.That(missed.Effects!.Select(e => e.Type), Does.Not.Contain(ActionEffectEntry.Damage(0, 0, 0).Type));
        Assert.That(party.Deaths, Is.Empty);
    }

    private static SeatedParty TwoInTheCircle()
    {
        var party = new SeatedParty();
        party[Holder].SetPosition(Centre);
        party[Other].SetPosition(Centre + new Vector3(1f, 0f, 0f));
        party[Holder].AddStatus(Looper, 30f);
        party.Frame();
        return party;
    }

    private static SimEnemy Helper(SeatedParty party)
        => party.World.SpawnEnemy(new EnemySpawnConfig(OmegaHelper, Visibility: SpawnVisibility.InvisibleHelper, Placement: new Placement(Centre, 0f)))
           ?? throw new InvalidOperationException("The helper didn't spawn.");

    private static EnemyAction Hit(params IEnemyActionEffect[] effects) => new(StorageViolation)
    {
        Timing = new() { ImpactDelay = 0.5f },
        Effects = effects,
    };
}

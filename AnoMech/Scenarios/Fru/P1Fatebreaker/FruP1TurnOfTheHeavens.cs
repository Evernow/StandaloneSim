using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// A lightning line west to east and a fire line north to south, eight orbs that burst wide on one side and small on
// the other, and Bound of Faith: two players tethered and then charged, each a stack for four.
internal static class FruP1TurnOfTheHeavens
{
    private const float OrbRadius = 15f;
    private const float FetteredAt = 68.08f, ChargedAt = 70.13f, StacksAt = 71.47f;
    private static readonly Direction[] WestHalf = [Direction.SW, Direction.W, Direction.NW, Direction.N];

    public static void Schedule(FruP1Script script)
    {
        var (world, rolls, objects) = (script.World, script.State.Rolls, script.Objects);

        script.At(48.3f, () => FruP1FatebreakerObjects.Appear(world, objects.TurnImage, new Placement(new Vector3(0f, 0f, -7.5f), 0f)));
        script.At(48.3f, () => FruP1FatebreakerObjects.Appear(world, objects.LightningImage, FruP1FatebreakerObjects.AtTheEdge(Direction.W)));
        script.At(49.44f, () => objects.TurnImage?.Cast(rolls.TurnOfTheHeavens.TurnOfTheHeavens, animationLock: 2.44f));
        script.At(56.41f, () => objects.TurnImage?.VoiceLine(VoiceLineId.TurnOfTheHeavens));
        script.At(49.44f, () => CutAcross(objects.LightningImage, Actions.BurntStrikeLightning, Actions.Burnout));
        script.At(54.31f, () => FruP1FatebreakerObjects.Appear(world, objects.FireImage, FruP1FatebreakerObjects.AtTheEdge(Direction.N)));
        script.At(55.46f, () => CutAcross(objects.FireImage, Actions.BurntStrikeFire, Actions.Blastburn));
        script.At(58.86f, () => FruP1FatebreakerObjects.Vanish(world, objects.TurnImage));
        script.At(61.5f, () => FruP1FatebreakerObjects.Vanish(world, objects.LightningImage));
        script.At(67.54f, () => FruP1FatebreakerObjects.Vanish(world, objects.FireImage));

        var orbs = new List<(SimEnemy? Orb, bool Small)>();
        script.At(56.38f, () =>
        {
            foreach (var from in Direction.All)
            {
                var small = WestHalf.Contains(from) == (rolls.SmallOrbs == Direction.W);
                orbs.Add((SpawnOrb(world, from, fire: small != (rolls.TurnOfTheHeavens == FatebreakerElement.Fire)), small));
            }
        });
        script.At(57.5f, () => orbs.ForEach(o => o.Orb?.SetVisibleInEnemyList(true)));
        script.At(59.54f, () => orbs.ForEach(o => o.Orb?.Cast(o.Small ? Actions.BrightfireSmall : Actions.BrightfireLarge)));
        script.At(69.5f, () => orbs.ForEach(o => o.Orb?.FadeOut()));

        BoundOfFaith(script);
    }

    // The slash, and what follows along the same line once it's gone off.
    private static void CutAcross(SimEnemy? image, Core.EnemyActions.EnemyAction slash, Core.EnemyActions.EnemyAction followUp)
    {
        if (image is null) return;
        var from = image.Placement().MoveForward(-Actions.FatebreakerLineStartsBehind).Position;
        image.Cast(slash, from);
        image.CastFromHelper(followUp, from, image.Placement());
    }

    private static SimEnemy? SpawnOrb(SimWorld world, Direction from, bool fire) => world.SpawnEnemy(new EnemySpawnConfig(
        fire ? BNpcBaseId.HaloOfFlame : BNpcBaseId.HaloOfLevin, fire ? BNpcNameId.HaloOfFlame : BNpcNameId.HaloOfLevin, Level,
        EnemyList: EnemyListMode.Manual, Placement: from.Apply(new Placement(new Vector3(0f, 0f, -OrbRadius), 0f)),
        LayoutId: fire ? LayoutId.HaloOfFlame : LayoutId.HaloOfLevin));

    private static void BoundOfFaith(FruP1Script script)
    {
        var (world, rolls) = (script.World, script.State.Rolls);
        var from = new[] { Direction.SW, Direction.SE };
        for (var i = 0; i < 2; i++)
        {
            var (index, corner) = (i, from[i]);
            var image = () => script.Objects.FaithImages.ElementAtOrDefault(index);
            var faith = new FruP1Faith(world, image, rolls.BoundOfFaithTarget(i));
            script.At(56.34f, () => FruP1FatebreakerObjects.Appear(world, image(), FruP1FatebreakerObjects.AtTheEdge(corner)));
            script.At(57.42f, () =>
            {
                faith.Tether(TetherId.FaithFire);
                faith.Target?.AddStatus(StatusId.FatedBurnMark, 15f);
            });
            script.At(57.47f, () => image()?.Cast(ActionId.BoundOfFaith));
            script.At(FetteredAt, faith.Fetter);
            script.At(ChargedAt, () => faith.Charge(Actions.BoundOfFaithCharge));
            script.At(StacksAt, () =>
            {
                if (faith.Target is { } target) image()?.CastFromHelper(Actions.BoundOfFaithSinsmoke, target);
            });
            script.At(ChargedAt + FruP1Faith.ImageLeavesAfter, () => FruP1FatebreakerObjects.Vanish(world, image()));
        }
    }
}

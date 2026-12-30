using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Eight images round the edge, three of which raise an arm and cut across the arena once they're out of sight. Only
// the ones close by show.
internal static class FruP1UtopianSky
{
    private const float WeatherFade = 3f;
    private const byte ArmRaised = 4;

    public static void Schedule(FruP1Script script)
    {
        var (world, rolls, objects) = (script.World, script.State.Rolls, script.Objects);
        var swinging = rolls.SwingingImages.Select(d => d.Index()).ToList();

        script.At(23.52f, () => objects.Talk(world, 1));
        script.At(23.6f, script.BossFacesNorth);
        script.At(23.65f, () => script.Boss?.Cast(rolls.UtopianSky.Cast, animationLock: 3.1f));
        script.At(27.6f, () => world.Map.SetWeather(WeatherId.UtopianSky, WeatherFade));
        script.At(27.65f, () => script.Boss?.SetTargetable(false));

        script.At(30.6f, () =>
        {
            foreach (var image in objects.SkyImages) image?.AddStatus(StatusId.Concealed, statusParam: 1);
        });
        script.At(30.69f, () => Each(i => objects.SkyImages[i]?.PlayActionTimeline(TimelineId.FatebreakerShow)));
        script.At(30.69f, () => Each(i => objects.SkyCasters[i]?.SetVisibleInEnemyList(true)));
        script.At(32.76f, () => swinging.ForEach(i => objects.SkyImages[i]?.SetModelState(ArmRaised)));
        script.At(32.88f, () => swinging.ForEach(i => objects.SkyCasters[i]?.Cast(ActionId.BlastingZoneCast, animationLock: 3.1f)));
        script.At(35.85f, () => Each(i => objects.SkyImages[i]?.PlayActionTimeline(swinging.Contains(i) ? TimelineId.FatebreakerFadeArmRaised : TimelineId.FatebreakerFadeArmDown)));
        script.At(35.85f, () => Each(i => objects.SkyCasters[i]?.SetVisibleInEnemyList(swinging.Contains(i))));
        script.At(41.78f, () => swinging.ForEach(i => objects.SkyImages[i]?.RemoveStatus(StatusId.Concealed)));
        script.At(41.94f, () => swinging.ForEach(i => objects.SkyImages[i]?.Cast(Actions.BlastingZone)));
        script.At(42.62f, () => swinging.ForEach(i => objects.SkyImages[i]?.SetModelState(0)));

        var centre = new Placement(Vector3.Zero, MathF.PI);
        var stacks = rolls.UtopianSky == UtopianSkyKind.Stacks;
        script.At(stacks ? 42.76f : 42.73f, () =>
        {
            foreach (var (role, member) in world.Party.FilledSlots())
                if (member.IsAlive() && (!stacks || rolls.SinboundFires.Contains(role)))
                    script.Boss?.CastFromHelper(stacks ? Actions.SinboundFire : Actions.SinboundThunder, member, centre);
        });
        script.At(44.26f, () => world.Map.SetWeather(WeatherId.Fatebreaker, WeatherFade));
        script.At(44.27f, () => swinging.ForEach(i => FruP1FatebreakerObjects.Vanish(world, objects.SkyImages[i])));
        script.At(45.4f, () => swinging.ForEach(i => objects.SkyCasters[i]?.SetVisibleInEnemyList(false)));
        return;

        void Each(Action<int> action)
        {
            for (var i = 0; i < Direction.All.Count; i++) action(i);
        }
    }
}

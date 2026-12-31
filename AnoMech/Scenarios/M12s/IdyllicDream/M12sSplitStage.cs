using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public enum Meteor { Wind, Dark, Earth, Fire }

// The stage without its middle: a platform on either side, with the four meteors' towers on each.
internal static class M12sSplitStage
{
    public const float PlatformsAt = 14f, PlatformRadius = 10f, TowerRadius = 3f;

    public static readonly PiecesArena Platforms = new([(West, new CircleArena(PlatformRadius)), (East, new CircleArena(PlatformRadius))]);

    public static Vector3 West => new(-PlatformsAt, 0f, 0f);
    public static Vector3 East => new(PlatformsAt, 0f, 0f);

    private const byte BossOnBothParam = 9;
    // Down for good, wherever they went over.
    private const float BodyIsBackAfter = 2.6f;
    private const float Outer = 18.24f, Inner = 9.76f, Row = 4.24f;

    // In the order of their map effects.
    public static readonly IReadOnlyList<Vector3> Towers =
        new[] { Outer, Inner, -Inner, -Outer }.SelectMany(x => new[] { new Vector3(x, 0f, -Row), new Vector3(x, 0f, Row) }).ToList();

    // Wind or earth in the north, dark or fire in the south; dark below earth, fire below wind.
    public static Meteor MeteorAt(int tower, bool darkIsOutsideWest)
    {
        var at = Towers[tower];
        var isOuter = System.MathF.Abs(at.X) > PlatformsAt;
        var hasDark = isOuter == (at.X < 0f) == darkIsOutsideWest;
        return at.Z < 0f ? hasDark ? Meteor.Earth : Meteor.Wind : hasDark ? Meteor.Dark : Meteor.Fire;
    }

    public static void Splits(M12sScript script, bool again)
    {
        if (again) M12sDream.Vision(script.World, MapEffect.VisionShows);
        script.World.Map.AddEffect(MapEffect.StageMiddleHide, MapEffect.StageMiddle);
        script.World.Map.AddEffect(again ? MapEffect.StageSplitsAgain : MapEffect.StageSplits, MapEffect.StageSplit);
        script.World.Map.DirectorUpdate(DirectorId.Floor, DirectorId.SplitStage);
        script.World.EnforceArenaBoundary(Platforms, "Fell off the platform", script.Objects.Dream.InTheAir.Contains, fell: who => ComesBackDead(script, who));
        // His hitbox grows to reach both.
        script.Boss?.AddStatus(StatusId.DirectionalDisregard);
        script.Boss?.AddStatus(StatusId.OnBothPlatforms, statusParam: BossOnBothParam);
    }

    private static void ComesBackDead(M12sScript script, SimCharacter who) => script.World.Events.Add(BodyIsBackAfter, () =>
    {
        if (!who.IsAlive()) who.TeleportTo(new Placement(East, who.Rotation));
    });

    public static void IsWholeAgain(M12sScript script)
    {
        M12sDream.Vision(script.World, MapEffect.VisionCleared);
        script.World.Map.AddEffect(MapEffect.StageMiddleShow, MapEffect.StageMiddle);
        script.World.Map.AddEffect(MapEffect.StageWhole, MapEffect.StageSplit);
        script.World.Map.DirectorUpdate(DirectorId.Floor, DirectorId.Stage);
        script.World.EnforceArenaBoundary(M12sFloors.Stage);
        script.Boss?.RemoveStatus(StatusId.DirectionalDisregard);
        script.Boss?.RemoveStatus(StatusId.OnBothPlatforms);
    }

    public static void Rings(SimWorld world, uint look)
    {
        for (var tower = 0; tower < Towers.Count; tower++) world.Map.AddEffect(look, (byte)(MapEffect.FirstTower + tower));
    }

    // Lit while somebody stands in them, whether or not anything is about to come down there.
    public static void RingsLightUp(M12sScript script, float from, float to)
    {
        var rings = Towers.Select((at, tower) => new MapEffectTower(script.World.Map, (byte)(MapEffect.FirstTower + tower), at, TowerRadius, [MapEffect.TowerSoaked], MapEffect.TowerEmpty)).ToList();
        script.While(from, to, _ => rings.ForEach(ring => ring.Tick(script.World.Party)));
    }

    public static void SpawnMeteors(M12sScript script)
    {
        for (var tower = 0; tower < Towers.Count; tower++)
            if (script.World.SpawnEventObject(new EventObjectSpawnConfig
                {
                    EObjId = MeteorAt(tower, script.Rolls.DarkIsOutsideWest) switch
                    {
                        Meteor.Wind => EObjId.WindMeteor,
                        Meteor.Dark => EObjId.DarkMeteor,
                        Meteor.Earth => EObjId.EarthMeteor,
                        _ => EObjId.FireMeteor,
                    },
                    Placement = new(Towers[tower], 0f),
                    LayoutId = LayoutId.Meteors[tower],
                    EventId = DirectorEventId,
                    TargetableStatus = 5,
                    Arg2 = (uint)(0x45 + tower) << 16 | 3,
                    TimelineState = 4,
                }) is { } meteor) script.Objects.Dream.Meteors.Add(meteor);
    }

    public static void MeteorsPlay(M12sScript script, uint state, uint timeline) => script.Objects.Dream.Meteors.ForEach(meteor => meteor.PlayBeat(state, timeline));
}

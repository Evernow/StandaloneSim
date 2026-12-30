using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FatebreakerObjects
{
    private const uint BattleTalkUpdate = 0x80000027;
    private const float ShowsAfter = 0.09f, ListedAfter = 0.9f, UnlistedAfter = 1f;
    private const float EdgeRadius = 20f;

    public SimEnemy? Fatebreaker { get; set; }

    // Utopian Sky's, round the edge clockwise from the north, each with the one at the centre that casts for it.
    public IReadOnlyList<SimEnemy?> SkyImages { get; private set; } = [];
    public IReadOnlyList<SimEnemy?> SkyCasters { get; private set; } = [];
    public SimEnemy? CyclonicBreakImage { get; private set; }
    public SimEnemy? TurnImage { get; private set; }
    public SimEnemy? LightningImage { get; private set; }
    public SimEnemy? FireImage { get; private set; }
    // The three that tether players: two in Bound of Faith, which come back with a third in Fall of Faith.
    public IReadOnlyList<SimEnemy?> FaithImages { get; private set; } = [];

    public static Placement AtTheEdge(Direction from) => from.Apply(new Placement(new Vector3(0f, 0f, -EdgeRadius), 0f));

    public void SpawnImages(SimWorld world, bool fromThePull)
    {
        FaithImages = Enumerable.Range(0, 3).Select(_ => SpawnImage(world)).ToList();
        if (!fromThePull) return;
        SkyImages = Direction.All.Select(from => SpawnImage(world, AtTheEdge(from))).ToList();
        SkyCasters = Direction.All.Select(_ => world.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId.UtopianSkyCaster, BNpcNameId.FatebreakersImage, Level,
            EnemyList: EnemyListMode.Manual, Visibility: SpawnVisibility.HiddenUntilShown, LayoutId: LayoutId.UtopianSkyCaster))).ToList();
        CyclonicBreakImage = SpawnImage(world);
        TurnImage = SpawnImage(world);
        LightningImage = SpawnImage(world);
        FireImage = SpawnImage(world);
    }

    private static SimEnemy? SpawnImage(SimWorld world, Placement at = default) => world.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId.FatebreakersImage, BNpcNameId.FatebreakersImage, Level,
        EnemyList: EnemyListMode.Manual, Visibility: SpawnVisibility.HiddenUntilShown, Placement: at, LayoutId: LayoutId.FatebreakersImage));

    public static void Appear(SimWorld world, SimEnemy? image, Placement at)
    {
        image?.SetPosition(at);
        world.Events.Add(ShowsAfter, () => image?.PlayActionTimeline(TimelineId.FatebreakerShow));
        world.Events.Add(ListedAfter, () => image?.SetVisibleInEnemyList(true));
    }

    public static void Vanish(SimWorld world, SimEnemy? image)
    {
        image?.PlayActionTimeline(TimelineId.FatebreakerHide);
        world.Events.Add(UnlistedAfter, () => image?.SetVisibleInEnemyList(false));
    }

    public void Talk(SimWorld world, uint line)
    {
        if (Fatebreaker is { } boss) world.Map.DirectorUpdate(BattleTalkUpdate, line, 0x2U, FatebreakerBattleTalk, boss.EntityId);
    }
}

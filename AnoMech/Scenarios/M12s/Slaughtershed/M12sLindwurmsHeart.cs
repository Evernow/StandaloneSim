using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// What is left of Lindwurm once he is beaten, and with it the end of the first phase.
internal static class M12sLindwurmsHeart
{
    private const float Over = M12sSlaughtershed.Overkill;
    private static readonly Placement UnderHim = new(new Vector3(0f, 0f, -15f), 0f);

    public static void Schedule(M12sScript script)
    {
        SimEnemy? heart = null;
        script.At(Over + 0.2f, () => heart = Spawn(script.World));
        script.At(Over + 15.8f, () =>
        {
            if (M12sSlaughtershed.IsBeaten(script)) heart?.PlayActionTimeline(TimelineId.CloneAppears);
        });
        script.At(M12sSlaughtershed.IsOver + 0.5f, () =>
        {
            if (M12sSlaughtershed.IsBeaten(script)) script.World.Announce("Phase 1 is finished. Phase 2 is a scenario of its own: P2 Lindwurm II.");
        });
    }

    private static SimEnemy? Spawn(SimWorld world) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.Heart,
        NameId: BNpcNameId.Lindwurm,
        Level: 1,
        Targetable: false,
        EnemyList: EnemyListMode.Never,
        Visibility: SpawnVisibility.HiddenUntilShown,
        Engaged: false,
        Placement: UnderHim,
        LayoutId: LayoutId.Heart,
        // The heads' model as a ball of light.
        ModelState: 6));
}

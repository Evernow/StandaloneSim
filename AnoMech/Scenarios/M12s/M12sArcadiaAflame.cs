using AnoMech.Core.EnemyActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Lindwurm II's raidwide, first thing and again after Netherworld.
internal static class M12sArcadiaAflame
{
    public static readonly EnemyAction Action = new(ActionId.ArcadiaAflame)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.3f + 1.79f },
    };

    public static void Schedule(M12sScript script)
    {
        script.TalkAt(-10.05f, 0x15);
        script.BossCastsAt(0f, Action);
    }
}

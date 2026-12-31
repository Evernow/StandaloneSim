using AnoMech.Core.EnemyActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Lindwurm's raidwide: first thing, after Act 1 and after Act 3.
internal static class M12sTheFixer
{
    private static readonly EnemyAction Action = new(ActionId.TheFixer)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.3f + 1.35f },
    };

    public static void Schedule(M12sScript script)
    {
        script.TalkAt(-10.15f, 0x00);
        script.At(M12sPart.MortalSlayer, 0f, Cast);
        script.At(M12sPart.Act1, 92.2f, Cast);
        script.At(M12sPart.Act3, 225.46f, Cast);

        void Cast() => script.Objects.Lindwurm?.Cast(Action);
    }
}

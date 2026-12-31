using AnoMech.Core.EnemyActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sArcadianHellActions
{
    private const float ToTheRelease = CastSpec.ActionEffectOffset;

    public static readonly EnemyAction Replication = new(ActionId.FinalReplication) { Cast = new() { AnimationLock = 3.1f } };

    public static readonly EnemyAction ArcadianHell = Raidwide(ActionId.ArcadianHell, 1.78f, Severity.Normal);
    public static readonly EnemyAction FromFour = Raidwide(ActionId.ArcadianHellFour, 1.43f, Severity.Normal);
    public static readonly EnemyAction FromEight = Raidwide(ActionId.ArcadianHellEight, 1.4f, Severity.Normal);
    public static readonly EnemyAction Enrage = Raidwide(ActionId.ArcadianHellEnrage, 1.78f, Severity.InstantDeath);
    public static readonly EnemyAction EnrageFromSixteen = Raidwide(ActionId.ArcadianHellEnrageClones, 1.29f, Severity.InstantDeath);

    private static EnemyAction Raidwide(uint actionId, float lands, Severity severity) => new(actionId)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(severity)],
        Timing = new() { ImpactDelay = ToTheRelease + lands },
    };
}

using AnoMech.Core.EnemyActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Core.EnemyActions.Targets;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sMortalSlayerActions
{
    private const float PoisonLasts = 12f;

    public static readonly EnemyAction Raises = Shows(ActionId.MortalSlayerRaises, 3.1f);
    public static readonly EnemyAction MortalSlayer = Shows(ActionId.MortalSlayer, 12.1f);
    public static readonly EnemyAction Ends = Shows(ActionId.MortalSlayerEnds, 3.1f);

    // A second one does about 12 times the damage.
    public static readonly EnemyAction Green = Orb(ActionId.MortalSlayerSpread, Severity.Normal) with { DeathExplanation = "had already been hit by an orb" };

    // As much mitigation as nearly every tank had who lived. UNVERIFIED for Superbolide: the other three don't help.
    public static readonly EnemyAction Purple = Orb(ActionId.MortalSlayerTank, Severity.TankBuster.MinMit(0.42f).PastInvulnerability());

    public static readonly EnemyAction GreenAtNobody = AtEveryone(ActionId.ArmySlayerSpread);
    public static readonly EnemyAction PurpleAtNobody = AtEveryone(ActionId.ArmySlayerTank);

    private static EnemyAction Orb(uint actionId, Severity severity) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(VulnerableTo(StatusId.PoisonResistanceDown), severity), ApplyStatus(StatusId.PoisonResistanceDown, PoisonLasts)],
        Timing = new() { ImpactDelay = 0.49f },
    };

    // As much as a green does, so only a tank lives through two at once. The poison adds nothing to it, but whoever still
    // has it isn't healed up from their own orb yet.
    private static EnemyAction AtEveryone(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects =
        [
            Damage(),
            On(NonTanks, OnHavingStatus(StatusId.PoisonResistanceDown, Damage(Severity.Lethal)), OnHavingStatus(StatusId.HitByANobodysOrb, Damage(Severity.Lethal))),
            OnHavingStatus(StatusId.OwesAnOrb, Damage(Severity.Lethal)),
            ApplyStatus(StatusId.HitByANobodysOrb, 0.1f),
        ],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "nobody stood on this orb's side",
    };
}

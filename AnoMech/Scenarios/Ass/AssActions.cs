using System;
using AnoMech.Core.EnemyActions;
using static AnoMech.Core.EnemyActions.Distribution;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Core.EnemyActions.Targets;
using static AnoMech.Core.EnemyActions.Severity;
using static AnoMech.Scenarios.Ass.AssConstants;

namespace AnoMech.Scenarios.Ass;

public static class AssActions
{
    private static readonly VulnSpec VulnToMagic = VulnerableTo(StatusId.MagicVulnerabilityUp);

    private static IEnemyActionEffect ApplyMagicVuln(float duration)
        => ApplyStatus(StatusId.MagicVulnerabilityUp, duration, amplitude: 3000);

    public static readonly EnemyAction AutoAttack = new(ActionId.AutoAttack)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.6f },
    };

    public static readonly EnemyAction ShowOfStrength = new(ActionId.ShowOfStrength)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.26f },
    };

    public static readonly EnemyAction FiresteelFracture = new(ActionId.FiresteelFracture)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 6f },
        Effects = [OnTarget(Damage(TankBuster)), OnOthers(Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "Firesteel Fracture is a tank buster cone; only the tank takes it",
    };

    public static readonly EnemyAction FiresteelStrikeFirst = new(ActionId.FiresteelStrikeFirst)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [OnTarget(Damage(VulnToMagic), ApplyMagicVuln(12f)), OnOthers(Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.4f },
        DeathExplanation = "the boss's leap hits everyone within 10y of its target",
    };

    public static readonly EnemyAction FiresteelStrikeSecond = FiresteelStrikeFirst with { ActionId = ActionId.FiresteelStrikeSecond };

    public static readonly EnemyAction Burn = new(ActionId.Burn)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "stood within 12y of where a ball of fire came out",
    };

    // The first in the line takes the brunt and a vuln; whoever it shields takes a little. A target
    // left alone in its line, still vulnerable from the leap, dies.
    private static EnemyAction BlessedBeaconCleave(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            On(Front(1), Damage(VulnToMagic), ApplyMagicVuln(5f)),
            On(BehindFront(1), Damage(VulnSpec.None, Flat.Showing(11000))),
        ],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "the cleave's first player takes its full force; a leap target needs someone in front",
    };

    public static readonly EnemyAction BlessedBeaconFirst = BlessedBeaconCleave(ActionId.BlessedBeaconFirst);
    public static readonly EnemyAction BlessedBeaconSecond = BlessedBeaconCleave(ActionId.BlessedBeaconSecond);

    public static readonly EnemyAction LaserBreak = new(ActionId.LaserBreak)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(7.96f)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "broke a laser while still vulnerable",
    };

    public static readonly EnemyAction WrongLaser = new(ActionId.WrongLaser)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "broke a laser that wasn't theirs, or out of turn",
    };

    public static readonly EnemyAction BigBurst = new(ActionId.BigBurst)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "a Flame went out unbroken",
    };

    // The line runs through the mirror both ways, whichever way it faces.
    public static readonly EnemyAction BlazingBenifice = new(ActionId.BlazingBenifice)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = 100f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.4f },
        DeathExplanation = "stood in a mirror's line",
    };

    private static EnemyAction CastShadowFan(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 12f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "stood in a Cast Shadow fan",
    };

    public static readonly EnemyAction CastShadowFast = CastShadowFan(ActionId.CastShadowFast);
    public static readonly EnemyAction CastShadowSlow = CastShadowFan(ActionId.CastShadowSlow);

    // Each lit beacon turns a cone on each of its two nearest; two cones on one player kill.
    public static readonly EnemyAction InfernWaveCone = new(ActionId.InfernWaveCone)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(VulnToMagic), ApplyMagicVuln(1.96f)],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "took a second beacon cone, or one while vulnerable",
    };

    public static readonly EnemyAction Brandfire = new(ActionId.Brandfire)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "wasn't on either end of a portal's link when Call of the Portal ended",
    };

    public static readonly EnemyAction TrespassersPyre = new(ActionId.TrespassersPyre)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "walked through a warded wall",
    };

    public static readonly EnemyAction PureFirePuddle = new(ActionId.PureFirePuddle)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "stood in a Pure Fire puddle",
    };
}

using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Scenarios.M12s.M12sActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

internal static class M12sAct3Actions
{
    private const string BesideTheirs = "stood within 9 yalms of someone else as the cells burst";

    public static readonly EnemyAction GrotesquerieAct3 = Shows(ActionId.GrotesquerieAct3);
    public static readonly EnemyAction FeralFission = Shows(ActionId.FeralFission, 4.1f);
    public static readonly EnemyAction BringDownTheHouse = Shows(ActionId.BringDownTheHouseCast, 1.1f);
    public static readonly EnemyAction HeadsLeave = Shows(ActionId.HeadsLeave);

    private static readonly EnemyAction DivesA = GrandEntrance(ActionId.GrandEntranceA), DivesB = GrandEntrance(ActionId.GrandEntranceB), DivesC = GrandEntrance(ActionId.GrandEntranceC);
    public static readonly EnemyAction ComesOut = GrandEntrance(ActionId.GrandEntranceRise, omenDelay: 0.5f);
    private static readonly EnemyAction LeavesA = Shows(ActionId.FloorSnakeLeaves), LeavesB = Shows(ActionId.FloorSnakeBLeaves), LeavesC = Shows(ActionId.FloorSnakeCLeaves);

    public static EnemyAction Dives(FloorSnakeKind kind) => kind switch { FloorSnakeKind.A => DivesA, FloorSnakeKind.B => DivesB, _ => DivesC };
    public static EnemyAction Leaves(FloorSnakeKind kind) => kind switch { FloorSnakeKind.A => LeavesA, FloorSnakeKind.B => LeavesB, _ => LeavesC };

    public static readonly EnemyAction BringDownTheHouse20 = Breaks(ActionId.BringDownTheHouse20);
    public static readonly EnemyAction BringDownTheHouse15 = Breaks(ActionId.BringDownTheHouse15);
    public static readonly EnemyAction BringDownTheHouse10 = Breaks(ActionId.BringDownTheHouse10);

    public static readonly EnemyAction MetamitosisArrow = Shows(ActionId.MetamitosisArrow, 1.1f);

    public static readonly EnemyAction DramaticLysis = new(ActionId.DramaticLysisMetamitosis)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(VulnerableTo(StatusId.PoisonResistanceDown)), ApplyStatus(StatusId.PoisonResistanceDown, 3.96f)],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = BesideTheirs,
    };

    public static readonly EnemyAction Metamitosis = new(ActionId.Metamitosis)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.48f },
    };

    // One leaves the party weakened; nobody but a tank gets over two.
    public static readonly EnemyAction UnmitigatedExplosion = new(ActionId.UnmitigatedExplosionTower)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            On(Targets.NonTanks, Damage(VulnerableTo(StatusId.SustainedDamage))),
            On(Targets.Tanks, Damage(VulnerableTo(StatusId.SustainedDamage, minStacks: 2))),
            ApplyStatus(StatusId.SustainedDamage, 15f),
        ],
        Timing = new() { ImpactDelay = 0.58f },
        DeathExplanation = "nobody stood where the cells of two players landed",
    };

    public static readonly EnemyAction SplitScourgeAims = Shows(ActionId.SplitScourgeCast, 3.6f);

    // Staying out, a tank's invulnerability only has to be up by the circles.
    public static EnemyAction SplitScourge(HeadsPlan plan) => new(ActionId.SplitScourge)
    {
        Cast = new() { AnimationLock = 0.6f },
        Effects = [Damage(VulnerableTo(StatusId.MagicVulnerabilityUp, 1f), Severity.TankBuster.MinMit(0.3f), new M12sPlannedBuster(tank => plan != HeadsPlan.StayOutInvulnerable && M12sPlans.IsInvulnerableForTheHeads(plan, tank), Distribution.Each)), ApplyStatus(StatusId.MagicVulnerabilityUp, 4.96f)],
        Timing = new() { ImpactDelay = 0.18f },
    };

    public static readonly ushort[] Invulnerable = [StatusId.HallowedGround, StatusId.Holmgang, StatusId.LivingDead, Mitigation.WalkingDead, Mitigation.UndeadRebirth, StatusId.Superbolide];

    // Right after a line or another circle it kills anyone who isn't invulnerable. A tank who is to stay out is taken
    // to be, short of their own buttons being checked; one who is to run in has to have it on.
    private static readonly EnemyAction VenomousScourgeStaysOut = Venomous(
        On(Targets.NonTanks, Damage(VulnerableTo(StatusId.MagicVulnerabilityUp))),
        On(Targets.Tanks, Damage(VulnerableTo(StatusId.MagicVulnerabilityUp, 1f))));
    private static readonly EnemyAction VenomousScourgeRunsIn = Venomous(
        Damage(Invulnerable.Aggregate(VulnerableTo(StatusId.MagicVulnerabilityUp), (hit, id) => hit.ProtectedBy(id))));

    public static EnemyAction VenomousScourge(HeadsPlan plan) => plan == HeadsPlan.StayOutInvulnerable ? VenomousScourgeStaysOut : VenomousScourgeRunsIn;

    private static EnemyAction Venomous(params IEnemyActionEffect[] hits) => new(ActionId.VenomousScourge)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [.. hits, ApplyStatus(StatusId.MagicVulnerabilityUp, 1.96f)],
        Timing = new() { ImpactDelay = 0.62f },
        DeathExplanation = "was hit by Venomous Scourge right after another hit of the heads",
    };

    private static EnemyAction GrandEntrance(uint actionId, float omenDelay = 0f) => new(actionId)
    {
        Cast = new() { OmenDelay = omenDelay, AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.61f },
    };

    private static EnemyAction Breaks(uint actionId) => new(actionId)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(Severity.Lethal), ApplyStatus(StatusId.DamageDown, 30f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.48f },
        DeathExplanation = "stood on a part of the floor that broke away",
    };
}

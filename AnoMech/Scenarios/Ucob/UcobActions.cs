using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using static AnoMech.Core.EnemyActions.EnemyActionEffects;
using static AnoMech.Core.EnemyActions.Severity;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob;

public static class UcobActions
{
    // Before the actions: statics initialise in order.
    private static readonly ITargetAdjustment Tanks = new ByRole(tanks: true);
    private static readonly ITargetAdjustment NonTanks = new ByRole(tanks: false);
    private static readonly ITargetAdjustment Originator = new ByOrigin(origin: true);
    private static readonly ITargetAdjustment NotOriginator = new ByOrigin(origin: false);
    private static readonly ITargetAdjustment TempestTethered = new ByTether(TetherId.TempestWing);
    private static readonly ushort[] TankLimitBreaks = [StatusId.LastBastion, StatusId.LandWaker, StatusId.DarkForce, StatusId.GunmetalSoul];
    private static readonly VulnSpec ProtectedByTankLimitBreak = TankLimitBreaks.Aggregate(VulnSpec.None, (spec, status) => spec.ProtectedBy(status));

    public static readonly EnemyAction AutoAttack = new(ActionId.AutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.03f },
    };

    // -- Twintania --

    public static readonly EnemyAction TwintaniaAutoAttack = new(ActionId.TwintaniaAutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(VulnerableTo(StatusId.SlashingResistanceDown))],
        Timing = new() { ImpactDelay = 0.8f },
        DeathExplanation = "kept Twintania while carrying Slashing Resistance Down; the other tank provokes after each Death Sentence",
    };

    public static readonly EnemyAction Plummet = new(ActionId.Plummet)
    {
        Cast = new() { AnimationLock = 2.1f },
        // The sheet has no omen to give the angle.
        Area = new() { Size = MathF.PI / 3f },
        Effects = [On(Tanks, Damage(TankBuster)), On(NonTanks, Damage(Lethal))],
        Timing = new() { ImpactDelay = 1.16f },
        DeathExplanation = "in Plummet's cone: only a tank lives through it",
    };

    public static readonly EnemyAction DeathSentence = new(ActionId.DeathSentence)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(VulnerableTo(StatusId.SlashingResistanceDown), TankBuster), ApplyStatus(StatusId.SlashingResistanceDown, 34f, atImpact: true)],
        Timing = new() { ImpactDelay = 1.19f },
        DeathExplanation = "took Death Sentence still carrying Slashing Resistance Down; the other tank provokes after each one",
    };

    public static readonly EnemyAction Twister = new(ActionId.Twister)
    {
        Cast = new() { AnimationLock = 1.1f },
    };

    public static readonly EnemyAction TwisterBurst = new(ActionId.TwisterBurst)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle },
        Effects = [On(Targets.OnlyCastTarget, Instakill()), On(Targets.ExceptCastTarget, Damage(), Knockback(KnockbackId.Twister))],
        Timing = new() { ImpactDelay = 0.49f },
        DeathExplanation = "walked into a twister",
    };

    public static readonly EnemyAction Fireball = FireballNeeding(P1Twintania.P1Timeline.FireballStackSize, "five");
    // Heavensfall's hits harder: one of five usually dies.
    public static readonly EnemyAction HeavensfallFireball = FireballNeeding(6, "six");

    private static EnemyAction FireballNeeding(int needs, string count) => new(ActionId.Fireball)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(split: Distribution.Stack(needs))],
        Timing = new() { ImpactDelay = 1f },
        DeathExplanation = $"Fireball landed with fewer than {count} in it",
    };

    // Cast at the bait, landing at their feet; whoever else the drop catches erred.
    public static readonly EnemyAction LiquidHell = new(ActionId.LiquidHell)
    {
        Cast = new() { AnimationLock = 1.2f, FaceTarget = false },
        Effects = [On(Targets.OnlyCastTarget, Damage()), On(Targets.ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 1.07f },
        DeathExplanation = "caught in a Liquid Hell drop meant for someone else",
    };

    // Dropped on a party walking stacked: everyone in it only takes the hit.
    public static readonly EnemyAction LiquidHellOnParty = new(ActionId.LiquidHell)
    {
        Cast = new() { AnimationLock = 1.2f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.07f },
    };

    public static readonly EnemyAction Generate = new(ActionId.Generate)
    {
        Cast = new() { AnimationLock = 1.1f },
    };

    public static readonly EnemyAction Hatch = new(ActionId.Hatch)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects =
        [
            OnHavingStatus(StatusId.Neurolink, Damage(VulnerableTo(StatusId.ManaHypersensitivity)), ApplyStatus(StatusId.ManaHypersensitivity, 16f, atImpact: true)),
            OnLackingStatus(StatusId.Neurolink, Damage(Lethal)),
        ],
        Timing = new() { ImpactDelay = 0.45f },
        DeathExplanation = "hit by a Hatch outside a neurolink, or again while Mana Hypersensitive",
    };

    public static readonly EnemyAction DeepHatch = new(ActionId.DeepHatch)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "a Generate orb hatched on someone outside a neurolink or still Mana Hypersensitive, or nobody took it",
    };

    // -- Nael deus Darnus --

    public static readonly EnemyAction NaelAutoAttack = new(ActionId.NaelAutoAttack)
    {
        Cast = new() { AnimationLock = 0.1f },
        Effects = [Damage(VulnerableTo(StatusId.PiercingResistanceDown))],
        Timing = new() { ImpactDelay = 0.53f },
        DeathExplanation = "kept Nael while carrying Piercing Resistance Down; the other tank provokes after each Ravensbeak",
    };

    public static readonly EnemyAction Heavensfall = new(ActionId.Heavensfall)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(split: Distribution.Falloff(3.5f)), Knockback(KnockbackId.Heavensfall, knockbackDelay: 0f)],
        Timing = new() { ImpactDelay = 0.56f },
        DeathExplanation = "too near the middle for Heavensfall",
    };

    public static readonly EnemyAction ThermionicBurst = new(ActionId.ThermionicBurst)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false, CastSecondsOverride = 2.7f },
        // Eight 30° slices; the safe gaps are half as wide.
        Area = new() { Size = MathF.PI / 12f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "stood in a Thermionic Burst slice",
    };

    // Every player takes one; a second, from someone else's, kills.
    public static readonly EnemyAction MeteorStream = new(ActionId.MeteorStream)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [On(Targets.OnlyCastTarget, Damage()), On(Targets.ExceptCastTarget, Damage(ProtectedByTankLimitBreak, Lethal))],
        Timing = new() { ImpactDelay = 0.62f },
        DeathExplanation = "caught in someone else's Meteor Stream",
    };

    public static readonly EnemyAction DalamudDive = new(ActionId.DalamudDive)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [On(Tanks, Damage(TankBuster)), On(NonTanks, Damage(ProtectedByTankLimitBreak, Lethal))],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "under Dalamud Dive: only the tank Nael dives on takes it",
    };

    public static readonly EnemyAction BahamutsClaw = new(ActionId.BahamutsClaw)
    {
        Cast = new() { AnimationLock = 0.7f },
        Effects = [Damage(VulnerableTo(StatusId.PiercingResistanceDown), TankBuster)],
        Timing = new() { ImpactDelay = 0.53f },
        DeathExplanation = "took Bahamut's Claw while carrying Piercing Resistance Down; the other tank provokes after each Ravensbeak",
    };

    public static readonly EnemyAction Ravensbeak = new(ActionId.Ravensbeak)
    {
        Cast = new() { AnimationLock = 2.1f, CastSecondsOverride = 3.7f },
        Effects = [Damage(VulnerableTo(StatusId.PiercingResistanceDown), TankBuster), ApplyStatus(StatusId.PiercingResistanceDown, 45f, atImpact: true)],
        Timing = new() { ImpactDelay = 0.83f },
        DeathExplanation = "took Ravensbeak still carrying Piercing Resistance Down; the other tank provokes after each one",
    };

    public static readonly EnemyAction BahamutsFavor = new(ActionId.BahamutsFavor)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false, CastSecondsOverride = 2.7f },
    };

    public static readonly EnemyAction ChainLightning = new(ActionId.ChainLightning)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle, AdjustTargets = Targets.Nobody },
    };

    // Out of each Thunderstruck player; whoever else it catches erred, the other one included.
    public static readonly EnemyAction ChainLightningSplash = new(ActionId.ChainLightningSplash)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle },
        Effects = [On(Targets.OnlyCastTarget, Damage()), On(Targets.ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "caught in a Thunderstruck player's Chain Lightning",
    };

    // The sheet gives only the outer radius.
    public static readonly EnemyAction LunarDynamo = new(ActionId.LunarDynamo)
    {
        Cast = new() { AnimationLock = 3.1f, FaceTarget = false },
        Area = new() { Size = 6f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "outside Nael for Lunar Dynamo (the moon: get in)",
    };

    public static readonly EnemyAction IronChariot = new(ActionId.IronChariot)
    {
        Cast = new() { AnimationLock = 3.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.5f },
        DeathExplanation = "under Nael for Iron Chariot (the iron path: get out)",
    };

    // With five in it one usually dies, with six hardly ever.
    public static readonly EnemyAction ThermionicBeam = new(ActionId.ThermionicBeam)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Damage(split: Distribution.Stack(6))],
        Timing = new() { ImpactDelay = 1.27f },
        DeathExplanation = "Thermionic Beam landed with fewer than six in it",
    };

    public static readonly EnemyAction RavenDive = new(ActionId.RavenDive)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [On(Targets.OnlyCastTarget, Damage()), On(Targets.ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 1.02f },
        DeathExplanation = "next to the player Nael's Raven Dive landed on (spread)",
    };

    // Of Firescorched and Icebitten.
    public const float ScarSeconds = 60f;

    public static readonly EnemyAction NaelFireball = new(ActionId.NaelFireball)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            OnHavingStatus(StatusId.Firescorched, Damage(Lethal)),
            OnHavingStatus(StatusId.Icebitten, Damage(), RemoveStatus(StatusId.Icebitten, atImpact: true)),
            OnLackingStatus(StatusId.Firescorched, OnLackingStatus(StatusId.Icebitten, Damage(), ApplyStatus(StatusId.Firescorched, ScarSeconds, atImpact: true))),
        ],
        Timing = new() { ImpactDelay = 1.43f },
        DeathExplanation = "took a Fireball while Firescorched",
    };

    public static readonly EnemyAction Iceball = new(ActionId.Iceball)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects =
        [
            OnHavingStatus(StatusId.Icebitten, Damage(Lethal)),
            OnHavingStatus(StatusId.Firescorched, Damage(), RemoveStatus(StatusId.Firescorched, atImpact: true)),
            OnLackingStatus(StatusId.Icebitten, OnLackingStatus(StatusId.Firescorched, Damage(), ApplyStatus(StatusId.Icebitten, ScarSeconds, atImpact: true))),
        ],
        Timing = new() { ImpactDelay = 1.07f },
        DeathExplanation = "took an Iceball while Icebitten",
    };

    public static readonly EnemyAction Deathstorm = new(ActionId.Deathstorm)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle, AdjustTargets = Targets.Nobody },
    };

    public static readonly EnemyAction WingsOfSalvation = new(ActionId.WingsOfSalvation)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false, CastSecondsOverride = 2.7f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.3f },
        DeathExplanation = "under a Wings of Salvation puddle as it landed",
    };

    public static readonly EnemyAction Hypernova = new(ActionId.Hypernova)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 1.16f },
    };

    // Each dragon dives the line it locked at its cast's start onto its marked player, who takes it;
    // anyone else on the line dies, unless a tank's limit break covers them.
    public static readonly IReadOnlyList<EnemyAction> Cauterize =
        [.. new[] { ActionId.CauterizeFire, ActionId.CauterizeIce, ActionId.CauterizeThunder, ActionId.CauterizeTail, ActionId.CauterizeFang }
            .Select(id => new EnemyAction(id)
            {
                Cast = new() { AnimationLock = 2.1f, FaceTarget = false, CastSecondsOverride = 3.7f },
                Effects = [On(Originator, Damage()), On(NotOriginator, Damage(ProtectedByTankLimitBreak, Lethal))],
                Timing = new() { ImpactDelay = 0.5f },
                DeathExplanation = "on a dragon's Cauterize line meant for someone else",
            })];

    // -- Bahamut Prime --

    public static readonly EnemyAction SeventhUmbralEra = new(ActionId.SeventhUmbralEra)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(split: Distribution.Falloff(6f)), Knockback(KnockbackId.Heavensfall)],
        Timing = new() { ImpactDelay = 0.33f },
        DeathExplanation = "too near the middle for Seventh Umbral Era",
    };

    // The same wherever it is taken.
    public static readonly EnemyAction CalamitousFlame = new(ActionId.CalamitousFlame)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.33f },
    };

    // So near the middle no limit break saves anyone.
    public static readonly EnemyAction CalamitousBlaze = new(ActionId.CalamitousBlaze)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(ProtectedByTankLimitBreak, Lethal, Distribution.Falloff(7f, new Hit(VulnSpec.None, Lethal)))],
        Timing = new() { ImpactDelay = 0.33f },
        DeathExplanation = "Calamitous Blaze takes a tank's limit break, well away from the middle",
    };

    public static readonly EnemyAction FlareBreath = new(ActionId.FlareBreath)
    {
        Cast = new() { AnimationLock = 2.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 0.89f },
        DeathExplanation = "in front of Bahamut for Flare Breath",
    };

    public static readonly EnemyAction Flatten = new(ActionId.Flatten)
    {
        Cast = new() { AnimationLock = 2.1f },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 1.1f },
    };

    public static readonly EnemyAction Gigaflare = new(ActionId.Gigaflare)
    {
        Cast = new() { AnimationLock = 5.1f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 4.51f },
    };

    public static readonly EnemyAction MegaflareDive = Dive(ActionId.MegaflareDive);
    public static readonly EnemyAction LunarDive = Dive(ActionId.LunarDive);
    public static readonly EnemyAction TwistingDive = Dive(ActionId.TwistingDive);

    private static EnemyAction Dive(uint id) => new(id)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(ProtectedByTankLimitBreak, Lethal)],
        Timing = new() { ImpactDelay = 1.24f },
        DeathExplanation = "in the way of a dive",
    };

    public static readonly EnemyAction MegaflareSpread = new(ActionId.MegaflareSpread)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [On(Targets.OnlyCastTarget, Damage()), On(Targets.ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = 0.4f },
        DeathExplanation = "caught in someone else's Megaflare (spread)",
    };

    public static readonly EnemyAction MegaflarePuddle = new(ActionId.MegaflarePuddle)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.65f },
        DeathExplanation = "stood in a Megaflare circle",
    };

    // Shared by whoever of the marked stands together; three in Quickmarch, four elsewhere.
    public static readonly EnemyAction MegaflareStackOfThree = MegaflareStack(3);
    public static readonly EnemyAction MegaflareStackOfFour = MegaflareStack(4);

    private static EnemyAction MegaflareStack(int needs) => new(ActionId.MegaflareStack)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle },
        Effects = [Damage(ProtectedByTankLimitBreak, split: Distribution.Stack(needs))],
        Timing = new() { ImpactDelay = 0.54f },
        DeathExplanation = $"Megaflare landed with fewer than {needs} in it",
    };

    public static readonly EnemyAction MegaflareTower = new(ActionId.MegaflareTower)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 0.66f },
    };

    public static readonly EnemyAction MegaflareStrike = new(ActionId.MegaflareStrike)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(ProtectedByTankLimitBreak, Lethal)],
        Timing = new() { ImpactDelay = 0.65f },
        DeathExplanation = "a Megaflare tower had nobody in it",
    };

    public static readonly EnemyAction EarthShaker = new(ActionId.EarthShaker)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Unknown3D()],
    };

    // At each marked player from Bahamut; a tank may stand in one with them, but nobody takes two.
    public static readonly EnemyAction EarthShakerCone = new(ActionId.EarthShakerCone)
    {
        Cast = new() { AnimationLock = 1.1f },
        Area = new() { Size = MathF.PI / 4f },
        Effects =
        [
            OnHavingStatus(StatusId.EarthShaken, Damage(Lethal)),
            OnLackingStatus(StatusId.EarthShaken,
                On(Targets.OnlyCastTarget, Damage()),
                On(Targets.ExceptCastTarget, On(Tanks, Damage()), On(NonTanks, Damage(Lethal))),
                ApplyStatus(StatusId.EarthShaken, 12f)),
        ],
        Timing = new() { ImpactDelay = 1.11f },
        DeathExplanation = "in an Earth Shaker meant for someone else, or in a second one",
    };

    public static readonly EnemyAction TempestWing = new(ActionId.TempestWing)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle, AdjustTargets = TempestTethered },
        Effects = [Damage(TankBuster)],
        Timing = new() { ImpactDelay = 1.18f },
        DeathExplanation = "held a Tempest Wing tether: only a tank takes one",
    };

    // Round each player a Tempest Wing hit; whoever stands by them dies.
    public static readonly EnemyAction TempestWingSplash = new(ActionId.TempestWingSplash)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle, AdjustTargets = Targets.ExceptOriginator },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.6f },
        DeathExplanation = "next to a tank taking Tempest Wing",
    };

    public static readonly EnemyAction AethericProfusion = new(ActionId.AethericProfusion)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [OnHavingStatus(StatusId.Neurolink, Damage()), OnLackingStatus(StatusId.Neurolink, Damage(Lethal))],
        Timing = new() { ImpactDelay = 1.57f },
        DeathExplanation = "outside a neurolink for Aetheric Profusion",
    };

    public static readonly EnemyAction HeavensfallCast = new(ActionId.HeavensfallCast)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Unknown3D()],
    };

    public static readonly EnemyAction HeavensfallOnTowers = new(ActionId.Heavensfall)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [Damage(split: Distribution.Falloff(3f)), Knockback(KnockbackId.Heavensfall)],
        Timing = new() { ImpactDelay = 0.56f },
        DeathExplanation = "too near the middle for Heavensfall",
    };

    public static readonly EnemyAction BahamutsFavorOnAdds = new(ActionId.BahamutsFavorOnAdds)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Area = new() { CastTypeOverride = CastType.Circle, AdjustTargets = Targets.Nobody },
    };

    public static readonly EnemyAction QuickmarchTrio = Trio(ActionId.QuickmarchTrio);
    public static readonly EnemyAction BlackfireTrio = Trio(ActionId.BlackfireTrio);
    public static readonly EnemyAction FellruinTrio = Trio(ActionId.FellruinTrio);
    public static readonly EnemyAction HeavensfallTrio = Trio(ActionId.HeavensfallTrio);
    public static readonly EnemyAction TenstrikeTrio = Trio(ActionId.TenstrikeTrio);
    public static readonly EnemyAction GrandOctet = Trio(ActionId.GrandOctet);

    private static EnemyAction Trio(uint id) => new(id)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Unknown3D()],
    };

    // -- The adds --

    public static readonly EnemyAction Megaflare = new(ActionId.Megaflare)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage()],
        Timing = new() { ImpactDelay = 3.83f },
    };

    // The add left standing, as the other falls; finished, it only hits harder.
    public static readonly EnemyAction TwinFury = Fury(ActionId.TwinFury);
    public static readonly EnemyAction WhiteFury = Fury(ActionId.WhiteFury);

    private static EnemyAction Fury(uint id) => new(id)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Area = new() { AdjustTargets = Targets.Nobody },
    };

    // -- Golden Bahamut --

    public static readonly EnemyAction MornAfah = new(ActionId.MornAfah)
    {
        Cast = new() { AnimationLock = 2.1f, FaceTarget = false },
        Effects = [Damage(split: Distribution.Stack(8))],
        Timing = new() { ImpactDelay = 1.33f },
        DeathExplanation = "Morn Afah landed without the whole party in it",
    };

    // Before the actions: statics initialise in order.
    private static readonly VulnSpec Invulnerable = StatusId.Invulnerabilities.Aggregate(VulnSpec.None, (spec, id) => spec.ProtectedBy(id));

    // Taken by both tanks, or by one on an invulnerability.
    public static readonly EnemyAction AkhMornShared = AkhMorn(ActionId.AkhMorn, 1.19f, shared: true);
    public static readonly EnemyAction AkhMornSharedAgain = AkhMorn(ActionId.AkhMornAgain, 0.89f, shared: true);
    public static readonly EnemyAction AkhMornAlone = AkhMorn(ActionId.AkhMorn, 1.19f, shared: false);
    public static readonly EnemyAction AkhMornAloneAgain = AkhMorn(ActionId.AkhMornAgain, 0.89f, shared: false);

    private static EnemyAction AkhMorn(uint id, float impactDelay, bool shared) => new(id)
    {
        Cast = new() { AnimationLock = 1.1f },
        Effects = [Damage(TankBuster, Distribution.Stack(2, shared ? new Hit(Invulnerable, Lethal) : TankBuster.MinMit(1f)))],
        Timing = new() { ImpactDelay = impactDelay },
        DeathExplanation = shared
            ? "in Akh Morn: both tanks share this one in front of Bahamut, everyone else stands behind him"
            : "in Akh Morn: one tank takes this one on an invulnerability, everyone else stands behind Bahamut",
    };

    // Whoever it's on goes down by the scenario's cue: nothing they do saves them.
    public static readonly EnemyAction MornAfahEnrage = Enrage(ActionId.MornAfahEnrage, 1.19f);
    public static readonly EnemyAction MornAfahEnrageAgain = Enrage(ActionId.MornAfahEnrageAgain, 0.89f);

    private static EnemyAction Enrage(uint id, float impactDelay) => new(id)
    {
        Cast = new() { AnimationLock = 1.1f, FaceTarget = false },
        Effects = [On(Targets.OnlyCastTarget, Damage()), On(Targets.ExceptCastTarget, Damage(Lethal))],
        Timing = new() { ImpactDelay = impactDelay },
        DeathExplanation = "next to the player Bahamut's last Morn Afah landed on (spread)",
    };

    // -- Exaflare --

    public static readonly EnemyAction Exaflare = new(ActionId.Exaflare)
    {
        Cast = new() { AnimationLock = 3.1f },
        Effects = [Unknown3D()],
    };

    public static readonly EnemyAction ExaflareFirst = new(ActionId.ExaflareFirst)
    {
        Cast = new() { AnimationLock = 1.6f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.52f },
    };

    public static readonly EnemyAction ExaflareRest = new(ActionId.ExaflareRest)
    {
        Cast = new() { AnimationLock = 1.5f },
        Effects = [Damage(Lethal)],
        Timing = new() { ImpactDelay = 0.22f },
    };

    private sealed class ByRole(bool tanks) : ITargetAdjustment
    {
        public IReadOnlyList<SimCharacter> Adjust(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
            => hits.Where(h => DamageCheck.IsTank(h) == tanks).ToList();
    }

    private sealed class ByTether(ushort tetherId) : ITargetAdjustment
    {
        public IReadOnlyList<SimCharacter> Adjust(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
            => hits.Where(h => h.HasTetherInSlot0(tetherId)).ToList();
    }

    private sealed class ByOrigin(bool origin) : ITargetAdjustment
    {
        public IReadOnlyList<SimCharacter> Adjust(EnemyActionContext ctx, IReadOnlyList<SimCharacter> hits)
            => hits.Where(h => h == ctx.Originator == origin).ToList();
    }
}

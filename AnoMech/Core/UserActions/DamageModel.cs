using System;
using System.Collections.Generic;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.UserActions;

// The numbers a player action shows: retail's damage and heal formula (Allagan Studies' structure)
// over the caster's stats. Flytext and plugins only: nothing here moves anyone's HP, which stays
// the sim's (ActionResult).
internal static class DamageModel
{
    // The level modifiers. MAIN / SUB / DIV at 100 are the published ones, below 100 remembered.
    // fAP slopes: the remembered ones (125/165/195/237, tanks 105/115/156/190) give half the retail
    // Lv100 MNK band (Dragon Kick 33.3-39.7k, autos 8.4-9.9k) with 7.x BiS stats, and a third of the
    // retail SCH Biolysis tick; all are scaled ×2.1, fit to that band.
    private readonly record struct Level(int Main, int Sub, int Div, int Slope, int TankSlope);

    private static readonly Level[] Levels =
    [
        new(292, 364, 900, 262, 220),
        new(340, 380, 1300, 346, 241),
        new(390, 400, 1900, 409, 327),
        new(440, 420, 2780, 497, 399),
    ];

    public readonly record struct Stats(int Main, int Det, int Crit, int DirectHit, int Speed, int Tenacity, int WeaponDamage, int DelayMs);

    // What a geared player of the level holds, with its job's weapon delay (a bot or peer, or a player whose stats the client
    // doesn't give): ultimate-sync BiS-like values. UNVERIFIED: 100's are 7.0 BiS-like, the rest remembered.
    private static readonly Stats[] Representative =
    [
        new(1200, 1050, 1250, 900, 450, 450, 80, 3000),
        new(2000, 1450, 1800, 1100, 500, 550, 98, 3000),
        new(3000, 1800, 2300, 1300, 550, 700, 126, 3000),
        new(5084, 2353, 3174, 1642, 600, 900, 146, 3000),
    ];

    private enum Role : byte { Tank, Healer, Melee, Ranged, Caster }

    // Main stat attribute (CS PlayerAttribute), ClassJob main-stat modifier (UNVERIFIED, remembered),
    // role, and weapon delay where it isn't 3 s.
    private readonly record struct Job(int MainAttribute, int Modifier, Role Role, int DelayMs = 3000);

    private const int Strength = 1, Dexterity = 2, Intelligence = 4, Mind = 5;
    private const int PhysicalDamage = 12, MagicDamage = 13, Delay = 14, Tenacity = 19, DirectHit = 22, CriticalHit = 27;
    private const int Determination = 44, SkillSpeed = 45, SpellSpeed = 46;

    private static readonly Dictionary<JobId, Job> Jobs = new()
    {
        [JobId.Paladin] = new(Strength, 100, Role.Tank), [JobId.Warrior] = new(Strength, 105, Role.Tank),
        [JobId.DarkKnight] = new(Strength, 105, Role.Tank), [JobId.Gunbreaker] = new(Strength, 100, Role.Tank),
        [JobId.WhiteMage] = new(Mind, 115, Role.Healer), [JobId.Scholar] = new(Mind, 115, Role.Healer),
        [JobId.Astrologian] = new(Mind, 115, Role.Healer), [JobId.Sage] = new(Mind, 115, Role.Healer),
        [JobId.Monk] = new(Strength, 110, Role.Melee, 2560), [JobId.Dragoon] = new(Strength, 115, Role.Melee, 2800),
        [JobId.Ninja] = new(Dexterity, 110, Role.Melee, 2560), [JobId.Samurai] = new(Strength, 112, Role.Melee, 2640),
        [JobId.Reaper] = new(Strength, 115, Role.Melee, 3200), [JobId.Viper] = new(Dexterity, 110, Role.Melee, 2640),
        [JobId.Bard] = new(Dexterity, 115, Role.Ranged), [JobId.Machinist] = new(Dexterity, 115, Role.Ranged, 2640),
        [JobId.Dancer] = new(Dexterity, 115, Role.Ranged),
        [JobId.BlackMage] = new(Intelligence, 115, Role.Caster), [JobId.Summoner] = new(Intelligence, 115, Role.Caster),
        [JobId.RedMage] = new(Intelligence, 115, Role.Caster), [JobId.Pictomancer] = new(Intelligence, 115, Role.Caster),
    };

    private static Job JobOf(byte classJob) => Jobs.GetValueOrDefault((JobId)classJob, new Job(Strength, 100, Role.Melee));

    // Trait sheet: Increased Action Damage II (+20) for physical ranged, Maim and Mend II (+30) for casters and healers.
    private static int Trait(Role role) => role switch { Role.Ranged => 120, Role.Caster or Role.Healer => 130, _ => 100 };

    private static Level LevelOf(int level) => Levels[Potencies.Band(level)];

    // The local player's from the client (PlayerState), clamped to the level when their gear is for a
    // higher one: LevelSync syncs only the speeds. Anyone else, or no stats: the level's representative.
    public static Stats StatsOf(SimCharacter source, byte classJob, int level)
    {
        var band = Potencies.Band(level);
        var job = JobOf(classJob);
        var representative = Representative[band] with { DelayMs = job.DelayMs };
        if (source is not SimPlayer) return representative;
        var client = Natives.PlayerActionState;
        var main = client.Attribute(job.MainAttribute);
        if (main <= 0) return representative;
        var physical = job.Role is Role.Tank or Role.Melee or Role.Ranged;
        var raw = new Stats(main, client.Attribute(Determination), client.Attribute(CriticalHit), client.Attribute(DirectHit),
            client.Attribute(physical ? SkillSpeed : SpellSpeed), client.Attribute(Tenacity), client.Attribute(physical ? PhysicalDamage : MagicDamage),
            client.Attribute(Delay) is var delay and >= 1000 ? delay : job.DelayMs);
        var gearLevel = Math.Max(client.GearLevel, (byte)level);
        return Potencies.Band(gearLevel) == band ? raw : Clamp(raw, band, Potencies.Band(gearLevel));
    }

    // Spec option (b): each substat moved onto the level's scale, main stat and weapon to at most the
    // level's representative.
    private static Stats Clamp(Stats gear, int band, int gearBand)
    {
        Level to = Levels[band], from = Levels[gearBand];
        var cap = Representative[band];
        int Sub(int value) => to.Sub + (value - from.Sub) * to.Div / from.Div;
        return new Stats(Math.Min(gear.Main, cap.Main), to.Main + (gear.Det - from.Main) * to.Div / from.Div, Sub(gear.Crit), Sub(gear.DirectHit),
            gear.Speed, Sub(gear.Tenacity), Math.Min(gear.WeaponDamage, cap.WeaponDamage), gear.DelayMs);
    }

    public static float CritRate(Stats s, int level)
    {
        var l = LevelOf(level);
        return Math.Clamp((200 * (s.Crit - l.Sub) / l.Div + 50) / 1000f, 0f, 1f);
    }

    public static float DirectHitRate(Stats s, int level)
    {
        var l = LevelOf(level);
        return Math.Clamp(550 * (s.DirectHit - l.Sub) / l.Div / 1000f, 0f, 1f);
    }

    private static int CritMultiplier(Stats s, int level)
    {
        var l = LevelOf(level);
        return 200 * (s.Crit - l.Sub) / l.Div + 1400;
    }

    public enum Kind : byte { Direct, Periodic, Auto }

    // Before crit, direct hit, variance and buffs. Integer floors as Allagan Studies writes them.
    public static long Base(Stats s, byte classJob, int level, int potency, Kind kind)
    {
        var l = LevelOf(level);
        var job = JobOf(classJob);
        var tank = job.Role == Role.Tank;
        long fAp = (tank ? l.TankSlope : l.Slope) * (long)(s.Main - l.Main) / l.Main + 100;
        long fDet = 140L * (s.Det - l.Main) / l.Div + 1000;
        long fTnc = tank ? 112L * (s.Tenacity - l.Sub) / l.Div + 1000 : 1000;
        long fSpd = 130L * (s.Speed - l.Sub) / l.Div + 1000;
        long fWd = l.Main * job.Modifier / 1000 + s.WeaponDamage;
        if (kind == Kind.Auto) fWd = fWd * s.DelayMs / 3000;
        var d = potency * fAp * fDet / 100 / 1000;
        d = d * fTnc / 1000;
        if (kind != Kind.Direct) d = d * fSpd / 1000;
        d = d * fWd / 100 * Trait(job.Role) / 100;
        return kind == Kind.Periodic ? d + 1 : d;
    }

    public readonly record struct Hit(uint Amount, bool Crit, bool DirectHit);

    // multiplier: the buffs' product. Heals never direct-hit, and vary less.
    public static Hit Roll(long baseAmount, Stats s, int level, float critRate, float dhRate, bool forceCrit, bool forceDirectHit, double multiplier,
        Random rng, bool heal = false, float critTimes = 0f)
    {
        var crit = forceCrit || rng.NextSingle() < critRate;
        var dh = !heal && (forceDirectHit || rng.NextSingle() < dhRate);
        var d = baseAmount;
        if (crit) d = critTimes > 0f ? (long)(d * critTimes) : d * CritMultiplier(s, level) / 1000;
        if (dh) d = d * 125 / 100;
        d = d * (heal ? rng.Next(97, 104) : rng.Next(95, 106)) / 100;
        d = (long)(d * multiplier);
        return new Hit((uint)Math.Clamp(d, 0, uint.MaxValue), crit, dh);
    }

    // A tick carries no crit or direct-hit flag; its amount still rolls them.
    public static uint Tick(long baseAmount, Stats s, int level, float critRate, float dhRate, double multiplier, Random rng, bool heal)
    {
        var d = baseAmount * (heal ? rng.Next(97, 104) : rng.Next(95, 106)) / 100;
        if (rng.NextSingle() < critRate) d = d * CritMultiplier(s, level) / 1000;
        if (!heal && rng.NextSingle() < dhRate) d = d * 125 / 100;
        return (uint)Math.Clamp((long)(d * multiplier), 0, uint.MaxValue);
    }

    // Retail's auto-attack potency: melee and casters' swings 90, a physical ranged job's shot 80.
    public static int AutoPotency(byte classJob) => JobOf(classJob).Role == Role.Ranged ? 80 : 90;
}

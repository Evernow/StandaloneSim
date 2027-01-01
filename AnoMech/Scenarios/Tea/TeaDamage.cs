using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Tea.TeaConstants;

namespace AnoMech.Scenarios.Tea;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class TeaDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.LivingLiquidAttack] = new(16_300, 10_600),
            [ActionId.LiquidHandAttack] = new(16_500, 10_700),
            [ActionId.JagdDollAttack] = new(1_230, 800, PastBossDebuffs: true),
            [ActionId.PhotonHit] = new(60_000, 60_000, Exact: true, LeavesOne: true),
        [ActionId.FluidSwing] = new(39_300, 25_500),
            [ActionId.FluidStrike] = new(39_900, 25_800),
            [ActionId.Cascade] = new(28_200, 17_900),
            [ActionId.HandOfPain] = new(3_300, 2_100),
            [ActionId.HandOfParting] = new(1_660, 1_050),
            [ActionId.ProteanWaveTornadoInvisible] = new(19_100, 11_600, PastBossDebuffs: true, VulnBy: StatusId.WaterResistanceDownII, VulnTimes: 9.2f),
            [ActionId.ProteanWaveHelperInvisible] = new(18_000, 11_600),
            [ActionId.Exhaust] = new(4_200, 2_600, PastBossDebuffs: true),
            [ActionId.ReducibleComplexity] = new(11_600, 7_500, PastBossDebuffs: true),
            [ActionId.Splash] = new(6_800, 4_300),
            [ActionId.Drainage] = new(59_100, 38_400),
            [ActionId.AlphaSword] = new(15_900, 9_700),
            [ActionId.SuperBlasstyCharge] = new(16_000, 9_700),
            [ActionId.JKick] = new(23_200, 14_800),
            [ActionId.CruiseChaserAttack] = new(16_500, 10_700),
            [ActionId.BruteJusticeAttack] = new(16_400, 10_600),
            [ActionId.Whirlwind] = new(19_200, 12_200),
            [ActionId.CrashingWave] = new(25_900, 16_500, Sharers: 3),
            [ActionId.CrashingThunder] = new(18_900, 12_200, Sharers: 2),
            [ActionId.EarthMissileIce] = new(19_300, 12_300),
            [ActionId.HiddenMine] = new(52_800, 34_400),
            [ActionId.FlarethrowerCone] = new(22_600, 14_700),
            [ActionId.Gavel] = new(1_650, 1_050),
            [ActionId.DoubleRocketPunch] = new(65_800, 42_500, Sharers: 2),
            [ActionId.SuperJumpLanding] = new(7_790, 27_900),
            [ActionId.AlphaSwordP3] = new(20_900, 13_100),
            [ActionId.FlarethrowerP3] = new(21_500, 14_600),
            [ActionId.PlaintOfSeverity] = new(22_600, 14_300),
            [ActionId.AlexanderPrimeAttack] = new(16_400, 10_600),
            [ActionId.ChasteningHeat] = new(97_600, 63_500),
            [ActionId.DivineSpear] = new(57_800, 37_800, VulnBy: StatusId.MagicVulnerabilityUp, VulnTimes: 5.05f),
            [ActionId.JudgmentCrystalAoe] = new(11_700, 7_400),
            [ActionId.Aetheroplasm] = new(10_060, 6_200),
            [ActionId.Tetrashatter] = new(3_300, 2_100),
            [ActionId.PlaintOfSolidarity] = new(27_400, 17_800, Sharers: 3),
            [ActionId.SuperBlasstyChargeP3] = new(16_000, 9_800),
            [ActionId.Repentance1] = new(8_400, 5_300),
            [ActionId.Repentance2] = new(8_300, 5_300),
            [ActionId.Repentance3] = new(8_300, 5_300),
            [ActionId.IncineratingHeat] = new(26_800, 17_300, Sharers: 8),
            [ActionId.MegaHoly] = new(33_100, 21_200),
            [ActionId.JStorm] = new(22_400, 14_400),
            [ActionId.JWave] = new(8_430, 5_100, Grows: 0.2f),
            [ActionId.DivineJudgmentRaidwide] = new(151_700, 97_900),
            [ActionId.PerfectAlexanderAttack] = new(16_500, 10_700),
            [ActionId.IndividualReprobation] = new(20_500, 13_200),
            [ActionId.CollectiveReprobation] = new(27_400, 17_700, Sharers: 3),
            [ActionId.PlaintOfObloquy] = new(22_500, 14_800),
            [ActionId.OrdainedCapitalPunishmentHit] = new(39_600, 25_700, Sharers: 2),
            [ActionId.OrdainedPunishment] = new(98_100, 63_600),
            [ActionId.JJump] = new(18_100, 11_400),
            [ActionId.IrresistibleGrace] = new(38_600, 25_000, Sharers: 8),
        },
        // The same on tanks as on anyone, and never the last HP: it can tick right behind Photon.
        Bleeds = Enum.GetValues<NisiLetter>().ToDictionary(StatusId.FinalDecreeNisi, _ => new RawHit(680, 680, LeavesOne: true)),
        Magic = new(1.027f, 1.028f, 0.972f),
        Physical = new(0.913f, 0.973f, 1.027f),
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 46_477, [JobId.Warrior] = 46_577, [JobId.DarkKnight] = 46_530, [JobId.Gunbreaker] = 46_477,
            [JobId.WhiteMage] = 29_378, [JobId.Scholar] = 29_341, [JobId.Astrologian] = 29_360, [JobId.Sage] = 29_360,
            [JobId.Monk] = 32_336, [JobId.Dragoon] = 32_850, [JobId.Ninja] = 32_334, [JobId.Samurai] = 32_354, [JobId.Reaper] = 32_850, [JobId.Viper] = 32_375,
            [JobId.Bard] = 32_236, [JobId.Machinist] = 32_274, [JobId.Dancer] = 32_274,
            [JobId.BlackMage] = 29_360, [JobId.Summoner] = 29_341, [JobId.RedMage] = 29_378, [JobId.Pictomancer] = 29_435,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.102f, 0.162f, 0.146f, 0.162f),   // Adloquium
            [(186, 297)] = new(0.061f, 0.097f, 0.088f, 0.097f),   // Succor
            [(185, 1918)] = new(0.101f, 0.160f, 0.145f, 0.160f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.142f, 0.226f, 0.204f, 0.226f),    // Divine Benison
            [(0, 1889)] = new(0.108f, 0.171f, 0.155f, 0.171f),    // Celestial Intersection
            [(3601, 1921)] = new(0.080f, 0.126f, 0.114f, 0.126f), // Aspected Helios, Neutral Sect
            [(0, 2607)] = new(0.103f, 0.163f, 0.147f, 0.163f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.101f, 0.160f, 0.145f, 0.160f),    // Differential Diagnosis
            [(0, 2609)] = new(0.061f, 0.097f, 0.088f, 0.097f),    // Eukrasian Prognosis
            [(0, 2612)] = new(0.085f, 0.135f, 0.122f, 0.135f),    // Haima
            [(0, 2613)] = new(0.058f, 0.091f, 0.083f, 0.091f),    // Panhaima
            [(0, 3365)] = new(0.080f, 0.127f, 0.115f, 0.127f),    // Holosakos
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 1362)] = new(0.100f, 0.158f, 0.143f, 0.158f),    // Divine Veil
            [(0, 1898)] = new(0.039f, 0.062f, 0.056f, 0.062f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(0, 1917)] = new(0.067f, 0.107f, 0.097f, 0.107f),    // Seraphic Veil
            [(0, 3892)] = new(0.108f, 0.171f, 0.155f, 0.171f),    // The Spire
            [(3595, 1921)] = new(0.081f, 0.128f, 0.116f, 0.128f), // Aspected Benefic, Neutral Sect
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
            [(0, 2697)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Improvised Finish
        },
        HealerHealing = 1255f,
        TankHealing = 950f,
        OtherHealing = 950f,
    };
}

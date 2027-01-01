using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class UmadDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.FlagrantFireSpread] = new(203_500, 126_100),
            [ActionId.FlagrantFireStack] = new(209_500, 125_900, Sharers: 4),
            [ActionId.DoubleTroubleTrapStack] = new(168_300, 102_400, Sharers: 3),
            [ActionId.IndulgentWill] = new(204_000, 127_400, PastBossDebuffs: true),
            [ActionId.IdyllicWill] = new(201_700, 130_600, PastBossDebuffs: true),
            [ActionId.Forsaken] = new(528_800, 333_700),
            [ActionId.LightOfJudgment] = new(408_400, 256_000),
            [ActionId.Spelldriver] = new(193_500, 119_700, Sharers: 3),
            [ActionId.Spellscatter] = new(188_000, 118_100),
            [ActionId.Spellwave] = new(187_800, 114_500),
            [ActionId.FutureSEnd_Resolve] = new(164_000, 101_300),
            [ActionId.PastSEnd_Resolve] = new(164_400, 103_000),
            [ActionId.FutureSEnd_CloneResolve] = new(163_300, 103_100, PastBossDebuffs: true),
            [ActionId.PastSEnd_CloneResolve] = new(163_900, 102_800, PastBossDebuffs: true),
            [ActionId.UltimaBlaster] = new(40_800, 25_600, PastBossDebuffs: true),
            [ActionId.UltimaBlasterCharge] = new(122_600, 77_300, PastBossDebuffs: true),
            [ActionId.ShockingImpact] = new(208_500, 134_200, Sharers: 8, PastBossDebuffs: true),
            [ActionId.ShockwaveCone] = new(213_100, 134_000, PastBossDebuffs: true),
            [ActionId.StompAMole] = new(218_900, 133_700, Sharers: 2, PastBossDebuffs: true),
            [ActionId.Cyclone] = new(213_600, 133_100, Sharers: 8),
            [ActionId.Earthquake_Cleanse] = new(81_800, 51_300),
            [ActionId.Nothingness] = new(22_300, 12_900),
            [ActionId.UmbraSmash] = new(10_200, 6_400),
            [ActionId.KnockDown] = new(192_200, 124_200, Sharers: 4),
            [ActionId.ThunderIII_Resolve] = new(892_400, 559_700, VulnBy: StatusId.LightningResistanceDownII, VulnTimes: 2.7f),
            [ActionId.GrandCross] = new(284_100, 179_000, PastBossDebuffs: true),
            [ActionId.DeathBolt] = new(215_200, 131_700, PastBossDebuffs: true),
            [ActionId.DeathBolt_Lie] = new(163_400, 101_100, Sharers: 3, PastBossDebuffs: true),
            [ActionId.DeathWave] = new(157_400, 101_600, Sharers: 3, PastBossDebuffs: true),
            [ActionId.DeathWave_Lie] = new(208_100, 136_400, PastBossDebuffs: true),
            [ActionId.Inferno_Visual] = new(223_500, 142_000, PastBossDebuffs: true),
            [ActionId.Tsunami_Visual] = new(224_000, 139_400, PastBossDebuffs: true),
            [ActionId.ForsakenP5Cast] = new(409_100, 256_000),
            [ActionId.ForsakenP5Raidwide] = new(304_000, 193_100),
            [ActionId.ForsakenBonds] = new(271_500, 176_400, Sharers: 8),
            [ActionId.ExaflareHit] = new(199_100, 124_900),
            [ActionId.ExaflareSpread] = new(163_000, 102_500),
            [ActionId.UltimaRepeaterHit] = new(123_200, 76_800),
            [ActionId.CelestriadFireIII] = new(168_300, 102_900, Sharers: 2),
            [ActionId.CelestriadBlizzardIII] = new(163_400, 100_600, Sharers: 2),
            [ActionId.CelestriadThunderIII] = new(158_000, 102_800, Sharers: 2),
            [ActionId.ChaoticFlood] = new(72_000, 44_800, Sharers: 8),
            [ActionId.Flare] = new(562_300, 352_600),
            [ActionId.ChaoticFlare] = new(559_100, 350_700, Sharers: 2),
            [ActionId.Holy] = new(161_000, 101_000),
            [ActionId.FlareDiffusion] = new(557_500, 349_600),
            [ActionId.ChaoticHoly] = new(1_664_300, 1_043_800),
            [ActionId.UltimaUpsurge] = new(213_600, 134_900),
            [ActionId.UltimateEmbrace] = new(1_955_600, 1_226_400, Sharers: 2),
            [ActionId.AutoAttack2] = new(146_100, 91_600),
            [ActionId.AutoAttack1] = new(145_900, 91_500),
            [ActionId.WhiteAntilight] = new(999, 999, Exact: true, LeavesOne: true),
            [ActionId.BlackAntilight] = new(999, 999, Exact: true, LeavesOne: true),
            [ActionId.FellForcesTanks] = new(668_100, 419_000, Sharers: 2),
            [ActionId.FellForcesHealers] = new(79_800, 35_400, Sharers: 2),
            [ActionId.FellForcesDps] = new(86_900, 54_500, Sharers: 4),
        },
        Magic = new(1.037f, 1.037f, 0.963f),
        Physical = new(0.909f, 0.964f, 1.036f),    // UNVERIFIED
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 325_047, [JobId.Warrior] = 325_290, [JobId.DarkKnight] = 325_047, [JobId.Gunbreaker] = 325_090,
            [JobId.WhiteMage] = 205_207, [JobId.Scholar] = 205_237, [JobId.Astrologian] = 205_177, [JobId.Sage] = 205_177,
            [JobId.Monk] = 226_688, [JobId.Dragoon] = 227_550, [JobId.Ninja] = 226_578, [JobId.Samurai] = 226_588, [JobId.Reaper] = 227_550, [JobId.Viper] = 226_698,
            [JobId.Bard] = 226_488, [JobId.Machinist] = 226_488, [JobId.Dancer] = 226_458,
            [JobId.BlackMage] = 205_177, [JobId.Summoner] = 205_177, [JobId.RedMage] = 205_237, [JobId.Pictomancer] = 205_177,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.140f, 0.221f, 0.200f, 0.221f),   // Adloquium
            [(37013, 297)] = new(0.090f, 0.143f, 0.129f, 0.143f), // Concitation
            [(37016, 297)] = new(0.108f, 0.172f, 0.155f, 0.172f), // Accession
            [(185, 1918)] = new(0.140f, 0.221f, 0.200f, 0.221f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.134f, 0.212f, 0.192f, 0.212f),    // Divine Benison
            [(0, 1889)] = new(0.103f, 0.163f, 0.147f, 0.163f),    // Celestial Intersection
            [(37030, 1921)] = new(0.096f, 0.152f, 0.137f, 0.152f),// Helios Conjunction, Neutral Sect
            [(0, 2607)] = new(0.135f, 0.215f, 0.194f, 0.215f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.140f, 0.221f, 0.200f, 0.221f),    // Differential Diagnosis
            [(0, 2609)] = new(0.091f, 0.144f, 0.130f, 0.144f),    // Eukrasian Prognosis
            [(0, 2612)] = new(0.081f, 0.128f, 0.116f, 0.128f),    // Haima
            [(0, 2613)] = new(0.054f, 0.085f, 0.077f, 0.085f),    // Panhaima
            [(0, 3365)] = new(0.076f, 0.121f, 0.109f, 0.121f),    // Holosakos
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 3687)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Tempera Grassa
            [(0, 1362)] = new(0.100f, 0.158f, 0.143f, 0.158f),    // Divine Veil
            [(0, 3830)] = new(0.202f, 0.320f, 0.290f, 0.320f),    // Guardian
            [(0, 2680)] = new(0.081f, 0.128f, 0.115f, 0.128f),    // Stem the Tide
            [(0, 1898)] = new(0.038f, 0.060f, 0.054f, 0.060f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(37015, 297)] = new(0.167f, 0.265f, 0.240f, 0.265f), // Manifestation
            [(37015, 1918)] = new(0.167f, 0.265f, 0.240f, 0.265f),// Manifestation, Catalyze
            [(0, 1917)] = new(0.065f, 0.102f, 0.093f, 0.102f),    // Seraphic Veil
            [(0, 3903)] = new(0.103f, 0.164f, 0.148f, 0.164f),    // Divine Aura
            [(0, 3892)] = new(0.103f, 0.164f, 0.148f, 0.164f),    // The Spire
            [(3595, 1921)] = new(0.097f, 0.154f, 0.139f, 0.154f), // Aspected Benefic, Neutral Sect
            [(0, 2697)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Improvised Finish
        },
        HealerHealing = 8400f,
        TankHealing = 6370f,
        OtherHealing = 6350f,
    };
}

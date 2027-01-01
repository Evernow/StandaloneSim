using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class FruDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.WingsBusterLight] = new(700_200, 448_300),
            [ActionId.WingsBusterDark] = new(721_400, 461_900),
            [ActionId.PandoraAutoAttack] = new(94_800, 60_500),
            [ActionId.FatebreakerAutoAttack] = new(95_100, 60_300),
            [ActionId.UsurperAutoAttack] = new(95_500, 60_500),
            [ActionId.OracleAutoAttack] = new(95_500, 60_500),
            [ActionId.UsurperP4AutoAttack] = new(94_800, 60_100),
            [ActionId.OracleP4AutoAttack] = new(94_800, 60_100),
            [ActionId.FireTowerTwo] = new(44_300, 28_400),
            [ActionId.FireTowerThree] = new(44_900, 28_800),
            [ActionId.FireTowerFour] = new(44_500, 29_300),
            [ActionId.LightningTowerTwo] = new(44_500, 28_500),
            [ActionId.LightningTowerThree] = new(44_500, 28_500),
            [ActionId.LightningTowerFour] = new(45_100, 28_900),
            [ActionId.FireTowerOne] = new(42_100, 27_000),
            [ActionId.LightningTowerOne] = new(42_600, 27_300),
            [ActionId.FallOfFaithSinsmite] = new(116_300, 76_500, PastBossDebuffs: true),
            [ActionId.BowShock] = new(117_200, 74_300, PastBossDebuffs: true),
            [ActionId.CyclonicBreakFirst] = new(89_500, 53_100),
            [ActionId.CyclonicBreakSinsmoke] = new(87_900, 55_300),
            [ActionId.CyclonicBreakSinsmite] = new(86_500, 56_300),
            [ActionId.Sinblaze] = new(116_600, 75_100, PastBossDebuffs: true),
            [ActionId.SinboundFire] = new(115_800, 73_900),
            [ActionId.SinboundThunder] = new(115_800, 75_000),
            [ActionId.BoundOfFaithSinsmoke] = new(117_700, 75_100),
            [ActionId.PowderMarkTrail] = new(1_031_500, 660_400),
            [ActionId.BurnMark] = new(430_200, 275_400),
            [ActionId.BurnishedGlory] = new(141_600, 89_300),
            [ActionId.EdgeOfOblivion] = new(58_600, 37_400, PastBossDebuffs: true),
            [ActionId.DarkestDance] = new(1_037_900, 664_500),
            [ActionId.DarkestDanceKnockback] = new(15_100, 9_400),
            [ActionId.HouseOfLight] = new(117_400, 74_900),
            [ActionId.PathOfLight] = new(116_700, 75_900),
            [ActionId.DiamondDust] = new(189_000, 121_100),
            [ActionId.FrigidStone] = new(116_100, 75_900),
            [ActionId.HouseOfLightDiamondDust] = new(116_300, 74_600),
            [ActionId.HeavenlyStrike] = new(29_300, 18_700),
            [ActionId.SinboundHoly] = new(65_700, 42_100),
            [ActionId.LightRampant] = new(187_600, 120_900),
            [ActionId.BrightHunger] = new(44_300, 27_900),
            [ActionId.PowerfulLight] = new(116_800, 74_600),
            [ActionId.LuminousHammer] = new(21_700, 13_800),
            [ActionId.BanishPairs] = new(86_000, 56_100, PastBossDebuffs: true),
            [ActionId.BanishSpread] = new(87_900, 56_400),
            [ActionId.SinboundMeltdownFirst] = new(117_700, 77_200),
            [ActionId.DarklitDragonsong] = new(187_500, 120_500),
            [ActionId.LongingOfTheLost] = new(103_800, 65_900),
            [ActionId.AkhMornUsurperHit] = new(262_000, 167_600, RestOthers: 37_600, RestTanks: 23_800),
            [ActionId.TidalLightRest] = new(138_900, 88_900),
            [ActionId.UltimateRelativity] = new(185_500, 120_500),
            [ActionId.DarkWater] = new(74_300, 47_000),
            [ActionId.DarkEruption] = new(73_300, 47_000),
            [ActionId.DarkFire] = new(146_900, 93_700),
            [ActionId.UnholyDarkness] = new(97_300, 63_100),
            [ActionId.DarkAero] = new(25_400, 16_000),
            [ActionId.Quietus] = new(19_700, 12_900),
            [ActionId.ShockwavePulsar] = new(151_500, 98_000),
            [ActionId.SomberDanceFar] = new(429_400, 275_000),
            [ActionId.SomberDanceNear] = new(13_310_000, 8_522_100),
            [ActionId.ShellCrusher] = new(115_200, 73_700),
            [ActionId.SpiritTaker] = new(70_300, 41_100),
            [ActionId.Apocalypse] = new(138_300, 88_600),
            [ActionId.CrystallizeTimeOracle] = new(184_400, 119_100),
            [ActionId.AkhMornOracleHit] = new(262_000, 170_500, RestOthers: 37_800, RestTanks: 23_800),
            [ActionId.FulgentBlade] = new(184_700, 111_400),
            [ActionId.PathOfLightRest] = new(136_800, 87_600),
            [ActionId.PathOfDarknessRest] = new(141_200, 90_400),
            [ActionId.AkhMornPandoraLeft] = new(187_500, 120_000),
            [ActionId.AkhMornPandoraRight] = new(187_700, 119_800),
            [ActionId.WingsCleaveLight] = new(727_600, 465_800),
            [ActionId.WingsCleaveDark] = new(709_900, 454_500),
            [ActionId.CruelPathOfLight] = new(111_400, 72_000),
            [ActionId.CruelPathOfDarkness] = new(110_900, 71_900),
            [ActionId.ParadiseTowerExplosion] = new(44_300, 27_900),
            [ActionId.PandorasBox] = new(768_000, 487_600),
            [ActionId.HallowedWingsKnockback] = new(68_600, 127_100),
        },
        Bleeds = new Dictionary<ushort, RawHit>
        {
            [1150] = new(4_700, 3_000),
            [StatusId.BurnishedGloryBleeding] = new(85_400, 54_600),
        },
        Magic = new(1.029f, 1.030f, 0.972f),
        Physical = new(0.918f, 0.972f, 1.029f),
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 233_113, [JobId.Warrior] = 234_044, [JobId.DarkKnight] = 233_113, [JobId.Gunbreaker] = 233_156,
            [JobId.WhiteMage] = 146_934, [JobId.Scholar] = 146_573, [JobId.Astrologian] = 146_934, [JobId.Sage] = 146_904,
            [JobId.Monk] = 162_786, [JobId.Dragoon] = 163_467, [JobId.Ninja] = 162_646, [JobId.Samurai] = 162_746, [JobId.Reaper] = 163_136, [JobId.Viper] = 162_766,
            [JobId.Bard] = 162_194, [JobId.Machinist] = 162_495, [JobId.Dancer] = 162_435,
            [JobId.BlackMage] = 145_158, [JobId.Summoner] = 146_693, [JobId.RedMage] = 147_325, [JobId.Pictomancer] = 147_295,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.135f, 0.215f, 0.194f, 0.215f),   // Adloquium
            [(37013, 297)] = new(0.088f, 0.140f, 0.127f, 0.141f), // Concitation
            [(37016, 297)] = new(0.106f, 0.169f, 0.153f, 0.169f), // Accession
            [(185, 1918)] = new(0.135f, 0.215f, 0.194f, 0.215f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.133f, 0.211f, 0.190f, 0.211f),    // Divine Benison
            [(0, 1889)] = new(0.098f, 0.155f, 0.140f, 0.156f),    // Celestial Intersection
            [(37030, 1921)] = new(0.091f, 0.145f, 0.131f, 0.145f),// Helios Conjunction, Neutral Sect
            [(0, 2607)] = new(0.134f, 0.213f, 0.192f, 0.213f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.135f, 0.215f, 0.194f, 0.215f),    // Differential Diagnosis
            [(0, 2609)] = new(0.089f, 0.142f, 0.128f, 0.142f),    // Eukrasian Prognosis
            [(0, 2613)] = new(0.053f, 0.084f, 0.076f, 0.084f),    // Panhaima
            [(0, 3365)] = new(0.073f, 0.117f, 0.105f, 0.117f),    // Holosakos
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 3687)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Tempera Grassa
            [(0, 1362)] = new(0.100f, 0.159f, 0.143f, 0.159f),    // Divine Veil
            [(0, 2680)] = new(0.079f, 0.125f, 0.113f, 0.126f),    // Stem the Tide
            [(0, 1898)] = new(0.036f, 0.058f, 0.052f, 0.058f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(37015, 297)] = new(0.162f, 0.258f, 0.233f, 0.259f), // Manifestation
            [(37015, 1918)] = new(0.162f, 0.258f, 0.233f, 0.259f),// Manifestation, Catalyze
            [(0, 1917)] = new(0.063f, 0.100f, 0.090f, 0.100f),    // Seraphic Veil
            [(0, 3903)] = new(0.100f, 0.159f, 0.144f, 0.160f),    // Divine Aura
            [(0, 3892)] = new(0.100f, 0.159f, 0.144f, 0.160f),    // The Spire
            [(3595, 1921)] = new(0.094f, 0.149f, 0.135f, 0.150f), // Aspected Benefic, Neutral Sect
            [(0, 2612)] = new(0.075f, 0.120f, 0.108f, 0.120f),    // Haima
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 2697)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Improvised Finish
            [(0, 3830)] = new(0.184f, 0.293f, 0.264f, 0.293f),    // Guardian
        },
        HealerHealing = 5850f,
        TankHealing = 4300f,
        OtherHealing = 4500f,
    };
}

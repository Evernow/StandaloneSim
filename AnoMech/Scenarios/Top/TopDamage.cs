using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Scenarios.Top;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class TopDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.AutoAttackP1] = new(57_800, 36_700),
            [ActionId.StorageViolationSolo] = new(33_600, 21_300),
            [ActionId.BlasterAoe] = new(32_300, 20_600),
            [ActionId.OptimizedFireIII] = new(30_700, 19_500),
            [ActionId.Spotlight] = new(54_000, 34_300, Sharers: 4),
            [ActionId.SniperCannon] = new(74_500, 47_300),
            [ActionId.HighPoweredSniperCannon] = new(74_000, 46_700, Sharers: 2),
            [ActionId.HelloWorld] = new(74_000, 46_500),
            [ActionId.CriticalOverflowBug] = new(40_600, 25_600),
            [ActionId.CriticalSynchronizationBug] = new(40_600, 25_500, Sharers: 2),
            // Goes off at both ends at once, the second on those the first left vulnerable: the average of the two.
            [ActionId.HwTetherBreak] = new(12_200, 7_700),
            [ActionId.CriticalError] = new(88_500, 56_100),
            [ActionId.AutoAttackP3] = new(57_900, 36_800),
            [ActionId.Unknown7c02] = new(57_500, 36_500),
            [ActionId.OversampledWaveCannonAoe] = new(47_500, 30_200),
            [ActionId.P4WaveCannonProtean] = new(36_600, 23_100),
            [ActionId.P4WaveCannonStack] = new(53_400, 34_100, Sharers: 4),
            [ActionId.BlueScreenAoe] = new(74_000, 46_900),
            [ActionId.RunMiDeltaVersion] = new(132_500, 83_800),
            [ActionId.BeyondDefenseAOE] = new(32_800, 18_600),
            [ActionId.PilePitch] = new(47_200, 29_700, Sharers: 3),
            [ActionId.HelloNearWorld] = new(47_700, 29_900),
            [ActionId.HelloNearWorldJump] = new(47_500, 29_700),
            [ActionId.HelloDistantWorld] = new(47_500, 30_100),
            [ActionId.HelloDistantWorldJump] = new(47_600, 30_500),
            [ActionId.RunMiSigmaVersion] = new(132_500, 83_200),
            [ActionId.HyperPulseSigma] = new(68_200, 42_900),
            [ActionId.WaveCannonAoe] = new(68_100, 44_000),
            [ActionId.StorageViolationPair] = new(33_700, 21_500),
            [ActionId.RunMiOmegaVersion] = new(132_300, 83_200),
            [ActionId.OmegaBlasterAoe] = new(47_100, 30_200),
            [ActionId.SolarRay_81AD] = new(450_000, 285_500),
            [ActionId.SolarRay_7B02] = new(455_000, 288_700),
            [ActionId.BlindFaithSuccess] = new(69_700, 45_000, PastBossDebuffs: true),
            [ActionId.CosmoMemory] = new(372_700, 235_600),
            [ActionId.FlashGale] = new(57_900, 36_800),
            [ActionId.CosmoDive_7BA7] = new(416_000, 264_200),
            [ActionId.CosmoDive_7BA8] = new(94_600, 60_000, Sharers: 6),
            [ActionId.WaveCannonProtean] = new(84_800, 53_400),
            [ActionId.WaveCannonWildCharge] = new(545_000, 346_400, RestOthers: 108_400, RestTanks: 68_500), // UNVERIFIED: a non-tank in front and a tank behind, by the ratio of the other hits
            [ActionId.CosmoMeteorSpread] = new(101_400, 65_300),
            [ActionId.CosmoMeteorStack] = new(53_500, 30_500, Sharers: 5),
            [ActionId.CosmoMeteorFlare] = new(65_000, 41_300, RestOthers: 6_900, RestTanks: 4_400, AtOnce: 3),
            [ActionId.MagicNumber] = new(284_000, 180_800),
        },
        Magic = new(1.035f, 1.035f, 0.965f),
        Physical = new(0.913f, 0.970f, 1.030f),    // UNVERIFIED
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 117_445, [JobId.Warrior] = 116_488, [JobId.DarkKnight] = 116_269, [JobId.Gunbreaker] = 116_269,
            [JobId.WhiteMage] = 74_737, [JobId.Scholar] = 74_203, [JobId.Astrologian] = 74_033, [JobId.Sage] = 74_203,
            [JobId.Monk] = 81_837, [JobId.Dragoon] = 81_696, [JobId.Ninja] = 81_121, [JobId.Samurai] = 81_005, [JobId.Reaper] = 81_671, [JobId.Viper] = 81_065,
            [JobId.Bard] = 81_177, [JobId.Machinist] = 81_639, [JobId.Dancer] = 81_055,
            [JobId.BlackMage] = 74_227, [JobId.Summoner] = 74_081, [JobId.RedMage] = 74_227, [JobId.Pictomancer] = 74_203,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.127f, 0.200f, 0.183f, 0.200f),   // Adloquium
            [(186, 297)] = new(0.074f, 0.117f, 0.107f, 0.117f),   // Succor
            [(185, 1918)] = new(0.127f, 0.200f, 0.183f, 0.200f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.123f, 0.193f, 0.176f, 0.193f),    // Divine Benison
            [(0, 1889)] = new(0.092f, 0.144f, 0.131f, 0.144f),    // Celestial Intersection
            [(3601, 1921)] = new(0.088f, 0.138f, 0.126f, 0.138f), // Aspected Helios, Neutral Sect
            [(0, 2607)] = new(0.126f, 0.198f, 0.181f, 0.198f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.127f, 0.200f, 0.183f, 0.200f),    // Differential Diagnosis
            [(0, 2609)] = new(0.077f, 0.120f, 0.110f, 0.120f),    // Eukrasian Prognosis
            [(0, 3365)] = new(0.072f, 0.113f, 0.103f, 0.113f),    // Holosakos
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 3687)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Tempera Grassa
            [(0, 1362)] = new(0.101f, 0.158f, 0.144f, 0.158f),    // Divine Veil
            [(0, 2680)] = new(0.077f, 0.120f, 0.110f, 0.121f),    // Stem the Tide
            [(0, 1898)] = new(0.036f, 0.056f, 0.051f, 0.056f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(0, 1917)] = new(0.059f, 0.093f, 0.084f, 0.093f),    // Seraphic Veil
            [(0, 3892)] = new(0.094f, 0.148f, 0.135f, 0.148f),    // The Spire
            [(3595, 1921)] = new(0.088f, 0.139f, 0.127f, 0.139f), // Aspected Benefic, Neutral Sect
            [(0, 2612)] = new(0.071f, 0.111f, 0.101f, 0.111f),    // Haima
            [(0, 2613)] = new(0.047f, 0.074f, 0.068f, 0.074f),    // Panhaima
            [(0, 2697)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Improvised Finish
        },
        HealerHealing = 2750f,
        TankHealing = 2140f,
        OtherHealing = 2120f,
    };
}

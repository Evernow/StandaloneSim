using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class M12sDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.TheFixer] = new(387_400, 246_300),
            [ActionId.LindwurmAutoAttack] = new(125_100, 79_300),
            [ActionId.MortalSlayerSpread] = new(189_300, 118_200, PastBossDebuffs: true),
            [ActionId.MortalSlayerTank] = new(942_500, 597_300, PastBossDebuffs: true),
            [ActionId.RavenousReachCone] = new(220_900, 140_200),
            [ActionId.DramaticLysisSpread] = new(299_300, 190_800),
            [ActionId.FourthWallFusionStack] = new(300_100, 190_900, Sharers: 4),
            [ActionId.VisceralBurst] = new(712_900, 451_800, AtOnce: 2),
            [ActionId.FourthWallFusionBurst] = new(172_200, 109_100, Sharers: 6),
            [ActionId.RoilingMassAlpha] = new(35_300, 21_900, PastBossDebuffs: true),
            [ActionId.RoilingMassBeta] = new(35_100, 22_000, PastBossDebuffs: true),
            [ActionId.DramaticLysisChain] = new(131_900, 84_200),
            [ActionId.DramaticLysisChainRing] = new(133_400, 79_200),
            [ActionId.SplattershedHits] = new(188_000, 119_300),
            [ActionId.DramaticLysisMetamitosis] = new(35_500, 22_500),
            // Three times as much on whoever the cells hit first.
            [ActionId.Metamitosis] = new(17_700, 11_200),
            [ActionId.SplitScourge] = new(704_400, 446_400),
            [ActionId.VenomousScourge] = new(176_300, 113_800),
            [ActionId.CellShedding] = new(85_100, 53_400),
            [ActionId.SlaughtershedHits] = new(256_000, 161_000),
            [ActionId.SlaughtershedSpread] = new(173_500, 109_800),
            [ActionId.SlaughtershedStack] = new(172_700, 110_900, Sharers: 4),
            [ActionId.RaptorKnuckles] = new(35_400, 20_600),
            [ActionId.RefreshingOverkillSurvived] = new(190_500, 120_600),
            [ActionId.LindwurmIIAutoAttack] = new(125_700, 79_700),
            [ActionId.ArcadiaAflame] = new(353_400, 223_700),
            [ActionId.TopTierSlam] = new(189_600, 120_200, Sharers: 2, PastBossDebuffs: true),
            [ActionId.MightyMagic] = new(191_600, 121_700),
            [ActionId.DoubleSobatThenAhead] = new(867_900, 549_500, Sharers: 2),
            [ActionId.DoubleSobatThenLeft] = new(867_900, 549_500, Sharers: 2),
            [ActionId.DoubleSobatThenBehind] = new(867_900, 549_500, Sharers: 2),
            [ActionId.DoubleSobatThenRight] = new(867_900, 549_500, Sharers: 2),
            [ActionId.EsotericFinisher] = new(794_000, 503_200),
            [ActionId.FirefallSplash] = new(141_200, 91_100),
            [ActionId.ScaldingWaves] = new(141_300, 89_200),
            [ActionId.ScaldingWavesReenacted] = new(189_800, 119_600),
            [ActionId.ManaBurst] = new(141_700, 87_900),
            [ActionId.HeavySlam] = new(144_800, 88_400, Sharers: 4, PastBossDebuffs: true),
            [ActionId.HeavySlamReenacted] = new(177_000, 111_800, Sharers: 4),
            [ActionId.TimelessSpite] = new(173_100, 113_000, Sharers: 2),
            [ActionId.BloodyBurst] = new(201_100, 383_900),
            [ActionId.WailingWave] = new(187_700, 122_100, Sharers: 4),
            [ActionId.IdyllicDream] = new(300_100, 188_000),
            [ActionId.LindwurmsMeteor] = new(301_100, 190_500),
            [ActionId.ArcadianArcanum] = new(191_200, 119_500),
            [ActionId.ManaBurstVision] = new(175_500, 110_900),
            [ActionId.HeavySlamVision] = new(176_300, 113_200, Sharers: 4, PastBossDebuffs: true),
            [ActionId.CosmicKiss] = new(35_300, 22_400),
            [ActionId.LindwurmsDark] = new(88_000, 55_600),
            [ActionId.LindwurmsGlare] = new(88_100, 56_200),
            [ActionId.LindwurmsThunder] = new(89_300, 56_400),
            [ActionId.ArcadianHell] = new(185_400, 113_600),
            [ActionId.ArcadianHellFour] = new(17_800, 11_000, PastBossDebuffs: true, AtOnce: 4),
            [ActionId.ArcadianHellEight] = new(17_600, 11_300, PastBossDebuffs: true, AtOnce: 8),
            // An orb with nobody on its side: as much as a green one.
            [ActionId.ArmySlayerSpread] = new(186_400, 118_200, PastBossDebuffs: true),
            [ActionId.ArmySlayerTank] = new(186_400, 118_200, PastBossDebuffs: true),
        },
        Bleeds = new Dictionary<ushort, RawHit>
        {
            [StatusId.SustainedDamage] = new(40_200, 40_800),
        },
        Magic = new(1.040f, 1.040f, 0.961f),
        Physical = new(0.909f, 0.964f, 1.036f),
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 325_133, [JobId.Warrior] = 325_290, [JobId.DarkKnight] = 325_047, [JobId.Gunbreaker] = 325_090,
            [JobId.WhiteMage] = 204_485, [JobId.Scholar] = 204_455, [JobId.Astrologian] = 204_485, [JobId.Sage] = 205_177,
            [JobId.Monk] = 226_748, [JobId.Dragoon] = 227_580, [JobId.Ninja] = 226_548, [JobId.Samurai] = 226_648, [JobId.Reaper] = 227_520, [JobId.Viper] = 226_698,
            [JobId.Bard] = 226_428, [JobId.Machinist] = 226_458, [JobId.Dancer] = 226_428,
            [JobId.BlackMage] = 205_177, [JobId.Summoner] = 205_207, [JobId.RedMage] = 205_237, [JobId.Pictomancer] = 205_177,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.139f, 0.220f, 0.199f, 0.220f),   // Adloquium
            [(37013, 297)] = new(0.089f, 0.141f, 0.128f, 0.141f), // Concitation
            [(37016, 297)] = new(0.111f, 0.176f, 0.158f, 0.175f), // Accession
            [(185, 1918)] = new(0.139f, 0.220f, 0.199f, 0.220f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.135f, 0.214f, 0.193f, 0.214f),    // Divine Benison
            [(0, 1889)] = new(0.102f, 0.162f, 0.146f, 0.161f),    // Celestial Intersection
            [(37030, 1921)] = new(0.095f, 0.151f, 0.137f, 0.151f),// Helios Conjunction, Neutral Sect
            [(0, 2607)] = new(0.153f, 0.243f, 0.220f, 0.243f),    // Eukrasian Diagnosis
            [(0, 2609)] = new(0.090f, 0.143f, 0.129f, 0.142f),    // Eukrasian Prognosis
            [(0, 3365)] = new(0.076f, 0.121f, 0.109f, 0.121f),    // Holosakos
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 3687)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Tempera Grassa
            [(0, 1362)] = new(0.100f, 0.159f, 0.143f, 0.158f),    // Divine Veil
            [(0, 3830)] = new(0.202f, 0.321f, 0.290f, 0.320f),    // Guardian
            [(0, 2680)] = new(0.083f, 0.131f, 0.118f, 0.131f),    // Stem the Tide
            [(0, 1898)] = new(0.038f, 0.060f, 0.054f, 0.060f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(37015, 297)] = new(0.166f, 0.264f, 0.239f, 0.264f), // Manifestation
            [(37015, 1918)] = new(0.166f, 0.264f, 0.239f, 0.264f),// Manifestation, Catalyze
            [(0, 1917)] = new(0.064f, 0.102f, 0.092f, 0.102f),    // Seraphic Veil
            [(0, 3903)] = new(0.103f, 0.163f, 0.147f, 0.163f),    // Divine Aura
            [(0, 3892)] = new(0.103f, 0.163f, 0.147f, 0.163f),    // The Spire
            [(3595, 1921)] = new(0.096f, 0.153f, 0.138f, 0.153f), // Aspected Benefic, Neutral Sect
            [(0, 2608)] = new(0.139f, 0.220f, 0.199f, 0.220f),    // Differential Diagnosis
            [(0, 2612)] = new(0.077f, 0.122f, 0.110f, 0.122f),    // Haima
            [(0, 2613)] = new(0.051f, 0.082f, 0.074f, 0.081f),    // Panhaima
            [(0, 2697)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Improvised Finish
        },
        HealerHealing = 8350f,
        TankHealing = 6150f,
        OtherHealing = 6350f,
    };
}

using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Ass.AssConstants;

namespace AnoMech.Scenarios.Ass;

// Raw, on the normal difficulty: before anyone's mitigation, everyone else's first, then a tank's.
internal static class AssDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.AutoAttack] = new(23_000, 13_400),
            [ActionId.ShowOfStrength] = new(53_800, 33_100),
            [ActionId.FiresteelFracture] = new(173_400, 98_800),
            [ActionId.FiresteelStrikeFirst] = new(16_400, 9_600),
            [ActionId.FiresteelStrikeSecond] = new(16_400, 9_600),
            // The one it's aimed at stands behind another, who takes the brunt.
            [ActionId.BlessedBeaconFirst] = new(14_600, 8_600, RestOthers: 42_000, RestTanks: 25_400),
            [ActionId.BlessedBeaconSecond] = new(14_600, 8_600, RestOthers: 42_000, RestTanks: 25_400),
            [ActionId.LaserBreak] = new(16_700, 10_000, PastBossDebuffs: true),
            [ActionId.InfernWaveCone] = new(30_000, 17_800, PastBossDebuffs: true),
        },
        Magic = new(1.029f, 1.029f, 0.970f),
        Physical = new(0.913f, 0.970f, 1.030f),    // UNVERIFIED
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 116_304, [JobId.Warrior] = 114_689, [JobId.DarkKnight] = 116_269, [JobId.Gunbreaker] = 114_539,
            [JobId.WhiteMage] = 72_793, [JobId.Scholar] = 72_793, [JobId.Astrologian] = 72_793, [JobId.Sage] = 74_033,
            [JobId.Monk] = 81_060, [JobId.Dragoon] = 79_363, [JobId.Ninja] = 79_712, [JobId.Samurai] = 81_030, [JobId.Reaper] = 80_991, [JobId.Viper] = 79_850,
            [JobId.Bard] = 80_569, [JobId.Machinist] = 80_302, [JobId.Dancer] = 79_719,
            [JobId.BlackMage] = 72_793, [JobId.Summoner] = 72_162, [JobId.RedMage] = 71_870, [JobId.Pictomancer] = 71_724,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.128f, 0.201f, 0.183f, 0.204f),   // Adloquium
            [(186, 297)] = new(0.076f, 0.120f, 0.109f, 0.122f),   // Succor
            [(185, 1918)] = new(0.131f, 0.207f, 0.188f, 0.210f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.129f, 0.203f, 0.185f, 0.206f),    // Divine Benison
            [(0, 1889)] = new(0.095f, 0.151f, 0.137f, 0.153f),    // Celestial Intersection
            [(3601, 1921)] = new(0.091f, 0.143f, 0.131f, 0.145f), // Aspected Helios, Neutral Sect
            [(0, 2607)] = new(0.133f, 0.210f, 0.191f, 0.213f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.131f, 0.207f, 0.188f, 0.210f),    // Differential Diagnosis
            [(0, 2609)] = new(0.077f, 0.121f, 0.110f, 0.123f),    // Eukrasian Prognosis
            [(0, 2612)] = new(0.077f, 0.121f, 0.110f, 0.123f),    // Haima
            [(0, 2613)] = new(0.050f, 0.080f, 0.073f, 0.081f),    // Panhaima
            [(0, 3365)] = new(0.071f, 0.113f, 0.103f, 0.114f),    // Holosakos
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 3687)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Tempera Grassa
            [(0, 1362)] = new(0.101f, 0.159f, 0.145f, 0.161f),    // Divine Veil
            [(0, 2680)] = new(0.078f, 0.123f, 0.112f, 0.124f),    // Stem the Tide
            [(0, 1898)] = new(0.036f, 0.057f, 0.052f, 0.058f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(0, 1917)] = new(0.061f, 0.096f, 0.087f, 0.097f),    // Seraphic Veil
            [(0, 3892)] = new(0.097f, 0.153f, 0.139f, 0.155f),    // The Spire
            [(3595, 1921)] = new(0.091f, 0.144f, 0.131f, 0.146f), // Aspected Benefic, Neutral Sect
            [(0, 2697)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Improvised Finish
        },
        HealerHealing = 2800f,
        TankHealing = 2100f,
        OtherHealing = 2100f,
    };
}

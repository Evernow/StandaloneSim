using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Uwu.UwuConstants;

namespace AnoMech.Scenarios.Uwu;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class UwuDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            // The primals' as they are in Ultima's phase, a tenth more than on their own; nothing on Ultima weakens them.
            [ActionId.MistralShriek] = new(16_100, 10_450, PastBossDebuffs: true),
            // In full on the front one, a tank.
            [ActionId.MistralSongSuparnaChirada] = new(5_400, 18_800, PastBossDebuffs: true, RestOthers: 5_400, RestTanks: 3_500),
            [ActionId.Mesohigh] = new(4_300, 2_750, PastBossDebuffs: true),
            [ActionId.SuperCyclone1] = new(1_550, 960, PastBossDebuffs: true),
            [ActionId.SuperCyclone2] = new(12_600, 7_900, PastBossDebuffs: true),
            [ActionId.FlamingCrush] = new(8_770, 5_570, Sharers: 8, PastBossDebuffs: true),
            [ActionId.InfernoHowl] = new(2_540, 1_610),
            [ActionId.InfernalFetters] = new(3_690, 2_250),
            // Between Titan's own and that of Ultima's phase.
            [ActionId.Tumult] = new(3_350, 2_090),
            [ActionId.TitanAutoAttack] = new(7_900, 5_000),
            [ActionId.GeocrushJump] = new(6_250, 3_900),
            [ActionId.Upheaval] = new(4_930, 3_100),
            [ActionId.LandslideLine] = new(14_500, 9_200),
            [ActionId.LandslideAwaken] = new(13_900, 8_800),
            [ActionId.LandslideLineUltima] = new(14_500, 9_200),   // UNVERIFIED: Titan's
            [ActionId.UltimaAttack] = new(8_260, 5_250),
            [ActionId.ViscousAetheroplasmUltima] = new(7_900, 5_000),
            [ActionId.ViscousAetheroplasmEffect] = new(8_650, 5_200, Sharers: 8),
            [ActionId.HomingLasers] = new(58_300, 37_000),
            [ActionId.TankPurge] = new(15_100, 9_400),
            [ActionId.Aetheroplasm] = new(10_100, 6_300),
        },
        // The same on tanks as on anyone.
        Bleeds = new Dictionary<ushort, RawHit>
        {
            [StatusId.InfernalFetters] = new(525, 525),
            [StatusId.AccursedFlame] = new(1_030, 1_030),
            [StatusId.SearingWind] = new(795, 795),
        },
        Magic = new(1.034f, 1.035f, 0.965f),
        Physical = new(0.913f, 0.970f, 1.030f),    // UNVERIFIED
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 26_068, [JobId.Warrior] = 26_190, [JobId.DarkKnight] = 26_086, [JobId.Gunbreaker] = 26_068,
            [JobId.WhiteMage] = 17_283, [JobId.Scholar] = 17_283, [JobId.Astrologian] = 17_283, [JobId.Sage] = 17_297,
            [JobId.Monk] = 19_048, [JobId.Dragoon] = 19_371, [JobId.Ninja] = 19_014, [JobId.Samurai] = 19_017, [JobId.Reaper] = 19_371, [JobId.Viper] = 19_051,
            [JobId.Bard] = 18_949, [JobId.Machinist] = 18_977, [JobId.Dancer] = 18_949,
            [JobId.BlackMage] = 17_297, [JobId.Summoner] = 17_297, [JobId.RedMage] = 17_269, [JobId.Pictomancer] = 17_283,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.138f, 0.209f, 0.189f, 0.209f),   // Adloquium
            [(186, 297)] = new(0.088f, 0.133f, 0.121f, 0.133f),   // Succor
            [(185, 1918)] = new(0.144f, 0.217f, 0.197f, 0.217f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.202f, 0.305f, 0.276f, 0.305f),    // Divine Benison
            [(0, 2607)] = new(0.140f, 0.212f, 0.192f, 0.212f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.144f, 0.217f, 0.197f, 0.217f),    // Differential Diagnosis
            [(0, 2609)] = new(0.088f, 0.132f, 0.120f, 0.132f),    // Eukrasian Prognosis
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 1362)] = new(0.100f, 0.151f, 0.137f, 0.151f),    // Divine Veil
            [(0, 1898)] = new(0.055f, 0.083f, 0.075f, 0.083f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(0, 3892)] = new(0.153f, 0.231f, 0.210f, 0.231f),    // The Spire
            [(0, 2612)] = new(0.115f, 0.174f, 0.157f, 0.174f),    // Haima
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
        },
        HealerHealing = 1000f,
        TankHealing = 757f,
        OtherHealing = 760f,
    };
}

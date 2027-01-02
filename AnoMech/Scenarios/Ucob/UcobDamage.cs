using System.Collections.Generic;
using AnoMech.Core.Game.Health;
using AnoMech.Core.UserActions;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob;

// Raw: before anyone's mitigation, everyone else's first, then a tank's.
internal static class UcobDamage
{
    public static readonly FightNumbers Numbers = new()
    {
        Hits = new Dictionary<uint, RawHit>
        {
            [ActionId.TwintaniaAutoAttack] = new(7_500, 4_900),
            [ActionId.Plummet] = new(14_700, 9_500),
            [ActionId.DeathSentence] = new(33_200, 21_600),
            [ActionId.TwisterBurst] = new(16_400, 10_700),
            [ActionId.Fireball] = new(19_500, 12_600, Sharers: 5),
            [ActionId.LiquidHell] = new(810, 520),
            [ActionId.Hatch] = new(1_620, 1_020, PastBossDebuffs: true),
            [ActionId.AethericProfusion] = new(7_650, 4_950),
            [ActionId.NaelAutoAttack] = new(7_700, 5_000),
            [ActionId.BahamutsClaw] = new(5_300, 3_450),
            [ActionId.Ravensbeak] = new(35_700, 23_200),
            [ActionId.Heavensfall] = new(10_700, 6_800),
            [ActionId.Megaflare] = new(17_700, 11_400),
            [ActionId.ThermionicBeam] = new(12_850, 8_300, Sharers: 8),
            [ActionId.RavenDive] = new(3_400, 2_050),
            [ActionId.Hypernova] = new(820, 530),
            [ActionId.MeteorStream] = new(12_950, 7_750),
            [ActionId.DalamudDive] = new(27_000, 15_700),
            [ActionId.NaelFireball] = new(3_300, 2_100, PastBossDebuffs: true),
            [ActionId.Iceball] = new(1_620, 1_010, PastBossDebuffs: true),
            [ActionId.ChainLightning] = new(1_620, 1_010, PastBossDebuffs: true),
            [ActionId.AutoAttack] = new(7_150, 4_650),
            [ActionId.SeventhUmbralEra] = new(11_800, 7_200, PastBossDebuffs: true),
            [ActionId.CalamitousFlame] = new(6_900, 4_400),
            [ActionId.CalamitousBlaze] = new(28_300, 18_000),
            [ActionId.FlareBreath] = new(18_700, 12_100),
            [ActionId.Flatten] = new(44_200, 28_800),
            [ActionId.Gigaflare] = new(17_700, 11_300),
            [ActionId.TempestWing] = new(21_700, 14_100),
            [ActionId.EarthShakerCone] = new(11_100, 6_700),
            [ActionId.MegaflareSpread] = new(12_150, 7_900),
            // In full on each of them, three or four.
            [ActionId.MegaflareStack] = new(14_200, 9_150),
            [ActionId.MegaflareTower] = new(4_850, 3_100),
            [ActionId.MegaflareStrike] = new(32_800, 21_300),
            [ActionId.AkhMorn] = new(36_800, 23_900, Sharers: 2),
            [ActionId.AkhMornAgain] = new(16_500, 10_750, Sharers: 2),
            [ActionId.MornAfah] = new(22_600, 14_600, Sharers: 8),
        },
        Magic = new(1.029f, 1.031f, 0.969f),
        Physical = new(0.918f, 0.968f, 1.031f),
        MaxHp = new Dictionary<JobId, uint>
        {
            [JobId.Paladin] = 23_981, [JobId.Warrior] = 24_066, [JobId.DarkKnight] = 23_981, [JobId.Gunbreaker] = 23_981,
            [JobId.WhiteMage] = 15_911, [JobId.Scholar] = 15_925, [JobId.Astrologian] = 15_897, [JobId.Sage] = 15_911,
            [JobId.Monk] = 17_438, [JobId.Dragoon] = 17_775, [JobId.Ninja] = 17_432, [JobId.Samurai] = 17_421, [JobId.Reaper] = 17_789, [JobId.Viper] = 17_469,
            [JobId.Bard] = 17_367, [JobId.Machinist] = 17_381, [JobId.Dancer] = 17_353,
            [JobId.BlackMage] = 15_911, [JobId.Summoner] = 15_897, [JobId.RedMage] = 15_897, [JobId.Pictomancer] = 15_925,
        },
        // Of max HP, by action and status: tanks, healers, melee and physical ranged, casters.
        Shields = new Dictionary<(uint Action, ushort Status), ShieldShare>
        {
            [(185, 297)] = new(0.137f, 0.207f, 0.189f, 0.207f),   // Adloquium
            [(186, 297)] = new(0.086f, 0.129f, 0.118f, 0.129f),   // Succor
            [(185, 1918)] = new(0.143f, 0.216f, 0.196f, 0.216f),  // Adloquium, Catalyze
            [(0, 1218)] = new(0.199f, 0.301f, 0.274f, 0.301f),    // Divine Benison
            [(0, 2607)] = new(0.143f, 0.216f, 0.196f, 0.216f),    // Eukrasian Diagnosis
            [(0, 2608)] = new(0.143f, 0.216f, 0.196f, 0.216f),    // Differential Diagnosis
            [(0, 2609)] = new(0.087f, 0.131f, 0.119f, 0.131f),    // Eukrasian Prognosis
            [(0, 2612)] = new(0.118f, 0.178f, 0.162f, 0.178f),    // Haima
            [(0, 1457)] = new(0.150f, 0.150f, 0.150f, 0.150f),    // Shake It Off
            [(0, 1178)] = new(0.250f, 0.250f, 0.250f, 0.250f),    // The Blackest Night
            [(0, 168)] = new(0.300f, 0.300f, 0.300f, 0.300f),     // Manaward
            [(0, 1362)] = new(0.100f, 0.151f, 0.137f, 0.150f),    // Divine Veil
            [(0, 1898)] = new(0.057f, 0.086f, 0.078f, 0.086f),    // Brutal Shell
            // UNVERIFIED: worked out from the tooltip, hardly seen in real clears here.
            [(0, 3686)] = new(0.200f, 0.200f, 0.200f, 0.200f),    // Tempera Coat
            [(0, 3892)] = new(0.153f, 0.230f, 0.209f, 0.230f),    // The Spire
            [(0, 2597)] = new(0.100f, 0.100f, 0.100f, 0.100f),    // Arcane Crest
        },
        HealerHealing = 915f,
        TankHealing = 698f,
        OtherHealing = 695f,
    };

    // Golden Bahamut's swings are harder.
    public static readonly FightNumbers Golden = Numbers with
    {
        Hits = new Dictionary<uint, RawHit>(Numbers.Hits) { [ActionId.AutoAttack] = new(8_600, 5_600) },
    };
}

using System.Collections.Generic;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.RotationStarts;

// Every job's sheet. Attacks run from the burst down; Others are what it defends and helps with.
internal static partial class JobSheets
{
    private static readonly ShownRecast Reprisal = new(7535, 60), Rampart = new(7531, 90), ArmsLength = new(7548, 120), Provoke = new(7533, 30), Shirk = new(7537, 120);
    private static readonly ShownRecast Feint = new(7549, 90), TrueNorth = new(7546, 45, 2), Bloodbath = new(7542, 90), SecondWind = new(7541, 120);
    private static readonly ShownRecast Addle = new(7560, 90), Swiftcast = new(7561, 40), Surecast = new(7559, 120), LucidDreaming = new(7562, 60);
    private static readonly ShownStatus Medicated = new(49, 30);

    private static readonly Dictionary<JobId, JobSheet> All = new()
    {
        [JobId.Samurai] = new(JobId.Samurai, "Samurai")
        {
            Attacks = [new(16482, 120), new(7499, 55, 2), new(16481, 60), new(16487, 15)],
            Others = [Feint, TrueNorth, new(36962, 15), Bloodbath, SecondWind, ArmsLength],
            Buffs = [new(1298, 40), new(1299, 40), new(1233, 20, 3), new(3856, 30), new(2959, 30), new(3855, 30), new(4216, 30), new(4218, 30), new(1250, 10), Medicated],
            OnBoss = [new(1228, 60)],
            Combos = [(36963, [7478, 7479, 7480]), (7478, [7481]), (7479, [7482]), (25780, [7484, 7485])],
        },
        [JobId.BlackMage] = new(JobId.BlackMage, "Black Mage")
        {
            Attacks = [new(3573, 120, 2), new(158, 100), new(25796, 120), new(7421, 60, 2), Swiftcast],
            Others = [Addle, new(157, 120), new(36988, 40), Surecast, LucidDreaming],
            Buffs = [new(3870, 0), new(165, 0), new(737, 20), new(1211, 15, 3), new(167, 10), Medicated],
            OnBoss = [new(3871, 30)],
            UsesMana = true,
        },
        [JobId.Astrologian] = new(JobId.Astrologian, "Astrologian")
        {
            Attacks = [new(16552, 120), new(37017, 55), new(3606, 60, 2), new(7439, 60)],
            Others = [new(16553, 60), new(16557, 60), new(16559, 120), new(3613, 60), new(16556, 30, 2), new(3614, 40, 3), new(25873, 60), new(25874, 180), LucidDreaming, Swiftcast, Surecast],
            Buffs = [new(1878, 20), new(3893, 30), new(841, 15), new(1224, 10), new(1248, 10), new(3894, 15), new(1892, 20), new(3895, 30), new(1204, 21), Medicated],
            OneOf = [[1224, 1248]],
            OnBoss = [new(1881, 30)],
            UsesMana = true,
        },
        [JobId.DarkKnight] = new(JobId.DarkKnight, "Dark Knight")
        {
            Attacks = [new(16472, 120), new(7390, 60), new(25757, 60, 2), new(3639, 90), new(3643, 60)],
            Others = [Reprisal, Rampart, new(36927, 120), new(16471, 90), new(7393, 15), new(25754, 60, 2), new(3634, 60), new(3638, 300), Provoke, Shirk, ArmsLength],
            Buffs = [new(3836, 15, 3), new(742, 15, 3), new(3837, 30), new(749, 15), new(1178, 7), new(1191, 20), new(3835, 15), new(743, 0), Medicated],
            Combos = [(3617, [3623]), (3623, [3632]), (3621, [16468])],
            UsesMana = true,
        },
        [JobId.Paladin] = new(JobId.Paladin, "Paladin")
        {
            Attacks = [new(20, 60), new(36921, 60), new(23, 30), new(25747, 30), new(16461, 30, 2)],
            Others = [Reprisal, Rampart, new(36920, 120), new(22, 90), new(3540, 90), new(7385, 120), new(7382, 10), new(30, 420), Provoke, Shirk, ArmsLength],
            Buffs = [new(76, 20), new(1368, 30, 4), new(3019, 30), new(3847, 30), new(3831, 30), new(2673, 30), new(1902, 30), new(3827, 30), new(3828, 30), new(1191, 20), new(3829, 15), new(77, 10), new(79, 0), Medicated],
            OnBoss = [new(248, 15)],
            Combos = [(9, [15]), (15, [3539]), (7381, [16457])],
            UsesMana = true,
        },
        [JobId.Warrior] = new(JobId.Warrior, "Warrior")
        {
            Attacks = [new(7389, 60), new(52, 60, 2), new(7387, 30), new(7386, 30, 3)],
            Others = [Reprisal, Rampart, new(36923, 120), new(40, 90), new(7388, 90), new(25751, 25), new(3552, 60), new(43, 240), Provoke, Shirk, ArmsLength],
            Buffs = [new(2677, 60), new(1177, 15, 3), new(2663, 15), new(2624, 30), new(3834, 20), new(3833, 30, 2), new(3901, 30), new(1897, 30), new(1191, 20), new(3832, 15), new(87, 10), new(2678, 8), new(91, 0), Medicated],
            Combos = [(31, [37]), (37, [42, 45]), (41, [16462])],
        },
        [JobId.Gunbreaker] = new(JobId.Gunbreaker, "Gunbreaker")
        {
            Attacks = [new(16138, 60), new(16164, 60), new(16146, 30, 2), new(25760, 60), new(16159, 60), new(16165, 30), new(36934, 30, 2)],
            Others = [Reprisal, Rampart, new(36935, 120), new(16140, 90), new(16160, 90), new(25758, 25), new(16151, 60, 2), new(16152, 360), Provoke, Shirk, ArmsLength],
            Buffs = [new(1831, 20), new(5051, 30), new(3840, 30), new(3886, 30), new(1842, 10), new(1843, 10), new(1844, 10), new(2686, 10), new(1898, 30), new(1191, 20), new(3838, 15), new(1832, 20), new(1833, 0), Medicated],
            OnBoss = [new(1837, 15), new(1838, 15)],
            Combos = [(16137, [16139]), (16139, [16145]), (16141, [16149])],
        },
        [JobId.WhiteMage] = new(JobId.WhiteMage, "White Mage")
        {
            Attacks = [new(136, 120), new(3571, 40)],
            Others = [new(16536, 120), new(3569, 90), new(25862, 180), new(7433, 60), new(7432, 30, 2), new(3570, 60, 2), new(25861, 60), new(7430, 60, 2), new(140, 180), new(37008, 60), LucidDreaming, Swiftcast, Surecast],
            Buffs = [new(157, 15), new(3879, 30, 3), new(1217, 12), new(1872, 20), new(3881, 30), new(1219, 10), new(3880, 15), new(1204, 21), new(167, 10), Medicated],
            OnBoss = [new(1871, 30)],
            UsesMana = true,
        },
        [JobId.Scholar] = new(JobId.Scholar, "Scholar")
        {
            Attacks = [new(7436, 120), new(166, 60), new(3587, 180)],
            Others = [new(188, 30), new(25868, 120), new(16537, 60), new(16538, 120), new(16543, 60), new(16545, 120), new(16546, 30, 2), new(37014, 180), new(16542, 60), new(3585, 90), new(25867, 60), new(3583, 30), new(7434, 45), new(3586, 15), LucidDreaming, Swiftcast, Surecast],
            Buffs = [new(3882, 30), new(791, 30), new(1896, 15), new(3884, 20), new(297, 30), new(315, 21), new(317, 20), new(2711, 20), new(2710, 10), new(1204, 21), new(167, 10), Medicated],
            OnBoss = [new(1895, 30), new(1221, 20), new(3883, 15)],
            UsesMana = true,
        },
        [JobId.Sage] = new(JobId.Sage, "Sage")
        {
            Attacks = [new(37033, 60), new(24313, 40, 2)],
            Others = [new(24298, 30), new(24303, 45), new(24299, 30), new(24302, 60), new(24310, 120), new(24311, 120), new(24305, 120), new(24300, 90), new(24318, 120), new(37035, 180), new(24317, 60), new(24309, 90), new(24294, 60), new(24295, 45), new(24301, 30), LucidDreaming, Swiftcast, Surecast],
            Buffs = [new(2604, 0), new(2611, 30), new(2610, 15, 4), new(3898, 20), new(2618, 15), new(2938, 15), new(2609, 30), new(2620, 15), new(3003, 20), new(2613, 15), new(1204, 21), new(167, 10), Medicated],
            OnBoss = [new(2616, 30)],
            UsesMana = true,
        },
        [JobId.Monk] = new(JobId.Monk, "Monk")
        {
            Attacks = [new(7396, 120), new(7395, 60), new(69, 40, 2), new(25766, 90)],
            Others = [Feint, new(65, 90), new(7394, 120), new(25762, 30, 3), TrueNorth, Bloodbath, SecondWind, ArmsLength],
            Buffs = [new(1181, 20), new(1185, 20), new(1182, 20), new(2687, 15), new(110, 20, 3), new(3843, 20), new(3842, 15), new(3841, 30), new(107, 30), new(108, 30), new(109, 30), new(2513, 30), new(1250, 10), Medicated],
            OneOf = [[107, 108, 109, 2513]],
        },
        [JobId.Dragoon] = new(JobId.Dragoon, "Dragoon")
        {
            Attacks = [new(3557, 120), new(85, 60), new(3555, 60), new(96, 120), new(16478, 30), new(16480, 30), new(83, 40, 2), new(25773, 10)],
            Others = [Feint, TrueNorth, new(36951, 60, 2), new(94, 30), Bloodbath, SecondWind, ArmsLength],
            Buffs = [new(2720, 30), new(1864, 20), new(786, 20), new(116, 5), new(1863, 30), new(1243, 15), new(3844, 20), new(3845, 30), new(3846, 20), new(1250, 10), Medicated],
            OnBoss = [new(2719, 24)],
            Combos = [(75, [36954, 36955]), (36954, [25771]), (36955, [25772]), (25771, [3554]), (25772, [3556]), (3554, [36952]), (3556, [36952]), (86, [7397]), (7397, [16477])],
        },
        [JobId.Ninja] = new(JobId.Ninja, "Ninja")
        {
            Attacks = [new(36957, 120), new(36958, 60), new(7403, 120), new(2264, 60), new(16493, 90), new(3566, 60), new(16489, 120), new(2259, 20, 2)],
            Others = [Feint, new(2241, 120), new(2262, 60, 2), TrueNorth, Bloodbath, SecondWind, ArmsLength],
            Buffs = [new(3848, 20), new(497, 15), new(1954, 30, 5), new(2723, 45), new(3850, 30), new(2690, 30, 3), new(2689, 30), new(3851, 30), new(1250, 10), Medicated],
            OnBoss = [new(3906, 15), new(3849, 20)],
            Combos = [(2240, [2242]), (2242, [2255, 3563]), (2254, [16488])],
        },
        [JobId.Reaper] = new(JobId.Reaper, "Reaper")
        {
            Attacks = [new(24405, 120), new(24393, 60), new(24380, 30, 2)],
            Others = [Feint, new(24404, 30), new(24401, 20), TrueNorth, Bloodbath, SecondWind, ArmsLength],
            Buffs = [new(2599, 20), new(2592, 30, 8), new(3905, 30), new(2593, 30), new(3857, 30), new(3859, 30), new(3860, 30), new(2590, 30), new(2591, 30), new(2587, 30), new(3858, 30, 2), new(2588, 60), new(2589, 60), new(2594, 0), new(1250, 10), Medicated],
            OneOf = [[2588, 2589]],
            OnBoss = [new(2586, 60)],
            Combos = [(24373, [24374]), (24374, [24375]), (24376, [24377])],
        },
        [JobId.Viper] = new(JobId.Viper, "Viper")
        {
            Attacks = [new(34647, 120), new(34620, 40, 2)],
            Others = [Feint, TrueNorth, new(34646, 30, 3), Bloodbath, SecondWind, ArmsLength],
            Buffs = [new(3668, 40), new(3669, 40), new(3672, 60), new(3772, 60), new(3645, 60), new(3646, 60), new(3647, 60), new(3648, 60), new(3657, 30), new(3658, 30), new(3665, 60), new(3666, 60), new(3670, 30), new(3671, 30), new(1250, 10), Medicated],
            OneOf = [[3645, 3646, 3647, 3648], [3672, 3772], [3665, 3666]],
            Combos = [(34606, [34608, 34609]), (34607, [34608, 34609]), (34608, [34610, 34611]), (34609, [34612, 34613]), (34614, [34616, 34617]), (34616, [34618, 34619])],
        },
        [JobId.Bard] = new(JobId.Bard, "Bard")
        {
            Attacks = [new(101, 120), new(118, 120), new(25785, 110), new(3559, 120), new(114, 120), new(116, 120), new(107, 120), new(3562, 60), new(3558, 15), new(36975, 15, 3)],
            Others = [new(7405, 90), new(7408, 120), new(3561, 45), new(112, 30), SecondWind, ArmsLength],
            Buffs = [new(125, 20), new(141, 20), new(2722, 20), new(2964, 20), new(128, 10), new(3861, 30), new(2692, 10), new(3862, 30), new(3863, 30), new(1932, 10), new(1933, 30), Medicated],
            OnBoss = [new(1201, 45), new(1200, 45)],
        },
        [JobId.Machinist] = new(JobId.Machinist, "Machinist")
        {
            Attacks = [new(7414, 120), new(2878, 120), new(16498, 20, 2), new(16500, 40), new(25788, 60), new(2876, 55, 2), new(36979, 30, 3), new(36980, 30, 3), new(17209, 10)],
            Others = [new(16889, 90), new(2887, 120), new(7418, 60), SecondWind, ArmsLength],
            Buffs = [new(2688, 10, 5), new(3864, 30), new(3865, 30), new(3866, 30), new(851, 5), new(1951, 15), new(1946, 10), Medicated],
            OnBoss = [new(861, 10), new(860, 10)],
            Combos = [(7411, [7412]), (7412, [7413])],
        },
        [JobId.Dancer] = new(JobId.Dancer, "Dancer")
        {
            Attacks = [new(15998, 120), new(16011, 120), new(16013, 60), new(15997, 30)],
            Others = [new(16012, 90), new(16015, 60), new(16014, 120), new(16010, 30, 3), SecondWind, ArmsLength],
            OneOf = [[1818, 1819]],
            Buffs = [new(1819, 15), new(1818, 15), new(1821, 60), new(1847, 60), new(1822, 20), new(1825, 20), new(2693, 30), new(2694, 30), new(3017, 30), new(3018, 30), new(1820, 30), new(2699, 30), new(2698, 30), new(2700, 20), new(3867, 30), new(3868, 30), new(3869, 30), Medicated],
            Combos = [(15989, [15990]), (15993, [15994])],
        },
        [JobId.Summoner] = new(JobId.Summoner, "Summoner")
        {
            Attacks = [new(25801, 120), new(7427, 60), new(16508, 60)],
            Others = [Addle, new(25799, 60, 2), new(36997, 60), LucidDreaming, Swiftcast, Surecast],
            Buffs = [new(2703, 20), new(3873, 30), new(2701, 60), new(2724, 0), new(4403, 0), new(2853, 0), new(2725, 0), new(3874, 30), new(1868, 21), new(2702, 30), new(1204, 21), new(167, 10), Medicated],
            UsesMana = true,
        },
        [JobId.RedMage] = new(JobId.RedMage, "Red Mage")
        {
            Attacks = [new(7520, 120), new(7521, 110), new(7517, 25), new(7519, 35), new(7518, 55, 2), new(7506, 35, 2), new(16527, 35, 2), Swiftcast],
            Others = [Addle, new(25857, 120), LucidDreaming, Surecast],
            Buffs = [new(1239, 20), new(1971, 30), new(3875, 30, 3), new(3876, 30), new(3878, 30), new(3877, 30), new(1238, 20), new(1234, 30), new(1235, 30), new(1249, 15), new(2707, 10), new(167, 10), new(1204, 21), Medicated],
            Combos = [(7504, [7512]), (7512, [7516]), (7525, [16530]), (16530, [25858])],
            UsesMana = true,
        },
        [JobId.Pictomancer] = new(JobId.Pictomancer, "Pictomancer")
        {
            Attacks = [new(35349, 120), new(35348, 60, 2), new(35347, 40, 3), new(34676, 30), Swiftcast],
            Others = [Addle, new(34685, 120), new(34684, 20), LucidDreaming, Surecast],
            Buffs = [new(3685, 20), new(3681, 20), new(3688, 30, 5), new(3690, 30), new(3680, 30, 3), new(3674, 0, 3), new(3691, 0), new(3675, 30), new(3676, 30), new(3679, 30), new(3686, 10), new(167, 10), new(1204, 21), Medicated],
            UsesMana = true,
        },
    };

    public static JobSheet? Of(JobId job) => All.GetValueOrDefault(job);
}

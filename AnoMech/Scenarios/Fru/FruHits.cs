using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Fru;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class FruHits
{
    public static readonly IReadOnlyList<KnownHit> P1Fatebreaker =
    [
        new(1.33f, 40116, 1, 0.82f, TanksOnly: true),   // 40116
        new(4.37f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(7.38f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(15.40f, 40145, 8, 0.63f),   // Cyclonic Break
        new(17.52f, 40149, 8, 0.63f, Share: 0.50f),   // Sinsmite
        new(17.57f, 40147, 8, 0.68f, Share: 0.50f),   // Sinsmoke
        new(25.48f, 40168, 1, 1.12f, TanksOnly: true),   // Powder Mark Trail
        new(27.85f, 40116, 1, 0.82f, TanksOnly: true),   // 40116
        new(30.90f, 40116, 1, 0.82f, TanksOnly: true),   // 40116
        new(41.37f, 40169, 2, 0.63f, TanksOnly: true),   // Burn Mark
        new(51.05f, 40160, 8, 0.63f, Share: 0.50f),   // Sinbound Thunder III
        new(51.15f, 40159, 8, 0.72f, Share: 0.50f),   // Sinbound Fire III
        new(57.33f, 40145, 8, 0.63f),   // Cyclonic Break
        new(59.45f, 40149, 8, 0.63f, Share: 0.50f),   // Sinsmite
        new(59.50f, 40147, 8, 0.68f, Share: 0.50f),   // Sinsmoke
        new(79.77f, 40167, 8, 0.62f),   // Sinsmoke
        new(82.40f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(87.69f, 40170, 8, 1.28f),   // Burnished Glory
        new(90.45f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(93.49f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(106.88f, 40142, 1, 0.53f, Share: 0.50f),   // Sinsmite
        new(107.06f, 40156, 4, 0.72f, Share: 0.50f),   // Sinblaze
        new(107.21f, 40143, 3, 0.63f, Share: 0.50f),   // Bow Shock
        new(109.91f, 40142, 1, 0.53f, Share: 0.62f),   // Sinsmite
        new(110.09f, 40156, 4, 0.72f, Share: 0.38f),   // Sinblaze
        new(110.24f, 40143, 3, 0.63f, Share: 0.62f),   // Bow Shock
        new(112.43f, 40142, 1, 0.53f, Share: 0.62f),   // Sinsmite
        new(112.61f, 40156, 4, 0.72f, Share: 0.38f),   // Sinblaze
        new(112.76f, 40143, 3, 0.63f, Share: 0.62f),   // Bow Shock
        new(115.11f, 40156, 4, 0.72f),   // Sinblaze
        new(116.84f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(123.15f, 40170, 8, 1.28f),   // Burnished Glory
        new(124.90f, 40116, 1, 0.80f, TanksOnly: true),   // 40116
        new(131.50f, 40168, 1, 1.12f, TanksOnly: true),   // Powder Mark Trail
        new(133.86f, 40116, 1, 0.82f, TanksOnly: true),   // 40116
        new(146.91f, 40135, 1, 0.93f, Share: 0.25f),   // Explosion
        new(146.91f, 40131, 1, 0.93f, Share: 0.62f),   // Explosion
        new(146.96f, 40126, 3, 0.98f, Share: 0.25f),   // Explosion
        new(146.96f, 40125, 2, 0.98f, Share: 0.38f),   // Explosion
        new(146.96f, 40122, 2, 0.98f, Share: 0.38f),   // Explosion
        new(146.96f, 40123, 3, 0.98f, Share: 0.38f),   // Explosion
        new(146.99f, 40124, 4, 1.02f, Share: 0.25f),   // Explosion
        new(147.09f, 40116, 1, 0.82f, TanksOnly: true),   // 40116
        new(147.39f, 40169, 2, 0.63f, TanksOnly: true),   // Burn Mark
        new(150.19f, 40116, 1, 0.82f, TanksOnly: true),   // 40116
    ];

    public static readonly IReadOnlyList<KnownHit> P2DiamondDust =
    [
        new(13.00f, 40197, 8, 1.18f),   // Diamond Dust
        new(22.35f, 40206, 4, 0.63f),   // the House of Light
        new(23.58f, 40199, 4, 0.27f),   // Frigid Stone
        new(28.53f, 40207, 8, 0.92f),   // Heavenly Strike
        new(32.37f, 40209, 8, 0.65f),   // Sinbound Holy
        new(33.93f, 40209, 8, 0.65f),   // Sinbound Holy
        new(35.50f, 40209, 8, 0.65f),   // Sinbound Holy
        new(37.07f, 40209, 8, 0.65f),   // Sinbound Holy
    ];

    public static readonly IReadOnlyList<KnownHit> P2LightRampant =
    [
        new(8.92f, 40212, 8, 1.20f),   // Light Rampant
        new(11.66f, 40176, 1, 0.80f, TanksOnly: true),   // 40176
        new(16.52f, 40218, 2, 0.65f),   // Luminous Hammer
        new(18.08f, 40218, 2, 0.65f),   // Luminous Hammer
        new(19.67f, 40218, 2, 0.65f),   // Luminous Hammer
        new(19.68f, 40213, 6, 0.67f),   // Bright Hunger
        new(21.25f, 40218, 2, 0.65f),   // Luminous Hammer
        new(22.83f, 40218, 4, 0.65f),   // Luminous Hammer
        new(25.68f, 40217, 8, 0.67f),   // Powerful Light
        new(34.48f, 40213, 4, 0.67f),   // Bright Hunger
        new(37.75f, 40222, 8, 0.63f, Share: 0.50f),   // Banish III
        new(37.75f, 40223, 8, 0.63f, Share: 0.50f),   // Banish III Divided
        new(40.84f, 40176, 1, 0.80f, TanksOnly: true),   // 40176
        new(46.62f, 40188, 8, 0.65f),   // the House of Light
    ];

    public static readonly IReadOnlyList<KnownHit> P3Apocalypse =
    [
        new(21.52f, 40264, 1, 0.80f, TanksOnly: true),   // 40264
        new(23.33f, 40271, 8, 0.52f),   // Dark Water III
        new(25.70f, 40289, 1, 0.88f),   // Spirit Taker
        new(36.68f, 40274, 8, 0.67f),   // Dark Eruption
        new(42.33f, 40271, 8, 0.52f),   // Dark Water III
        new(45.18f, 40182, 1, 1.17f, TanksOnly: true),   // Darkest Dance
        new(47.65f, 40183, 8, 0.83f),   // Darkest Dance
        new(50.78f, 40264, 1, 0.80f, TanksOnly: true),   // 40264
        new(51.33f, 40271, 8, 0.52f),   // Dark Water III
        new(57.03f, 40282, 8, 1.10f),   // Shockwave Pulsar
    ];

    public static readonly IReadOnlyList<KnownHit> P3UltimateRelativity =
    [
        new(11.93f, 40266, 8, 1.22f),   // Ultimate Relativity
        new(23.47f, 40276, 3, 0.65f),   // Dark Fire III
        new(23.58f, 40277, 5, 0.77f),   // Unholy Darkness
        new(28.62f, 40235, 3, 0.65f),   // Sinbound Meltdown
        new(33.47f, 40276, 2, 0.65f),   // Dark Fire III
        new(33.58f, 40277, 6, 0.77f),   // Unholy Darkness
        new(38.67f, 40235, 3, 0.65f),   // Sinbound Meltdown
        new(43.47f, 40276, 2, 0.65f),   // Dark Fire III
        new(43.58f, 40277, 6, 0.77f),   // Unholy Darkness
        new(49.67f, 40235, 2, 0.65f),   // Sinbound Meltdown
        new(55.33f, 40271, 4, 0.52f),   // Dark Water III
        new(55.48f, 40274, 4, 0.67f),   // Dark Eruption
        new(60.08f, 40287, 8, 0.87f),   // Shell Crusher
    ];

    public static readonly IReadOnlyList<KnownHit> P4CrystallizeTime =
    [
        new(11.88f, 40298, 8, 1.17f),   // Crystallize Time
        new(17.68f, 40174, 8, 0.95f),   // Edge of Oblivion
        new(24.43f, 40271, 4, 0.52f),   // Dark Water III
        new(26.53f, 40280, 5, 0.62f),   // Dark Aero III
        new(26.58f, 40274, 1, 0.67f),   // Dark Eruption
        new(29.58f, 40277, 5, 0.77f),   // Unholy Darkness
        new(43.55f, 40281, 8, 0.63f),   // Quietus
        new(49.40f, 40289, 1, 0.88f),   // Spirit Taker
        new(55.75f, 40332, 8, 1.82f),   // Hallowed Wings
        new(60.35f, 40332, 8, 1.82f),   // Hallowed Wings
        new(69.63f, 40248, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(69.63f, 40303, 7, 0.63f),   // Akh Morn
        new(70.68f, 40248, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(70.68f, 40303, 7, 0.63f),   // Akh Morn
        new(71.73f, 40248, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(71.73f, 40303, 7, 0.63f),   // Akh Morn
        new(72.78f, 40248, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(72.78f, 40303, 7, 0.63f),   // Akh Morn
    ];

    public static readonly IReadOnlyList<KnownHit> P4DarklitDragonsong =
    [
        new(9.95f, 40178, 1, 0.80f, TanksOnly: true),   // 40178
        new(12.27f, 40174, 8, 0.95f),   // Edge of Oblivion
        new(12.98f, 40178, 1, 0.80f, TanksOnly: true),   // 40178
        new(16.01f, 40178, 1, 0.80f, TanksOnly: true),   // 40178
        new(22.05f, 40239, 8, 1.22f),   // Darklit Dragonsong
        new(32.88f, 40213, 4, 0.67f),   // Bright Hunger
        new(33.75f, 40190, 4, 0.68f),   // the Path of Light
        new(36.50f, 40289, 1, 0.88f),   // Spirit Taker
        new(40.68f, 40271, 8, 0.52f),   // Dark Water III
        new(44.98f, 40284, 1, 1.17f, TanksOnly: true),   // Somber Dance
        new(48.33f, 40285, 1, 1.32f, TanksOnly: true),   // Somber Dance
        new(51.03f, 40178, 1, 0.80f, TanksOnly: true),   // 40178
        new(51.08f, 40174, 8, 0.95f),   // Edge of Oblivion
        new(51.20f, 40177, 1, 0.80f, TanksOnly: true),   // 40177
        new(58.40f, 40248, 7, 0.63f),   // Akh Morn
        new(58.40f, 40303, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(59.45f, 40248, 7, 0.63f),   // Akh Morn
        new(59.45f, 40303, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(60.50f, 40248, 7, 0.63f),   // Akh Morn
        new(60.50f, 40303, 1, 0.63f, TanksOnly: true),   // Akh Morn
        new(61.55f, 40248, 7, 0.63f),   // Akh Morn
        new(61.55f, 40303, 1, 0.63f, TanksOnly: true),   // Akh Morn
    ];

    public static readonly IReadOnlyList<KnownHit> P5Pandora =
    [
        new(4.73f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(12.35f, 40306, 8, 1.13f),   // Fulgent Blade
        new(16.02f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(19.22f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(22.37f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(25.47f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(28.62f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(38.82f, 40311, 4, 0.35f),   // Akh Morn
        new(38.83f, 40312, 4, 0.37f),   // Akh Morn
        new(42.92f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(57.77f, 40320, 2, 0.65f),   // Explosion
        new(57.93f, 40315, 1, 0.82f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(57.95f, 40314, 1, 0.83f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(58.38f, 39880, 1, 0.47f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(58.55f, 39879, 1, 0.63f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(61.27f, 40320, 2, 0.65f),   // Explosion
        new(61.63f, 40315, 1, 0.82f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(61.65f, 40314, 1, 0.83f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(62.08f, 39880, 1, 0.47f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(62.25f, 39879, 1, 0.63f, TanksOnly: true, Share: 0.50f),   // Wings Dark and Light
        new(64.77f, 40320, 2, 0.65f),   // Explosion
        new(67.78f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(70.93f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(79.45f, 40317, 4, 0.95f),   // Cruel Path of Light
        new(79.45f, 40318, 4, 0.95f),   // Cruel Path of Darkness
        new(84.05f, 40317, 4, 0.95f),   // Cruel Path of Light
        new(84.05f, 40318, 4, 0.95f),   // Cruel Path of Darkness
        new(88.65f, 40317, 4, 0.95f),   // Cruel Path of Light
        new(88.65f, 40318, 4, 0.95f),   // Cruel Path of Darkness
        new(93.26f, 40317, 4, 0.95f),   // Cruel Path of Light
        new(93.26f, 40318, 4, 0.95f),   // Cruel Path of Darkness
        new(95.57f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(98.72f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(125.53f, 40306, 8, 1.13f),   // Fulgent Blade
        new(129.20f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(132.40f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(135.54f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(138.64f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(141.79f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(151.99f, 40311, 4, 0.35f),   // Akh Morn
        new(152.01f, 40312, 4, 0.37f),   // Akh Morn
        new(156.11f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(159.26f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(175.08f, 40320, 2, 0.65f),   // Explosion
        new(175.25f, 40315, 1, 0.82f, TanksOnly: true, Share: 0.75f),   // Wings Dark and Light
        new(175.27f, 40314, 1, 0.83f, TanksOnly: true, Share: 0.25f),   // Wings Dark and Light
        new(175.70f, 39880, 1, 0.47f, TanksOnly: true, Share: 0.75f),   // Wings Dark and Light
        new(175.87f, 39879, 1, 0.63f, TanksOnly: true, Share: 0.25f),   // Wings Dark and Light
        new(178.58f, 40320, 2, 0.65f),   // Explosion
        new(178.95f, 40315, 1, 0.82f, TanksOnly: true, Share: 0.25f),   // Wings Dark and Light
        new(178.97f, 40314, 1, 0.83f, TanksOnly: true, Share: 0.75f),   // Wings Dark and Light
        new(179.40f, 39880, 1, 0.47f, TanksOnly: true, Share: 0.25f),   // Wings Dark and Light
        new(179.57f, 39879, 1, 0.63f, TanksOnly: true, Share: 0.75f),   // Wings Dark and Light
        new(182.08f, 40320, 2, 0.65f),   // Explosion
        new(191.53f, 40317, 4, 0.97f),   // Cruel Path of Light
        new(191.53f, 40318, 4, 0.97f),   // Cruel Path of Darkness
        new(196.13f, 40317, 4, 0.97f),   // Cruel Path of Light
        new(196.13f, 40318, 4, 0.97f),   // Cruel Path of Darkness
        new(200.73f, 40317, 4, 0.97f),   // Cruel Path of Light
        new(200.73f, 40318, 4, 0.97f),   // Cruel Path of Darkness
        new(205.33f, 40317, 4, 0.97f),   // Cruel Path of Light
        new(205.33f, 40318, 4, 0.97f),   // Cruel Path of Darkness
        new(207.61f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(216.24f, 40306, 8, 1.13f),   // Fulgent Blade
        new(219.89f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(223.11f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(226.26f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(229.35f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(232.50f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(242.70f, 40311, 4, 0.35f),   // Akh Morn
        new(242.72f, 40312, 4, 0.37f),   // Akh Morn
        new(246.80f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
        new(249.95f, 40115, 2, 0.65f, TanksOnly: true),   // 40115
    ];
}

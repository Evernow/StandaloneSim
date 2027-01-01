using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.M12s;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class M12sHits
{
    public static readonly IReadOnlyList<KnownHit> P1Lindwurm =
    [
        new(3.58f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(6.62f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(9.63f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(16.58f, 46295, 8, 1.67f),   // The Fixer
        new(17.70f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(20.73f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(23.77f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(41.12f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.38f),   // Mortal Slayer
        new(41.12f, 46230, 2, 0.50f, Share: 0.88f),   // Mortal Slayer
        new(44.15f, 46232, 2, 0.50f, TanksOnly: true, Share: 0.25f),   // Mortal Slayer
        new(44.15f, 46230, 2, 0.50f, Share: 0.88f),   // Mortal Slayer
        new(47.13f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.44f),   // Mortal Slayer
        new(47.13f, 46230, 2, 0.50f, Share: 0.94f),   // Mortal Slayer
        new(50.13f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.44f),   // Mortal Slayer
        new(50.13f, 46230, 2, 0.50f, Share: 0.81f),   // Mortal Slayer
        new(56.17f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(59.20f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(88.65f, 46250, 4, 0.50f),   // Dramatic Lysis
        new(88.69f, 46254, 4, 0.53f),   // Fourth-wall Fusion
        new(97.94f, 47545, 6, 0.58f),   // Fourth-wall Fusion
        new(98.01f, 46294, 2, 0.65f, TanksOnly: true),   // Visceral Burst
        new(108.76f, 46295, 8, 1.65f),   // The Fixer
        new(110.99f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(114.03f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(117.04f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(123.11f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(126.15f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(129.16f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(132.20f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(150.19f, 46260, 2, 0.50f),   // Dramatic Lysis
        new(153.16f, 46263, 1, 0.80f),   // Roiling Mass
        new(154.32f, 46259, 1, 0.80f),   // Roiling Mass
        new(155.32f, 46260, 2, 0.50f),   // Dramatic Lysis
        new(158.17f, 46263, 1, 0.80f),   // Roiling Mass
        new(159.46f, 46259, 1, 0.80f),   // Roiling Mass
        new(160.24f, 46260, 2, 0.50f),   // Dramatic Lysis
        new(163.19f, 46263, 1, 0.80f),   // Roiling Mass
        new(164.37f, 46259, 1, 0.80f),   // Roiling Mass
        new(165.25f, 46260, 2, 0.50f),   // Dramatic Lysis
        new(168.17f, 46263, 1, 0.80f),   // Roiling Mass
        new(169.39f, 46259, 1, 0.80f),   // Roiling Mass
        new(183.15f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(188.55f, 47558, 8, 0.32f),   // Splattershed
        new(199.41f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(202.44f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(219.22f, 47395, 8, 0.48f),   // Metamitosis
        new(219.29f, 46256, 8, 0.50f),   // Dramatic Lysis
        new(229.07f, 46251, 2, 0.18f, TanksOnly: true),   // Split Scourge
        new(231.99f, 46248, 6, 0.63f),   // Venomous Scourge
        new(242.05f, 46295, 8, 1.67f),   // The Fixer
        new(244.23f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(247.27f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(267.91f, 46237, 4, 0.53f),   // Ravenous Reach
        new(268.35f, 46252, 4, 0.50f),   // Cell Shedding
        new(268.56f, 46250, 4, 0.50f),   // Dramatic Lysis
        new(276.16f, 46260, 2, 0.50f),   // Dramatic Lysis
        new(290.09f, 47558, 8, 0.32f),   // Splattershed
        new(316.23f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.38f),   // Mortal Slayer
        new(316.23f, 46230, 2, 0.50f, Share: 0.94f),   // Mortal Slayer
        new(319.27f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.50f),   // Mortal Slayer
        new(319.27f, 46230, 2, 0.50f, Share: 0.88f),   // Mortal Slayer
        new(322.25f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.38f),   // Mortal Slayer
        new(322.25f, 46230, 2, 0.50f, Share: 0.94f),   // Mortal Slayer
        new(325.25f, 46232, 1, 0.50f, TanksOnly: true, Share: 0.38f),   // Mortal Slayer
        new(325.25f, 46230, 2, 0.50f, Share: 0.88f),   // Mortal Slayer
        new(331.26f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(334.31f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(342.71f, 44489, 8, 0.32f),   // Slaughtershed
        new(351.57f, 46292, 4, 0.50f),   // Dramatic Lysis
        new(351.62f, 46293, 4, 0.55f),   // Fourth-wall Fusion
        new(357.81f, 47559, 8, 0.62f, Share: 0.44f),   // Raptor Knuckles
        new(362.39f, 47559, 8, 0.62f, Share: 0.44f),   // Raptor Knuckles
        new(371.62f, 44489, 8, 0.32f),   // Slaughtershed
        new(380.48f, 46292, 4, 0.50f),   // Dramatic Lysis
        new(380.53f, 46293, 4, 0.55f),   // Fourth-wall Fusion
        new(386.72f, 47559, 8, 0.62f, Share: 0.56f),   // Raptor Knuckles
        new(391.30f, 47559, 8, 0.62f, Share: 0.56f),   // Raptor Knuckles
        new(400.53f, 44489, 8, 0.32f),   // Slaughtershed
        new(409.39f, 46292, 4, 0.50f),   // Dramatic Lysis
        new(409.44f, 46293, 4, 0.55f),   // Fourth-wall Fusion
        new(415.63f, 47559, 8, 0.62f, Share: 0.50f),   // Raptor Knuckles
        new(420.19f, 47559, 8, 0.62f, Share: 0.50f),   // Raptor Knuckles
        new(424.12f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(427.17f, 46291, 2, 0.50f, TanksOnly: true),   // 46291
        new(443.89f, 46393, 8, 5.52f),   // Refreshing Overkill
    ];

    public static readonly IReadOnlyList<KnownHit> P2LindwurmII =
    [
        new(3.75f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(6.77f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(9.80f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(16.92f, 46376, 8, 2.10f),   // Arcadia Aflame
        new(17.88f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(20.90f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(23.93f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(30.00f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(33.02f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(36.05f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(39.08f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(39.97f, 46302, 2, 0.68f),   // Top-tier Slam
        new(40.88f, 46304, 4, 0.50f),   // Mighty Magic
        new(47.15f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(50.18f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(53.20f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(56.23f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(59.27f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(61.42f, 46302, 4, 0.68f),   // Top-tier Slam
        new(62.30f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(62.33f, 46304, 4, 0.50f),   // Mighty Magic
        new(70.87f, 46372, 1, 1.17f, TanksOnly: true, Share: 0.19f),   // Double Sobat
        new(70.87f, 46370, 1, 1.17f, TanksOnly: true, Share: 0.25f),   // Double Sobat
        new(70.87f, 46371, 1, 1.17f, TanksOnly: true, Share: 0.25f),   // Double Sobat
        new(70.87f, 46369, 1, 1.17f, TanksOnly: true, Share: 0.31f),   // Double Sobat
        new(77.37f, 46374, 2, 0.63f, TanksOnly: true),   // Esoteric Finisher
        new(80.49f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(83.52f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(86.52f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(92.59f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(95.62f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(98.66f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(101.69f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(107.74f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(110.78f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(113.81f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(116.84f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(119.88f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(128.23f, 46308, 1, 0.63f),   // Firefall Splash
        new(128.63f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(128.71f, 46309, 4, 0.50f),   // Scalding Waves
        new(130.20f, 46311, 3, 0.50f),   // Mana Burst
        new(131.66f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(134.69f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(135.89f, 46312, 8, 0.72f),   // Heavy Slam
        new(142.76f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(145.79f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(160.99f, 46384, 4, 0.68f),   // Timeless Spite
        new(162.84f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(164.69f, 48733, 4, 0.23f),   // Heavy Slam
        new(165.87f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(168.90f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(168.97f, 47329, 4, 0.50f),   // Scalding Waves
        new(171.94f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(172.72f, 48733, 4, 0.23f),   // Heavy Slam
        new(174.97f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(178.00f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(181.02f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(193.43f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(196.46f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(199.48f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(201.16f, 46334, 3, 0.50f),   // Bloody Burst
        new(207.46f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(210.49f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(213.53f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(219.57f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(222.61f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(230.02f, 46381, 4, 0.72f),   // Wailing Wave
        new(230.67f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(237.99f, 46376, 8, 2.10f),   // Arcadia Aflame
        new(238.75f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(247.15f, 46372, 1, 1.17f, TanksOnly: true, Share: 0.25f),   // Double Sobat
        new(247.15f, 46370, 1, 1.17f, TanksOnly: true, Share: 0.31f),   // Double Sobat
        new(247.15f, 46371, 1, 1.17f, TanksOnly: true, Share: 0.25f),   // Double Sobat
        new(247.15f, 46369, 1, 1.17f, TanksOnly: true, Share: 0.19f),   // Double Sobat
        new(253.65f, 46374, 2, 0.63f, TanksOnly: true),   // Esoteric Finisher
        new(256.76f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(259.80f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(262.83f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(270.69f, 46345, 8, 1.73f),   // Idyllic Dream
        new(270.89f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(276.94f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(279.98f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(283.01f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(286.04f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(293.09f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(299.17f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(302.19f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(305.24f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(312.28f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(318.35f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(321.38f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(324.41f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(327.45f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(330.48f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(337.53f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(345.59f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(345.66f, 46322, 8, 2.58f),   // Lindwurm's Meteor
        new(351.64f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(357.57f, 47577, 4, 0.63f),   // Arcadian Arcanum
        new(357.71f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(364.76f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(367.79f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(370.82f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(370.95f, 46361, 8, 0.72f, Share: 0.50f),   // Heavy Slam
        new(371.92f, 46360, 2, 0.50f, Share: 0.50f),   // Mana Burst
        new(373.85f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(375.89f, 46361, 8, 0.72f, Share: 0.50f),   // Heavy Slam
        new(376.87f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(377.07f, 46360, 2, 0.50f, Share: 0.50f),   // Mana Burst
        new(379.90f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(380.97f, 46361, 8, 0.72f, Share: 0.50f),   // Heavy Slam
        new(381.95f, 46360, 2, 0.50f, Share: 0.50f),   // Mana Burst
        new(382.92f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(385.87f, 46361, 8, 0.72f, Share: 0.50f),   // Heavy Slam
        new(385.93f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(387.07f, 46360, 2, 0.50f, Share: 0.50f),   // Mana Burst
        new(388.98f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(396.01f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(399.05f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(399.23f, 46324, 8, 0.63f),   // Cosmic Kiss
        new(399.78f, 46326, 2, 0.50f),   // Lindwurm's Dark II
        new(402.03f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(405.06f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(408.13f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(409.91f, 46328, 4, 0.63f),   // Lindwurm's Glare
        new(409.91f, 46330, 4, 0.63f),   // Lindwurm's Thunder II
        new(411.16f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(414.19f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(420.24f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(423.26f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(426.29f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(433.35f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(439.42f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(440.25f, 48733, 8, 0.23f),   // Heavy Slam
        new(446.45f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(449.47f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(456.53f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(459.55f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(461.20f, 48733, 8, 0.23f),   // Heavy Slam
        new(462.58f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(465.60f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(473.08f, 46345, 8, 1.73f),   // Idyllic Dream
        new(473.65f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(481.51f, 46372, 1, 1.17f, TanksOnly: true, Share: 0.31f),   // Double Sobat
        new(481.51f, 46370, 1, 1.17f, TanksOnly: true, Share: 0.25f),   // Double Sobat
        new(481.51f, 46371, 1, 1.17f, TanksOnly: true, Share: 0.25f),   // Double Sobat
        new(481.51f, 46369, 1, 1.17f, TanksOnly: true, Share: 0.19f),   // Double Sobat
        new(481.69f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(484.73f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(487.74f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(488.01f, 46374, 2, 0.63f, TanksOnly: true),   // Esoteric Finisher
        new(490.76f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(493.79f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(501.87f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(504.82f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(507.85f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(515.92f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(515.98f, 46388, 8, 1.73f),   // Arcadian Hell
        new(516.33f, 46387, 8, 2.08f),   // Arcadian Hell
        new(518.95f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(521.97f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(525.00f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(532.25f, 46389, 8, 1.72f),   // Arcadian Hell
        new(532.61f, 46387, 8, 2.08f),   // Arcadian Hell
        new(533.01f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(535.95f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(538.98f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
        new(542.01f, 46367, 1, 0.77f, TanksOnly: true),   // 46367
    ];
}

using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Ucob;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class UcobHits
{
    public static readonly IReadOnlyList<KnownHit> P2Nael =
    [
        new(3.70f, 9912, 8, 0.57f),   // Heavensfall
        new(9.28f, 9920, 4, 0.63f),   // Meteor Stream
        new(12.40f, 9920, 4, 0.63f),   // Meteor Stream
        new(15.18f, 9921, 1, 0.52f, TanksOnly: true),   // Dalamud Dive
        new(17.22f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(17.35f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(18.15f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(18.97f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(19.77f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(20.23f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(20.57f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(23.25f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(26.27f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(29.28f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(32.30f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(35.32f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(36.97f, 9926, 1, 1.08f),   // Iceball
        new(38.33f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(39.02f, 9926, 1, 1.08f),   // Iceball
        new(41.07f, 9926, 1, 1.08f),   // Iceball
        new(41.35f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(43.12f, 9926, 1, 1.08f),   // Iceball
        new(43.47f, 9917, 8, 1.28f, Share: 0.50f),   // Thermionic Beam
        new(44.37f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(46.37f, 9925, 8, 1.43f),   // Fireball
        new(47.38f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(50.40f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(52.25f, 9926, 1, 1.08f),   // Iceball
        new(53.42f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(53.93f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(54.30f, 9926, 1, 1.08f),   // Iceball
        new(54.73f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(55.55f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(56.35f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(56.35f, 9926, 1, 1.08f),   // Iceball
        new(56.43f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(57.15f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(58.42f, 9926, 1, 1.08f),   // Iceball
        new(59.45f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(61.52f, 9925, 1, 1.43f),   // Fireball
        new(62.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(65.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(68.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(68.77f, 9917, 8, 1.28f),   // Thermionic Beam
        new(71.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(74.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(77.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(78.57f, 9926, 1, 1.08f),   // Iceball
        new(80.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(80.62f, 9926, 1, 1.08f),   // Iceball
        new(82.67f, 9926, 1, 1.08f),   // Iceball
        new(83.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(84.70f, 9926, 1, 1.08f),   // Iceball
        new(86.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(87.69f, 9925, 7, 1.43f),   // Fireball
        new(89.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(90.20f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(91.02f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(91.82f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(92.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(92.62f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(93.44f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(95.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(98.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(99.86f, 9926, 1, 1.08f),   // Iceball
        new(101.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(101.91f, 9926, 1, 1.08f),   // Iceball
        new(101.91f, 9918, 1, 1.03f),   // Raven Dive
        new(103.96f, 9926, 1, 1.08f),   // Iceball
        new(104.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(106.01f, 9926, 1, 1.08f),   // Iceball
        new(107.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(108.86f, 9925, 6, 1.43f),   // Fireball
        new(110.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(113.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(114.14f, 9926, 1, 1.08f),   // Iceball
        new(115.26f, 9926, 1, 1.08f),   // Iceball
        new(116.38f, 9926, 1, 1.08f),   // Iceball
        new(116.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(117.49f, 9926, 1, 1.08f),   // Iceball
        new(118.59f, 9926, 1, 1.08f),   // Iceball
        new(119.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(119.73f, 9926, 1, 1.08f),   // Iceball
        new(120.83f, 9926, 1, 1.08f),   // Iceball
        new(121.94f, 9926, 1, 1.08f),   // Iceball
        new(122.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(125.48f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(129.65f, 9910, 1, 0.83f, TanksOnly: true),   // Ravensbeak
        new(130.63f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(133.64f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(136.66f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(140.61f, 9919, 1, 1.17f),   // Hypernova
        new(142.18f, 9919, 1, 1.17f),   // Hypernova
        new(143.84f, 9919, 1, 1.17f),   // Hypernova
        new(145.41f, 9919, 1, 1.17f),   // Hypernova
        new(149.39f, 9921, 1, 0.52f, TanksOnly: true, Share: 0.56f),   // Dalamud Dive
        new(149.51f, 9920, 4, 0.63f, Share: 0.44f),   // Meteor Stream
        new(152.36f, 9917, 8, 1.28f, Share: 0.56f),   // Thermionic Beam
        new(152.54f, 9921, 1, 0.52f, TanksOnly: true, Share: 0.44f),   // Dalamud Dive
        new(154.51f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(156.71f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(157.52f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(157.52f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(158.32f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(159.12f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(159.94f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(160.54f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(163.55f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(166.57f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(169.59f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(172.60f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(174.32f, 9918, 1, 1.03f, Share: 0.25f),   // Raven Dive
        new(174.57f, 9917, 8, 1.28f, Share: 0.44f),   // Thermionic Beam
        new(175.62f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(177.67f, 9917, 8, 1.28f, Share: 0.12f),   // Thermionic Beam
        new(178.63f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(181.65f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(184.67f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(185.62f, 9918, 1, 1.03f, Share: 0.38f),   // Raven Dive
        new(185.87f, 9917, 8, 1.28f, Share: 0.25f),   // Thermionic Beam
        new(187.68f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(188.96f, 9917, 8, 1.28f, Share: 0.25f),   // Thermionic Beam
        new(190.70f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(196.41f, 9910, 1, 0.83f, TanksOnly: true),   // Ravensbeak
        new(197.38f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(200.40f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(203.41f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(206.43f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(209.44f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(212.46f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(215.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
    ];

    public static readonly IReadOnlyList<KnownHit> P3Bahamut =
    [
        new(4.48f, 9937, 8, 0.33f),   // Seventh Umbral Era
        new(7.47f, 9938, 8, 0.33f),   // Calamitous Flame
        new(8.53f, 9938, 8, 0.33f),   // Calamitous Flame
        new(9.60f, 9938, 8, 0.33f),   // Calamitous Flame
        new(12.50f, 9939, 8, 0.33f),   // Calamitous Blaze
        new(16.23f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(19.25f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(22.25f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(22.27f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(25.28f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(30.28f, 9941, 1, 1.12f, TanksOnly: true),   // Flatten
        new(31.32f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(37.35f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(49.37f, 9948, 4, 0.42f),   // Megaflare
        new(52.43f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(53.53f, 9950, 3, 0.55f),   // Megaflare
        new(55.45f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(56.43f, 9946, 5, 1.12f),   // Earth Shaker
        new(58.47f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(58.52f, 9943, 2, 1.18f, TanksOnly: true),   // Tempest Wing
        new(61.48f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(62.35f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(64.50f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(70.35f, 9941, 1, 1.10f, TanksOnly: true),   // Flatten
        new(70.50f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(73.50f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(79.50f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(83.14f, 9901, 8, 1.08f),   // Liquid Hell
        new(84.30f, 9901, 8, 1.08f),   // Liquid Hell
        new(85.45f, 9901, 8, 1.08f),   // Liquid Hell
        new(86.37f, 9917, 8, 1.28f),   // Thermionic Beam
        new(86.62f, 9901, 8, 1.08f),   // Liquid Hell
        new(87.79f, 9901, 8, 1.08f),   // Liquid Hell
        new(93.41f, 9919, 1, 1.17f),   // Hypernova
        new(94.67f, 9950, 4, 0.55f),   // Megaflare
        new(94.99f, 9919, 1, 1.17f),   // Hypernova
        new(96.44f, 9951, 4, 0.67f),   // Megaflare
        new(96.57f, 9919, 2, 1.17f),   // Hypernova
        new(98.14f, 9919, 3, 1.17f),   // Hypernova
        new(103.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(106.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(106.64f, 9942, 8, 4.52f),   // Gigaflare
        new(109.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(112.48f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(112.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(114.58f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(115.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(116.66f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(118.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(121.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(124.51f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(130.53f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(139.39f, 9918, 1, 1.03f, Share: 0.56f),   // Raven Dive
        new(142.58f, 9918, 1, 1.03f, Share: 0.44f),   // Raven Dive
        new(145.56f, 9943, 2, 1.18f, TanksOnly: true),   // Tempest Wing
        new(146.61f, 9905, 8, 1.58f),   // Aetheric Profusion
        new(149.32f, 9920, 4, 0.63f),   // Meteor Stream
        new(154.66f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(157.67f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(157.72f, 9942, 8, 4.52f),   // Gigaflare
        new(159.74f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(160.69f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(163.70f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(168.80f, 9941, 1, 1.12f, TanksOnly: true),   // Flatten
        new(169.74f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(172.75f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(174.00f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(175.77f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(197.78f, 9912, 8, 0.57f),   // Heavensfall
        new(200.00f, 9951, 8, 0.67f),   // Megaflare
        new(203.96f, 9919, 1, 1.17f),   // Hypernova
        new(205.54f, 9919, 2, 1.17f),   // Hypernova
        new(207.13f, 9919, 5, 1.17f),   // Hypernova
        new(211.96f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(213.04f, 9900, 8, 1.02f),   // Fireball
        new(217.99f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(221.01f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(221.19f, 9942, 8, 4.52f),   // Gigaflare
        new(224.02f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(227.01f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(227.04f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(229.10f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(230.05f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(231.20f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(233.07f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(236.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(239.10f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(245.13f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(251.33f, 9920, 1, 0.63f, InTurns: true),   // Meteor Stream
        new(252.37f, 9920, 1, 0.63f, InTurns: true),   // Meteor Stream
        new(253.00f, 9903, 2, 0.47f),   // Hatch
        new(253.35f, 9920, 1, 0.63f, InTurns: true),   // Meteor Stream
        new(254.37f, 9920, 1, 0.63f, InTurns: true),   // Meteor Stream
        new(255.35f, 9920, 1, 0.63f, InTurns: true),   // Meteor Stream
        new(256.36f, 9920, 1, 0.63f, InTurns: true),   // Meteor Stream
        new(257.15f, 9903, 2, 0.47f),   // Hatch
        new(257.35f, 9920, 1, 0.63f, TanksOnly: true, InTurns: true),   // Meteor Stream
        new(258.36f, 9920, 1, 0.63f, TanksOnly: true, InTurns: true),   // Meteor Stream
        new(265.03f, 9946, 4, 1.12f),   // Earth Shaker
        new(266.25f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(269.26f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(270.06f, 9946, 4, 1.12f),   // Earth Shaker
        new(278.31f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(281.28f, 9942, 8, 4.52f),   // Gigaflare
        new(281.33f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(284.34f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(289.01f, 9941, 1, 1.12f, TanksOnly: true),   // Flatten
        new(290.37f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(292.22f, 9940, 1, 0.90f, TanksOnly: true),   // Flare Breath
        new(293.39f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(296.41f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(302.44f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(337.46f, 9950, 4, 0.55f),   // Megaflare
        new(339.24f, 9951, 4, 0.67f),   // Megaflare
    ];

    public static readonly IReadOnlyList<KnownHit> P4Adds =
    [
        new(8.00f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(9.30f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(11.03f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(12.33f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(13.12f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(13.75f, 9896, 1, 1.17f, TanksOnly: true),   // Plummet
        new(13.92f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(14.07f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(14.72f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(15.37f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(15.52f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(16.32f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(16.97f, 9901, 1, 1.08f),   // Liquid Hell
        new(17.10f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(18.13f, 9901, 1, 1.08f),   // Liquid Hell
        new(18.40f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(19.30f, 9901, 1, 1.08f),   // Liquid Hell
        new(20.13f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(20.45f, 9901, 1, 1.08f),   // Liquid Hell
        new(21.43f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(21.62f, 9901, 1, 1.08f),   // Liquid Hell
        new(23.17f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(26.20f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(27.50f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(28.10f, 9903, 1, 0.47f),   // Hatch
        new(29.23f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(30.35f, 9903, 1, 0.47f),   // Hatch
        new(30.53f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(32.27f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(33.57f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(35.30f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.50f),   // 9908
        new(36.60f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(38.33f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.50f),   // 9908
        new(39.63f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(40.85f, 9918, 1, 1.03f, Share: 0.44f),   // Raven Dive
        new(41.22f, 9917, 8, 1.28f, Share: 0.19f),   // Thermionic Beam
        new(41.37f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.44f),   // 9908
        new(42.67f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(43.92f, 9918, 1, 1.03f, Share: 0.56f),   // Raven Dive
        new(44.30f, 9917, 8, 1.28f, Share: 0.44f),   // Thermionic Beam
        new(44.40f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.56f),   // 9908
        new(47.43f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.88f),   // 9908
        new(48.73f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(50.47f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(51.77f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(54.80f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(57.83f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(59.57f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(60.63f, 9914, 8, 3.83f),   // Megaflare
        new(60.87f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(65.77f, 9910, 1, 0.83f, TanksOnly: true),   // Ravensbeak
        new(66.10f, 9897, 1, 1.20f, TanksOnly: true),   // Death Sentence
        new(66.75f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(66.98f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(69.78f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(69.88f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(70.02f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(70.48f, 9896, 1, 1.17f, TanksOnly: true),   // Plummet
        new(70.68f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(71.48f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(72.28f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(72.82f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(73.05f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(73.08f, 9909, 1, 0.53f, TanksOnly: true),   // Bahamut's Claw
        new(75.85f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(76.09f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(78.89f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(79.12f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(79.69f, 9901, 1, 1.08f),   // Liquid Hell
        new(80.85f, 9901, 1, 1.08f),   // Liquid Hell
        new(81.92f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(82.02f, 9901, 1, 1.08f),   // Liquid Hell
        new(82.15f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(83.17f, 9901, 1, 1.08f),   // Liquid Hell
        new(84.34f, 9901, 1, 1.08f),   // Liquid Hell
        new(84.95f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(85.19f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(87.99f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(88.22f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(91.02f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(91.07f, 9903, 1, 0.45f),   // Hatch
        new(93.24f, 9903, 1, 0.45f),   // Hatch
        new(94.06f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(94.29f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(97.09f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.50f),   // 9908
        new(97.32f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(100.12f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.50f),   // 9908
        new(100.36f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(103.16f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.12f),   // 9908
        new(103.39f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(103.52f, 9918, 1, 1.03f, Share: 0.50f),   // Raven Dive
        new(103.91f, 9917, 8, 1.28f, Share: 0.25f),   // Thermionic Beam
        new(106.19f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.62f),   // 9908
        new(106.42f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(106.61f, 9918, 1, 1.03f, Share: 0.50f),   // Raven Dive
        new(106.98f, 9917, 8, 1.28f, Share: 0.50f),   // Thermionic Beam
        new(109.23f, 9908, 1, 0.53f, TanksOnly: true, Share: 0.44f),   // 9908
        new(109.46f, 9895, 1, 0.80f, TanksOnly: true, Share: 0.50f),   // 9895
        new(112.26f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(112.49f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(115.29f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(115.53f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(118.33f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(121.83f, 9897, 1, 1.20f, TanksOnly: true),   // Death Sentence
        new(122.39f, 9910, 1, 0.83f, TanksOnly: true),   // Ravensbeak
        new(122.71f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(123.38f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(125.75f, 9895, 1, 0.80f, TanksOnly: true),   // 9895
        new(126.41f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(128.80f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(129.45f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(131.83f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(134.86f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(135.51f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(137.56f, 9914, 8, 3.83f),   // Megaflare
        new(137.89f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(138.54f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(140.93f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(141.58f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(143.96f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(144.61f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(146.99f, 9895, 1, 0.82f, TanksOnly: true),   // 9895
        new(147.64f, 9908, 1, 0.53f, TanksOnly: true),   // 9908
        new(150.02f, 9895, 1, 0.82f, TanksOnly: true, Share: 0.56f),   // 9895
    ];

    public static readonly IReadOnlyList<KnownHit> P5Golden =
    [
        new(9.97f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(16.05f, 9964, 8, 1.33f),   // Morn Afah
        new(22.08f, 9962, 2, 1.20f, TanksOnly: true),   // Akh Morn
        new(24.13f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(25.20f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(26.33f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(29.35f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(35.38f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(38.40f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(41.42f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(44.43f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(47.45f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(53.58f, 9962, 1, 1.20f, TanksOnly: true),   // Akh Morn
        new(55.63f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(56.70f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(57.77f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(58.90f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(61.92f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(64.93f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(71.12f, 9964, 8, 1.33f),   // Morn Afah
        new(74.08f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(77.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(83.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(86.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(89.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(92.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(95.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(98.09f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(104.44f, 9964, 8, 1.33f),   // Morn Afah
        new(105.36f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(108.36f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(111.36f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(116.44f, 9962, 1, 1.20f, TanksOnly: true),   // Akh Morn
        new(118.51f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(119.59f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(120.66f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(121.73f, 9963, 1, 0.90f, TanksOnly: true),   // Akh Morn
        new(122.86f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(125.86f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(128.86f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(134.89f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(137.91f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(140.93f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(143.94f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(146.96f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(154.22f, 9964, 8, 1.33f),   // Morn Afah
        new(157.17f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(160.19f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(166.20f, 9962, 2, 1.20f, TanksOnly: true),   // Akh Morn
        new(168.25f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(169.34f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(170.40f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(171.47f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(172.54f, 9963, 2, 0.90f, TanksOnly: true),   // Akh Morn
        new(173.67f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(176.68f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(179.70f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(185.73f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(188.75f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(191.76f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(194.78f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(197.80f, 9936, 1, 1.03f, TanksOnly: true),   // 9936
        new(205.06f, 9964, 8, 1.33f),   // Morn Afah
    ];
}

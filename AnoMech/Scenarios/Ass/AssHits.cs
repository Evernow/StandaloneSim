using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Ass;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class AssHits
{
    public static readonly IReadOnlyList<KnownHit> Zeless =
    [
        new(3.53f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(6.57f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(9.63f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(15.32f, 29871, 4, 0.30f),   // Show of Strength
        new(17.38f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(20.43f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(23.48f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(30.25f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(37.02f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(40.07f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(46.47f, 29873, 1, 0.42f),   // Firesteel Strike
        new(47.72f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(47.75f, 29874, 1, 0.42f),   // Firesteel Strike
        new(50.77f, 872, 1, 0.62f, TanksOnly: true, Share: 0.43f),   // attack
        new(55.78f, 872, 1, 0.62f, TanksOnly: true, Share: 0.35f),   // attack
        new(56.33f, 29876, 2, 0.52f),   // Blessed Beacon
        new(58.53f, 29877, 2, 0.52f),   // Blessed Beacon
        new(58.83f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(61.88f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(68.50f, 29869, 1, 0.60f, TanksOnly: true),   // Firesteel Fracture
        new(69.62f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(72.67f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(75.72f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(82.49f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(94.01f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(95.74f, 29879, 1, 0.30f),   // Cryptic Flames
        new(97.06f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(97.76f, 29879, 1, 0.30f),   // Cryptic Flames
        new(98.56f, 29879, 1, 0.30f),   // Cryptic Flames
        new(99.22f, 872, 1, 0.60f, TanksOnly: true, Share: 0.10f),   // attack
        new(100.56f, 29879, 1, 0.30f),   // Cryptic Flames
        new(106.76f, 872, 1, 0.60f, TanksOnly: true, Share: 0.17f),   // attack
        new(109.26f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(112.31f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(112.38f, 29879, 1, 0.30f),   // Cryptic Flames
        new(115.36f, 872, 1, 0.60f, TanksOnly: true, Share: 0.98f),   // attack
        new(121.51f, 29869, 1, 0.60f, TanksOnly: true),   // Firesteel Fracture
        new(121.74f, 872, 1, 0.60f, TanksOnly: true, Share: 0.03f),   // attack
        new(123.13f, 872, 1, 0.60f, TanksOnly: true),   // attack
        new(125.91f, 872, 1, 0.60f, TanksOnly: true, Share: 0.15f),   // attack
        new(130.56f, 29871, 4, 0.30f),   // Show of Strength
        new(131.01f, 872, 1, 0.62f, TanksOnly: true, Share: 0.85f),   // attack
        new(133.94f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(136.99f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(143.76f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(146.79f, 872, 1, 0.62f, TanksOnly: true, Share: 0.77f),   // attack
        new(151.61f, 872, 1, 0.62f, TanksOnly: true, Share: 0.22f),   // attack
        new(153.57f, 872, 1, 0.62f, TanksOnly: true, Share: 0.90f),   // attack
        new(176.12f, 29883, 4, 0.52f),   // Infern Wave
        new(184.13f, 29883, 4, 0.52f),   // Infern Wave
        new(192.01f, 29869, 1, 0.62f, TanksOnly: true),   // Firesteel Fracture
        new(192.43f, 872, 1, 0.62f, TanksOnly: true, Share: 0.10f),   // attack
        new(194.18f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(197.23f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(200.26f, 872, 1, 0.62f, TanksOnly: true, Share: 0.68f),   // attack
        new(204.94f, 872, 1, 0.62f, TanksOnly: true, Share: 0.32f),   // attack
        new(207.03f, 872, 1, 0.62f, TanksOnly: true, Share: 0.77f),   // attack
        new(211.84f, 872, 1, 0.62f, TanksOnly: true, Share: 0.22f),   // attack
        new(213.81f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(216.86f, 872, 1, 0.62f, TanksOnly: true, Share: 0.90f),   // attack
        new(223.06f, 29873, 1, 0.42f),   // Firesteel Strike
        new(224.49f, 29874, 1, 0.42f),   // Firesteel Strike
        new(225.46f, 872, 1, 0.62f, TanksOnly: true, Share: 0.52f),   // attack
        new(227.51f, 872, 1, 0.62f, TanksOnly: true, Share: 0.15f),   // attack
        new(232.39f, 872, 1, 0.62f, TanksOnly: true, Share: 0.35f),   // attack
        new(232.97f, 29876, 2, 0.52f),   // Blessed Beacon
        new(235.14f, 29877, 2, 0.52f),   // Blessed Beacon
        new(235.99f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(239.04f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(244.80f, 29871, 4, 0.30f),   // Show of Strength
        new(246.78f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(249.83f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(252.88f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(259.65f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(266.41f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(269.46f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(280.51f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(281.31f, 29879, 1, 0.32f),   // Cryptic Flames
        new(282.04f, 29883, 2, 0.52f),   // Infern Wave
        new(283.56f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(284.42f, 29879, 1, 0.32f),   // Cryptic Flames
        new(286.61f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(289.66f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(292.02f, 29883, 2, 0.52f),   // Infern Wave
        new(295.14f, 29879, 1, 0.32f),   // Cryptic Flames
        new(295.42f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(298.47f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(302.04f, 29883, 2, 0.52f),   // Infern Wave
        new(303.92f, 29879, 1, 0.32f),   // Cryptic Flames
        new(308.30f, 29879, 1, 0.32f),   // Cryptic Flames
        new(308.79f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(311.83f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(312.05f, 29883, 2, 0.52f),   // Infern Wave
        new(318.53f, 29869, 1, 0.62f, TanksOnly: true),   // Firesteel Fracture
        new(319.58f, 872, 1, 0.62f, TanksOnly: true),   // attack
        new(322.63f, 872, 1, 0.62f, TanksOnly: true),   // attack
    ];
}

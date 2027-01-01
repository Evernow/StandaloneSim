using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Tea;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class TeaHits
{
    public static readonly IReadOnlyList<KnownHit> P1LivingLiquid =
    [
        new(3.62f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(6.62f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(9.68f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(10.97f, 18864, 1, 0.82f, TanksOnly: true),   // Fluid Swing
        new(12.72f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(19.62f, 18470, 8, 1.62f),   // Cascade
        new(19.75f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(22.77f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(24.83f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(25.75f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(27.92f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(28.77f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(30.95f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(31.85f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(33.95f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(34.88f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(35.47f, 18476, 8, 1.00f),   // Hand of Parting
        new(36.92f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(37.30f, 18864, 1, 0.82f, TanksOnly: true),   // Fluid Swing
        new(37.40f, 18871, 1, 0.78f, TanksOnly: true),   // Fluid Strike
        new(37.90f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(38.32f, 18870, 3, 0.78f),   // Protean Wave
        new(39.20f, 18462, 5, 0.63f),   // Exhaust
        new(40.12f, 19278, 4, 0.53f),   // 19278
        new(40.90f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(42.73f, 18477, 8, 1.28f),   // Hand of Pain
        new(43.05f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(43.12f, 19278, 4, 0.53f),   // 19278
        new(43.87f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(46.12f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(46.12f, 19278, 2, 0.53f),   // 19278
        new(46.83f, 18464, 8, 0.93f),   // Reducible Complexity
        new(46.93f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(48.57f, 18464, 8, 0.93f, Share: 0.25f),   // Reducible Complexity
        new(49.12f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(49.12f, 19278, 2, 0.53f),   // 19278
        new(49.83f, 18462, 3, 0.63f),   // Exhaust
        new(49.97f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(52.12f, 19278, 2, 0.53f),   // 19278
        new(52.13f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(53.03f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(53.90f, 18464, 8, 0.93f),   // Reducible Complexity
        new(55.18f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(55.27f, 18464, 8, 0.93f, Share: 0.12f),   // Reducible Complexity
        new(56.10f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(56.43f, 18864, 1, 0.82f, TanksOnly: true),   // Fluid Swing
        new(56.55f, 18464, 8, 0.93f, Share: 0.12f),   // Reducible Complexity
        new(56.65f, 18871, 1, 0.78f, TanksOnly: true),   // Fluid Strike
        new(58.27f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(59.07f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(61.30f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(62.10f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(64.27f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(65.15f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(70.00f, 18477, 8, 1.28f),   // Hand of Pain
        new(70.37f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(71.63f, 18469, 4, 0.80f),   // Protean Wave
        new(73.35f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(74.70f, 18469, 4, 0.80f),   // Protean Wave
        new(76.42f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(77.49f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(79.44f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(80.50f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(80.67f, 18866, 8, 0.55f),   // Splash
        new(81.75f, 18866, 8, 0.55f),   // Splash
        new(82.50f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(82.84f, 18866, 8, 0.55f),   // Splash
        new(83.54f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(83.95f, 18866, 8, 0.55f),   // Splash
        new(85.07f, 18866, 8, 0.55f),   // Splash
        new(85.49f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(86.17f, 18471, 2, 0.52f, TanksOnly: true),   // Drainage
        new(86.20f, 18866, 8, 0.55f),   // Splash
        new(86.60f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(89.15f, 18477, 8, 1.28f),   // Hand of Pain
        new(91.52f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(92.11f, 18470, 8, 1.60f),   // Cascade
        new(93.61f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(94.61f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(96.64f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(97.61f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(99.72f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(100.72f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(102.72f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(103.69f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(108.84f, 18469, 4, 0.80f),   // Protean Wave
        new(108.91f, 18477, 8, 1.28f),   // Hand of Pain
        new(109.79f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(111.98f, 18469, 4, 0.80f),   // Protean Wave
        new(112.79f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(114.93f, 18870, 3, 0.78f),   // Protean Wave
        new(115.78f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(115.83f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(118.79f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(118.86f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(121.83f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(121.89f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
        new(124.13f, 18476, 8, 1.00f),   // Hand of Parting
        new(124.86f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(126.81f, 18866, 8, 0.55f),   // Splash
        new(127.90f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(127.95f, 18866, 8, 0.55f),   // Splash
        new(129.05f, 18866, 8, 0.55f),   // Splash
        new(129.18f, 18477, 8, 1.28f),   // Hand of Pain
        new(130.16f, 18866, 8, 0.55f),   // Splash
        new(131.28f, 18866, 8, 0.55f),   // Splash
        new(132.41f, 18866, 8, 0.55f),   // Splash
        new(133.78f, 18864, 1, 0.82f, TanksOnly: true),   // Fluid Swing
        new(133.94f, 18808, 1, 0.53f, TanksOnly: true),   // 18808
        new(134.01f, 18809, 1, 0.53f, TanksOnly: true),   // 18809
    ];

    public static readonly IReadOnlyList<KnownHit> I1LimitCut =
    [
        new(12.97f, 18484, 1, 0.32f),   // Alpha Sword
        new(14.68f, 19279, 1, 0.53f),   // Super Blassty Charge
        new(17.63f, 18484, 1, 0.32f),   // Alpha Sword
        new(19.35f, 19279, 1, 0.53f),   // Super Blassty Charge
        new(22.28f, 18484, 1, 0.32f),   // Alpha Sword
        new(23.97f, 19279, 1, 0.53f),   // Super Blassty Charge
        new(26.90f, 18484, 1, 0.32f),   // Alpha Sword
        new(28.60f, 19279, 1, 0.53f),   // Super Blassty Charge
        new(32.55f, 18516, 8, 1.28f),   // J Kick
    ];

    public static readonly IReadOnlyList<KnownHit> P2BjCc =
    [
        new(3.30f, 18516, 8, 1.28f),   // J Kick
        new(10.68f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(10.95f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(13.98f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(15.17f, 18882, 8, 1.25f),   // Whirlwind
        new(17.80f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(20.82f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(21.10f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(23.85f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(26.88f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(27.10f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(30.13f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(33.15f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(39.43f, 18487, 8, 0.63f),   // Photon
        new(46.12f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(46.30f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(49.33f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(52.30f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(52.35f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(53.83f, 18496, 3, 0.62f),   // Crashing Wave
        new(53.83f, 18497, 2, 0.62f),   // Crashing Thunder
        new(55.32f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(55.38f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(58.35f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(61.38f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(61.50f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(64.42f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(64.52f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(67.45f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(67.53f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(69.37f, 18511, 1, 0.63f, TanksOnly: true),   // Earth Missile
        new(70.47f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(70.57f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(71.18f, 18514, 1, 0.32f, TanksOnly: true),   // Hidden Mine
        new(72.32f, 18514, 1, 0.32f, TanksOnly: true, Share: 0.38f),   // Hidden Mine
        new(73.50f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(73.60f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(76.54f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(76.64f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(79.57f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(79.65f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(82.59f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(83.50f, 18496, 3, 0.60f),   // Crashing Wave
        new(83.50f, 18497, 2, 0.60f),   // Crashing Thunder
        new(85.62f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(86.67f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(92.87f, 18502, 1, 0.85f, TanksOnly: true),   // Flarethrower
        new(93.67f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(96.71f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(99.74f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(100.49f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(102.77f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(104.91f, 18882, 8, 1.25f),   // Whirlwind
        new(105.79f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(107.59f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(108.83f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(110.63f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(111.86f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(113.26f, 18496, 4, 0.60f),   // Crashing Wave
        new(113.26f, 18497, 2, 0.60f),   // Crashing Thunder
        new(113.66f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(114.89f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(116.68f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(117.91f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(119.71f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(120.94f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(122.75f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(123.98f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(127.01f, 18811, 1, 0.80f, TanksOnly: true),   // 18811
        new(134.19f, 18492, 8, 1.33f),   // Gavel
        new(135.09f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(135.89f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(138.13f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(138.93f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(141.16f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(144.29f, 18487, 2, 0.63f, TanksOnly: true),   // Photon
        new(152.19f, 18503, 2, 1.12f, TanksOnly: true),   // Double Rocket Punch
        new(154.09f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(154.29f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(157.12f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(159.81f, 18506, 1, 0.98f),   // Super Jump
        new(160.16f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(163.19f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(166.20f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(172.55f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(172.55f, 18882, 8, 1.25f),   // Whirlwind
        new(173.14f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(175.58f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(176.17f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(178.62f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(180.67f, 18882, 8, 1.25f),   // Whirlwind
        new(181.65f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(183.20f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(184.68f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
        new(186.22f, 18810, 1, 0.53f, TanksOnly: true),   // 18810
        new(187.70f, 18811, 1, 0.82f, TanksOnly: true),   // 18811
    ];

    public static readonly IReadOnlyList<KnownHit> I2TemporalStasis =
    [
        new(19.25f, 18529, 2, 0.67f),   // Plaint of Severity
        new(20.95f, 18539, 1, 0.32f, TanksOnly: true),   // Alpha Sword
        new(21.68f, 18540, 1, 0.82f, TanksOnly: true),   // Flarethrower
        new(22.02f, 18539, 1, 0.32f),   // Alpha Sword
        new(23.08f, 18539, 1, 0.32f),   // Alpha Sword
        new(24.02f, 18540, 1, 0.82f),   // Flarethrower
    ];

    public static readonly IReadOnlyList<KnownHit> P3AlexanderPrime =
    [
        new(13.05f, 19072, 1, 1.12f, TanksOnly: true),   // Chastening Heat
        new(14.78f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(16.20f, 19074, 1, 0.82f, TanksOnly: true),   // Divine Spear
        new(18.28f, 19074, 1, 0.82f, TanksOnly: true),   // Divine Spear
        new(20.38f, 19074, 1, 0.82f, TanksOnly: true),   // Divine Spear
        new(22.10f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(25.13f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(49.63f, 18524, 4, 0.62f),   // Judgment Crystal
        new(51.13f, 18546, 1, 0.32f),   // Aetheroplasm
        new(52.40f, 18546, 2, 0.32f),   // Aetheroplasm
        new(55.68f, 19080, 8, 0.82f),   // Tetrashatter
        new(56.62f, 19080, 8, 0.82f),   // Tetrashatter
        new(61.18f, 18540, 1, 0.82f, TanksOnly: true),   // Flarethrower
        new(63.30f, 18540, 1, 0.82f, TanksOnly: true),   // Flarethrower
        new(65.42f, 18540, 6, 0.80f),   // Flarethrower
        new(80.60f, 18529, 2, 0.67f),   // Plaint of Severity
        new(80.60f, 18530, 3, 0.67f),   // Plaint of Solidarity
        new(86.55f, 18539, 1, 0.30f),   // Alpha Sword
        new(87.62f, 18539, 1, 0.30f),   // Alpha Sword
        new(88.69f, 18539, 1, 0.30f),   // Alpha Sword
        new(90.40f, 18506, 1, 0.98f, TanksOnly: true),   // Super Jump
        new(93.07f, 18812, 1, 0.50f, TanksOnly: true),   // 18812
        new(96.11f, 18812, 1, 0.50f, TanksOnly: true),   // 18812
        new(102.47f, 19072, 1, 1.10f, TanksOnly: true),   // Chastening Heat
        new(104.17f, 18812, 1, 0.50f, TanksOnly: true),   // 18812
        new(107.19f, 18812, 1, 0.50f, TanksOnly: true),   // 18812
        new(107.64f, 19074, 1, 0.80f, TanksOnly: true),   // Divine Spear
        new(109.74f, 19074, 1, 0.80f, TanksOnly: true),   // Divine Spear
        new(111.84f, 19074, 1, 0.80f, TanksOnly: true),   // Divine Spear
        new(113.54f, 18812, 1, 0.50f, TanksOnly: true),   // 18812
        new(116.58f, 18812, 1, 0.50f, TanksOnly: true),   // 18812
        new(142.23f, 18484, 1, 0.32f),   // Alpha Sword
        new(142.89f, 18506, 1, 0.98f),   // Super Jump
        new(143.91f, 18883, 1, 0.53f),   // Super Blassty Charge
        new(146.46f, 18484, 1, 0.32f),   // Alpha Sword
        new(146.67f, 18537, 2, 0.17f),   // Repentance
        new(148.14f, 18883, 1, 0.53f),   // Super Blassty Charge
        new(150.71f, 18484, 1, 0.32f),   // Alpha Sword
        new(150.91f, 18536, 2, 0.17f),   // Repentance
        new(152.39f, 18883, 1, 0.53f),   // Super Blassty Charge
        new(154.94f, 18484, 1, 0.32f),   // Alpha Sword
        new(155.14f, 18535, 2, 0.17f),   // Repentance
        new(156.62f, 18883, 1, 0.53f),   // Super Blassty Charge
        new(161.82f, 19025, 8, 1.12f),   // Incinerating Heat
        new(166.34f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(169.37f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(174.85f, 19075, 8, 1.20f),   // Mega Holy
        new(176.42f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(181.98f, 19075, 8, 1.20f),   // Mega Holy
        new(183.47f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(186.50f, 18812, 1, 0.52f, TanksOnly: true),   // 18812
        new(198.06f, 18550, 8, 1.17f),   // J Storm
        new(202.63f, 18551, 8, 0.62f),   // J Wave
        new(205.66f, 18551, 8, 0.62f),   // J Wave
        new(208.69f, 18551, 8, 0.62f),   // J Wave
        new(211.73f, 18551, 8, 0.62f),   // J Wave
        new(214.76f, 18551, 8, 0.62f),   // J Wave
        new(217.79f, 18551, 8, 0.62f),   // J Wave
        new(220.81f, 18551, 8, 0.62f),   // J Wave
        new(223.84f, 18551, 8, 0.62f),   // J Wave
        new(226.87f, 18551, 8, 0.62f),   // J Wave
        new(229.90f, 18551, 8, 0.62f),   // J Wave
        new(232.94f, 18551, 8, 0.62f),   // J Wave
        new(287.92f, 18554, 8, 0.18f),   // Divine Judgment
    ];

    public static readonly IReadOnlyList<KnownHit> P4PerfectAlexander =
    [
        new(7.37f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(10.40f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(28.58f, 19083, 1, 0.53f, TanksOnly: true, Share: 0.75f),   // 19083
        new(37.67f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(40.70f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(47.10f, 18572, 8, 0.52f, Share: 0.50f),   // Individual Reprobation
        new(47.10f, 18573, 8, 0.52f, Share: 0.50f),   // Collective Reprobation
        new(53.17f, 18572, 8, 0.52f, Share: 0.50f),   // Individual Reprobation
        new(53.17f, 18573, 8, 0.52f, Share: 0.50f),   // Collective Reprobation
        new(55.85f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(101.56f, 18528, 1, 0.67f),   // Plaint of Obloquy
        new(102.11f, 18530, 4, 0.67f),   // Plaint of Solidarity
        new(102.64f, 18529, 3, 0.67f),   // Plaint of Severity
        new(110.39f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(113.43f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(119.48f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(119.81f, 18579, 2, 0.50f, TanksOnly: true),   // Ordained Capital Punishment
        new(120.89f, 18579, 2, 0.50f, TanksOnly: true),   // Ordained Capital Punishment
        new(121.96f, 18579, 2, 0.50f, TanksOnly: true),   // Ordained Capital Punishment
        new(125.60f, 18577, 1, 0.50f, TanksOnly: true),   // Ordained Punishment
        new(128.58f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(131.60f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(143.73f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(191.46f, 18530, 5, 0.67f),   // Plaint of Solidarity
        new(192.31f, 18565, 3, 0.52f),   // J Jump
        new(198.43f, 18572, 8, 0.52f, Share: 0.38f),   // Individual Reprobation
        new(198.43f, 18573, 8, 0.52f, Share: 0.62f),   // Collective Reprobation
        new(210.38f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(213.41f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(219.47f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(219.77f, 18579, 1, 0.52f, TanksOnly: true),   // Ordained Capital Punishment
        new(220.84f, 18579, 1, 0.52f, TanksOnly: true),   // Ordained Capital Punishment
        new(221.91f, 18579, 1, 0.52f, TanksOnly: true),   // Ordained Capital Punishment
        new(225.56f, 18577, 1, 0.52f, TanksOnly: true),   // Ordained Punishment
        new(228.55f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(231.59f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(240.69f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(243.72f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(246.73f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(251.92f, 18580, 8, 0.52f),   // Irresistible Grace
        new(255.83f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(258.86f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(264.93f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(265.45f, 18579, 1, 0.52f, TanksOnly: true),   // Ordained Capital Punishment
        new(266.51f, 18579, 1, 0.52f, TanksOnly: true),   // Ordained Capital Punishment
        new(267.58f, 18579, 1, 0.52f, TanksOnly: true),   // Ordained Capital Punishment
        new(271.23f, 18577, 1, 0.52f, TanksOnly: true),   // Ordained Punishment
        new(274.01f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(277.04f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(286.12f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(289.16f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(292.19f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(297.35f, 18580, 8, 0.52f),   // Irresistible Grace
        new(301.29f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(304.30f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
        new(307.34f, 19083, 1, 0.53f, TanksOnly: true),   // 19083
    ];
}

using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Umad;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static partial class UmadHits
{
    public static readonly IReadOnlyList<KnownHit> P1TeleTrouncing =
    [
        new(9.72f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(12.75f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(19.83f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(23.43f, 47783, 6, 0.65f),   // Double-trouble Trap
        new(29.08f, 47797, 4, 0.62f),   // Indulgent Will
        new(29.10f, 47798, 4, 0.63f),   // Idyllic Will
        new(42.82f, 47778, 8, 0.62f, Share: 0.50f),   // Flagrant Fire III
        new(42.83f, 47779, 8, 0.63f, Share: 0.50f),   // Flagrant Fire III
        new(45.30f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(49.45f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(52.48f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
    ];

    public static readonly IReadOnlyList<KnownHit> P2Forsaken =
    [
        new(2.13f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(11.08f, 47804, 8, 1.92f),   // Forsaken
        new(12.18f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(15.22f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(18.25f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(21.30f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(23.92f, 47809, 1, 0.63f),   // Spellscatter
        new(23.92f, 47808, 6, 0.63f),   // Spelldriver
        new(23.92f, 47810, 1, 0.63f),   // Spellwave
        new(25.33f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(33.08f, 47830, 1, 0.77f, TanksOnly: true, Share: 0.50f),   // Future's End
        new(33.08f, 47831, 1, 0.77f, Share: 0.50f),   // Past's End
        new(33.13f, 47832, 3, 0.77f, Share: 0.50f),   // Future's End
        new(33.13f, 47833, 3, 0.77f, Share: 0.50f),   // Past's End
        new(33.93f, 47809, 2, 0.63f),   // Spellscatter
        new(33.93f, 47810, 2, 0.63f),   // Spellwave
        new(44.97f, 47809, 1, 0.63f),   // Spellscatter
        new(44.97f, 47808, 6, 0.63f),   // Spelldriver
        new(44.97f, 47810, 1, 0.63f),   // Spellwave
        new(54.23f, 47830, 1, 0.77f, Share: 0.50f),   // Future's End
        new(54.23f, 47831, 1, 0.77f, Share: 0.50f),   // Past's End
        new(54.37f, 47832, 3, 0.77f, Share: 0.50f),   // Future's End
        new(54.37f, 47833, 3, 0.77f, Share: 0.50f),   // Past's End
        new(54.98f, 47809, 2, 0.63f),   // Spellscatter
        new(54.98f, 47810, 2, 0.63f),   // Spellwave
        new(66.00f, 47809, 1, 0.63f),   // Spellscatter
        new(66.00f, 47808, 6, 0.63f),   // Spelldriver
        new(66.00f, 47810, 1, 0.63f),   // Spellwave
        new(75.22f, 47830, 1, 0.75f, Share: 0.50f),   // Future's End
        new(75.22f, 47831, 1, 0.75f, Share: 0.50f),   // Past's End
        new(75.37f, 47832, 3, 0.75f, Share: 0.50f),   // Future's End
        new(75.37f, 47833, 3, 0.75f, Share: 0.50f),   // Past's End
        new(76.02f, 47809, 2, 0.63f),   // Spellscatter
        new(76.02f, 47810, 2, 0.63f),   // Spellwave
        new(87.05f, 47809, 1, 0.63f),   // Spellscatter
        new(87.05f, 47808, 6, 0.63f),   // Spelldriver
        new(87.05f, 47810, 1, 0.63f),   // Spellwave
        new(96.27f, 47830, 1, 0.75f, Share: 0.50f),   // Future's End
        new(96.27f, 47832, 3, 0.75f, Share: 0.50f),   // Future's End
        new(96.27f, 47831, 1, 0.75f, Share: 0.50f),   // Past's End
        new(96.27f, 47833, 3, 0.75f, Share: 0.50f),   // Past's End
        new(97.06f, 47809, 2, 0.63f),   // Spellscatter
        new(97.06f, 47810, 2, 0.63f),   // Spellwave
        new(110.28f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(116.64f, 47805, 8, 1.10f),   // Light of Judgment
    ];

    public static readonly IReadOnlyList<KnownHit> P3LimitCut =
    [
        new(4.47f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(5.07f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(7.48f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(8.10f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(9.28f, 47843, 8, 0.38f),   // Ultima Blaster
        new(11.28f, 47843, 8, 0.38f),   // Ultima Blaster
        new(13.30f, 47843, 8, 0.38f),   // Ultima Blaster
        new(14.97f, 47872, 8, 2.02f),   // Umbra Smash
        new(15.30f, 47843, 8, 0.38f),   // Ultima Blaster
        new(17.32f, 47843, 8, 0.38f),   // Ultima Blaster
        new(18.62f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(19.32f, 47843, 8, 0.38f),   // Ultima Blaster
        new(20.63f, 47864, 8, 0.63f),   // Cyclone
        new(21.20f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(21.32f, 47843, 8, 0.38f),   // Ultima Blaster
        new(21.65f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(23.32f, 47843, 8, 0.38f),   // Ultima Blaster
        new(26.72f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(27.30f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(29.75f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(30.33f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(32.22f, 47844, 1, 0.37f),   // Ultima Blaster
        new(32.77f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(33.35f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(37.85f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(38.82f, 47884, 1, 0.23f, TanksOnly: true),   // Thunder III
        new(40.87f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(41.85f, 47884, 1, 0.23f, TanksOnly: true),   // Thunder III
        new(42.43f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
    ];

    public static readonly IReadOnlyList<KnownHit> P3BlackHole =
    [
        new(12.63f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(12.90f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(14.07f, 47866, 7, 0.65f),   // Earthquake
        new(15.65f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(15.92f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(17.98f, 47866, 7, 0.65f),   // Earthquake
        new(18.68f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(18.95f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(21.72f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(21.98f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(24.75f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(25.45f, 47850, 8, 0.63f, Share: 0.50f),   // Shocking Impact
        new(25.48f, 47851, 8, 0.67f, Share: 0.50f),   // Shockwave
        new(27.78f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(28.05f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(30.82f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(31.08f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(32.80f, 47868, 1, 0.52f),   // Nothingness
        new(33.85f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(34.12f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(36.90f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(37.17f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(39.85f, 47868, 2, 0.52f),   // Nothingness
        new(39.93f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(42.87f, 47884, 1, 0.23f, TanksOnly: true),   // Thunder III
        new(42.97f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(45.20f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(45.87f, 47884, 1, 0.23f, TanksOnly: true),   // Thunder III
        new(48.23f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(51.28f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(54.03f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(54.30f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(55.90f, 47850, 8, 0.63f, Share: 0.50f),   // Shocking Impact
        new(55.93f, 47851, 8, 0.67f, Share: 0.50f),   // Shockwave
        new(57.07f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(57.33f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(60.10f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(60.37f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(63.35f, 47868, 3, 0.52f),   // Nothingness
        new(65.05f, 47866, 8, 0.65f),   // Earthquake
        new(68.43f, 47868, 3, 0.50f),   // Nothingness
        new(70.13f, 47866, 8, 0.65f),   // Earthquake
        new(73.53f, 47868, 3, 0.50f),   // Nothingness
        new(75.23f, 47866, 8, 0.65f),   // Earthquake
        new(78.59f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(81.45f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(84.19f, 47884, 1, 0.23f, TanksOnly: true),   // Thunder III
        new(84.50f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(86.65f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(87.19f, 47884, 1, 0.23f, TanksOnly: true),   // Thunder III
        new(87.52f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(89.70f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(90.55f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(92.72f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(93.57f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(94.66f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(97.62f, 47868, 3, 0.50f),   // Nothingness
        new(99.32f, 47866, 8, 0.65f),   // Earthquake
        new(102.72f, 47868, 3, 0.50f),   // Nothingness
        new(104.42f, 47866, 8, 0.65f),   // Earthquake
        new(107.83f, 47868, 3, 0.50f),   // Nothingness
        new(109.53f, 47866, 8, 0.65f),   // Earthquake
        new(123.26f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(123.90f, 47850, 8, 0.63f, Share: 0.50f),   // Shocking Impact
        new(123.91f, 47851, 8, 0.65f, Share: 0.50f),   // Shockwave
        new(124.96f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(126.30f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(131.13f, 47868, 2, 0.52f),   // Nothingness
        new(132.85f, 47866, 8, 0.65f),   // Earthquake
        new(138.19f, 47868, 1, 0.52f, TanksOnly: true),   // Nothingness
        new(139.91f, 47866, 8, 0.65f),   // Earthquake
        new(142.03f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(142.34f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(145.06f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(148.36f, 49744, 1, 0.80f, TanksOnly: true),   // 49744
        new(151.49f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(152.42f, 47856, 2, 0.48f, InTurns: true),   // Stomp-a-Mole
        new(152.62f, 47875, 4, 0.48f),   // Knock Down
        new(153.09f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(153.71f, 47856, 2, 0.48f, InTurns: true),   // Stomp-a-Mole
        new(154.52f, 49744, 1, 0.82f, TanksOnly: true),   // 49744
        new(154.99f, 47856, 2, 0.48f, InTurns: true),   // Stomp-a-Mole
        new(156.12f, 49746, 1, 0.55f, TanksOnly: true),   // 49746
        new(156.34f, 47856, 2, 0.48f, InTurns: true),   // Stomp-a-Mole
        new(158.16f, 47875, 4, 0.48f),   // Knock Down
    ];

    public static readonly IReadOnlyList<KnownHit> P4KefkaSays =
    [
        new(2.18f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(10.23f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(18.28f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(21.32f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(21.52f, 47892, 8, 1.42f),   // Grand Cross
        new(24.35f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(26.17f, 47905, 8, 0.93f, Share: 0.50f),   // Tsunami
        new(27.35f, 47904, 8, 2.12f, Share: 0.50f),   // Inferno
        new(32.40f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(35.43f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(36.45f, 47892, 8, 1.42f),   // Grand Cross
        new(38.47f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(41.08f, 47905, 8, 0.93f, Share: 0.50f),   // Tsunami
        new(41.50f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(42.27f, 47904, 8, 2.12f, Share: 0.50f),   // Inferno
        new(49.58f, 49746, 1, 0.82f, TanksOnly: true),   // 49746
        new(51.40f, 47892, 8, 1.42f),   // Grand Cross
        new(63.10f, 50068, 4, 0.48f),   // White Antilight
        new(63.10f, 50069, 4, 0.48f),   // Black Antilight
        new(68.84f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(72.02f, 47896, 2, 0.63f, Share: 0.50f),   // Death Bolt
        new(72.02f, 47898, 6, 0.63f, Share: 0.50f),   // Death Wave
        new(72.02f, 47897, 6, 0.63f, Share: 0.50f),   // Death Bolt
        new(72.02f, 47899, 2, 0.63f, Share: 0.50f),   // Death Wave
        new(74.00f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(82.05f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(85.09f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(90.42f, 49738, 8, 1.12f),   // Ultima Upsurge
        new(91.00f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(97.12f, 47896, 2, 0.63f, Share: 0.50f),   // Death Bolt
        new(97.12f, 47898, 6, 0.63f, Share: 0.50f),   // Death Wave
        new(97.12f, 47897, 6, 0.63f, Share: 0.50f),   // Death Bolt
        new(97.12f, 47899, 2, 0.63f, Share: 0.50f),   // Death Wave
        new(99.07f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(101.22f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(104.26f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(112.15f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(114.33f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(117.31f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
        new(120.34f, 49746, 1, 0.80f, TanksOnly: true),   // 49746
    ];

    public static readonly IReadOnlyList<KnownHit> P5Kefka =
    [
        new(13.57f, 47937, 8, 0.33f),   // Ultima Repeater
        new(14.27f, 47937, 8, 0.33f),   // Ultima Repeater
        new(14.98f, 47937, 8, 0.33f),   // Ultima Repeater
        new(15.65f, 47937, 8, 0.33f),   // Ultima Repeater
        new(18.67f, 50773, 4, 0.55f),   // Fell Forces
        new(18.75f, 50771, 2, 0.63f, TanksOnly: true),   // Fell Forces
        new(18.78f, 50772, 2, 0.67f),   // Fell Forces
        new(21.78f, 50773, 4, 0.55f),   // Fell Forces
        new(21.87f, 50771, 2, 0.63f, TanksOnly: true),   // Fell Forces
        new(21.90f, 50772, 2, 0.67f),   // Fell Forces
        new(24.92f, 50773, 4, 0.55f),   // Fell Forces
        new(25.00f, 50771, 2, 0.63f, TanksOnly: true),   // Fell Forces
        new(25.03f, 50772, 2, 0.67f),   // Fell Forces
        new(31.35f, 47951, 8, 0.65f),   // Chaotic Flood
        new(32.37f, 47951, 8, 0.65f),   // Chaotic Flood
        new(33.38f, 47951, 8, 0.65f),   // Chaotic Flood
        new(34.42f, 47951, 8, 0.65f),   // Chaotic Flood
        new(44.42f, 47954, 2, 0.63f, TanksOnly: true),   // Flare
        new(44.42f, 47956, 3, 0.63f),   // Holy
        new(47.60f, 47956, 3, 0.63f),   // Holy
        new(47.60f, 47955, 2, 0.63f, TanksOnly: true),   // Chaotic Flare
        new(51.17f, 47957, 2, 0.63f, TanksOnly: true),   // Flare Diffusion
        new(51.20f, 47958, 1, 0.67f, TanksOnly: true),   // Chaotic Holy
        new(55.57f, 50773, 4, 0.55f),   // Fell Forces
        new(55.65f, 50771, 1, 0.63f, TanksOnly: true),   // Fell Forces
        new(55.68f, 50772, 2, 0.67f),   // Fell Forces
        new(58.68f, 50773, 4, 0.55f),   // Fell Forces
        new(58.77f, 50771, 1, 0.63f, TanksOnly: true),   // Fell Forces
        new(58.80f, 50772, 2, 0.67f),   // Fell Forces
        new(74.27f, 47939, 4, 0.65f),   // Fire III
        new(74.27f, 47941, 2, 0.65f),   // Thunder III
        new(74.27f, 47940, 2, 0.65f),   // Blizzard III
        new(80.32f, 47939, 2, 0.65f),   // Fire III
        new(80.32f, 47941, 2, 0.65f),   // Thunder III
        new(80.32f, 47940, 2, 0.65f),   // Blizzard III
        new(86.30f, 47939, 2, 0.65f),   // Fire III
        new(86.30f, 47941, 2, 0.65f),   // Thunder III
        new(86.30f, 47940, 4, 0.65f),   // Blizzard III
        new(95.47f, 47937, 8, 0.33f),   // Ultima Repeater
        new(96.19f, 47937, 8, 0.33f),   // Ultima Repeater
        new(96.86f, 47937, 8, 0.33f),   // Ultima Repeater
        new(97.57f, 47937, 8, 0.33f),   // Ultima Repeater
        new(100.54f, 50773, 4, 0.55f),   // Fell Forces
        new(100.62f, 50771, 2, 0.63f, TanksOnly: true),   // Fell Forces
        new(100.66f, 50772, 2, 0.67f),   // Fell Forces
        new(103.72f, 50773, 4, 0.55f),   // Fell Forces
        new(103.81f, 50771, 2, 0.63f, TanksOnly: true),   // Fell Forces
        new(103.84f, 50772, 2, 0.67f),   // Fell Forces
        new(127.33f, 47935, 8, 0.63f),   // Stray Entropy
        new(136.43f, 47954, 2, 0.63f, TanksOnly: true),   // Flare
        new(136.43f, 47956, 3, 0.63f),   // Holy
        new(139.59f, 47956, 3, 0.63f),   // Holy
        new(139.59f, 47955, 2, 0.63f, TanksOnly: true),   // Chaotic Flare
        new(143.16f, 47957, 2, 0.63f, TanksOnly: true),   // Flare Diffusion
        new(143.19f, 47958, 1, 0.67f, TanksOnly: true),   // Chaotic Holy
        new(147.62f, 50773, 4, 0.55f),   // Fell Forces
        new(147.71f, 50771, 1, 0.63f, TanksOnly: true),   // Fell Forces
        new(147.74f, 50772, 2, 0.67f),   // Fell Forces
        new(150.74f, 50773, 4, 0.55f),   // Fell Forces
        new(150.82f, 50771, 1, 0.63f, TanksOnly: true),   // Fell Forces
        new(150.86f, 50772, 2, 0.67f),   // Fell Forces
        new(153.87f, 50773, 4, 0.55f),   // Fell Forces
        new(153.96f, 50771, 2, 0.63f, TanksOnly: true),   // Fell Forces
        new(153.99f, 50772, 2, 0.67f),   // Fell Forces
        new(165.32f, 47925, 8, 0.95f),   // Forsaken
        new(170.54f, 47929, 8, 0.82f),   // Forsaken Bonds
        new(173.70f, 47926, 8, 0.95f),   // Forsaken
        new(178.68f, 47929, 8, 0.82f),   // Forsaken Bonds
        new(181.87f, 47926, 8, 0.95f),   // Forsaken
        new(186.85f, 47929, 8, 0.82f),   // Forsaken Bonds
        new(190.03f, 47926, 8, 0.95f),   // Forsaken
        new(195.01f, 47929, 8, 0.82f),   // Forsaken Bonds
    ];
}

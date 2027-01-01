using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Uwu;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class UwuHits
{
    public static readonly IReadOnlyList<KnownHit> P3TitanGaols =
    [
        new(9.13f, 11110, 8, 0.75f),   // Geocrush
        new(17.72f, 11111, 8, 0.78f),   // Upheaval
        new(31.20f, 11288, 8, 0.92f),   // Tumult
        new(32.33f, 11288, 8, 0.92f),   // Tumult
        new(33.43f, 11288, 8, 0.92f),   // Tumult
        new(34.55f, 11288, 8, 0.92f),   // Tumult
        new(35.67f, 11288, 8, 0.92f),   // Tumult
        new(36.78f, 11288, 8, 0.92f),   // Tumult
        new(37.90f, 11288, 8, 0.92f),   // Tumult
        new(39.00f, 11288, 8, 0.92f),   // Tumult
        new(39.88f, 872, 1, 0.78f, TanksOnly: true),   // attack
        new(42.90f, 872, 1, 0.78f, TanksOnly: true),   // attack
    ];

    public static readonly IReadOnlyList<KnownHit> UltimatePredation =
    [
        new(30.85f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(33.88f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(38.90f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(41.93f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(44.98f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(47.52f, 11289, 2, 0.32f),   // Infernal Fetters
        new(50.00f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(59.50f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(62.72f, 11288, 8, 0.92f),   // Tumult
        new(63.72f, 11288, 8, 0.92f),   // Tumult
        new(64.55f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(64.82f, 11288, 8, 0.90f),   // Tumult
        new(65.48f, 11129, 1, 1.10f, TanksOnly: true),   // Viscous Aetheroplasm
        new(66.05f, 11288, 8, 0.90f),   // Tumult
        new(67.05f, 11288, 8, 0.90f),   // Tumult
        new(67.58f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(68.18f, 11288, 8, 0.90f),   // Tumult
        new(69.27f, 11288, 8, 0.90f),   // Tumult
        new(70.65f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(72.55f, 11092, 8, 1.23f),   // Mistral Shriek
        new(73.65f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
        new(76.07f, 11130, 1, 0.60f, TanksOnly: true),   // Viscous Aetheroplasm
        new(79.29f, 11131, 1, 2.93f, TanksOnly: true),   // Homing Lasers
        new(79.72f, 11127, 1, 1.17f, TanksOnly: true),   // 11127
    ];

    public static readonly IReadOnlyList<KnownHit> UltimateAnnihilation =
    [
        new(20.28f, 11101, 8, 0.93f),   // Flaming Crush
        new(21.95f, 11137, 2, 0.32f, TanksOnly: true),   // Aetheroplasm
        new(23.52f, 11081, 1, 1.00f),   // Mesohigh
        new(24.12f, 11079, 8, 0.52f),   // Super Cyclone
        new(24.37f, 11099, 1, 1.22f),   // Inferno Howl
        new(27.92f, 11137, 2, 0.32f, TanksOnly: true),   // Aetheroplasm
        new(35.92f, 11137, 1, 0.32f, TanksOnly: true),   // Aetheroplasm
        new(39.97f, 11137, 1, 0.32f, TanksOnly: true),   // Aetheroplasm
        new(40.93f, 11081, 1, 1.00f),   // Mesohigh
        new(41.53f, 11079, 8, 0.52f),   // Super Cyclone
        new(43.57f, 11143, 8, 1.13f),   // Tank Purge
    ];

    public static readonly IReadOnlyList<KnownHit> UltimateSuppression =
    [
        new(20.90f, 11083, 5, 0.42f),   // Mistral Song
        new(38.73f, 11081, 1, 1.00f, TanksOnly: true),   // Mesohigh
        new(39.33f, 11079, 8, 0.52f),   // Super Cyclone
        new(39.55f, 11101, 7, 0.93f),   // Flaming Crush
        new(44.82f, 11143, 8, 1.13f),   // Tank Purge
    ];
}

using System.Collections.Generic;
using AnoMech.Core.Game.Health;

namespace AnoMech.Scenarios.Top;

// The hits each scenario deals, when each lands on the clock of its whole run, on how many, and how long before that it is decided.
internal static class TopHits
{
    public static readonly IReadOnlyList<KnownHit> P1ProgramLoop =
    [
        new(3.85f, 31741, 1, 0.63f, TanksOnly: true),   // 31741
        new(6.87f, 31741, 1, 0.63f, TanksOnly: true),   // 31741
        new(9.88f, 31741, 1, 0.63f, TanksOnly: true),   // 31741
        new(17.97f, 31741, 1, 0.63f, TanksOnly: true),   // 31741
        new(29.12f, 31492, 2, 0.63f),   // Storage Violation
        new(29.20f, 31498, 2, 0.63f),   // Blaster
        new(38.12f, 31492, 2, 0.63f),   // Storage Violation
        new(38.17f, 31498, 2, 0.63f),   // Blaster
        new(47.12f, 31492, 2, 0.63f),   // Storage Violation
        new(47.13f, 31498, 2, 0.63f),   // Blaster
        new(56.08f, 31498, 2, 0.63f),   // Blaster
        new(56.12f, 31492, 2, 0.63f),   // Storage Violation
    ];

    public static readonly IReadOnlyList<KnownHit> P2PartySynergy =
    [
        new(22.38f, 31535, 8, 0.63f),   // Optimized Fire III
        new(33.88f, 31536, 8, 0.62f),   // Spotlight
    ];

    public static readonly IReadOnlyList<KnownHit> P3Intermission =
    [
        new(29.75f, 31571, 4, 0.63f),   // Sniper Cannon
        new(29.80f, 31572, 4, 0.68f),   // High-powered Sniper Cannon
    ];

    public static readonly IReadOnlyList<KnownHit> P3HelloWorld =
    [
        new(8.98f, 31573, 8, 1.27f),   // Hello, World
        new(14.93f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(17.95f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(20.98f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(32.80f, 31575, 4, 0.67f),   // Critical Overflow Bug
        new(32.82f, 31574, 4, 0.68f),   // Critical Synchronization Bug
        new(34.55f, 31587, 8, 0.63f),   // Patch
        new(36.10f, 31744, 1, 0.80f, TanksOnly: true),   // 31744
        new(37.42f, 31587, 8, 0.63f),   // Patch
        new(39.10f, 31744, 1, 0.82f, TanksOnly: true, Share: 0.75f),   // 31744
        new(42.13f, 31744, 1, 0.82f, TanksOnly: true, Share: 0.75f),   // 31744
        new(53.87f, 31575, 4, 0.67f),   // Critical Overflow Bug
        new(53.88f, 31574, 4, 0.68f),   // Critical Synchronization Bug
        new(55.63f, 31587, 8, 0.63f),   // Patch
        new(57.23f, 31744, 1, 0.82f, TanksOnly: true, Share: 0.88f),   // 31744
        new(58.48f, 31587, 8, 0.63f),   // Patch
        new(60.25f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(63.28f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(74.92f, 31575, 4, 0.65f),   // Critical Overflow Bug
        new(74.95f, 31574, 4, 0.68f),   // Critical Synchronization Bug
        new(76.70f, 31587, 8, 0.63f),   // Patch
        new(78.37f, 31744, 1, 0.80f, TanksOnly: true, Share: 0.75f),   // 31744
        new(79.50f, 31587, 8, 0.63f),   // Patch
        new(81.40f, 31744, 1, 0.80f, TanksOnly: true, Share: 0.75f),   // 31744
        new(84.42f, 31744, 1, 0.80f, TanksOnly: true, Share: 0.75f),   // 31744
        new(94.87f, 31587, 8, 0.63f),   // Patch
        new(96.01f, 31575, 2, 0.65f),   // Critical Overflow Bug
        new(96.04f, 31574, 4, 0.68f),   // Critical Synchronization Bug
        new(98.14f, 31587, 8, 0.63f),   // Patch
        new(99.54f, 31744, 1, 0.80f, TanksOnly: true),   // 31744
        new(102.57f, 31744, 1, 0.80f, TanksOnly: true),   // 31744
        new(105.59f, 31744, 1, 0.80f, TanksOnly: true),   // 31744
        new(108.63f, 31744, 1, 0.80f, TanksOnly: true),   // 31744
        new(117.43f, 31588, 8, 1.27f),   // Critical Error
    ];

    public static readonly IReadOnlyList<KnownHit> P3Monitors =
    [
        new(2.87f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(5.87f, 31744, 1, 0.80f, TanksOnly: true),   // 31744
        new(8.92f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
        new(20.73f, 31597, 8, 0.65f),   // Oversampled Wave Cannon
        new(24.90f, 31744, 1, 0.82f, TanksOnly: true),   // 31744
    ];

    public static readonly IReadOnlyList<KnownHit> P4BlueScreen =
    [
        new(24.77f, 31614, 8, 0.50f),   // Wave Cannon
        new(29.60f, 31615, 8, 0.38f),   // Wave Cannon
        new(34.92f, 31614, 8, 0.50f),   // Wave Cannon
        new(39.70f, 31615, 8, 0.38f),   // Wave Cannon
        new(45.15f, 31614, 8, 0.50f),   // Wave Cannon
        new(49.95f, 31615, 8, 0.38f),   // Wave Cannon
        new(65.78f, 31612, 8, 0.65f),   // Blue Screen
    ];

    public static readonly IReadOnlyList<KnownHit> P5Delta =
    [
        new(7.87f, 31624, 8, 1.15f),   // Run: ****mi* (Delta Version)
        new(28.75f, 31587, 8, 0.63f),   // Patch
        new(32.65f, 31587, 8, 0.63f),   // Patch
        new(36.48f, 31528, 1, 0.77f),   // Beyond Defense
        new(41.17f, 31597, 4, 0.65f),   // Oversampled Wave Cannon
        new(41.83f, 31529, 3, 0.82f),   // Pile Pitch
        new(52.18f, 31587, 8, 0.63f),   // Patch
        new(54.75f, 31625, 1, 0.63f),   // Hello, Near World
        new(54.75f, 33040, 1, 0.63f),   // Hello, Distant World
        new(55.83f, 31626, 1, 0.62f),   // Hello, Near World
        new(55.83f, 33041, 1, 0.62f),   // Hello, Distant World
        new(56.73f, 31626, 1, 0.62f),   // Hello, Near World
        new(56.73f, 33041, 1, 0.62f),   // Hello, Distant World
        new(62.30f, 31587, 8, 0.63f),   // Patch
    ];

    public static readonly IReadOnlyList<KnownHit> P5Sigma =
    [
        new(9.50f, 32788, 8, 1.03f),   // Run: ****mi* (Sigma Version)
        new(31.42f, 31602, 2, 0.48f),   // Hyper Pulse
        new(31.70f, 31604, 6, 0.67f),   // Wave Cannon
        new(44.32f, 31492, 4, 0.63f),   // Storage Violation
        new(44.35f, 31493, 4, 0.67f),   // Storage Violation
        new(68.43f, 31625, 1, 0.63f),   // Hello, Near World
        new(68.43f, 33040, 1, 0.63f),   // Hello, Distant World
        new(68.47f, 31602, 2, 0.48f),   // Hyper Pulse
        new(69.42f, 31626, 1, 0.62f),   // Hello, Near World
        new(69.42f, 33041, 1, 0.62f),   // Hello, Distant World
        new(70.42f, 31626, 1, 0.62f),   // Hello, Near World
        new(70.42f, 33041, 1, 0.62f),   // Hello, Distant World
    ];

    public static readonly IReadOnlyList<KnownHit> P5Omega =
    [
        new(7.03f, 32789, 8, 1.17f),   // Run: ****mi* (Omega Version)
        new(7.40f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(10.48f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(13.52f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(16.57f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(19.53f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(22.62f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(25.64f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(28.63f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(31.69f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(41.90f, 31625, 1, 0.63f),   // Hello, Near World
        new(41.90f, 33040, 1, 0.63f),   // Hello, Distant World
        new(42.40f, 31597, 2, 0.65f),   // Oversampled Wave Cannon
        new(42.88f, 31626, 1, 0.62f),   // Hello, Near World
        new(42.88f, 33041, 1, 0.62f),   // Hello, Distant World
        new(43.88f, 31626, 1, 0.62f),   // Hello, Near World
        new(43.88f, 33041, 1, 0.62f),   // Hello, Distant World
        new(58.23f, 32373, 2, 0.65f),   // Blaster
        new(59.92f, 31625, 1, 0.63f),   // Hello, Near World
        new(59.92f, 33040, 1, 0.63f),   // Hello, Distant World
        new(60.90f, 31626, 1, 0.62f),   // Hello, Near World
        new(60.90f, 33041, 1, 0.62f),   // Hello, Distant World
        new(61.90f, 31626, 1, 0.62f),   // Hello, Near World
        new(61.90f, 33041, 1, 0.62f),   // Hello, Distant World
        new(73.43f, 33197, 1, 1.00f, TanksOnly: true),   // Solar Ray
        new(76.95f, 31490, 1, 1.00f, TanksOnly: true),   // Solar Ray
        new(80.81f, 31746, 1, 0.80f, TanksOnly: true),   // 31746
        new(96.27f, 32626, 8, 1.00f),   // Blind Faith
    ];

    public static readonly IReadOnlyList<KnownHit> P6AlphaOmega =
    [
        new(15.22f, 31649, 8, 2.27f),   // Cosmo Memory
        new(18.78f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(21.90f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(45.38f, 31655, 2, 0.63f, TanksOnly: true),   // Cosmo Dive
        new(45.38f, 31656, 6, 0.63f),   // Cosmo Dive
        new(52.92f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(56.03f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(82.57f, 31659, 4, 0.65f),   // Wave Cannon
        new(84.59f, 31659, 4, 0.65f),   // Wave Cannon
        new(91.04f, 31658, 8, 0.78f),   // Wave Cannon
        new(95.77f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(98.91f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(116.38f, 31659, 4, 0.65f),   // Wave Cannon
        new(118.39f, 31659, 4, 0.65f),   // Wave Cannon
        new(124.85f, 31658, 8, 0.78f),   // Wave Cannon
        new(129.58f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(132.70f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(159.21f, 31655, 2, 0.63f, TanksOnly: true),   // Cosmo Dive
        new(159.21f, 31656, 6, 0.63f),   // Cosmo Dive
        new(166.74f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(169.85f, 32223, 2, 0.63f, TanksOnly: true),   // 32223
        new(183.47f, 32699, 4, 0.63f),   // Cosmo Meteor
        new(184.50f, 32699, 4, 0.63f),   // Cosmo Meteor
        new(189.48f, 32699, 4, 0.63f),   // Cosmo Meteor
        new(190.51f, 32699, 4, 0.63f),   // Cosmo Meteor
        new(201.49f, 31667, 5, 0.63f),   // Cosmo Meteor
        new(201.49f, 31668, 8, 0.63f),   // Cosmo Meteor
        new(215.02f, 31670, 8, 2.27f),   // Magic Number
        new(231.19f, 31670, 8, 2.27f),   // Magic Number
    ];
}

using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// For each hit: how late people still set off in pulls that go well and how far off they still stand, both on top of what the bots vary
// by themselves, and how long before the hit nearly all of them are there.
internal sealed record UmadSloppiness(Type Scenario, Sloppiness[] Hits, string? Part = null, Action<object>? Rolls = null)
{
    public static readonly IReadOnlyList<UmadSloppiness> All =
    [
        new(typeof(UmadP5KefkaScenario),
        [
            new(7.1f, 0.2f, 0.75f, 1.6f), new(8.1f, 0.2f, 1.25f, 0.2f), new(9.1f, 0.25f, 1.45f, 0.2f), new(10.1f, 0.2f, 1.5f, 0.2f),
        ], "Flood", KefkaPart.Flood()),
        new(typeof(UmadP5KefkaScenario),
        [
            new(14.18f, 0.2f, 0.45f, 1.65f), new(20.5f, 0.2f, 0.55f, 1.05f), new(26.34f, 0.2f, 0.5f, 0.6f),
        ], "Celestriad", KefkaPart.Celestriad()),
        new(typeof(UmadP5KefkaScenario),
        [
            new(7.58f, 0.2f, 2.3f, 0.3f), new(10.08f, 0.2f, 2.45f, 0.2f), new(12.58f, 0.6f, 1.95f, 0.3f), new(15.08f, 0.75f, 2.8f, 0.3f), new(17.58f, 0.85f, 3.15f, 0.3f),
            new(20.08f, 0.8f, 3.65f, 0.3f), new(25.09f, 0.2f, 0.3f, 0.3f),
        ], "Exaflares", KefkaPart.Exaflares()),
    ];
}

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Full before Pandora's Box, empty after it, and filled to the top once Paradise Lost's cast ends.
public sealed class FruP5PandoraGauge(float phaseTime)
    : FruGauge(phaseTime, phaseTime > SpentAt ? 0f : UnitsAtZero, phaseTime > SpentAt ? SpentAt : 0f, Fills)
{
    // On the phase's clock.
    private const float UnitsAtZero = 24_860f;
    // When the tank LB3 for Pandora's Box empties it, for a run that starts later.
    private const float SpentAt = 104.4f;

    private static readonly (float At, float Units)[] Fills =
    [
        (108.42f, 2400f), (120.7f, 900f), (147.7f, 1500f), (171.1f, 600f), (211.3f, 900f), (238.3f, 1800f), (259.19f, FullUnits),
    ];
}

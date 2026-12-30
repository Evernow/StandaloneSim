namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Empty at the pull. The marks' explosions, the last two charges and the second buster fill it.
public sealed class FruP1FatebreakerGauge(float time) : FruGauge(time, 0f, -FruP1FatebreakerState.FirstCastAfterPull, Fills)
{
    private static readonly (float At, float Units)[] Fills = [(33.06f, 300f), (104.21f, 300f), (106.71f, 300f), (122.97f, 300f), (139.08f, 300f)];
}

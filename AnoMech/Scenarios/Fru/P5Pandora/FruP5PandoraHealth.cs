using System;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Pandora's HP as the slowest parties that beat her take it down, each run a little ahead of or
// behind that.
internal sealed class FruP5PandoraHealth(Rng rng)
{
    public const float DiesAt = 268.1f;
    private const float EverySeconds = 6f;

    private static readonly float[] Percent =
    [
        100f, 96.5f, 91.6f, 87.6f, 84.7f, 82.9f, 81.6f, 79.7f, 78f, 76.6f, 75f, 73f, 70.9f, 68.7f, 66.8f, 65.2f, 63.5f, 61.8f, 60.5f, 58.7f, 57.5f, 55f,
        50.5f, 46.7f, 43.4f, 41.3f, 39.7f, 37.9f, 36.2f, 35f, 33.4f, 32.1f, 29.6f, 27.3f, 25.7f, 24.2f, 22.7f, 21.3f, 19.8f, 18.3f, 17.1f, 15.2f, 11f, 6.8f,
        3.6f, 0.3f,
    ];

    private readonly float aheadAtFirst = rng.NextSingle(-1.5f, 1.5f), aheadAtLast = rng.NextSingle(-1.5f, 1.5f);

    public float FractionAt(float phaseTime)
    {
        phaseTime = MathF.Max(phaseTime, 0f);
        var at = Math.Clamp(phaseTime / EverySeconds, 0f, Percent.Length - 1.001f);
        var usual = float.Lerp(Percent[(int)at], Percent[(int)at + 1], at % 1f);
        // Under 1% off early on, and closing in on the kill as it nears.
        var ahead = float.Lerp(aheadAtFirst, aheadAtLast, phaseTime / DiesAt) * MathF.Min(1f, MathF.Min(phaseTime / 18f, usual / 10f));
        return Math.Clamp((usual - ahead) / 100f, 0.001f, 1f);
    }
}

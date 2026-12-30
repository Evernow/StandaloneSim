using System;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// His HP as the slowest parties that beat him take it down, each run a little ahead of or behind that.
internal sealed class FruP1FatebreakerHealth(Rng rng)
{
    // Just before the cast that kills everyone goes off.
    public const float DiesAt = 153.2f;

    private static readonly (float At, float Percent)[] Usual =
    [
        (-FruP1FatebreakerState.FirstCastAfterPull, 100f), (-6f, 98.7f), (0f, 95.6f), (6f, 86.4f), (12f, 76.1f), (18f, 67.2f), (24f, 62.5f), (28f, 59.3f), (72.8f, 58.6f),
        (78f, 55.5f), (84f, 50.9f), (90f, 46.9f), (96f, 43.2f), (102f, 40.1f), (108f, 37f), (114f, 33.7f), (120f, 29.9f), (126f, 22f), (132f, 13.5f), (138f, 7f), (144f, 3.1f),
        (150f, 1f), (DiesAt, 0.2f),
    ];

    private readonly float aheadAtFirst = rng.NextSingle(-1.5f, 1.5f), aheadAtLast = rng.NextSingle(-1.5f, 1.5f);

    public float FractionAt(float time)
    {
        var next = Math.Clamp(Array.FindIndex(Usual, u => u.At > time), 1, Usual.Length - 1);
        var (before, after) = (Usual[next - 1], Usual[next]);
        var usual = float.Lerp(before.Percent, after.Percent, Math.Clamp((time - before.At) / (after.At - before.At), 0f, 1f));
        // Under 1% off early on, and closing in on the kill as it nears.
        var ahead = float.Lerp(aheadAtFirst, aheadAtLast, time / DiesAt) * MathF.Min(1f, MathF.Min((time - Usual[0].At) / 18f, usual / 10f));
        return Math.Clamp((usual - ahead) / 100f, 0.001f, 1f);
    }
}

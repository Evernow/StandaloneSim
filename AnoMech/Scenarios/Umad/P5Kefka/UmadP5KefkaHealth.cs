using System;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// Kefka's HP as the slowest parties that beat him take it down, each run a little ahead of or behind
// that. What the damage limit break takes comes off once it lands.
internal sealed class UmadP5KefkaHealth(Rng rng)
{
    public const float DiesAt = 224.4f;
    private const float LimitBreakTakes = 2.7f;
    private const float EverySeconds = 6f;

    private static readonly float[] Percent =
    [
        100f, 97.4f, 95f, 92.6f, 89.8f, 86.8f, 84.7f, 82.2f, 80.5f, 78.6f, 76.4f, 74.3f, 72.4f, 70.7f, 67.6f, 63.1f, 57.4f, 53.8f, 51.3f, 49.5f,
        47.8f, 46.1f, 44.3f, 42.6f, 40.5f, 37.8f, 35.4f, 33.4f, 31.5f, 29.6f, 27.9f, 26.1f, 24f, 22.1f, 19f, 13f, 7.7f, 4.4f, 1.9f,
    ];

    private readonly float aheadAtFirst = rng.NextSingle(-1.5f, 1.5f), aheadAtLast = rng.NextSingle(-1.5f, 1.5f);

    public float FractionAt(float phaseTime, bool limitBreakLanded)
    {
        phaseTime = MathF.Max(phaseTime, 0f);
        var at = Math.Clamp(phaseTime / EverySeconds, 0f, Percent.Length - 1.001f);
        var usual = float.Lerp(Percent[(int)at], Percent[(int)at + 1], at % 1f) - (limitBreakLanded ? LimitBreakTakes : 0f);
        // Under 1% off early on, and closing in on the kill as it nears.
        var ahead = float.Lerp(aheadAtFirst, aheadAtLast, phaseTime / DiesAt) * MathF.Min(1f, MathF.Min(phaseTime / 18f, usual / 10f));
        return Math.Clamp((usual - ahead) / 100f, 0.001f, 1f);
    }
}

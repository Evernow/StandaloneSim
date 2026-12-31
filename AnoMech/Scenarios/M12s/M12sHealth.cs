using System;
using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.M12s;

// Their HP as the slowest parties that beat them take it down, each run a little ahead of or behind that.
internal sealed class M12sHealth(Rng rng)
{
    // Lindwurm is down to his last hit point just before Refreshing Overkill goes off, Lindwurm II falls just before
    // its last Arcadian Hell does.
    public const float LindwurmIsBeaten = 427.3f, LindwurmIIDies = 543f;
    // The first can't be killed.
    public const float LastHitPoint = 1e-9f;

    private static readonly (float At, float Percent)[] First =
    [
        (-10f, 100f), (-6f, 99.2f), (0f, 97f), (6f, 93.9f), (12f, 90.8f), (18f, 88.8f), (24f, 87.6f), (30f, 86.6f), (36f, 85.6f), (42f, 84.3f), (48f, 83.2f), (54f, 82.2f),
        (60f, 80.7f), (66f, 79.1f), (72f, 77.6f), (78f, 76.7f), (84f, 75.7f), (90f, 74.8f), (96f, 73.6f), (102f, 72.6f), (108f, 71.7f), (114f, 70.6f), (120f, 68.9f), (126f, 65.8f),
        (132f, 63.2f), (138f, 61.2f), (144f, 60.1f), (150f, 59f), (156f, 58f), (162f, 56.9f), (168f, 55.7f), (174f, 54.6f), (180f, 53.3f), (186f, 51.5f), (192f, 50f), (198f, 48.6f),
        (204f, 48.3f), (210f, 48.3f), (216f, 47.7f), (222f, 46.6f), (228f, 45.7f), (234f, 44.5f), (240f, 43.2f), (246f, 40.4f), (252f, 38.1f), (258f, 36.5f), (264f, 35.4f), (270f, 34.4f),
        (276f, 33.4f), (282f, 32.2f), (288f, 31.3f), (294f, 30.2f), (300f, 29f), (306f, 27.5f), (312f, 26f), (318f, 24.8f), (324f, 23.8f), (330f, 22.6f), (336f, 21.6f), (342f, 20.8f),
        (348f, 19.8f), (354f, 18.9f), (360f, 17.7f), (366f, 15.3f), (372f, 13.1f), (378f, 10.9f), (384f, 9.1f), (390f, 7.7f), (396f, 6.4f), (402f, 5.6f), (408f, 4.3f), (414f, 3.2f),
        (420f, 1.9f),
        (425f, 0.6f), (LindwurmIsBeaten, 0f),
    ];

    private static readonly (float At, float Percent)[] Second =
    [
        (-10f, 100f), (-6f, 99.4f), (0f, 97.8f), (6f, 95.3f), (12f, 92.9f), (18f, 91.4f), (24f, 90.4f), (30f, 89.4f), (36f, 88.6f), (42f, 87.8f), (48f, 86.9f), (54f, 86.2f),
        (60f, 85f), (66f, 83.6f), (72f, 82.4f), (78f, 81.4f), (84f, 80.4f), (90f, 79.6f), (96f, 78.7f), (102f, 77.8f), (108f, 76.8f), (114f, 76f), (120f, 75.3f), (126f, 73.8f),
        (132f, 72f), (138f, 70.1f), (144f, 69.1f), (150f, 68.2f), (156f, 67.3f), (162f, 66.5f), (168f, 65.6f), (174f, 64.7f), (180f, 63.7f), (186f, 62.6f), (192f, 61.5f), (198f, 60.5f),
        (204f, 59.5f), (210f, 58.5f), (216f, 57.8f), (222f, 57f), (228f, 56.3f), (234f, 55.4f), (240f, 54.6f), (246f, 53.4f), (252f, 51.4f), (258f, 49.4f), (264f, 47.7f), (270f, 46.6f),
        (276f, 45.7f), (282f, 45f), (288f, 44.2f), (294f, 43.3f), (300f, 42.4f), (306f, 41.1f), (312f, 39.7f), (318f, 38.5f), (324f, 37.6f), (330f, 36.8f), (336f, 35.9f), (342f, 34.9f),
        (348f, 34.1f), (354f, 33.3f), (360f, 32.5f), (366f, 31.5f), (372f, 29.8f), (378f, 28.4f), (384f, 26.7f), (390f, 25.5f), (396f, 24.6f), (402f, 24f), (408f, 23.5f), (414f, 22.8f),
        (420f, 22f), (426f, 21.1f), (432f, 20.4f), (438f, 19.4f), (444f, 18.2f), (450f, 17.3f), (456f, 16.5f), (462f, 15.7f), (468f, 15f), (474f, 14.1f), (480f, 13.2f), (486f, 12.1f),
        (492f, 10.5f), (498f, 8.8f), (504f, 7f), (510f, 5.4f), (516f, 4.3f), (522f, 3.5f), (528f, 2.5f), (534f, 1.5f), (540f, 0.4f),
        (LindwurmIIDies, 0f),
    ];

    private readonly float aheadAtFirst = rng.NextSingle(-1.5f, 1.5f), aheadAtLast = rng.NextSingle(-1.5f, 1.5f);

    public float FractionAt(bool secondPhase, float time)
    {
        var usually = secondPhase ? Second : First;
        var next = Math.Clamp(Array.FindIndex(usually, u => u.At > time), 1, usually.Length - 1);
        if (time >= usually[^1].At) return secondPhase ? 0f : LastHitPoint;
        var (before, after) = (usually[next - 1], usually[next]);
        var usual = float.Lerp(before.Percent, after.Percent, Math.Clamp((time - before.At) / (after.At - before.At), 0f, 1f));
        // Under 1% off early on, and closing in on the end as it nears.
        var ahead = float.Lerp(aheadAtFirst, aheadAtLast, time / usually[^1].At) * MathF.Min(1f, MathF.Min((time - usually[0].At) / 18f, usual / 10f));
        return Math.Clamp((usual - ahead) / 100f, 0.0005f, 1f);
    }
}

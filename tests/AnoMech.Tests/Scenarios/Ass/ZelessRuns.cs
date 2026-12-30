using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Ass;

namespace AnoMech.Tests;

internal static class ZelessRuns
{
    public static readonly ZelessPractice[] Parts =
        [ZelessPractice.CrypticPortal, ZelessPractice.CrypticFlames, ZelessPractice.Banishment, ZelessPractice.MirrorPortals, ZelessPractice.FinalBrand];

    public static StartPick Only(ZelessPractice part) => new((int)part, AfterStart.Stop);

    // A part's own time, five seconds of which come before its Infern Brand, on the clock of a run from its start.
    public static float At(ZelessPractice part, float time) => time + part switch
    {
        ZelessPractice.CrypticPortal => 18.5f,
        ZelessPractice.Banishment => 10f,
        _ => 0f,
    };
}

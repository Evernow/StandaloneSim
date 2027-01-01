using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Tea.P3AlexanderPrime;

public enum P3Practice
{
    WholePhase,
    ChasteningHeatOne,
    Inception,
    ChasteningHeatTwo,
    Wormhole,
    MegaHolyAndDivineJudgment,
}

public sealed record P3PracticeEntry(P3Practice Practice, string Label, float Start, string Covers) : StartPoint(Label, Start, Covers);

// Each part starts under Alexander Prime in the centre, once the last hit before it has landed and the
// tanks have swapped.
public static class TeaP3AlexanderPrimePractice
{
    public static readonly P3PracticeEntry[] All =
    [
        new(P3Practice.WholePhase, "Whole phase", 0f, "Alexander Prime's arrival to Divine Judgment."),
        new(P3Practice.ChasteningHeatOne, "Chastening Heat 1", 0f, "The first tankbuster and three Divine Spears, up to Inception Formation."),
        new(P3Practice.Inception, "Inception", 22.5f,
            "The orbs, crystals and True Heart, then the debuffs, Sacrament, swords and Super Jump, up to the second Chastening Heat."),
        new(P3Practice.ChasteningHeatTwo, "Chastening Heat 2", 91.6f, "The second tankbuster and three Divine Spears, up to Wormhole Formation."),
        new(P3Practice.Wormhole, "Wormhole", 113.5f,
            "The numbers, chakrams, wormholes, Sacrament and Apocalyptic Ray, then the stack and Enumerations, up to Mega Holy."),
        new(P3Practice.MegaHolyAndDivineJudgment, "Mega Holy + Divine Judgment", 167f,
            "Two raidwides, then the robots with their J Waves, up to the raidwide that needs a tank LB3."),
    ];

    public static P3PracticeEntry Of(P3Practice practice) => All[(int)practice];

    public static bool Plays(P3Practice practice, bool keepsGoing, P3Practice part)
        => practice == P3Practice.WholePhase || part == practice || keepsGoing && part > practice;

    // Where a run stops: the next part's start, or the phase's end.
    public static float RunEnd(P3Practice practice, bool keepsGoing)
        => keepsGoing || practice is P3Practice.WholePhase or P3Practice.MegaHolyAndDivineJudgment ? float.MaxValue : All[(int)practice + 1].Start;

    // Whether a timeline moment is part of the run.
    public static bool Covers(P3Practice practice, bool keepsGoing, float time)
        => time >= Of(practice).Start && time < RunEnd(practice, keepsGoing);
}

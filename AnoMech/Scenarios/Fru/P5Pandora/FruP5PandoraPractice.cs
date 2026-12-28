using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public enum P5Practice
{
    WholePhase,
    FulgentBladeOne,
    ParadiseRegainedOne,
    PolarizingStrikesOne,
    PandorasBox,
    FulgentBladeTwo,
    ParadiseRegainedTwo,
    PolarizingStrikesTwo,
    FulgentBladeThree,
    ParadiseLost,
}

// PhaseTime: on the clock everything in the phase is timed by, which stands at PartyIsFree as the phase opens.
public sealed record P5PracticeEntry(P5Practice Practice, string Label, float PhaseTime, string Covers) : StartPoint(Label, PhaseTime - FruP5PandoraPractice.PartyIsFree, Covers);

public static class FruP5PandoraPractice
{
    // The cutscene is over and the party opens its burst.
    public const float PartyIsFree = -4f;

    public static readonly P5PracticeEntry[] All =
    [
        new(P5Practice.WholePhase, "Whole phase", PartyIsFree, "The first Fulgent Blade to Pandora's death."),
        new(P5Practice.FulgentBladeOne, "Fulgent Blade 1", PartyIsFree, "The exalines, then Akh Morn's two stacks."),
        new(P5Practice.ParadiseRegainedOne, "Paradise Regained 1", 37.4f, "The towers and wings, then Polarizing Strikes."),
        new(P5Practice.PolarizingStrikesOne, "Polarizing Strikes 1", 66.2f, "The four pairs of line stacks, from the last tower on."),
        new(P5Practice.PandorasBox, "Pandora's Box", 95f, "The raidwide that needs a tank LB3."),
        new(P5Practice.FulgentBladeTwo, "Fulgent Blade 2", 113.19f, "The second exalines and Akh Morn."),
        new(P5Practice.ParadiseRegainedTwo, "Paradise Regained 2", 154.72f, "The second towers and wings, then Polarizing Strikes, sooner than the first time."),
        new(P5Practice.PolarizingStrikesTwo, "Polarizing Strikes 2", 178.25f, "The second four pairs of line stacks, from the last tower on."),
        new(P5Practice.FulgentBladeThree, "Fulgent Blade 3", 203.89f, "The last exalines and Akh Morn."),
        new(P5Practice.ParadiseLost, "Paradise Lost", 245.27f, "The enrage and its melee LB3."),
    ];

    public static P5PracticeEntry Of(P5Practice practice) => All[(int)practice];

    // Paradise Regained runs on into Polarizing Strikes, whose own start is for those alone.
    public static bool Plays(P5Practice practice, bool keepsGoing, P5Practice part)
        => practice == P5Practice.WholePhase || part == practice || keepsGoing && part > practice
           || (practice, part) is (P5Practice.ParadiseRegainedOne, P5Practice.PolarizingStrikesOne) or (P5Practice.ParadiseRegainedTwo, P5Practice.PolarizingStrikesTwo);
}

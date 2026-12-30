using AnoMech.Core.Scenarios;

namespace AnoMech.Scenarios.Umad.P5Kefka;

public enum UmadP5Part
{
    WholePhase,
    UltimaRepeater,
    Flood,
    OrchestraOne,
    Celestriad,
    Exaflares,
    OrchestraTwo,
    Forsaken,
}

// PhaseTime: on the clock everything in the phase is timed by, which stands at 0 as Kefka can first be hit.
public sealed record UmadP5PracticeEntry(UmadP5Part Part, string Label, float PhaseTime, string Covers) : StartPoint(Label, PhaseTime - UmadP5KefkaPractice.PartyIsFree, Covers);

public static class UmadP5KefkaPractice
{
    // The party can move and Kefka already stands there.
    public const float PartyIsFree = -5f;

    public static readonly UmadP5PracticeEntry[] All =
    [
        new(UmadP5Part.WholePhase, "Whole phase", PartyIsFree, "The first Ultima Repeater to Kefka's death."),
        new(UmadP5Part.UltimaRepeater, "Ultima Repeater", PartyIsFree, "The opening raidwides, then three Fell Forces."),
        new(UmadP5Part.Flood, "Flood", 18.66f, "The four waves of lanes with a stack on each."),
        new(UmadP5Part.OrchestraOne, "Maddening Orchestra 1", 31.4f, "Flares and Holies, the tank swap, then two Fell Forces on the tank with the invulnerability."),
        new(UmadP5Part.Celestriad, "Celestriad", 53.55f, "The three sets of element towers."),
        new(UmadP5Part.Exaflares, "Exaflares", 96.59f, "The rolling fire, then the spread."),
        new(UmadP5Part.OrchestraTwo, "Maddening Orchestra 2", 123.4f, "The second Flares and Holies and the swap back, then three Fell Forces."),
        new(UmadP5Part.Forsaken, "Forsaken", 148.1f, "The four stacks around the arena while the floor breaks away, then the enrage and its LB3."),
    ];

    public static UmadP5PracticeEntry Of(UmadP5Part part) => All[(int)part];

    public static bool Plays(UmadP5Part practice, bool keepsGoing, UmadP5Part part)
        => practice == UmadP5Part.WholePhase || part == practice || keepsGoing && part > practice;
}

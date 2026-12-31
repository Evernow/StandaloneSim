using System.Linq;

namespace AnoMech.Scenarios.M12s;

public static class M12sTimes
{
    // From when on a part's bots are on their way to it, on its phase's clock.
    public static float Begins(M12sPart part) => part switch
    {
        M12sPart.Act1 => 52f,
        M12sPart.Act2 => 98f,
        M12sPart.Act3 => 187f,
        M12sPart.CurtainCall => 233f,
        M12sPart.SecondMortalSlayer => 284f,
        M12sPart.Slaughtershed => 320f,
        M12sPart.Replication2 => 69f,
        M12sPart.MutatingCells => 167.5f,
        M12sPart.IdyllicDream => 251f,
        M12sPart.IdyllicTowers => 378f,
        M12sPart.ArcadianHell => 456.2f,
        _ => -20f,
    };

    // The part a moment of a phase falls in.
    public static M12sPart At(bool secondPhase, float time)
        => System.Enum.GetValues<M12sPart>().Last(part => part is not (M12sPart.FirstPhase or M12sPart.SecondPhase) && M12sSettings.IsInTheSecondPhase(part) == secondPhase && Begins(part) <= time);
}

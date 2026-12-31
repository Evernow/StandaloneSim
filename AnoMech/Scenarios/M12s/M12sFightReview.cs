using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.M12s;

// Each part the run plays, on the phase's clock.
internal static class M12sFightReview
{
    private static readonly (M12sPart Part, string Name, Func<Pull, M12sPlayed, MechanicReview> Of)[] Parts =
    [
        (M12sPart.MortalSlayer, "Mortal Slayer", (its, played) => new M12sMortalSlayerReview(its, played, second: false)),
        (M12sPart.Act1, "Act 1", (its, played) => new M12sAct1Review(its, played)),
        (M12sPart.Act2, "Act 2", (its, played) => new M12sAct2Review(its, played)),
        (M12sPart.Act3, "Act 3", (its, played) => new M12sAct3Review(its, played)),
        (M12sPart.CurtainCall, "Curtain Call", (its, played) => new M12sCurtainCallReview(its, played)),
        (M12sPart.SecondMortalSlayer, "Mortal Slayer 2", (its, played) => new M12sMortalSlayerReview(its, played, second: true)),
        (M12sPart.Slaughtershed, "Slaughtershed", (its, played) => new M12sSlaughtershedReview(its, played)),
        (M12sPart.Replication1, "Replication 1", (its, played) => new M12sReplication1Review(its, played)),
        (M12sPart.Replication2, "Replication 2", (its, played) => new M12sReplication2Review(its, played)),
        (M12sPart.MutatingCells, "Mutating Cells", (its, played) => new M12sMutatingCellsReview(its, played)),
        (M12sPart.IdyllicDream, "Idyllic Dream", (its, played) => new M12sIdyllicDreamReview(its, played)),
        (M12sPart.IdyllicTowers, "Idyllic Dream towers", (its, played) => new M12sIdyllicTowersReview(its, played)),
        (M12sPart.ArcadianHell, "Arcadian Hell", (its, played) => new M12sArcadianHellReview(its, played)),
    ];

    public static MechanicReview Of(Pull pull, M12sState state, M12sStrat strat, AggroRecord targets)
    {
        var parts = new List<ReviewPart>();
        var zero = state.OnTheRunClock(0f);
        foreach (var (part, name, explain) in Parts.Where(p => state.Plays(p.Part)))
        {
            var begins = parts.Count == 0 ? 0f : state.OnTheRunClock(M12sTimes.Begins(part));
            if (parts.Count > 0) parts[^1] = parts[^1] with { Until = begins };
            var played = new M12sPlayed(state, strat, part, targets, zero);
            parts.Add(new ReviewPart(name, zero, begins, float.MaxValue, its => explain(its, played)));
        }
        return new JoinedReview(pull, parts);
    }
}

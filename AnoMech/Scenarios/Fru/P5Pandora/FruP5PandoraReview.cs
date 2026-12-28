using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Scenarios.Fru.P5Pandora.FruP5PandoraState;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Each round and cast the run plays, from where it starts to where the next one does.
internal static class FruP5PandoraReview
{
    public static MechanicReview Of(Pull pull, FruP5PandoraState state, FruP5PandoraAi strat, FruP5PandoraTargets targets, IReadOnlyList<FruLimitBreak> limitBreaks, IReadOnlyList<FruLimitBreakBar> bars)
    {
        var parts = new List<ReviewPart>();
        // The last ones still roll when the next part has begun.
        var stripsOverBy = 0f;
        FulgentBlade(0);
        ParadiseRegained(0);
        if (state.Plays(P5Practice.PandorasBox)) Add(P5Practice.PandorasBox, state.OnTheRunClock(0f), its => new FruP5PandorasBoxReview(its, state, limitBreaks, bars));
        FulgentBlade(1);
        ParadiseRegained(1);
        FulgentBlade(2);
        if (state.Plays(P5Practice.ParadiseLost)) Add(P5Practice.ParadiseLost, state.OnTheRunClock(0f), its => new FruP5ParadiseLostReview(its, state, limitBreaks));
        return new JoinedReview(pull, parts);

        void FulgentBlade(int round)
        {
            if (!state.Plays(FulgentBladeParts[round])) return;
            var blade = state.FulgentBlades[round];
            Add(FulgentBladeParts[round], blade.StartsAt, its => new FruP5FulgentBladeReview(its, blade, strat.FulgentBlade(round)));
            stripsOverBy = blade.StartsAt + FruP5FulgentBladeState.StripsOverBy;
        }

        void ParadiseRegained(int round)
        {
            if (!state.Plays(PolarizingStrikesParts[round])) return;
            var linesOnly = !state.Plays(ParadiseRegainedParts[round]);
            Add(linesOnly ? PolarizingStrikesParts[round] : ParadiseRegainedParts[round], state.ParadisesRegained[round].StartsAt,
                its => new FruP5ParadiseRegainedReview(its, state.ParadisesRegained[round], strat.ParadiseRegained(round), targets, linesOnly));
        }

        void Add(P5Practice part, float clockStartsAt, Func<Pull, MechanicReview> explain)
        {
            var entry = FruP5PandoraPractice.Of(part);
            var from = parts.Count == 0 ? 0f : MathF.Max(state.OnTheRunClock(entry.PhaseTime), stripsOverBy);
            if (parts.Count > 0) parts[^1] = parts[^1] with { Until = from };
            parts.Add(new ReviewPart(entry.Label, clockStartsAt, from, float.MaxValue, explain));
        }
    }
}

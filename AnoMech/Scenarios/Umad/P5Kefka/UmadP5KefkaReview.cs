using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Orchestra;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// Each mechanic the run plays, from when the last hits of the one before have landed.
internal static class UmadP5KefkaReview
{
    public static MechanicReview Of(Pull pull, UmadP5KefkaState state, UmadP5KefkaAi strat, AggroRecord aggro, IReadOnlyList<BrokenFloor> broke, IReadOnlyList<UmadLimitBreak> limitBreaks)
    {
        var parts = new List<ReviewPart>();
        var phase = state.OnTheRunClock(0f);
        if (state.Plays(UmadP5Part.UltimaRepeater)) Add("Ultima Repeater", UmadP5KefkaPractice.PartyIsFree, phase, its => new UmadP5FellForcesReview(its, 8.22f, UmadP5KefkaScenario.OpeningSwings));
        if (state.Plays(UmadP5Part.Flood)) Add("Flood", 20.4f, state.Flood.StartsAt, its => new UmadP5FloodReview(its, state.Flood, strat.Flood));
        Orchestra(0, "Maddening Orchestra 1", 31.4f, UmadP5KefkaScenario.SwingsAfterTheFirstOrchestra);
        if (state.Plays(UmadP5Part.Celestriad)) Add("Celestriad", 54.6f, state.Celestriad.StartsAt, its => new UmadP5CelestriadReview(its, state.Celestriad, strat.Celestriad));
        if (state.ComesTo(UmadP5Part.Exaflares)) Add("Ultima Repeater 2", 84f, phase, its => new UmadP5FellForcesReview(its, 90.13f, UmadP5KefkaScenario.SwingsBeforeTheFire));
        if (state.Plays(UmadP5Part.Exaflares)) Add("Exaflares", 99.4f, state.Exaflares.StartsAt, its => new UmadP5ExaflaresReview(its, state.Exaflares, strat.Exaflares));
        Orchestra(1, "Maddening Orchestra 2", 123.4f, UmadP5KefkaScenario.SwingsAfterTheSecondOrchestra);
        if (state.Plays(UmadP5Part.Forsaken)) Add("Forsaken", 149.6f, state.Forsaken.StartsAt, its => new UmadP5ForsakenReview(its, state.Forsaken, strat.Forsaken, broke));
        if (state.Plays(UmadP5Part.Forsaken)) Add("Forsaken Null", UmadP5ForsakenNull.StartsAt, phase, its => new UmadP5ForsakenNullReview(its, phase, state.LimitBreaker, limitBreaks, broke));
        return new JoinedReview(pull, parts);

        void Orchestra(int round, string name, float from, IReadOnlyList<float> swings)
        {
            if (!state.Plays(UmadP5KefkaState.OrchestraParts[round])) return;
            var its = state.Orchestras[round];
            Add(name, from, its.StartsAt, stretch => new UmadP5OrchestraReview(stretch, its, strat.Orchestra(round), aggro, swings.Select(time => state.OnTheRunClock(time) - its.StartsAt).ToList(),
                round > 0 && state.Plays(UmadP5KefkaState.OrchestraParts[round - 1]) ? state.OnTheRunClock(UmadP5KefkaScenario.SwingsAfterTheFirstOrchestra[^1]) : null));
        }

        // `from`: on the phase's clock.
        void Add(string name, float from, float clockStartsAt, Func<Pull, MechanicReview> explain)
        {
            var begins = parts.Count == 0 ? 0f : state.OnTheRunClock(from);
            if (parts.Count > 0) parts[^1] = parts[^1] with { Until = begins };
            parts.Add(new ReviewPart(name, clockStartsAt, begins, float.MaxValue, explain));
        }
    }
}

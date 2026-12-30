using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Each mechanic the run plays, all of them on the phase's clock.
internal static class FruP1FatebreakerReview
{
    public static MechanicReview Of(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruTargets targets)
    {
        var zero = state.OnTheRunClock(0f);
        var tanks = new FruP1TankRecord(pull, targets, zero);
        var parts = new List<ReviewPart>();
        if (state.Plays(P1Practice.CyclonicBreak))
        {
            Add("Cyclonic Break", 0f, its => new FruP1CyclonicBreakReview(its, state, strat, tanks));
            Add("Utopian Sky", 23.4f, its => new FruP1UtopianSkyReview(its, state, strat, tanks));
            Add("Turn of the Heavens", 45.5f, its => new FruP1TurnOfTheHeavensReview(its, state, strat, tanks));
        }
        if (state.Plays(P1Practice.FallOfFaith)) Add("Fall of Faith", 80f, its => new FruP1FallOfFaithReview(its, state, strat, tanks));
        if (state.Plays(P1Practice.LastTowers)) Add("Towers", 116f, its => new FruP1TowersReview(its, state, strat, tanks));
        return new JoinedReview(pull, parts);

        void Add(string name, float from, Func<Pull, MechanicReview> explain)
        {
            var begins = parts.Count == 0 ? 0f : from + zero;
            if (parts.Count > 0) parts[^1] = parts[^1] with { Until = begins };
            parts.Add(new ReviewPart(name, zero, begins, float.MaxValue, explain));
        }
    }
}

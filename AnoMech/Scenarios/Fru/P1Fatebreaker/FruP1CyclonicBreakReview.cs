using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// From the pull until he leaps to the middle for Utopian Sky.
public sealed class FruP1CyclonicBreakReview(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruP1TankRecord tanks) : FruP1Review(pull, state, strat, tanks)
{
    public const float Cones = 7.09f, TrailLands = 16.95f;

    protected override IReadOnlyList<ReviewName> Names { get; } = [CyclonicBreakName, PowderMarkTrailName, BurnMarkName, Fatebreaker];
    protected override string ConesSignal => "When you see his cast bar for Cyclonic Break";

    protected override void Describe()
    {
        DescribeTheCones(Rolls.FirstCyclonicBreak, Cones, "Cyclonic Break 1");
        TrailStep(TrailLands);
        DrawTheMark(TrailLands, Pull.End);
        DrawHim();
    }

    protected override Finding? Explain(Failure f) => f.Is(0) ? Wall(f) : CyclonicBreakMistake(f, Cones) ?? TankMistake(f, TrailLands, FruP1UtopianSkyReview.MarkExplodes);
}

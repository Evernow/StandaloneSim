using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5ParadiseLostReview(Pull pull, FruP5PandoraState state, IReadOnlyList<FruLimitBreak> landed) : FruReview(pull)
{
    private const float LimitBreakLandsBy = 266f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Paradise Lost", "Her last cast. The party has to kill her before it's over, and a melee's limit break helps with that."),
        Name("Pandora", "The boss of this phase."),
    ];

    protected override void Describe()
    {
        var melee = state.MeleeLimitBreaker;
        // Any limit break after Pandora's Box keeps the gauge from filling up again before the end.
        var used = landed.Where(l => l.Counted && l.Time > FruP5PandoraPractice.Of(P5Practice.FulgentBladeTwo).PhaseTime).ToList();
        var other = used.FirstOrDefault(l => l.Role != melee);
        Fact("Last limit break", r => r == melee ? "yours" : ShortName(melee));
        Step("Paradise Lost", LimitBreakLandsBy, $"Her last cast. {You(melee)} uses the limit break when the gauge is full again.",
            r => used.Any(l => l.Role == r && l.Time > FruP5PandoraPractice.Of(P5Practice.ParadiseLost).PhaseTime) ? $"{You(r)} used the limit break." : r != melee ? $"{You(r)} kept hitting her."
                : other is null ? $"{You(r)} didn't use the limit break." : $"{You(other.Role)} had used the limit break, so the gauge wasn't full for {You(r)}.");
        Draw(new MapMark(MarkKind.Diamond, Pull.Frames.Count > 0 ? Pull.Frames[0].Time : 0f, Pull.End, Vector2.Zero, White) { Label = "Pandora" });
    }

    protected override Finding? Explain(Failure f) => f.Is(0) ? Wall(f) : null;
}

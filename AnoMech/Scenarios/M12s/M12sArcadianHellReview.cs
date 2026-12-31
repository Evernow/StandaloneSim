using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sArcadianHellReview(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        LindwurmII, .. DoubleSobatNames,
        Name("Arcadian Hell", "Raidwides at the end of the fight, out of more and more clones. Nobody lives through the third one."),
    ];

    protected override void Describe()
    {
        DescribeDoubleSobat(M12sArcadianHell.SobatAt);
        foreach (var (name, at, clones) in new[] { ("Arcadian Hell 1", 504.4f, "four"), ("Arcadian Hell 2", 520.7f, "eight") })
            Step(name, at, $"A raidwide from him and {clones} clones.", r => $"{You(r)} lived.");
        Step("The last Arcadian Hell", M12sArcadianHell.EnrageAt, "It kills everyone, so he has to be dead before it.", _ => "He was still alive.");
        Draw(new MapMark(MarkKind.Diamond, Pull.Frames.Count > 0 ? Pull.Frames[0].Time : 0f, Pull.End, Vector2.Zero, White) { Label = "Lindwurm II" });
        foreach (var way in new Vector2[] { new(0f, -10f), new(10f, 0f), new(0f, 10f), new(-10f, 0f) })
        {
            var aside = new Vector2(way.Y, way.X) / 2f;
            Clone(way, 497.4f, 507.7f);
            Clone(way + aside, 507.7f, 525.5f);
            Clone(way - aside, 507.7f, 525.5f);
        }
    }

    private void Clone(Vector2 at, float from, float until) => Draw(new MapMark(MarkKind.Circle, from, until, at, Grey) { Size = 1.3f, Filled = true, Label = "clone" });

    protected override uint? HitColor(PullHit hit) => KickColor(hit);

    protected override Finding? ExplainPart(Failure f) => f.Is(ActionId.ArcadianHellEnrage, ActionId.ArcadianHellEnrageClones) ? Enraged(f) : null;

    private Finding Enraged(Failure f)
        => DeadBy(f.HitTime - 1f) is { Count: > 0 } dead ? Follows(dead, "Without them it wasn't enough damage, and the last Arcadian Hell killed everyone.")
            : Blame(f.HitTime, [], "Lindwurm II was still alive when the last Arcadian Hell went off.", "Nobody lives through it.");
}

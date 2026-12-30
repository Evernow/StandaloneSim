using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// An Ultima Repeater and the Fell Forces that follow it, on the phase's clock.
public sealed class UmadP5FellForcesReview(Pull pull, float firstWaveAt, IReadOnlyList<float> hitsAt) : UmadP5Review(pull)
{
    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Ultima Repeater", "A cast bar on Kefka that hits everybody four times in a row."),
        FellForcesName,
        KefkaName,
    ];

    protected override Vector2? Planned(PartyRole role, float time) => SwingSpot(role);

    protected override void Describe()
    {
        DrawKefka();
        Fact("Fell Forces", r => $"{Group(r)}, {Place(SwingSpot(r))}");
        Step("Ultima Repeater", firstWaveAt, "Four hits on everybody. Each role is already on its way to its own spot.", r => $"{You(r)} {Was(r)} {Place(At(r, firstWaveAt))}.");
        for (var i = 0; i < hitsAt.Count; i++) SwingStep($"Fell Forces {i + 1}", hitsAt[i], "Three stacks at once: tanks with tanks, healers with healers, DPS with DPS.");
    }

    protected override uint? HitColor(PullHit hit) => IsFellForces(hit) ? Yellow : null;

    protected override Finding? Explain(Failure f) => f.Is(0) ? Wall(f) : FellForces(f, r => StackMove(r, f.HitTime));

    private Fix StackMove(PartyRole role, float hits)
    {
        var place = WhereTheyStack(role);
        var stay = $"and stay there until he has swung his arm {(hitsAt.Count == 3 ? "three times" : "twice")}";
        return Do(role, hits, At(role, firstWaveAt + 2f) is var then && Vector2.Distance(then, SwingSpot(role)) < 2.5f
                ? $"You were in the right place after Ultima Repeater, {place}. Go back to it after every step you take away, {stay}."
                : $"Stand {place}. Go there when you see the cast bar for Ultima Repeater, {stay}. Ultima Repeater hits everybody wherever they are, so you can use it to get into place.",
            HowFellForcesGo) with { Pictures = [SwingPicture(role, hits)] };
    }
}

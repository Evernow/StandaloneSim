using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Health;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

// The hits of a run on its clock. They come later or sooner with her HP, which a run has settled and the menu hasn't.
internal static class P1Hits
{
    private const float OftenAsTypical = 0.6f;
    private const float SwingsEvery = 3.02f;
    private const float FirstSwingLands = 0.83f;
    private const float PlummetLands = 1.13f, DeathSentenceLands = 4.92f, FireballFlies = 1f, FirstDropLands = 1.1f, OrbMeetsThem = 7.6f;

    public static readonly IReadOnlyList<KnownHit> Typically = Of(P1Pace.Typical, known: false);

    public static IReadOnlyList<KnownHit> Of(P1Pace pace) => Of(pace, known: true);

    private static IReadOnlyList<KnownHit> Of(P1Pace pace, bool known)
    {
        var steps = P1Timeline.Build(pace);
        // The first loop's second Plummet: only the slowest groups see it, and a sheet's numbers leave it out.
        var hits = steps.Where(s => s is not { Band: 0, Kind: P1Kind.Plummet, Index: > 0 }).SelectMany(HitsOf).Concat(Swings(steps)).OrderBy(h => h.At);
        return [.. hits.Select(h => h with { At = h.At + P1Timeline.OpeningLead, Share = known || h.At < pace.SeventyFour ? 1f : OftenAsTypical })];
    }

    private static IEnumerable<KnownHit> HitsOf(P1Step step) => step.Kind switch
    {
        P1Kind.Plummet => [new(step.At + PlummetLands, ActionId.Plummet, 1, 1.17f, TanksOnly: true)],
        P1Kind.DeathSentence => [new(step.At + DeathSentenceLands, ActionId.DeathSentence, 1, 1.2f, TanksOnly: true)],
        P1Kind.Fireball => [new(step.At + P1Timeline.FireballLandsAfterMark(step.Band) + FireballFlies, ActionId.Fireball, P1Timeline.FireballStackSize, 1f)],
        P1Kind.LiquidHell => Enumerable.Range(0, P1Timeline.LiquidHellDrops).Select(i => new KnownHit(step.At + FirstDropLands + i * P1Timeline.LiquidHellInterval, ActionId.LiquidHell, 1, 1.08f)),
        P1Kind.Generate => [new(step.At + OrbMeetsThem, ActionId.Hatch, step.Count, 0.45f)],
        _ => [],
    };

    private static IEnumerable<KnownHit> Swings(IReadOnlyList<P1Step> steps)
    {
        for (var at = 0f; at < P1Timeline.PushAt; at += SwingsEvery)
        {
            if (steps.LastOrDefault(s => s.Kind == P1Kind.DeathSentence && s.At <= at) is { } sentence)
                at = System.MathF.Max(at, sentence.At + P1Timeline.DeathSentenceLandsAfterCast + P1Timeline.AttacksAfterDeathSentence);
            if (steps.Any(s => Casts(s) is var casts && casts > 0f && s.At <= at && at < s.At + casts)) continue;
            yield return new(at + FirstSwingLands, ActionId.TwintaniaAutoAttack, 1, 0.82f, TanksOnly: true);
        }
    }

    private static float Casts(P1Step step) => step.Kind switch
    {
        P1Kind.Twister => P1Timeline.TwisterResolvesAfterCast,
        P1Kind.Generate => P1Timeline.GenerateResolvesAfterCast,
        _ => 0f,
    };
}

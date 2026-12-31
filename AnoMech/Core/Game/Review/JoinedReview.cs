using System;
using System.Collections.Generic;
using System.Linq;

namespace AnoMech.Core.Game.Review;

// One mechanic of a longer run. StartsAt: where its own clock starts on the run's. Explain: its account
// of what happened between From and Until.
public sealed record ReviewPart(string Name, float StartsAt, float From, float Until, Func<Pull, MechanicReview> Explain);

// A run through several mechanics, each accounting for its own stretch of it on its own clock.
public sealed class JoinedReview(Pull pull, IReadOnlyList<ReviewPart> parts) : MechanicReview(pull)
{
    private readonly List<string> trail = [];
    public override IReadOnlyList<string> Trail => trail;

    protected override IReadOnlyList<ReviewName> Names => [];
    protected override void Describe() { }
    protected override Finding? Explain(Failure failure) => null;

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        trail.Clear();
        var reached = parts.Where(part => part.From <= Pull.End).ToList();
        var steps = new List<ReviewStep>();
        var facts = Everyone.Select(_ => new List<ReviewFact>()).ToArray();
        var marks = new List<MapMark>();
        var mistakes = new List<Mistake>();
        var names = new List<ReviewName>();
        var floors = new List<ReviewFloor>();
        var joined = base.Build(scenario, strat, placed);
        foreach (var part in reached)
        {
            var review = part.Explain(Pull.Stretch(part.From, part.Until, part.StartsAt));
            PullReview its;
            try { its = review.Build(scenario, strat, placed); }
            finally { trail.AddRange(review.Trail.Prepend($"{part.Name}{(mistakes.Count > 0 ? $", whose mistake 1 is mistake {mistakes.Count + 1}" : "")}:")); }

            string Named(string own) => reached.Count > 1 && own != part.Name ? $"{part.Name}: {own}" : own;
            var before = steps.Count;
            steps.AddRange(its.Steps.Select((s, i) => s with { Name = i == 0 ? Named(s.Name) : s.Name, Time = s.Time + part.StartsAt }));
            for (var seat = 0; seat < facts.Length; seat++) facts[seat].AddRange(its.Facts[seat].Select(f => f with { Label = Named(f.Label) }));
            marks.AddRange(its.Marks.Select(m => m with { From = m.From + part.StartsAt, Until = m.Until + part.StartsAt }));
            mistakes.AddRange(its.Mistakes.Select(m => m with
            {
                Time = m.Time + part.StartsAt,
                Step = m.Step + before,
                Deaths = m.Deaths.Select(d => d with { Time = d.Time + part.StartsAt }).ToList(),
            }));
            floors.Add(its.Floors.Count > 0 ? its.Floors[0] with { From = part.From } : new ReviewFloor(part.From, 0f, 0f));
            names.AddRange(its.Names.Where(name => names.All(known => known.Name != name.Name)));
        }
        return joined with { Steps = steps, Facts = facts, Marks = marks, Mistakes = mistakes, Names = names, Floors = floors.All(f => f.Round) ? [] : floors };
    }
}

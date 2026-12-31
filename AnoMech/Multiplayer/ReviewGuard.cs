using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;

namespace AnoMech.Multiplayer;

// NetGuard for a review: null for one the replay window couldn't draw. Limits are ~10x what a pull holds.
internal static class ReviewGuard
{
    private const int MaxText = 4096, MaxSteps = 200, MaxMistakes = 100, MaxDeaths = 1000, MaxMarks = 20_000, MaxFrames = 100_000, MaxNames = 64, MaxPictures = 30, MaxFloors = 100, Seats = 8;
    private const float MaxSeconds = 3600f, MaxYalms = 500f;

    public static PullReview? Checked(PullReview? review)
    {
        if (review is not { Track: not null, Seats.Count: Seats, Facts.Count: Seats, Steps.Count: > 0 and <= MaxSteps,
                Mistakes.Count: <= MaxMistakes, Marks.Count: <= MaxMarks, Deaths.Count: <= MaxDeaths, Waymarks.Count: <= Seats, Names.Count: <= MaxNames, Floors.Count: <= MaxFloors }
            || review.Track.FrameCount > MaxFrames || !Time(review.Length) || !Yalms(review.ArenaRadius) || !NetGuard.IsFinite(review.North)
            || !review.Steps.All(Valid) || !review.Mistakes.All(m => Valid(m, review.Steps.Count)) || !review.Marks.All(Valid)
            || !review.Names.All(n => n is { Also: not null }) || !review.Deaths.All(Valid) || !review.Waymarks.All(w => w is not null && Yalms(w.X) && Yalms(w.Z))
            || !review.Floors.All(f => f is not null && NetGuard.IsFinite(f.From) && Yalms(f.HalfWidth) && Yalms(f.HalfDepth))
            || !review.Facts.All(f => f is { Count: <= MaxSteps } && f.All(x => x is not null))) return null;
        return review with
        {
            Scenario = NetGuard.Clean(review.Scenario),
            Strat = NetGuard.Clean(review.Strat),
            NorthName = review.NorthName is { } north ? NetGuard.Clean(north) : null,
            Seats = review.Seats.Select(s => s is null ? null : s with { Name = s.Name is { } name ? NetGuard.Clean(name) : null }).ToList(),
            Steps = review.Steps.Select(s => s with { Name = Text(s.Name), What = Text(s.What), Results = s.Results.Select(Text).ToList() }).ToList(),
            Facts = review.Facts.Select(IReadOnlyList<ReviewFact> (f) => f.Select(x => new ReviewFact(Text(x.Label), Text(x.Text))).ToList()).ToList(),
            Mistakes = review.Mistakes.Select(m => m with
            {
                What = Text(m.What), How = Text(m.How), Deaths = m.Deaths.Select(Cleaned).ToList(),
                Fixes = m.Fixes.Select(f => f with { Instead = Text(f.Instead), Why = Text(f.Why), Pictures = f.Pictures.Select(Cleaned).ToList() }).ToList(),
            }).ToList(),
            Names = review.Names.Select(n => new ReviewName(Text(n.Name), Text(n.Meaning), n.Also.Take(MaxNames).Select(Text).ToList())).ToList(),
            Deaths = review.Deaths.Select(Cleaned).ToList(),
            Marks = review.Marks.Select(Cleaned).ToList(),
        };
    }

    private static string Text(string? value)
        => value is null ? "" : new string((value.Length > MaxText ? value[..MaxText] : value).Where(c => !char.IsControl(c)).ToArray());

    private static PullDeath Cleaned(PullDeath death) => death with { Cause = NetGuard.Clean(death.Cause) };
    private static MapMark Cleaned(MapMark mark) => mark.Label is { } label ? mark with { Label = Text(label) } : mark;
    private static Picture Cleaned(Picture picture)
        => picture with { Title = Text(picture.Title), Caption = Text(picture.Caption), Marks = picture.Marks.Select(Cleaned).ToList() };

    private static bool Time(float seconds) => seconds is >= 0f and <= MaxSeconds;
    private static bool Yalms(float value) => MathF.Abs(value) <= MaxYalms;
    private static bool Valid(PartyRole role) => Enum.IsDefined(role);
    private static bool Valid(Spot spot) => Yalms(spot.X) && Yalms(spot.Z) && (spot.On is not { } on || Valid(on));
    private static bool Valid(ReviewStep step) => step is { Results.Count: Seats } && Time(step.Time);
    private static bool Valid(PullDeath death) => death is not null && Valid(death.Role) && Time(death.Time);
    private static bool Valid(Mistake mistake, int steps)
        => mistake is { By: not null, Fixes: not null, Deaths: not null } && Time(mistake.Time) && mistake.Step >= 0 && mistake.Step < steps
            && mistake.By.All(Valid) && mistake.Fixes.All(Valid) && mistake.Deaths.All(Valid);
    private static bool Valid(Fix fix) => fix is { Pictures.Count: <= MaxPictures } && Valid(fix.Role) && Valid(fix.Where) && fix.Pictures.All(Valid);
    private static bool Valid(Picture picture)
        => picture is { Marks.Count: <= MaxMarks, Across: > 0f and <= MaxYalms } && Valid(picture.At) && Valid(picture.Middle) && picture.Marks.All(Valid);
    private static bool Valid(MapMark mark)
        => mark is not null && NetGuard.IsFinite(mark.From) && NetGuard.IsFinite(mark.Until) && Valid(mark.At) && Valid(mark.To)
            && Yalms(mark.Size) && Yalms(mark.Inner) && Yalms(mark.Width) && NetGuard.IsFinite(mark.Angle);
}

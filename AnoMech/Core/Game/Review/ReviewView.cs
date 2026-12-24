using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Party;

namespace AnoMech.Core.Game.Review;

public enum StepMark { Fine, Mistake, Deaths, NotReached }

// A review as one seat reads it.
public sealed class ReviewView(PullReview review, PartyRole viewer)
{
    // How far off your spot is worth telling you about when the mistake was somebody else's.
    private const float WorthMentioning = 2f;

    public PullReview Review { get; } = review;
    public PartyRole Viewer { get; } = viewer;

    public string Say(string template) => Say(template, Viewer);
    public string Say(string template, PartyRole reader) => Voice.Render(template, reader, Review.Seats);

    private readonly Dictionary<string, IReadOnlyList<(string Text, ReviewName? Name)>> parts = [];
    private readonly List<(string Said, ReviewName Name)> names = review.Names.SelectMany(n => n.Also.Prepend(n.Name).Select(said => (said, n)))
        .Where(n => n.said.Length > 0).OrderByDescending(n => n.said.Length).ToList();
    private Regex? anyName;

    // A text that has been through Say, cut where a word only this mechanic uses begins and ends.
    public IReadOnlyList<(string Text, ReviewName? Name)> Parts(string text)
    {
        if (names.Count == 0) return [(text, null)];
        if (parts.TryGetValue(text, out var known)) return known;
        anyName ??= new Regex($@"(?<![\p{{L}}\d])(?:{string.Join('|', names.Select((n, i) => $"(?<n{i}>{EitherCase(n.Said)})"))})(?:e?s)?(?![\p{{L}}\d])", RegexOptions.ExplicitCapture);
        var cut = new List<(string, ReviewName?)>();
        var from = 0;
        foreach (Match match in anyName.Matches(text))
        {
            if (match.Index > from) cut.Add((text[from..match.Index], null));
            cut.Add((match.Value, names[Enumerable.Range(0, names.Count).First(i => match.Groups[$"n{i}"].Success)].Name));
            from = match.Index + match.Length;
        }
        if (from < text.Length) cut.Add((text[from..], null));
        return parts[text] = cut;
    }

    // One written small has a capital at the start of a sentence. One with a capital keeps it, so "return" isn't "Return".
    private static string EitherCase(string name)
        => char.IsLower(name[0]) ? $"[{name[0]}{char.ToUpperInvariant(name[0])}]{Regex.Escape(name[1..])}" : Regex.Escape(name);

    // The small window's.
    public string Line => (Review.Mistakes.Count, Review.Wiped) switch
    {
        (_, true) => "You wiped.",
        (1, _) => "1 mistake.",
        var (count, _) => $"{count} mistakes.",
    };

    public string Outcome => Review.Wiped ? "wiped" : Review.Mistakes.Count == 1 ? "1 mistake" : $"{Review.Mistakes.Count} mistakes";

    public IReadOnlyList<ReviewFact> Facts => (int)Viewer < Review.Facts.Count ? Review.Facts[(int)Viewer] : [];

    // "You and Healer 1 (Astrologian) at 55.5s. Everyone else at 60.1s."
    public string? WhoDied(Mistake mistake)
    {
        if (mistake.Deaths.Count == 0) return null;
        var filled = Review.Seats.Count(s => s is not null);
        var told = new HashSet<PartyRole>();
        var groups = new List<(string Who, List<string> At)>();
        foreach (var death in mistake.Deaths.GroupBy(d => $"{d.Time:0.0}s"))
        {
            var who = death.Select(d => d.Role).Distinct().ToList();
            var rest = who.Count(told.Add) == who.Count && told.Count == filled;
            var named = who.Count > 2 && who.Count == filled ? "Everyone" : who.Count > 2 && rest ? "Everyone else" : Voice.You(who);
            if (groups.Count > 0 && groups[^1].Who == named) groups[^1].At.Add(death.Key);
            else groups.Add((named, [death.Key]));
        }
        return Say($"{(Review.GodMode ? "Would have died" : "Died")}: {string.Join(" ", groups.Select(g => $"{g.Who} at {Voice.Join(g.At)}."))}");
    }

    public StepMark MarkOf(int step)
    {
        var at = Review.Steps[step];
        if (Review.Mistakes.Any(m => m.Step == step)) return StepMark.Mistake;
        if (at.Time > Review.Length + 0.05f || EveryoneDeadBy(at.Time)) return StepMark.NotReached;
        return Review.Deaths.Any(d => Review.StepAt(d.Time) == step && d.Time >= at.Time) ? StepMark.Deaths : StepMark.Fine;
    }

    private bool EveryoneDeadBy(float time) => Review.Seats.All(s => s is null || !Review.Track.At(s.Role, time).Alive);

    public string Result(int step) => Say(Review.Steps[step].Results[(int)Viewer]);

    // What each person should have done, headed by whom it is for; the viewer's own first.
    public IReadOnlyList<(string Title, string Instead, string? Why, Fix? Fix)> Instead(Mistake mistake)
    {
        var said = new List<(string, string, string?, Fix?)>();
        var mine = mistake.Fixes.FirstOrDefault(f => f.Role == Viewer);
        if (mine is not null) said.Add(("What to do instead", Say(mine.Instead), Say(mine.Why), mine));
        else if (Review.Seats.Count > (int)Viewer && Review.Seats[(int)Viewer] is not null) said.Add(("What to do instead", NotYours(mistake), null, null));
        foreach (var fix in mistake.Fixes.Where(f => f.Role != Viewer))
            said.Add((Say($"What {Voice.You(fix.Role)} should have done"), Say(fix.Instead, fix.Role), Say(fix.Why, fix.Role), fix));
        return said;
    }

    private string NotYours(Mistake mistake)
    {
        if (!mistake.Explained) return "This one isn't covered yet, so there's only the replay to go by.";
        var me = Review.Track.At(Viewer, mistake.Time);
        if (!me.Alive) return "Nothing. You were already dead.";
        return me.Off < WorthMentioning ? "Nothing. You were where you belonged."
            : $"Nothing for this one. You were {me.Off:0} yalms from where you belonged, but that isn't what caused it.";
    }

    // The mistake the map points out at `time`.
    public Mistake? ShownAt(float time) => Review.Mistakes.FirstOrDefault(m => time >= m.Time - 2f && time <= m.Time + 1.5f);

    // By the north the map is drawn with.
    public static Vector2 Turned(Vector2 point, float north) => Vector2.Transform(point, Matrix3x2.CreateRotation(-north));
}

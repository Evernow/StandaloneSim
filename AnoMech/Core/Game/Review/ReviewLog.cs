using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using static AnoMech.Core.Game.Review.Voice;

namespace AnoMech.Core.Game.Review;

// What a review said and how it got there. Whoever reports a wrong tip has the log and not the pull, so with the seed, the
// settings and the players' walks it's enough to play the pull again. People are their role here, never their name.
internal static class ReviewLog
{
    private const float WayBefore = 5f, WayAfter = 0.6f, WayStep = 0.2f, HitsBefore = 3f;

    private static readonly PullSeat?[] Nameless = new PullSeat?[8];

    internal static string Number(float value) => value.ToString("0.00", CultureInfo.InvariantCulture);
    internal static string Place(Vector2 at) => $"({Number(at.X)},{Number(at.Y)})";
    internal static string Roles(IEnumerable<PartyRole> who) => string.Join(" ", who.Select(ShortName)) is { Length: > 0 } names ? names : "nobody";
    private static string Action(uint id) => $"{Natives.Data.ActionName(id)} [{id}]";

    // "MT (0.10,-9.80)", with where the strat had them when that's elsewhere.
    internal static string Standing(PartyRole role, Vector2 at, Vector2 spot)
        => $"{ShortName(role)} {Place(at)}{(Vector2.Distance(at, spot) is > 0.05f and var off ? $" spot {Place(spot)} off {Number(off)}" : "")}";

    // On the run's own clock.
    internal static string When(Pull pull, float time) => $"t={Number(pull.Zero + time)}";

    internal static IEnumerable<string> WhatHappened(Pull pull, float time, float hitTime, string cause, IReadOnlyList<PullDeath> deaths, IReadOnlyList<PullHit> hits)
    {
        yield return deaths.Count > 0 ? $"{Roles(deaths.Select(d => d.Role))} died at {When(pull, time)}: {cause}{(deaths[0].ActionId is { } action ? $" [action {action}]" : "")}{(deaths[0].StatusId is { } status ? $" [status {status}]" : "")}" : $"Failed at {When(pull, time)}: {cause}";
        foreach (var hit in pull.Hits.Where(h => h.Time > hitTime - HitsBefore && h.Time <= time + 0.05f || hits.Contains(h)))
            yield return $"  {(hits.Contains(hit) ? "the hit" : "hit")} {When(pull, hit.Time)} {Action(hit.ActionId)} at {Place(hit.Centre)} from {Place(hit.Caster)}{(hit.Aimed is { } aimed ? $" on {ShortName(aimed)}" : "")}, hit {Roles(hit.Hits)}, killed {Roles(hit.Killed)}{string.Concat(hit.Judged.Select(j => $", the server had {Standing(j.Role, j.At, j.Spot)}, on the screen {Place(j.OnScreen)}"))}";
        yield return $"  everyone at {When(pull, hitTime)}: {string.Join(", ", pull.SeatsAt(hitTime).Select((s, role) => s is { } seat ? $"{Standing((PartyRole)role, seat.At, seat.Spot)}{(seat.Alive ? "" : " dead")}" : null).Where(s => s is not null))}";
    }

    // What only the one who ran it knows. Settings: with the seed, what it takes to roll it again. Players: whose walks no seed gives back.
    internal sealed record Run(string Settings, IReadOnlyList<string> Trail, Pull Pull, IReadOnlyDictionary<PartyRole, JobId> Players, bool Over);

    // `run` is null for a review that came from the host. Never throws: a tip that can't be logged is still a tip.
    public static void Write(PullReview review, PartyRole viewer, Run? run = null)
    {
        try
        {
            var said = review.Mistakes is [var first, ..] ? $"\"{Render(first.What, viewer, Nameless)}\"" : "nothing went wrong";
            DiagnosticLog.Info($"[Review] {review.Scenario}, {review.Strat}, as {ShortName(viewer)}: {said} ({run?.Settings ?? "from the host"})");
            DiagnosticLog.LogSnapshot($"Review of {review.Scenario}", string.Join(Environment.NewLine, Lines(review, viewer, run)));
        }
        catch (Exception e)
        {
            DiagnosticLog.Warn($"[Review] Couldn't log a review of {review.Scenario}: {e}");
        }
    }

    private static IEnumerable<string> Lines(PullReview review, PartyRole viewer, Run? run)
    {
        yield return $"Run: {review.Strat}, as {ShortName(viewer)}, {Number(review.Length)}s{(review.GodMode ? ", god mode" : "")}, {run?.Settings ?? "from the host"}";
        if (run is not null) yield return $"Players: {string.Join(", ", run.Players.Select(p => $"{ShortName(p.Key)} {p.Value}"))}";
        foreach (var fact in review.Facts[(int)viewer]) yield return $"Pattern: {Render(fact.Label, viewer, Nameless)}: {Render(fact.Text, viewer, Nameless)}";
        foreach (var line in run?.Trail ?? []) yield return line;
        foreach (var (mistake, number) in review.Mistakes.Select((m, i) => (m, i + 1)))
        {
            yield return $"Mistake {number}: t={Number(mistake.Time)}, step \"{review.Steps.ElementAtOrDefault(mistake.Step)?.Name}\", by {Roles(mistake.By)}{(mistake.Explained ? "" : ", unexplained")}";
            yield return $"  What: {Render(mistake.What, viewer, Nameless)}";
            yield return $"  How: {Render(mistake.How, viewer, Nameless)}";
            foreach (var fix in mistake.Fixes)
            {
                yield return $"  Tip for {ShortName(fix.Role)}, whose spot was {Place(fix.Where.At)}: {Render(fix.Instead, fix.Role, Nameless)}";
                yield return $"    Next time: {Render(fix.Why, fix.Role, Nameless)}";
                foreach (var picture in fix.Pictures)
                    yield return $"    Picture \"{picture.Title}\": {Render(picture.Caption, fix.Role, Nameless)} They're at {Place(picture.At.At)}{string.Concat(picture.Marks.Where(m => m.Kind == MarkKind.Cross).Select(m => $", X at {Place(m.At.At)}"))}";
            }
            foreach (var role in run is null ? [] : mistake.By)
                yield return $"  {ShortName(role)}'s way there, time:at>spot: {string.Join(" ", Way(run!.Pull, role, mistake.Time))}";
        }
        if (run is not { Over: true }) yield break;
        foreach (var role in run.Players.Keys)
        {
            yield return $"Statuses {ShortName(role)}, time:id x stacks: {string.Join(" ", run.Pull.Statuses.Where(s => s.Role == role).Select(s => $"{Number(s.Time)}:{s.StatusId}x{s.Stacks}"))}";
            yield return $"Walk {ShortName(role)}, time:x,z,facing: {string.Join(" ", run.Pull.Frames.Select(f => (f.Time, Seat: f.Seats[(int)role])).Where(f => f.Seat is { Alive: true })
                .Select(f => $"{Number(f.Time)}:{Number(f.Seat!.Value.At.X)},{Number(f.Seat.Value.At.Y)},{Number(f.Seat.Value.Facing)}"))}";
        }
    }

    private static IEnumerable<string> Way(Pull pull, PartyRole role, float time)
    {
        for (var t = MathF.Max(0f, time - WayBefore); t <= MathF.Min(pull.End, time + WayAfter); t += WayStep)
        {
            var seat = pull.At(role, t);
            yield return $"{Number(t)}:{Place(seat.At)}>{Place(seat.Spot)}{(seat.Alive ? "" : " dead")}";
        }
    }
}

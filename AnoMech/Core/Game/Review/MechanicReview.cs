using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using static AnoMech.Core.Game.Review.Voice;

namespace AnoMech.Core.Game.Review;

// One mechanic's account of one run: its steps, what each seat had, what to draw, and why each death
// happened. A subclass sits beside its scenario and is made fresh for every review.
public abstract class MechanicReview(Pull pull)
{
    // Close enough that nobody is blamed for the difference, unless nothing else explains it and it's more than bots differ by.
    protected const float OnSpot = 1f, BarelyOff = 0.3f;

    // A recorded position can be this far from the one the hit was decided with.
    protected const float Edge = 0.05f;

    protected static readonly PartyRole[] Everyone = Enum.GetValues<PartyRole>();

    protected Pull Pull { get; } = pull;

    private readonly List<ReviewStep> steps = [];
    private readonly List<ReviewFact>[] facts = Everyone.Select(_ => new List<ReviewFact>()).ToArray();
    private readonly List<MapMark> marks = [];
    private IReadOnlyList<ReviewWaymark> waymarks = [];

    // How it got to what it says, for the log.
    private readonly List<string> trail = [];
    private int notedFrom;
    public virtual IReadOnlyList<string> Trail => trail;

    protected void Note(string line)
    {
        if (trail.IndexOf(line, notedFrom) < 0) trail.Add(line);
    }

    // Which of a move's ways to go wrong its tip is written for.
    protected void NoteKind(PartyRole role, object kind) => Note($"  {ShortName(role)}'s slip: {kind}");

    // Clockwise from true north to the north this mechanic's strat calls by, and what to call it.
    protected virtual float North => 0f;
    protected virtual string? NorthName => null;
    protected virtual float ArenaRadius => 20f;
    // Half its width and depth, for an arena with corners.
    protected virtual Vector2? FloorHalf => null;

    // Every word only this mechanic uses, for whoever hasn't learned them.
    protected abstract IReadOnlyList<ReviewName> Names { get; }

    protected static ReviewName Name(string name, string meaning, params string[] also) => new(name, meaning, also);

    // Adds the steps, facts and marks.
    protected abstract void Describe();

    // Null when none of the mechanic's wipe conditions fits.
    protected abstract Finding? Explain(Failure failure);

    // The colour a hit's shape flashes in; null leaves it out.
    protected virtual uint? HitColor(PullHit hit) => Orange;

    // Everyone one hit killed, or one mechanic failure, which has no victims.
    protected sealed record Failure(float Time, uint? ActionId, ushort? StatusId, string Cause, IReadOnlyList<PullDeath> Deaths, IReadOnlyList<PullHit> Hits)
    {
        public IReadOnlyList<PartyRole> Victims => Deaths.Select(d => d.Role).ToList();
        public PartyRole Victim => Deaths[0].Role;
        // The one that killed the first victim.
        public PullHit Hit => Hits[^1];
        public float HitTime => Hits.Count > 0 ? Hits[^1].Time : Time;
        public bool Is(params uint[] actionIds) => ActionId is { } id && actionIds.Contains(id);
    }

    // Either a mistake of its own, or what an earlier death led to.
    protected abstract record Finding
    {
        public sealed record Blame(Mistake Mistake) : Finding;
        public sealed record Follows(IReadOnlyList<PartyRole> Dead, string Then) : Finding;
    }

    public virtual PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        waymarks = placed;
        Describe();
        DrawHits();
        return new PullReview
        {
            Id = Pull.Id,
            Scenario = scenario,
            Strat = strat,
            Length = Pull.End,
            GodMode = Pull.GodMode,
            Seats = Pull.Seats,
            North = North,
            NorthName = NorthName,
            ArenaRadius = ArenaRadius,
            Floors = FloorHalf is { } half ? [new ReviewFloor(0f, half.X, half.Y)] : [],
            Waymarks = waymarks,
            Steps = steps,
            Facts = facts,
            Mistakes = Mistakes(),
            Names = [.. Names, .. HitNames()],
            Deaths = Pull.Deaths,
            Marks = marks,
            Track = new PullTrack(Pull),
        };
    }

    // -- What went wrong --

    private List<Mistake> Mistakes()
    {
        var mistakes = new List<Mistake>();
        trail.Clear();
        foreach (var failure in Failures())
        {
            notedFrom = trail.Count;
            trail.AddRange(ReviewLog.WhatHappened(Pull, failure.Time, failure.HitTime, failure.Cause, failure.Deaths, failure.Hits));
            var finding = ByPing(failure) ?? ByMit(failure, usual: true) ?? WithPing(Explain(failure), failure) ?? ByMit(failure, usual: false);
            if (finding is null) Note("  none of this mechanic's mistakes fits");
            finding ??= Aftermath(failure, mistakes);
            if (finding is Finding.Follows follows && mistakes.FindLastIndex(m => m.Deaths.Any(d => follows.Dead.Contains(d.Role))) is >= 0 and var cause)
            {
                Note($"  => follows from mistake {cause + 1}");
                var first = mistakes[cause];
                mistakes[cause] = first with
                {
                    How = first.How.Contains(follows.Then) ? first.How : $"{first.How} {follows.Then}".Trim(),
                    Deaths = [.. first.Deaths, .. failure.Deaths],
                };
                continue;
            }
            var mistake = (finding as Finding.Blame)?.Mistake ?? Unexplained(failure);
            var same = mistakes.FindIndex(m => MathF.Abs(m.Time - mistake.Time) < 0.5f
                && (m.What == mistake.What || mistake.By.Count > 0 && m.By.SequenceEqual(mistake.By)));
            Note(same >= 0 ? $"  => part of mistake {same + 1}" : $"  => mistake {mistakes.Count + 1}");
            if (same >= 0)
                mistakes[same] = mistakes[same] with
                {
                    How = mistake.How.StartsWith(mistakes[same].How) ? mistake.How
                        : Says(mistakes[same], mistake.What) ? mistakes[same].How : $"{mistakes[same].How} {mistake.What}".Trim(),
                    Deaths = [.. mistakes[same].Deaths, .. failure.Deaths],
                };
            else mistakes.Add(mistake with { Deaths = failure.Deaths });
        }
        return mistakes;
    }

    // -- A simulated ping --

    private static bool StillIn(PullHit hit, JudgedSpot spot) => hit.Covers(spot.At) && !hit.Covers(spot.OnScreen);
    private static bool StillOut(PullHit hit, JudgedSpot spot) => !hit.Covers(spot.At) && hit.Covers(spot.OnScreen) && hit.Covers(spot.Spot);

    // Out of it on their own screen, and hit: nobody's mistake to explain, and any other reason would be wrong.
    private Finding? ByPing(Failure failure)
    {
        if (failure.Hits.Count == 0) return null;
        var late = failure.Hit.Judged.Where(j => failure.Victims.Contains(j.Role) && StillIn(failure.Hit, j)).ToList();
        if (late.Count == 0 || late.Count < failure.Victims.Count) return null;
        ShowServer(failure.Hit, late);
        var who = late.Select(j => j.Role).ToList();
        Note($"  by ping: {string.Join(", ", late.Select(j => $"{ShortName(j.Role)} on the screen {ReviewLog.Place(j.OnScreen)}, for the server {ReviewLog.Place(j.At)}"))}");
        return Blame(failure.HitTime, [], $"On {Your(who)} own screen, {They(who)} were out of it. The server still had {Them(who)} inside.", $"{You(who)} died to {failure.Cause}.",
            late.Select(j => Do(j.Role, failure.HitTime, "You got out, just a little too late. Go sooner: the server has you a moment behind your own screen.",
                "An attack hits where the server has you, not where you see yourself. The higher your ping, the further behind that is.") with { Where = j.OnScreen }));
    }

    // -- Buttons and HP --

    // `usual`: only a hit that was as hard as it always is, or a strict plan's.
    private Finding? ByMit(Failure failure, bool usual)
    {
        if (Pull.Mits.Where(m => m.ActionId == failure.ActionId && MathF.Abs(m.Time - failure.Time) < 0.6f).MinBy(m => MathF.Abs(m.Time - failure.Time)) is not { } mit) return null;
        if (mit.Strict)
        {
            if (mit.Slips.Count == 0) return null;
            Note($"  the sheet needs {Slips(mit.Slips)}");
            return Missed(failure.HitTime, mit, mit.Slips, "The mit plan needs it there, so everyone died.");
        }
        var fell = mit.Fell.Where(f => failure.Victims.Contains(f.Role)).ToList();
        if (fell.Count == 0 || usual && !fell.All(f => f.Usual)) return null;
        var who = fell.Select(f => f.Role).ToList();
        Note($"  HP: {string.Join(", ", fell.Select(f => $"{ShortName(f.Role)} {f.Hp}+{f.Shield} of {f.Max}, took {f.Took}"))}; missing {Slips(mit.Slips)}");
        if (mit.Slips.Count > 0 && fell.All(f => f.PlanSaves))
            return Missed(failure.HitTime, mit, mit.Slips, $"Without it, {mit.Hit} took more than {You(who)} had left.");
        if (fell.All(f => f.FullHpSaves) && Healers() is { Count: > 0 } healers)
        {
            var share = fell.Count == 1 ? $"at {100.0 * fell[0].Hp / fell[0].Max:F0}% HP" : $"between {fell.Min(f => 100.0 * f.Hp / f.Max):F0}% and {fell.Max(f => 100.0 * f.Hp / f.Max):F0}% HP";
            return Blame(failure.HitTime, healers, $"{You(who)} {Was(who)} still {share} when {mit.Hit} hit.", $"{mit.Hit} took more than {They(who)} had left. With full HP, {They(who)} would have lived.",
                healers.Select(h => Do(h, failure.HitTime, $"Heal everyone back up {Between(mit.After, mit.Hit)}.",
                    "Look at the party list after every hit. If someone is still low and the next cast has started, use whatever heals at once and keep the slow spells for later.")));
        }
        return usual ? null : new Finding.Blame(new Mistake(failure.HitTime, StepAt(failure.HitTime), [], $"{You(who)} died to {mit.Hit}.",
            $"It took {fell[0].Took:N0} HP, and {You(fell[0].Role)} had {fell[0].Hp + fell[0].Shield:N0} left.", []) { Explained = false });
    }

    private Finding Missed(float at, PullMit mit, IReadOnlyList<PullMitSlip> slips, string how)
        => Blame(at, slips.Select(s => s.Seat).Distinct().ToList(), string.Join(" ", slips.Select(s => What(s, mit.Hit))), how, slips.Select(s => Do(s.Seat, at, Instead(s, mit.Hit),
            "\"Open plan\" in the menu shows which hits each of your buttons is for. To see your next ones during a run, turn on \"Show my next mitigation buttons during a run\" in the settings.")));

    private static string What(PullMitSlip s, string hit) => s.Slip switch
    {
        MitSlip.RanOut => $"{Your(s.Seat)} {Button(s)} had run out again before {hit}.",
        MitSlip.Recharging => $"{Your(s.Seat)} {Button(s)} wasn't ready for {hit}, because {They(s.Seat)} had already used it{(s.UsedFor is { } spent && spent != hit ? $" for {spent}" : "")}.",
        _ => $"{You(s.Seat)} didn't press {Button(s)} for {hit}.",
    };

    private static string Instead(PullMitSlip s, string hit) => s.Slip switch
    {
        MitSlip.RanOut => $"Press {Button(s)} later: {Between(s.After, hit)}.",
        MitSlip.Recharging => $"Save {Button(s)} for {hit}, and press it {Between(s.After, hit)}.",
        _ => $"Press {Button(s)} {Between(s.After, hit)}.",
    };

    // The mit plan's hits, for a tip that names one the mechanic itself doesn't explain.
    private IEnumerable<ReviewName> HitNames()
        => Pull.Mits.SelectMany(m => m.Slips.SelectMany(s => new[] { s.After, s.UsedFor }).Append(m.Hit).Append(m.After)).OfType<string>().Distinct()
            .Where(hit => !Names.Any(n => n.Name == hit || n.Also.Contains(hit))).Select(hit => Name(hit, "One of the hits on the mit plan."));

    private static string Button(PullMitSlip s) => Natives.Data.ActionName(s.ActionId) is { Length: > 0 } name ? name : s.Button;
    private static string Between(string? after, string hit) => after is null ? $"just before {hit} hits" : after == hit ? $"after the last {hit}, before the next one" : $"after {after} and before {hit} hits";
    private static string Slips(IEnumerable<PullMitSlip> slips) => string.Join(", ", slips.Select(s => $"{ShortName(s.Seat)} {s.Button} {s.Slip}"));
    private List<PartyRole> Healers() => Pull.Seats.OfType<PullSeat>().Select(s => s.Role).Where(r => r is PartyRole.RegenHealer or PartyRole.ShieldHealer).ToList();

    // What the server knew of the ones a mistake names, when their own screen said otherwise.
    private Finding? WithPing(Finding? finding, Failure failure)
    {
        if (failure.Hits.Count == 0 || failure.Hit.Judged.Count == 0 || finding is not Finding.Blame { Mistake: var mistake }) return finding;
        var said = new List<string>();
        var shown = new List<JudgedSpot>();
        foreach (var spot in failure.Hit.Judged)
        {
            var named = mistake.By.Contains(spot.Role) || failure.Victims.Contains(spot.Role);
            var still = StillIn(failure.Hit, spot) && failure.Victims.Contains(spot.Role) ? "inside" : StillOut(failure.Hit, spot) && named ? "outside" : null;
            if (still is not null)
            {
                shown.Add(spot);
                said.Add($"On {Your(spot.Role)} own screen, {They(spot.Role)} were {(still == "inside" ? "out of it" : "in it")}. The server still had {Them(spot.Role)} {still}.");
            }
            foreach (var id in named ? spot.Pending : [])
                said.Add($"{Your(spot.Role)} {Natives.Data.StatusName(id)} was up on {Their(spot.Role)} screen, but the server wasn't counting it yet.");
        }
        if (said.Count == 0) return finding;
        ShowServer(failure.Hit, shown);
        return new Finding.Blame(mistake with { How = $"{mistake.How} {string.Join(" ", said)}".Trim() });
    }

    private void ShowServer(PullHit hit, IEnumerable<JudgedSpot> spots)
    {
        foreach (var spot in spots)
            Draw(new MapMark(MarkKind.Server, hit.Time - 0.05f, spot.ShownAt + HitShownFor, spot.At, ServerColor(spot.Role)) { Size = ServerRing, Label = $"Server: {ShortName(spot.Role)}" });
    }

    private const float ServerRing = 0.9f;

    // As the map colours their dot.
    private static uint ServerColor(PartyRole role) => role.IsTank() ? 0x3F73D8u : role is PartyRole.RegenHealer or PartyRole.ShieldHealer ? 0x3C9A50u : 0xB8433Fu;

    // Whatever else it hit, it's one thing they did wrong.
    private static bool Says(Mistake mistake, string what) => $"{mistake.What} {mistake.How}".Contains(what.TrimEnd('.').Split(", and ")[0]);

    private const float SameHit = 0.25f;

    private List<Failure> Failures()
    {
        var failures = new List<Failure>();
        foreach (var death in Pull.Deaths)
        {
            var hit = Pull.Hits.LastOrDefault(h => h.ActionId == death.ActionId && h.Time <= death.Time && death.Time - h.Time < 5f && h.Killed.Contains(death.Role));
            var at = failures.FindIndex(f => f.Deaths.Count > 0 && f.ActionId == death.ActionId && f.StatusId == death.StatusId && MathF.Abs(f.Time - death.Time) < SameHit
                && (hit is null || f.Hits.Contains(hit)));
            if (at >= 0) failures[at] = failures[at] with { Deaths = [.. failures[at].Deaths, death] };
            else failures.Add(new Failure(death.Time, death.ActionId, death.StatusId, death.Cause, [death], hit is null ? [] : [hit]));
        }
        failures.AddRange(Pull.Failures.Select(f => new Failure(f.Time, null, null, f.Reason, [], [])));
        return failures.OrderBy(f => f.Time).ToList();
    }

    // God mode plays on after a mistake, with bosses and people where the strat's own spots no longer work.
    private Finding? Aftermath(Failure failure, List<Mistake> mistakes)
        => Pull.GodMode && failure.Deaths.Count > 0 && mistakes.LastOrDefault() is { Explained: true, Deaths.Count: > 0 } last
            ? Follows(last.Deaths.Select(d => d.Role).ToList(), failure.Victims.Except(last.Deaths.Select(d => d.Role)).ToList() is { Count: > 0 } more
                ? $"That put people out of place, so {You(more)} would have died later too." : "")
            : null;

    private Mistake Unexplained(Failure failure)
        => new(failure.HitTime, StepAt(failure.HitTime), [],
            failure.Deaths.Count > 0 ? $"{You(failure.Victims)} died to {failure.Cause}." : $"{failure.Cause}.", "", []) { Explained = false };

    protected Finding Blame(float decided, IReadOnlyList<PartyRole> by, string what, string how, params IEnumerable<Fix> fixes)
        => new Finding.Blame(new Mistake(decided, StepAt(decided), by, what, how, fixes.ToList()));

    // For a decision that isn't in the step running at that moment.
    protected Finding BlameIn(string step, float decided, IReadOnlyList<PartyRole> by, string what, string how, params IEnumerable<Fix> fixes)
        => new Finding.Blame(new Mistake(decided, Math.Max(0, steps.FindIndex(s => s.Name == step)), by, what, how, fixes.ToList()));

    protected static Finding Follows(IReadOnlyList<PartyRole> dead, string then) => new Finding.Follows(dead, then);

    // `instead`: where they start, what they see that tells them to go, where that takes them and what's there to line up with. A clock
    // time or a distance alone helps nobody in the fight. Read by `role` themself, so "you" is them.
    protected Fix Do(PartyRole role, float when, string instead, string why, [CallerMemberName] string from = "")
    {
        Note($"  tip for {ShortName(role)}: {from}, for {ReviewLog.When(Pull, when)}");
        return new(role, instead, why, SpotOf(role, when));
    }

    // The same finding under another step, for a hit that lands between two later ones.
    protected Finding? In(string step, Finding? finding)
        => finding is Finding.Blame blame && steps.FindIndex(s => s.Name == step) is >= 0 and var at ? blame with { Mistake = blame.Mistake with { Step = at } } : finding;

    private int StepAt(float time)
    {
        var step = 0;
        for (var i = 0; i < steps.Count; i++)
            if (steps[i].Time <= time + 0.5f) step = i;
        return step;
    }

    // Two ways of not being where you belong that need different advice: they were there and left, or hadn't got there yet.
    protected bool LeftEarly(PartyRole role, float time)
        => Noted($"{ShortName(role)} was there and left by {ReviewLog.When(Pull, time)}",
            Off(role, time) > OnSpot && Enumerable.Range(1, 10).Any(i => Vector2.Distance(At(role, time - 0.2f * i), SpotOf(role, time)) <= MathF.Min(1.5f, Off(role, time) - 0.5f)));
    protected bool OnTheWay(PartyRole role, float time)
        => Noted($"{ShortName(role)} was still getting there at {ReviewLog.When(Pull, time)}",
            Off(role, time) > OnSpot && Vector2.Distance(At(role, time - 0.4f), SpotOf(role, time)) - Off(role, time) > 0.8f);

    protected bool Noted(string question, bool answer)
    {
        Note($"  {question}: {(answer ? "yes" : "no")}");
        return answer;
    }

    // `mixed` has to be true of every one of them, for when they didn't all do the same.
    protected string Paced(IReadOnlyList<PartyRole> by, float time, string left, string late, string never, string mixed)
        => by.All(r => LeftEarly(r, time)) ? left : by.All(r => OnTheWay(r, time)) ? late : by.Any(r => LeftEarly(r, time) || OnTheWay(r, time)) ? mixed : never;

    // The four kinds of hit most wipes come down to. Null when the numbers don't say whose it was.

    // Whoever died was standing in something that lands where it lands.
    protected Finding? Stood(Failure f, string what, Func<PartyRole, Fix> fix, string how = "") => Stood(f, by => what.Replace("$", You(by)).Replace("#", Was(by)), fix, how);

    protected Finding? Stood(Failure f, Func<IReadOnlyList<PartyRole>, string> what, Func<PartyRole, Fix> fix, string how = "")
    {
        // Nobody else can have caused it, so here a small step off the spot counts.
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        Note($"  stood in it, with their own spot clear of it: {ReviewLog.Roles(by)}");
        return by.Count == 0 ? null : Blame(f.HitTime, by, what(by), how, by.Select(fix));
    }

    // Two circles on one person, each centred on its own seat.
    protected (IReadOnlyList<PartyRole> By, IReadOnlyList<PartyRole> Owners) Overlap(Failure f, float decided, IReadOnlyList<PullHit> circles,
        Func<PartyRole, Vector2>? at = null, Func<PartyRole, Vector2>? spot = null)
    {
        var victim = f.Victim;
        var owners = circles.Where(h => h.Aimed is not null && h.Hits.Contains(victim)).ToList();
        var by = WhoseFault(at ?? (r => At(r, decided)), spot ?? (r => SpotOf(r, decided)), owners.Select(h => h.Aimed!.Value).Append(victim),
            p => owners.Count(h => Vector2.Distance(p(h.Aimed!.Value), p(victim)) <= h.Radius + Edge) > 1);
        return (by, owners.Select(h => h.Aimed!.Value).Distinct().Order().ToList());
    }

    // Too few in a stack on `holder`. Dead: why, when no living person's return would have filled it.
    protected (IReadOnlyList<PartyRole> By, IReadOnlyList<PartyRole> Dead) Short(PullHit stack, PartyRole holder, int needs, float? decided = null,
        Func<PartyRole, Vector2>? at = null, Func<PartyRole, Vector2>? spot = null)
    {
        var time = decided ?? stack.Time;
        var by = WhoseFault(at ?? (r => At(r, time)), spot ?? (r => SpotOf(r, time)), Living(stack.Time),
            p => Living(stack.Time).Count(r => Vector2.Distance(p(r), p(holder)) <= stack.Radius - Edge) < needs);
        return (by, by.Count == 0 ? DeadBy(stack.Time) : []);
    }

    // A stack that killed: somebody in two of them at once, or one with too few in it. `stack`: "the first Dark Water".
    protected Finding? SharedHit(Failure f, int needs, string stack, Func<PartyRole, Fix> fix, params uint[] alsoStacks)
    {
        var together = Pull.HitsOf([f.Hit.ActionId, .. alsoStacks]).Where(h => MathF.Abs(h.Time - f.HitTime) < 0.3f && h.Aimed is not null).ToList();
        var twice = together.Where(h => h.Hits.Contains(f.Victim)).ToList();
        if (twice.Count > 1)
        {
            var into = WhoseFault(f.HitTime, twice.Select(h => h.Aimed!.Value).Append(f.Victim),
                p => twice.Count(h => Vector2.Distance(p(h.Aimed!.Value), p(f.Victim)) <= h.Radius + Edge) > 1);
            if (into.Count > 0)
                return Blame(f.HitTime, into, into.Contains(f.Victim) ? $"{You(into)} stood in both stacks for {stack}." : $"{You(into)} brought {stack} onto {You(f.Victims.Except(into).ToList())}.",
                    $"{You(f.Victims)} {Was(f.Victims)} hit twice, and the second one kills.", into.Select(fix));
            // One too many on that side can put both stacks on it.
            var extra = twice[0].Hits.Where(r => Off(r, f.HitTime) > OnSpot).ToList();
            if (extra.Count > 0)
                return Blame(f.HitTime, extra, $"{You(extra)} {Was(extra)} in the other group's stack for {stack}.", $"Both stacks went to that group, and the second one kills. They hit {You(f.Victims)}.", extra.Select(fix));
        }
        if (f.Hit.Aimed is not { } holder) return null;
        var (by, dead) = Short(f.Hit, holder, needs);
        if (dead.Count > 0) return Follows(dead, $"That left too few people for {stack}, which needs {needs} in a stack.");
        // Something else held them up on the way.
        if (by.Count == 0 && f.Hit.Hits.Count < needs) by = Living(f.HitTime).Where(r => !together.Any(h => h.Hits.Contains(r))).ToList();
        if (by.Count == 0) return null;
        return Blame(f.HitTime, by,
            by.Contains(holder) ? $"{You(by)} had {stack} and {Verb(by, "weren't", "wasn't")} with {Their(by)} group."
                : together.Any(h => h != f.Hit && by.All(h.Hits.Contains)) ? $"{You(by)} {Was(by)} in the other group's stack for {stack}."
                : by.All(r => LeftEarly(r, f.HitTime)) ? $"{You(by)} left before {stack} went off."
                : by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} still on {Their(by)} way when {stack} went off."
                : $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} stack for {stack}.",
            $"It needs {needs} people and got {f.Hit.Hits.Count}.", by.Select(fix));
    }

    // Two of the same circle on one person. `on`: whom it was on, where the hits don't say.
    protected Finding? TwoOnOne(Failure f, string what, Func<PartyRole, Fix> fix, IReadOnlyList<PartyRole>? on = null)
    {
        on = (on ?? Pull.HitsOf(f.Hit.ActionId).Where(h => MathF.Abs(h.Time - f.HitTime) < 0.3f && h.Aimed is not null).Select(h => h.Aimed!.Value))
            .Where(r => Alive(r, f.HitTime)).Distinct().ToList();
        IReadOnlyList<PartyRole> Over(PartyRole victim, Func<PartyRole, Vector2> p) => on.Where(o => Vector2.Distance(p(o), p(victim)) <= f.Hit.Radius + Edge).ToList();
        var by = WhoseFault(f.HitTime, on.Concat(f.Victims), p => f.Victims.Any(v => Over(v, p).Count > 1));
        var two = by.Count > 0;
        // One is enough on somebody an earlier hit left weak to it.
        if (!two) by = WhoseFault(f.HitTime, on.Concat(f.Victims), p => f.Victims.Any(v => !on.Contains(v) && Over(v, p).Count > 0));
        if (by.Count == 0) return null;
        var other = f.Victims.SelectMany(v => Over(v, r => At(r, f.HitTime))).Concat(f.Victims).Except(by).OrderBy(r => Apart(by[0], r, f.HitTime)).Cast<PartyRole?>().FirstOrDefault();
        return Blame(f.HitTime, by,
            other is { } near ? $"{You(by)} {Was(by)} too close to {You(near)} for {what}." : by.Count > 1 ? $"{You(by)} {Was(by)} too close to each other for {what}." : $"{You(by)} {Was(by)} {Ground(At(by[0], f.HitTime))} for {what}, and that wasn't {Their(by)} place.",
            $"It reaches {Yalms(f.Hit.Radius)} around {(on.Count > 4 ? "everyone" : "whoever has it")}{(other is { } next ? $", and {You(next)} {Was(next)} {(Apart(by[0], next, f.HitTime) is >= 0.5f and var apart ? $"{Yalms(apart)} away" : "right there")}" : "")}. {(two ? $"{You(f.Victims)} {Was(f.Victims)} in two at once, and the second one kills." : $"It hit {You(f.Victims)} while {They(f.Victims)} were still weak to it from the hit before.")}", by.Select(fix));
    }

    // A wall death that a knockback caused, from its caster, from whoever it was aimed at, or all one way (`along`).
    // The push, and whose place would have kept everyone in.
    protected (PullHit Push, IReadOnlyList<PartyRole> By)? Thrown(Failure f, uint actionId, uint knockbackId, bool fromTarget, Vector2? along = null)
    {
        if (!f.Is(0) || Natives.Data.Knockback(knockbackId) is not { } row) return null;
        var pushes = Pull.HitsOf(actionId).Where(h => h.Time < f.Time && f.Time - h.Time < 3f && h.Hits.Contains(f.Victim) && !(fromTarget && h.Aimed == f.Victim)).Reverse()
            .Select(h => (Push: h, By: ThrownBy(f, h, row.Distance, fromTarget, along))).ToList();
        return pushes.Count == 0 ? null : pushes.FirstOrDefault(p => p.By.Count > 0, pushes[0]);
    }

    private IReadOnlyList<PartyRole> ThrownBy(Failure f, PullHit push, float distance, bool fromTarget, Vector2? along)
    {
        var thrown = f.Victims.Where(push.Hits.Contains).ToList();
        var aimed = fromTarget ? push.Aimed : null;
        return WhoseFault(push.Time, aimed is { } target ? thrown.Append(target) : thrown, p =>
        {
            var from = aimed is { } at ? p(at) : push.Caster;
            return thrown.Any(v => along is { } way ? (p(v) + way * distance).Length() > ArenaRadius - 0.5f
                : Vector2.Distance(p(v), from) <= push.Radius && Landing(p(v), from, distance).Length() > ArenaRadius - 0.5f);
        });
    }

    protected static Vector2 Landing(Vector2 at, Vector2 from, float distance)
        => at == from ? at : at + Vector2.Normalize(at - from) * distance;

    protected Finding Wall(Failure f)
        => Blame(f.Time, f.Victims, $"{You(f.Victims)} walked into the wall.", "Touching the edge of the arena kills.",
            f.Victims.Select(v => Do(v, f.Time, "Stay a step off the wall the whole time, also when your place is at the wall.", "The edge of the arena is deadly for the whole phase, not only during a knockback.")));

    // -- Whose --

    protected Vector2 At(PartyRole role, float time) => Pull.At(role, time).At;
    // Their walk ends where they die. For a time after that, it's where the strat sends them.
    protected Vector2 SpotOf(PartyRole role, float time)
        => (time > Pull.End || !Alive(role, time)) && Planned(role, time) is { } planned ? planned : Pull.At(role, time).Spot;
    protected virtual Vector2? Planned(PartyRole role, float time) => null;
    protected float Off(PartyRole role, float time) => Pull.At(role, time).Off;
    protected bool Alive(PartyRole role, float time) => Pull.At(role, time).Alive;
    protected float Apart(PartyRole a, PartyRole b, float time) => Vector2.Distance(At(a, time), At(b, time));
    protected IReadOnlyList<PartyRole> Living(float time) => Everyone.Where(r => Alive(r, time)).ToList();
    protected IReadOnlyList<PartyRole> DeadBy(float time) => Everyone.Where(r => Pull.Seats[(int)r] is not null && !Alive(r, time)).ToList();

    // Whoever's return to their spot at `time` would have prevented it: one person if one is enough, else the
    // fewest who are. Empty when nobody was off their spot, when it would have failed anyway, or when it doesn't
    // fail as they stood. `fails` says whether it fails with everyone where the function puts them.
    protected IReadOnlyList<PartyRole> WhoseFault(float time, IEnumerable<PartyRole> involved, Func<Func<PartyRole, Vector2>, bool> fails, [CallerMemberName] string from = "")
        => WhoseFault(r => At(r, time), r => SpotOf(r, time), involved.Where(r => Alive(r, time)), fails, $"{from}, {ReviewLog.When(Pull, time)}");

    protected IReadOnlyList<PartyRole> WhoseFault(Func<PartyRole, Vector2> at, Func<PartyRole, Vector2> spot, IEnumerable<PartyRole> involved,
        Func<Func<PartyRole, Vector2>, bool> fails, [CallerMemberName] string from = "")
    {
        var everyone = involved.Distinct().ToList();
        Note($"  whose fault ({from}): {string.Join(", ", everyone.Select(r => ReviewLog.Standing(r, at(r), spot(r))))}");
        return WhoseFault(at, spot, everyone, fails, OnSpot) is { Count: > 0 } by ? by : WhoseFault(at, spot, everyone, fails, BarelyOff);
    }

    private IReadOnlyList<PartyRole> WhoseFault(Func<PartyRole, Vector2> at, Func<PartyRole, Vector2> spot, IReadOnlyList<PartyRole> involved,
        Func<Func<PartyRole, Vector2>, bool> fails, float tolerance)
    {
        var off = involved.Select(r => (Role: r, Off: Vector2.Distance(at(r), spot(r)))).Where(r => r.Off > tolerance)
            .OrderByDescending(r => r.Off).ToList();
        bool FailsWithout(params IEnumerable<PartyRole> fixedOnes)
        {
            var moved = fixedOnes.ToHashSet();
            return fails(r => moved.Contains(r) ? spot(r) : at(r));
        }
        IReadOnlyList<PartyRole> Verdict(string why, params IEnumerable<PartyRole> by)
        {
            var whose = by.ToList();
            Note($"    {(whose.Count == 0 ? "nobody's" : string.Join(", ", whose.Select(ShortName)))}: {why} (more than {ReviewLog.Number(tolerance)} off)");
            return whose;
        }
        if (off.Count == 0) return Verdict("everyone was on their spot");
        if (!FailsWithout()) return Verdict("it doesn't fail as they stood");
        if (FailsWithout(off.Select(o => o.Role))) return Verdict("it fails with everyone on their spot too");
        var alone = off.Where(o => !FailsWithout(o.Role)).ToList();
        if (alone.Count > 0) return Verdict($"one on their spot is enough, and that's true of {string.Join(", ", alone.Select(o => ShortName(o.Role)))}", alone.Where(o => o.Off >= alone[0].Off / 2f).Select(o => o.Role).Take(2));
        // Drop, nearest their spot first, everyone it fails without.
        var needed = off.Select(o => o.Role).ToList();
        foreach (var role in off.Select(o => o.Role).Reverse().ToList())
            if (!FailsWithout(needed.Where(r => r != role))) needed.Remove(role);
        return Verdict("it takes all of them", needed.Order());
    }

    // -- What it was --

    protected void Step(string name, float time, string what, Func<PartyRole, string> result)
        => steps.Add(new ReviewStep(name, time, what, Everyone.Select(r =>
            Pull.Seats[(int)r] is null ? ""
            : time > Pull.End + 0.05f ? "The pull hadn't got this far."
            : !Alive(r, time - 0.05f) ? Pull.Deaths.FirstOrDefault(d => d.Role == r) is not null ? $"{You(r)} {Was(r)} already dead." : $"{You(r)} {Was(r)} dead."
            : result(r)).ToList()));

    protected void Fact(string label, string text)
    {
        foreach (var role in Everyone) facts[(int)role].Add(new ReviewFact(label, text));
    }

    protected void Fact(string label, Func<PartyRole, string?> text)
    {
        foreach (var role in Everyone)
            if (text(role) is { } t) facts[(int)role].Add(new ReviewFact(label, t));
    }

    // -- Words --

    // By the north the map is turned to.
    protected string Dir(Vector2 point) => Octants[Clock(point, North)];
    protected string Dir(Vector3 point) => Dir(new Vector2(point.X, point.Z));
    protected static string TrueDir(Vector2 point) => Octants[Clock(point, 0f)];

    // Farther than this from the eight directions reads as between two of them.
    private const float NearlyOn = 13f * MathF.PI / 180f;
    private const float WaymarkFromMiddle = 10f, AtTheWall = 4f;

    // "north (waymark A)", or "between north (waymark A) and northeast (waymark 2)".
    protected string Toward(Vector2 point)
    {
        var (nearest, off) = Nearest(point);
        if (MathF.Abs(off) <= NearlyOn) return Marked(nearest);
        var (a, b) = off < 0f ? ((nearest + 7) % 8, nearest) : (nearest, (nearest + 1) % 8);
        return $"between {Marked(a)} and {Marked(b)}";
    }

    // A place by what is on the floor there: a number of yalms is nothing to line up with.
    protected virtual string Ground(Vector2 at)
    {
        var out_ = at.Length();
        if (out_ < 1.5f) return "in the middle";
        if (out_ < 5.5f) return $"a few steps {Dir(at)} of the middle";
        var (nearest, off) = Nearest(at);
        var mark = WaymarkIn(nearest);
        var between = MathF.Abs(off) > NearlyOn;
        var from = out_ - (mark is { } w ? new Vector2(w.X, w.Z).Length() : WaymarkFromMiddle);
        return $"{Toward(at)}, " + (out_ > ArenaRadius - AtTheWall ? "at the wall"
            : mark is null ? from > 1.3f ? "past halfway to the wall" : from < -1.3f ? "short of halfway to the wall" : "halfway to the wall"
            : between ? from > 3f ? "halfway between the waymarks and the wall" : from > 1.3f ? "a little farther out than the waymarks" : from < -1.3f ? "a little closer in than the waymarks" : "as far out as the waymarks"
            : from > 3f ? "halfway between the waymark and the wall" : from > 1.3f ? "just past the waymark" : from < -1.3f ? "just inside the waymark" : "right on the waymark");
    }

    // "waymark 2", for a strat whose own north needs pointing at.
    protected string WaymarkBy(Vector2 point) => WaymarkIn(Clock(point, 0f)) is { } mark ? $"waymark {MarkName(mark.Slot)}" : $"the {TrueDir(point)}";

    private string Marked(int octant) => WaymarkIn(octant) is { } mark ? $"{Octants[(octant - NorthOctant + 8) % 8]} (waymark {MarkName(mark.Slot)})" : Octants[(octant - NorthOctant + 8) % 8];
    private int NorthOctant => (int)MathF.Round(North / (MathF.Tau / 8f));
    private ReviewWaymark? WaymarkIn(int octant) => waymarks.FirstOrDefault(w => Clock(new Vector2(w.X, w.Z), 0f) == octant);

    // Of the eight by true north, and how far round from it.
    private static (int Octant, float Off) Nearest(Vector2 point)
    {
        var bearing = MathF.Atan2(point.X, -point.Y);
        var octant = Clock(point, 0f);
        return (octant, MathF.IEEERemainder(bearing - octant * MathF.Tau / 8f, MathF.Tau));
    }

    public static string MarkName(WaymarkSlot slot) => slot is >= WaymarkSlot.One ? ((int)slot - 3).ToString() : slot.ToString();

    private static int Clock(Vector2 point, float north)
        => (int)MathF.Round((MathF.Atan2(point.X, -point.Y) - north) / (MathF.Tau / 8f) + 16f) % 8;

    protected string Place(Vector2 point) => point.Length() < 2.5f ? "in the middle" : Dir(point);
    protected string Where(Vector2 point)
        => point.Length() < 2.5f ? "in the middle" : $"{Dir(point)}, {Yalms(point.Length())} from the middle";

    protected static string Yalms(float yalms) => $"{yalms:0.#} yalm{(MathF.Abs(yalms - 1f) < 0.05f ? "" : "s")}";
    protected static string AwayFrom(float yalms, params IEnumerable<PartyRole> who) => $"{(yalms >= 0.5f ? $"{Yalms(yalms)} from" : "right on top of")} {You(who)}";

    protected static string Count(int n) => n switch
    {
        0 => "nobody", 1 => "one", 2 => "two", 3 => "three", 4 => "four", 5 => "five", 6 => "six", 7 => "seven", 8 => "eight", _ => n.ToString(),
    };

    protected static string Nth(int n) => n switch { 0 => "first", 1 => "second", 2 => "third", 3 => "fourth", 4 => "fifth", 5 => "sixth", 6 => "seventh", _ => "eighth" };

    // -- The map --

    protected const uint Orange = 0xFFA640, Red = 0xFF6159, Green = 0x59D973, Yellow = 0xFFD35A, Blue = 0x7FD4FF, Purple = 0xC78BFF, White = 0xE8E8EE,
        Grey = 0x8D8D93, Fire = 0xFF7A30, Dark = 0xA070E0, Light = 0xFFF2B0;

    protected void Draw(MapMark mark) => marks.Add(mark);

    protected void Circle(float from, float until, Spot at, float radius, uint color, string? label = null, bool filled = false)
        => Draw(new MapMark(MarkKind.Circle, from, until, at, color) { Size = radius, Label = label, Filled = filled });

    protected void Ring(float from, float until, Spot at, float inner, float outer, uint color, bool filled = false)
        => Draw(new MapMark(MarkKind.Ring, from, until, at, color) { Size = outer, Inner = inner, Filled = filled });

    protected void Rect(float from, float until, Vector2 back, float facing, float width, float length, uint color, string? label = null, bool filled = false)
        => Draw(new MapMark(MarkKind.Rect, from, until, back, color) { Angle = facing, Width = width, Size = length, Label = label, Filled = filled });

    protected void Line(float from, float until, Spot a, Spot b, uint color, float shortest = 0f, string? label = null)
        => Draw(new MapMark(MarkKind.Line, from, until, a, color) { To = b, Width = shortest, Label = label });

    protected void Arrow(float from, float until, Spot a, Spot b, uint color)
        => Draw(new MapMark(MarkKind.Arrow, from, until, a, color) { To = b });

    protected void Tag(float from, float until, PartyRole role, uint color, string label)
        => Draw(new MapMark(MarkKind.Tag, from, until, role, color) { Label = label });

    protected void Text(float from, float until, Vector2 at, uint color, string label)
        => Draw(new MapMark(MarkKind.Text, from, until, at, color) { Label = label });

    // -- A tip's small pictures --

    protected Picture WholeFloor(string title, string caption, Vector2 you, params IEnumerable<IEnumerable<MapMark>> marks)
        => new(title, caption, you, Vector2.Zero, ArenaRadius * 2.1f, [.. marks.SelectMany(m => m)]);

    // Where they were. Bigger on the whole floor, where a yalm is only a few pixels.
    protected static MapMark X(Vector2 at) => new(MarkKind.Cross, 0f, 0f, at, Red) { Size = 0.7f };
    protected static MapMark BigX(Vector2 at) => X(at) with { Size = 1.3f };

    protected static IEnumerable<MapMark> StepFrom(Vector2 from, Vector2 to)
        => [new MapMark(MarkKind.Circle, 0f, 0f, from, Green) { Size = 0.9f }, new MapMark(MarkKind.Arrow, 0f, 0f, from, Green) { To = to }];

    // The short way around the arena, as far out as the two ends are.
    protected static IEnumerable<MapMark> WalkAround(Vector2 from, Vector2 to)
    {
        var turn = Turned(from, to);
        var legs = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(turn) / (MathF.PI / 12f)));
        Vector2 After(int leg) => leg == legs ? to : TurnedBy(from, turn * leg / legs) * float.Lerp(1f, to.Length() / from.Length(), (float)leg / legs);
        yield return new MapMark(MarkKind.Circle, 0f, 0f, from, Green) { Size = 0.9f };
        for (var leg = 0; leg < legs; leg++)
            yield return new MapMark(leg + 1 < legs ? MarkKind.Line : MarkKind.Arrow, 0f, 0f, After(leg), Green) { To = After(leg + 1) };
    }

    // Clockwise around the middle.
    protected static Vector2 TurnedBy(Vector2 at, float angle) => Vector2.Transform(at, Matrix3x2.CreateRotation(angle));

    // The short way around the middle, clockwise when it's above 0.
    protected static float Turned(Vector2 from, Vector2 to) => MathF.IEEERemainder(MathF.Atan2(to.X, -to.Y) - MathF.Atan2(from.X, -from.Y), MathF.Tau);

    // From when each stack of it was gained to when it went.
    protected void TagWhileHeld(ushort statusId, uint color, Func<int, string?> label)
    {
        foreach (var role in Everyone)
        {
            var changes = Pull.Statuses.Where(s => s.Role == role && s.StatusId == statusId).ToList();
            for (var i = 0; i < changes.Count; i++)
                if (changes[i].Stacks > 0 && label(changes[i].Stacks) is { } text)
                    Tag(changes[i].Time, i + 1 < changes.Count ? changes[i + 1].Time : Pull.End + 1f, role, color, text);
        }
    }

    private const float HitShownFor = 0.6f;
    private const float TooBigToDraw = 30f;

    private void DrawHits()
    {
        foreach (var hit in Pull.Hits)
            if (HitColor(hit) is { } color && Shape(hit, hit.Time - 0.05f, hit.Time + HitShownFor, color) is { } mark)
                Draw(mark);
    }

    protected static MapMark? Shape(PullHit hit, float from, float until, uint color)
    {
        if (hit.Area is not { } area || Natives.Data.Action(hit.ActionId) is not { } action) return null;
        var type = area.CastTypeOverride ?? action.CastType;
        var width = action.XAxisModifier > 0 ? action.XAxisModifier : action.EffectRange * 2f;
        var range = action.EffectRange + (type.AddsCasterHitbox() ? area.CasterHitboxRadius : 0f);
        var facing = area.Source.Rotation + area.OmenRotate;
        var back = area.Source with { Rotation = facing };
        Vector2 at = area.Source.Position2;
        return type switch
        {
            CastType.Circle or CastType.Circle2 or CastType.Custom when range < TooBigToDraw
                => new MapMark(MarkKind.Circle, from, until, at, color) { Size = range, Filled = true },
            CastType.Donut => new MapMark(MarkKind.Ring, from, until, at, color) { Size = range, Inner = area.Size ?? 0f, Filled = true },
            CastType.Cone or CastType.Cone2
                => new MapMark(MarkKind.Cone, from, until, at, color) { Size = range, Angle = facing, Width = area.Size ?? MathF.PI / 6f, Filled = true },
            CastType.Rectangle or CastType.Rectangle2 => new MapMark(MarkKind.Rect, from, until, back.MoveForward(-(area.Size ?? 0f)).Position2, color)
                { Size = range + (area.Size ?? 0f), Angle = facing, Width = width, Filled = true },
            _ => null,
        };
    }
}

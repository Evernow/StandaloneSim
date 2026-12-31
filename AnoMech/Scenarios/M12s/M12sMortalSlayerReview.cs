using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.UserActions;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Turn = AnoMech.Scenarios.M12s.M12sOrbPlan.Turn;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sMortalSlayerReview(Pull pull, M12sPlayed played, bool second) : M12sReview(pull, played)
{
    private const float Reach = 6f, WeakFor = 12.5f, OutBy = 2.6f;
    private static readonly uint[] Orbs = [ActionId.MortalSlayerSpread, ActionId.MortalSlayerTank], AtNobody = [ActionId.ArmySlayerSpread, ActionId.ArmySlayerTank];
    private static readonly Vector2 HisMiddle = new(0f, -15f);
    // Down each of his arms, in the order the side's orbs go off. They really hang behind him, off the map.
    private static readonly Vector2[] Hangs = [new(12.2f, -14f), new(11.8f, -11.4f), new(11.6f, -9.2f), new(10.6f, -7f)];

    private readonly M12sOrbPlan plan = new(played.Rolls.Orbs(second), played.State.Plans.MortalSlayer, played.Region);

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Lindwurm,
        Name("purple orb", "An orb only a tank can take, with cooldowns up.", "purple orbs"),
        Name("green orb", "An orb for a healer or a DPS.", "green orbs"),
        Name("side", "West or east of the middle of the arena. Four people take the orbs on each.", "sides"),
    ];

    private float HitsAt(int pair) => M12sMortalSlayer.Hits[pair] + (second ? M12sMortalSlayer.SecondAfter : 0f);
    private float ShowsAt(int pair) => M12sMortalSlayer.Shows[pair] + (second ? M12sMortalSlayer.SecondAfter : 0f);
    private static string Side(bool west) => west ? "west" : "east";
    private static bool IsWest(Vector2 at) => at.X < 0f;
    private bool IsPurple(PartyRole role) => role.IsTank();
    private string OrbOf(PartyRole role) => IsPurple(role) ? "purple orb" : "green orb";
    private int InLine(PartyRole role) => plan.Before(plan.Of(role)).Count + (plan.Of(role) is { IsPaired: true } own && !IsUpper(role, own) ? 1 : 0);
    // Of two on one side the upper one goes to whoever is closest.
    private static bool IsUpper(PartyRole role, Turn own) => own.IsNearest;
    private IReadOnlyList<PartyRole> TurnsOf(int pair, bool west) => Everyone.Where(r => plan.Of(r) is var t && t.Pair == pair && t.IsWest == west).OrderByDescending(r => plan.Of(r).IsNearest).ToList();
    private int PairAt(float time) => Enumerable.Range(0, 4).OrderBy(p => MathF.Abs(HitsAt(p) - time)).First();
    private PartyRole? Nearest(int pair, bool west, Func<PartyRole, Vector2> p, int nth = 0)
        => Living(HitsAt(pair)).Where(r => IsWest(p(r)) == west).OrderBy(r => Vector2.Distance(p(r), HisMiddle)).Skip(nth).Cast<PartyRole?>().FirstOrDefault();

    protected override void Describe()
    {
        Fact("Your orb", r => plan.Of(r) is var t ? $"{OrbOf(r)}, the {Nth(InLine(r))} one on the {Side(t.IsWest)} side" : null);
        for (var i = 0; i < 4; i++)
        {
            var pair = i;
            var (west, east) = (TurnsOf(pair, true), TurnsOf(pair, false));
            Step($"Orbs {pair + 1}", HitsAt(pair), west.Count == 0 ? $"Both {Side(false)}, for {You(east)}." : east.Count == 0 ? $"Both {Side(true)}, for {You(west)}." : $"One west for {You(west)}, one east for {You(east)}.", r =>
            {
                var on = Around(HitsAt(pair), Orbs).Where(h => h.Hits.Contains(r)).ToList();
                return on.Count == 0 ? $"Neither hit {You(r)}." : on.Any(h => h.Aimed == r) ? $"{You(r)} took one." : $"The one on {You(on[0].Aimed!.Value)} hit {You(r)} too.";
            });
            var hung = new[] { west, east }.SelectMany(side => side.Select(r => (Role: r, At: Hangs[Math.Min(3, InLine(r))])));
            foreach (var (role, at) in hung)
                Circle(ShowsAt(pair), HitsAt(pair) + 0.4f, plan.Of(role).IsWest ? at with { X = -at.X } : at, 0.9f, IsPurple(role) ? Purple : Green, filled: true);
        }
        TagWhileHeld(StatusId.PoisonResistanceDown, Red, _ => "had one");
        Draw(new MapMark(MarkKind.Diamond, HitsAt(0) - 20f, Pull.End, HisMiddle with { Y = -14f }, White) { Label = "Lindwurm" });
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId == ActionId.MortalSlayerTank ? Purple : hit.ActionId == ActionId.MortalSlayerSpread ? Green : null;

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(AtNobody)) return SideLeftEmpty(f);
        if (!f.Is(Orbs)) return null;
        // Those an orb killed. Whoever let that side down dies with them.
        var struck = f.Victims.Where(v => f.Hits.Any(h => h.Killed.Contains(v))).ToList();
        var pair = PairAt(f.HitTime);
        if (LetDown(f, pair, f.Hits.FirstOrDefault()?.Aimed is { } aimed ? IsWest(At(aimed, f.HitTime)) : plan.Of(f.Victim).IsWest, struck) is { } rule) return rule;
        var victim = struck.Count > 0 ? struck[0] : f.Victim;
        if (Wrongly(f, victim) is { } own) return own;
        // An earlier one that went wrong for someone else put them next in line.
        foreach (var hit in Pull.HitsOf(Orbs).Where(h => h.Time < f.HitTime - 0.5f))
            foreach (var other in hit.Hits.Where(r => r != victim))
                if (Wrongly(f, other, hit) is { } before) return before;
        if (!f.Is(ActionId.MortalSlayerTank) || !victim.IsTank()) return null;
        return IsInvulnerable(victim, f.HitTime)
            ? Blame(f.HitTime, [victim], $"{You(victim)} took {Their(victim)} purple orb with {Their(victim)} invulnerability up.", "An invulnerability doesn't stop a purple orb. Only cooldowns do.", MitigateMove(victim, " Save the invulnerability for a tank buster."))
            : Blame(f.HitTime, [victim], $"{You(victim)} took {Their(victim)} purple orb with too little up.", "It hits harder than a tank can take without a big cooldown, and an invulnerability doesn't stop it.", MitigateMove(victim));
    }

    private bool IsInvulnerable(PartyRole tank, float time) => Mitigation.ByStatusId.Any(m => m.Value.IsInvulnerability && Has(tank, (ushort)m.Key, time - 0.05f));

    // -- Who let their side down, as the pull went by it --

    private (M12sOrbTurns Turns, IReadOnlyDictionary<PartyRole, int> Since) Upto(int pair)
    {
        var (turns, since) = (new M12sOrbTurns(plan), new Dictionary<PartyRole, int>());
        for (var i = 0; i <= pair; i++)
            foreach (var west in new[] { true, false }.Where(w => TurnsOf(i, w).Count > 0).OrderBy(w => OnSide(i, w).Count == 0).ToList())
            {
                turns.WentOff(i, west, Living(HitsAt(i)).ToDictionary(r => r, r => IsWest(At(r, HitsAt(i))) == west ? Vector2.Distance(At(r, HitsAt(i)), HisMiddle) : (float?)null), HitOn(i, west).SelectMany(h => h.Hits).ToHashSet());
                foreach (var role in Everyone)
                    if (turns.MistakeOn(plan.Of(role).IsWest, role) is null) since.Remove(role);
                    else since.TryAdd(role, i);
            }
        return (turns, since);
    }

    private List<PartyRole> OnSide(int pair, bool west) => Living(HitsAt(pair)).Where(r => IsWest(At(r, HitsAt(pair))) == west).ToList();
    private List<PullHit> HitOn(int pair, bool west) => Around(HitsAt(pair), Orbs).Where(h => h.Aimed is { } o && IsWest(At(o, h.Time)) == west).ToList();

    private Finding? LetDown(Failure f, int pair, bool west, IReadOnlyList<PartyRole> struck)
    {
        var since = Upto(pair).Since;
        var guilty = since.Keys.Where(r => plan.Of(r).IsWest == west && Alive(r, HitsAt(pair))).OrderBy(r => since[r]).ToList();
        if (guilty.Count == 0) return null;
        var at = since[guilty[0]];
        // Theirs can have been one on the other side.
        PullHit? Took(PartyRole role) => Around(HitsAt(since[role]), Orbs).OrderBy(h => h.Aimed != role).FirstOrDefault(h => h.Hits.Contains(role));
        if (Took(guilty[0]) is not { } hit)
        {
            return Missing(HitsAt(at), guilty.Where(r => Took(r) is null).ToList(), at, Consequence(f, pair, at, west, struck));
        }
        var early = guilty[0];
        if (hit.Aimed is { } taker && taker != early) return Beside(f, hit, taker, early, at);
        var how = struck.Count == 0 || struck.Contains(early) ? $"{ToWhoever} {Your(early)} own came later, and {They(early)} {Was(early)} still weak from this one." : Consequence(f, pair, at, west, struck);
        return IsWest(At(early, hit.Time)) != west ? OnTheWrongSide(hit.Time, early, how)
            : Blame(hit.Time, [early], $"{You(early)} went in too soon, and got the orb that was for {You(TurnsOf(at, west))}.", how, WaitMove(early));
    }

    private const string ToWhoever = "Each orb goes to whoever is closest to the middle of him on its side.";

    // What it led to for the others.
    private string Consequence(Failure f, int pair, int since, bool west, IReadOnlyList<PartyRole> struck)
    {
        var tooFew = since < pair ? " That left one person too few for the orbs after it." : "";
        if (f.Is(AtNobody)) return $"{(tooFew == "" ? "" : $"{ToWhoever}{tooFew} ")}{AtEveryone(pair, west, struck.Count > 0)}";
        if (struck.Count == 0) return ToWhoever + tooFew;
        return $"{ToWhoever}{tooFew} " + (f.Is(ActionId.MortalSlayerTank) && struck.All(v => !v.IsTank()) ? $"{You(struck)} got a purple one, and only a tank lives through those."
            : struck.All(v => HadOneBefore(v, f.HitTime)) ? $"{You(struck)} {Was(struck)} still weak from the one {They(struck)} had already taken."
            : $"{You(struck)} {Was(struck)} hit by two, and the second one kills.");
    }

    private bool HadOneBefore(PartyRole role, float time) => Pull.HitsOf(Orbs).Any(h => h.Time < time - 0.5f && time - h.Time < WeakFor && h.Hits.Contains(role));

    // Two at once are the second hit for everyone.
    private string AtEveryone(int pair, bool west, bool others)
        => TurnsOf(pair, west).Count > 1 ? "With nobody on their side, both orbs hit everyone in the arena, and only a tank lives through two."
            : $"With nobody on its side, an orb hits everyone in the arena{(others ? ", and it kills whoever is still weak from their own" : "")}.";

    // The first orb to hit them that wasn't theirs is where it went wrong.
    private Finding? Wrongly(Failure f, PartyRole victim, PullHit? only = null)
    {
        foreach (var hit in Pull.HitsOf(Orbs).Where(h => (only is null || h == only) && h.Time <= f.HitTime + 0.01f && f.HitTime - h.Time < WeakFor && h.Hits.Contains(victim)))
        {
            if (hit.Aimed is not { } taker) continue;
            var pair = PairAt(hit.Time);
            var finding = taker != victim ? Beside(f, hit, taker, victim, pair)
                : plan.Of(victim).Pair != pair || plan.Of(victim).IsWest != IsWest(At(victim, hit.Time)) || hit.ActionId == ActionId.MortalSlayerTank != victim.IsTank() ? NotTheirs(f, hit, victim, pair) : null;
            if (finding is not null) return finding;
        }
        return null;
    }

    private Finding? NotTheirs(Failure f, PullHit hit, PartyRole taker, int pair)
    {
        var west = IsWest(At(taker, hit.Time));
        var meant = TurnsOf(pair, west);
        var due = meant.Where(r => Around(hit.Time, Orbs).All(h => h.Aimed != r)).ToList();
        var weak = f.HitTime > hit.Time + 0.5f ? $"{Your(taker)} own came later, and {They(taker)} were still weak from this one."
            : hit.ActionId == ActionId.MortalSlayerTank && !taker.IsTank() ? "It was a purple one, and only a tank lives through those." : $"{You(taker)} {Was(taker)} still weak from the one {They(taker)} had already taken.";
        var how = $"{ToWhoever} {weak}";
        if (due.Count == 0) return Closer(hit, taker, meant, pair, how);
        var by = WhoseFault(hit.Time, [taker, .. due], p => due.Any(d => Alive(d, hit.Time) && !Gets(d, pair, p)));
        if (due.All(d => !Alive(d, hit.Time))) return Follows(due, $"That left nobody for the {Nth(meant.Min(InLine))} orb on the {Side(west)} side, and it went to {You(taker)}.");
        if (by.Count == 0) return null;
        return by.Contains(taker) && by.Count == 1 ? Closer(hit, taker, due, pair, how) : Missing(hit.Time, by.Where(due.Contains).ToList() is { Count: > 0 } late ? late : by, pair, how);
    }

    private bool Gets(PartyRole role, int pair, Func<PartyRole, Vector2> p)
        => Enumerable.Range(0, plan.Of(role).IsPaired ? 2 : 1).Any(nth => Nearest(pair, plan.Of(role).IsWest, p, nth) == role);

    // They were in front although it wasn't their turn: not away yet, or in too soon.
    private Finding Closer(PullHit hit, PartyRole taker, IReadOnlyList<PartyRole> due, int pair, string how)
    {
        var own = plan.Of(taker);
        if (own.Pair == pair && due.Count > 0 && own.IsPaired)
            return Blame(hit.Time, [taker], $"{You(taker)} stood {(own.IsNearest ? "farther from" : "closer to")} him than {You(due[0])}, and it should have been the other way round.", how, TakeMove(taker));
        if (own.IsWest != IsWest(At(taker, hit.Time))) return OnTheWrongSide(hit.Time, taker, how);
        return own.Pair < pair
            ? Blame(hit.Time, [taker], $"{You(taker)} {(OnTheWay(taker, hit.Time) ? $"{Was(taker)} too slow to get out" : "didn't get out")} after {Their(taker)} own orb, and the next one hit {Them(taker)} too.", how, LeaveMove(taker))
            : Blame(hit.Time, [taker], $"{You(taker)} went in too soon, and got the orb that was for {You(due.Count > 0 ? due : TurnsOf(pair, own.IsWest))}.", how, WaitMove(taker));
    }

    private Finding OnTheWrongSide(float time, PartyRole role, string how)
        => Blame(time, [role], $"{You(role)} {Was(role)} on the {Side(!plan.Of(role).IsWest)} side, and {Their(role)} own orb was {Side(plan.Of(role).IsWest)}.", how, TakeMove(role));

    private Finding Missing(float time, IReadOnlyList<PartyRole> by, int pair, string how)
    {
        var wrong = by.Where(r => IsWest(At(r, time)) != plan.Of(r).IsWest).ToList();
        return Blame(time, by, wrong.Count == by.Count ? $"{You(by)} {Was(by)} on the {Side(!plan.Of(by[0]).IsWest)} side, and {Their(by)} orb was {Side(plan.Of(by[0]).IsWest)}."
            : Paced(by, time, $"{You(by)} left before {Their(by)} orb had hit.", $"{You(by)} went in too late for {Their(by)} orb.", $"{You(by)} {Verb(by, "weren't", "wasn't")} there for {Their(by)} orb.", $"{You(by)} {Verb(by, "weren't", "wasn't")} there for {Their(by)} orb."), how, by.Select(TakeMove));
    }

    // Within reach of someone else's.
    private Finding? Beside(Failure f, PullHit hit, PartyRole taker, PartyRole victim, int pair)
    {
        var by = WhoseFault(hit.Time, [taker, victim], p => Vector2.Distance(p(taker), p(victim)) <= Reach + Edge);
        if (by.Count == 0) return null;
        var how = $"An orb hits everyone within {Yalms(Reach)} of whoever it goes to. " + (!victim.IsTank() && hit.ActionId == ActionId.MortalSlayerTank ? "A purple one kills anyone who isn't a tank."
            : f.HitTime > hit.Time + 0.5f ? $"It left {You(victim)} weak to {Their(victim)} own." : $"{You(victim)} {Was(victim)} hit by two, and the second one kills.");
        if (by.Contains(victim) && by.Count == 1 && plan.Of(victim) is var own)
            return own.IsWest != IsWest(At(victim, hit.Time))
                ? Blame(hit.Time, by, $"{You(victim)} {Was(victim)} on the {Side(!own.IsWest)} side, too close to {You(taker)}, and {Their(victim)} own orb was {Side(own.IsWest)}.", how, own.Pair < pair ? LeaveMove(victim) : TakeMove(victim))
                : own.Pair < pair
                ? Blame(hit.Time, by, $"{You(victim)} {(OnTheWay(victim, hit.Time) ? $"{Was(victim)} too slow to get out" : "didn't get out far enough")} after {Their(victim)} own orb, and {Was(victim)} hit by {Your(taker)} too.", how, LeaveMove(victim))
                : own.Pair == pair ? Blame(hit.Time, by, $"{You(victim)} stood too close to {You(taker)}. You both had an orb at the same time.".Replace("You both", $"{You(victim, taker)}"), how, TakeMove(victim))
                : Blame(hit.Time, by, $"{You(victim)} waited too close to {You(taker)}, and it wasn't {Their(victim)} turn yet.", how, WaitMove(victim));
        return Blame(hit.Time, by, $"{You(by)} took {Their(by)} orb too close to {You(new[] { taker, victim }.Except(by).DefaultIfEmpty(victim))}.", how, by.Select(TakeMove));
    }

    private Finding? SideLeftEmpty(Failure f)
    {
        var pair = PairAt(f.HitTime);
        if (new[] { true, false }.Cast<bool?>().FirstOrDefault(side => TurnsOf(pair, side!.Value).Count > 0 && OnSide(pair, side.Value).Count == 0) is not { } empty) return null;
        var struck = f.Victims.Where(v => HadOneBefore(v, f.HitTime) || TurnsOf(pair, empty).Count > 1).ToList();
        if (LetDown(f, pair, empty, struck) is { } rule) return rule;
        var due = TurnsOf(pair, empty);
        if (due.All(d => !Alive(d, f.HitTime))) return Follows(due, $"That left nobody on the {Side(empty)} side for its {Nth(due.Min(InLine))} orb, so it hit everyone.");
        var by = WhoseFault(f.HitTime, due, p => Nearest(pair, empty, p) is null);
        return by.Count == 0 ? null : Missing(f.HitTime, by, pair, AtEveryone(pair, empty, struck.Count > 0));
    }

    // -- What to do instead --

    private string OrderRule => State.Plans.MortalSlayer == MortalSlayerPlan.Roles
        ? "Each orb goes to whoever is closest to the middle of him on its side, and leaves them weak to the next one. So everyone takes exactly one. Both purple orbs are on one side. The tanks and healers go there, and all four DPS go to the other side. The Main Tank goes before the Off Tank, Healer 1 before Healer 2, and the DPS go Melee 1, Melee 2, Ranged 1, Ranged 2."
        : $"Each orb goes to whoever is closest to the middle of him on its side, and leaves them weak to the next one. So everyone takes exactly one. Healer 1 and Melee 1 are always west, Healer 2 and Melee 2 always east, and the healer goes first. Both purple orbs are on one side, and the tanks go there{(Played.Region == M12sRegion.Jp ? ". West the Main Tank goes first, east the Off Tank" : ", the Main Tank first")}. Both ranged go to the other side, after the melee.";

    private Vector2 WaitsAt(PartyRole role)
        => plan.Before(plan.Of(role)) is { Count: > 0 } before ? SpotOf(role, HitsAt(before[^1].Pair)) : SpotOf(role, HitsAt(plan.Of(role).Pair));

    private string WhenToGoIn(PartyRole role)
    {
        var own = plan.Of(role);
        var spot = Ground(SpotOf(role, HitsAt(own.Pair)));
        if (plan.Before(own) is not { Count: > 0 } before) return $"Nobody goes before you there, so go in as soon as you know which side is yours: {spot}.";
        var last = TurnsOf(before[^1].Pair, own.IsWest);
        var stays = Vector2.Distance(WaitsAt(role), SpotOf(role, HitsAt(own.Pair))) < 2f;
        return $"Wait {Ground(WaitsAt(role))}, behind the others. {(stays ? "You can stay there for yours. " : "")}Right before you {(last.Count > 1 ? "come" : "comes")} {You(last)}{(stays ? "." : $", and when {Verb(last, "their orbs have", "their orb has")} hit, go in as they come out: {spot}.")}";
    }

    private string TheOtherOne(PartyRole role)
    {
        var own = plan.Of(role);
        if (!own.IsPaired) return "";
        var other = plan.PartnerOf(role);
        return $" Two orbs come down on your side at once, and {You(other)} takes the other. The upper one goes to whoever is closer to him, and that's {(own.IsNearest ? $"you, so stand closer than {They(other)} do" : $"{Them(other)}, so stay farther away than {They(other)} do")}. Keep more than {Yalms(Reach)} between you.";
    }

    // Nobody needs the place after the last pair.
    private string ThenOut(PartyRole role) => plan.Of(role).Pair == 3 ? " Stay until yours has hit you." : $" Stay until yours has hit you, and then {WhereOut(role)}.";
    private string WhereOut(PartyRole role) => $"get out right away, {Ground(SpotOf(role, HitsAt(plan.Of(role).Pair) + OutBy))}";

    private Fix TakeMove(PartyRole role)
    {
        var own = plan.Of(role);
        return Do(role, HitsAt(own.Pair), $"Your orb was the {Nth(InLine(role))} one on the {Side(own.IsWest)} side. {WhenToGoIn(role)}{TheOtherOne(role)}{ThenOut(role)}", OrderRule);
    }

    private Fix LeaveMove(PartyRole role)
    {
        var own = plan.Of(role);
        return Do(role, HitsAt(own.Pair) + OutBy, $"You took your own orb, the {Nth(InLine(role))} one on the {Side(own.IsWest)} side. The moment it hits you, {WhereOut(role)}. The next one needs your place, and its circle is {Yalms(Reach)} wide around them.", OrderRule);
    }

    private Fix WaitMove(PartyRole role)
    {
        var own = plan.Of(role);
        return Do(role, plan.Before(own) is { Count: > 0 } before ? HitsAt(before[^1].Pair) : HitsAt(own.Pair), $"Your orb was the {Nth(InLine(role))} one on the {Side(own.IsWest)} side, so let the others go first. {WhenToGoIn(role)}{TheOtherOne(role)}", OrderRule);
    }

    private Fix MitigateMove(PartyRole role, string more = "")
        => Do(role, HitsAt(plan.Of(role).Pair), $"Your purple orb was the {Nth(InLine(role))} one on the {Side(plan.Of(role).IsWest)} side. {(plan.Before(plan.Of(role)).Count > 0 ? "When the one before it has hit and you go in" : "When you go in for it")}, press your big cooldown together with your short one, so both are up when it hits.{more}", OrderRule);
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru;

// Wipe conditions more than one of the fight's mechanics share.
public abstract class FruReview(Pull pull) : MechanicReview(pull)
{
    protected const string FifthStackKills = "The fifth stack of Lightsteeped explodes and kills everyone.";

    protected static readonly Vector2 Fragment = new(0f, -16f);

    protected static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
    protected static Vector2? Flat(Vector3? at) => at is { } spot ? Flat(spot) : null;

    protected IReadOnlyList<PartyRole> WithFiveStacks(float time)
        => Everyone.Where(r => Pull.Statuses.Any(s => s.Role == r && s.StatusId == StatusId.Lightsteeped && s.Stacks >= 5 && s.Time <= time + 0.05f)).ToList();

    protected void DrawLightsteeped() => TagWhileHeld(StatusId.Lightsteeped, Light, n => $"{n}/5");

    // -- P2's light puddles --

    // `slack`: how far off its center and whoever touched it can be recorded.
    protected sealed record HolyPuddle(int Drop, Vector2 At, PartyRole By, float DroppedAt, float Shows, float Arms, float Fades, float Slack)
    {
        public const float Radius = 6f;
        public bool Covers(Vector2 point, float time) => time >= Arms - 0.05f && time <= Fades && Vector2.Distance(At, point) <= Radius + Slack;
        public bool Holds(Vector2 point) => Vector2.Distance(At, point) <= Radius;
    }

    // `drops`: the hits that left them. The other times count from each hit.
    protected IReadOnlyList<HolyPuddle> HolyPuddles(IEnumerable<PullHit> drops, float shows, float arms, float fades, float slack = 0.05f)
        => drops.Where(h => h.Aimed is not null).GroupBy(h => h.Aimed!.Value).SelectMany(own => own.Select((h, i) =>
        {
            var dropped = h.Time - FruHolyPuddles.SnapshotBeforeHit;
            return new HolyPuddle(i, At(own.Key, dropped), own.Key, dropped, h.Time + shows, h.Time + arms, h.Time + fades, slack);
        })).ToList();

    protected bool StayedIn(HolyPuddle puddle, PartyRole who, float until)
        => Enumerable.Range(0, 11).All(i => puddle.Holds(At(who, puddle.DroppedAt + (until - puddle.DroppedAt) * i / 10f)));

    protected static MapMark Shown(HolyPuddle puddle, uint color) => new(MarkKind.Circle, 0f, 0f, puddle.At, color) { Size = HolyPuddle.Radius, Filled = true };

    // `f`: a death to Bleeding, a while after the step that caused it.
    protected Finding? Bled(Failure f, IReadOnlyList<HolyPuddle> puddles, string from, Func<PartyRole, float, Fix> around, Func<PartyRole, float, Fix> drop)
    {
        var who = f.Victim;
        if (Pull.Statuses.LastOrDefault(s => s.Role == who && s.StatusId == StatusId.Bleeding && s.Stacks > 0 && s.Time <= f.Time) is not { } bled) return null;
        var stepped = bled.Time;
        if (puddles.FirstOrDefault(p => p.Covers(At(who, stepped), stepped)) is not { } puddle) return null;
        const string kills = "Standing in one makes you bleed, and that kills about a second later.";
        var by = WhoseFault(stepped, [who], p => puddles.Any(q => q.Covers(p(who), stepped)));
        if (by.Count > 0)
        {
            return Blame(stepped, by, StayedIn(puddle, who, stepped) ? $"{You(by)} stayed where {Your(puddle.By)} {Nth(puddle.Drop)} {from} hit, and its puddle came up there." : $"{You(by)} walked into {Your(puddle.By)} {Nth(puddle.Drop)} {from} puddle.",
                kills, by.Select(r => around(r, stepped)));
        }
        by = WhoseFault(puddle.DroppedAt, [puddle.By], p => Vector2.Distance(p(puddle.By), At(who, stepped)) <= HolyPuddle.Radius);
        return by.Count == 0 ? null : Blame(puddle.DroppedAt, by, $"{You(by)} dropped {Their(by)} {Nth(puddle.Drop)} {from} puddle {(by.Contains(who) ? $"in {Their(by)} own way" : $"where {You(who)} had to go")}.", kills, by.Select(r => drop(r, puddle.DroppedAt)));
    }

    // -- Chains --

    protected string LetTheChainShrink(IReadOnlyList<PartyRole> by, IEnumerable<(PartyRole A, PartyRole B)> chains, float time)
    {
        var (a, b) = chains.Where(c => by.Contains(c.A) || by.Contains(c.B)).MinBy(c => Apart(c.A, c.B, time));
        if (by.Contains(a) && by.Contains(b)) return $"{You(a, b)} let the chain between {Them(a, b)} get too short.";
        var (who, other) = by.Contains(a) ? (a, b) : (b, a);
        return $"{You(who)} let {Their(who)} chain with {You(other)} get too short.";
    }

    // -- Cones --

    // A cone at everyone, from the middle.
    protected Finding? ConesOverlap(Failure f, string what, Func<PartyRole, Fix> fix)
    {
        var living = Living(f.HitTime);
        IReadOnlyList<PartyRole> On(PartyRole victim, Func<PartyRole, Vector2> p) => living.Where(r => f.Hit.CoversFrom(p(r), p(victim))).ToList();
        var by = WhoseFault(f.HitTime, living, p => f.Victims.Any(v => On(v, p).Count > 1));
        if (by.Count == 0) return null;
        var other = On(f.Victim, r => At(r, f.HitTime)).Append(f.Victim).Except(by).Distinct().ToList();
        return Blame(f.HitTime, by, other.Count > 0 ? $"{You(by)} {Was(by)} in the same direction as {You(other)} for {what}." : by.Count > 1 ? $"{You(by)} {Was(by)} in the same direction as each other for {what}." : $"{You(by)} {Was(by)} {Ground(At(by[0], f.HitTime))} for {what}, and that wasn't {Their(by)} direction.",
            $"Two cones hit {You(f.Victims)}, and the second one kills.", by.Select(fix));
    }

    // -- Knockbacks and jumps --

    protected Finding? ThrownBySpiritTaker(Failure f, Func<PartyRole, Fix> fix)
    {
        if (Thrown(f, ActionId.SpiritTaker, KnockbackId.SpiritTaker, fromTarget: true) is not { } thrown || thrown.Push.Aimed is not { } target) return null;
        if (thrown.By.Count == 0 && f.Time - thrown.Push.Time > 1.2f) return null;
        var by = thrown.By.Count > 0 ? thrown.By : f.Victims;
        return Blame(thrown.Push.Time, by,
            by.Contains(target) ? $"{You(by)} {Was(by)} too close to {You(f.Victims.Except(by))} when Spirit Taker landed on {Them(by)}."
                : $"{You(by)} {Was(by)} too close to {You(target)} when Spirit Taker landed on {Them(target)}.",
            $"It throws everyone within {Yalms(thrown.Push.Radius)}, and {You(f.Victims)} hit the wall.",
            by.Select(fix));
    }

    // -- P4: Akh Morn and the Fragment of Fate --

    protected static readonly uint[] AkhMorn = [ActionId.AkhMornUsurperHit, ActionId.AkhMornOracleHit];
    private const int AkhMornNeeds = 4;

    // What tells everyone to go to their Akh Morn stacks: "When the stun ends".
    protected virtual string AkhMornSignal => "";

    protected static bool IsAkhMorn(Failure f) => f.Is(AkhMorn);

    protected IReadOnlyList<PartyRole> AkhMornGroup(PartyRole role, float time) => Everyone.Where(o => o != role && Vector2.Distance(SpotOf(o, time), SpotOf(role, time)) < 4f).ToList();

    protected string AkhMornResult(PartyRole role, float time)
    {
        var mine = Pull.HitsOf(AkhMorn).Where(h => MathF.Abs(h.Time - time) < 0.3f && h.Hits.Contains(role)).ToList();
        return mine.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack.",
            1 when mine[0].Hits.Count == 1 => $"{You(role)} took one alone.",
            1 => $"{You(role)} {Was(role)} in a stack of {mine[0].Hits.Count}.",
            _ => $"{You(role)} {Was(role)} in both stacks.",
        };
    }

    protected Finding? WrongAkhMorn(Failure f)
    {
        // Two stacks at once leave people weak to the hit after, so that one can kill them where they belong.
        var times = Pull.HitsOf(AkhMorn).Select(h => h.Time).Where(t => t < f.HitTime - 0.3f && f.HitTime - t < 2f).Distinct().Reverse();
        if (times.Prepend(f.HitTime).Select(t => WrongAkhMorn(f, t)).FirstOrDefault(found => found is not null) is { } wrong) return wrong;
        if (ChangedAkhMornStacks(f) is { } changed) return changed;
        return DeadBy(f.HitTime) is { Count: > 0 } dead ? Follows(dead, Pull.HitsOf(AkhMorn).Any(h => h.Time < f.HitTime - 0.3f && f.HitTime - h.Time < 10f)
            ? "That left too few people for the next Akh Morn." : $"That left too few people for Akh Morn. {AkhMornRule}") : null;
    }

    private static readonly string AkhMornRule = $"Akh Morn needs {AkhMornNeeds} people in a stack, or one tank alone.";

    // Each hit leaves whoever takes it weak to the other tank's.
    private Finding? ChangedAkhMornStacks(Failure f)
    {
        var before = Pull.HitsOf(AkhMorn).Where(h => h.Time < f.HitTime - 0.3f && f.HitTime - h.Time < 4f && h.Aimed is not null).ToList();
        var living = Living(f.HitTime);
        var by = WhoseFault(f.HitTime, living, p => f.Victims.Any(v => living.Any(t => t.IsTank() && Vector2.Distance(p(v), p(t)) <= f.Hit.Radius
            && before.Any(b => b.Aimed != t && b.Hits.Contains(v)))));
        return by.Count == 0 ? null : Blame(f.HitTime, by, $"{You(by)} changed stacks in the middle of Akh Morn.",
            $"It hits four times, and each hit leaves you weak to the other stack's. It killed {You(f.Victims)}.", by.Select(r => AkhMornFix(r, f.HitTime)));
    }

    private Finding? WrongAkhMorn(Failure f, float time)
    {
        var stacks = Pull.HitsOf(AkhMorn).Where(h => MathF.Abs(h.Time - time) < 0.3f && h.Aimed is not null).ToList();
        var living = Living(time);
        IReadOnlyList<PartyRole> Inside(PullHit stack, Func<PartyRole, Vector2> p, float edge) => living.Where(r => Vector2.Distance(p(r), p(stack.Aimed!.Value)) <= stack.Radius + edge).ToList();
        var by = WhoseFault(time, living, p =>
        {
            var reached = stacks.Select(s => Inside(s, p, Edge)).ToList();
            return stacks.Any(s => Inside(s, p, -Edge).Count < AkhMornNeeds && Inside(s, p, Edge).Any(r => !r.IsTank())) || reached.Count == 2 && reached[0].Intersect(reached[1]).Any();
        });
        if (by.Count == 0) return null;
        var hits = stacks.Count(s => s.Hits.Contains(by[0]));
        var with = stacks.FirstOrDefault(s => s.Hits.Contains(by[0]))?.Aimed;
        return Blame(time, by,
            hits == 0 ? $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} stack for Akh Morn."
                : hits > 1 ? $"{You(by)} stood in both Akh Morn stacks."
                : with is { } tank && !by.Contains(tank) ? $"{You(by)} stood with {You(tank)} for Akh Morn."
                : $"{You(by)} took Akh Morn to the wrong place.",
            $"{(hits > 1 ? "Each one leaves you weak to the other." : AkhMornRule)} It killed {You(f.Victims)}.",
            by.Select(r => AkhMornFix(r, time)));
    }

    protected Fix AkhMornFix(PartyRole role, float time)
    {
        var group = AkhMornGroup(role, time);
        var place = Ground(SpotOf(role, time));
        return Do(role, time, group.Count switch
        {
            0 => $"{AkhMornSignal}, go {place}, and take one Akh Morn stack alone. The other seven share the other one. Stay there for all four hits.",
            > 3 => $"{AkhMornSignal}, go stack {place} with everyone except {You(Everyone.Except(group).Where(r => r != role))}, who takes the other Akh Morn stack alone. Stay there for all four hits.",
            _ => $"{AkhMornSignal}, stack {place} with {You(group)}. The other four stack straight across from you. Stay there for all four hits.",
        }, "There's one stack on each tank, and it hits four times. A tank lives through theirs alone, and anyone else needs four people in it.");
    }

    // The hit that broke the Fragment of Fate, for the failure the scenario reports without a death.
    protected PullHit? HitOnTheFragment(Failure f)
        => f.Deaths.Count > 0 ? null : Pull.Hits.LastOrDefault(h => h.Time <= f.Time + 0.05f && f.Time - h.Time < 0.5f && FragmentIn(h) is not null
            && Natives.Data.ActionName(h.ActionId) is { Length: > 0 } name && f.Cause.StartsWith(name));

    protected static PullNpc? FragmentIn(PullHit hit) => hit.NpcHits.FirstOrDefault(n => n.BaseId == BNpcBaseId.FragmentOfFate);

    protected const string FragmentIsNorth = "The Fragment of Fate is the crystal in the north, between the waymark and the wall.";

    protected Finding? OntoTheFragment(PullHit hit, string what, Func<PartyRole, Fix> fix)
    {
        if (hit.Aimed is not { } holder || FragmentIn(hit) is not { } fragment) return null;
        var by = WhoseFault(hit.Time, [holder], p => hit.CoversFrom(p(holder), fragment));
        if (by.Count == 0) return null;
        // A hit also reaches as far as the Fragment is wide.
        var apart = Vector2.Distance(At(holder, hit.Time), Fragment);
        return Blame(hit.Time, by, $"{Your(by)} {what} hit the Fragment of Fate.",
            $"It reaches {Yalms(hit.Radius)}, and {You(by)} {Was(by)} {(apart > hit.Radius - 0.05f ? "only just too close to" : $"{Yalms(apart)} from")} the Fragment. If the Fragment breaks, it's a wipe.", by.Select(fix));
    }
}

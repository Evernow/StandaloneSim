using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Ucob.P2Nael;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P4Adds;

public sealed class UcobP4Review(Pull pull, UcobP4State state, P4Plan plan) : UcobReview(pull, plan.Region, -state.Origin)
{
    private const float PoolReach = 6f;


    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Twintania, Nael, Plummet, TwisterName, LiquidHellName, OrbName, HatchName, GenerateName, HypersensitivityName, DeathSentenceName, SlashingName,
        Name("neurolink", "One of the three circles Twintania left on the floor in the first phase. Inside one you survive an orb.", "Neurolink"),
        Name("Bahamut's Claw", "Five quick hits on the tank who has Nael. It has no cast bar, and it comes together with Plummet."),
        Name("Ravensbeak", "Nael's big tank buster. It leaves Piercing Resistance Down."),
        Name("Piercing Resistance Down", "The debuff from Ravensbeak. While you have it, Nael's swings, Bahamut's Claw and her next Ravensbeak kill you."),
        Name("Lunar Dynamo", "“Moon” in her quote. It hits everything except a circle of 6 yalms around her. It reaches 22 yalms."),
        Name("Iron Chariot", "“Iron” in her quote. A circle around her, a bit over 8 yalms."),
        Name("Thermionic Beam", "“Fire” or “burning” in her quote. A stack on one player, 4 yalms around them. It needs six people."),
        Name("Raven Dive", "“Descend” or “descent” in her quote. She jumps to one player, never the tank who has her, and hits everyone within 3 yalms of them."),
        Name("Megaflare", "One big hit on everyone. There's nothing to dodge."),
    ];

    private static int Loop(float phaseTime) => phaseTime < P4Timeline.Plummets[1] - 3f ? 0 : 1;
    private PartyRole Baiter(int loop) => Everyone.MaxBy(r => Vector2.Distance(SpotOf(r, On(P4Timeline.LiquidHells[loop])), TwintaniaAt(On(P4Timeline.LiquidHells[loop]))));
    private Vector2 TwintaniaAt(float pullTime) => Pull.HitsOf(ActionId.TwintaniaAutoAttack, ActionId.Plummet, ActionId.LiquidHell, ActionId.DeathSentence).Where(h => h.Time < pullTime + 3f).OrderBy(h => MathF.Abs(h.Time - pullTime)).Select(h => h.Caster).FirstOrDefault(new Vector2(0f, -9f));
    private string LinkOf(PartyRole role, float at) => $"the neurolink on {Mark(plan.Links.MinBy(l => Vector2.Distance(l, SpotOf(role, at))))}";
    private bool IsFar(PartyRole role, float at) => plan.Links.OrderByDescending(l => Vector2.Distance(l, TwintaniaAt(at))).First() is var far && Vector2.Distance(far, SpotOf(role, at)) < 3.5f;

    protected override void Describe()
    {
        var steps = new List<(float At, string Name, string What, Func<PartyRole, string> Result)>();
        void S(string name, float at, string what, Func<PartyRole, string>? result = null)
        {
            if (state.Plays(at)) steps.Add((at, name, what, result ?? (r => $"{You(r)} {Was(r)} {Ground(At(r, On(at)))}.")));
        }

        for (var i = 0; i < 2; i++)
        {
            var (loop, orbs) = (i, state.Hatches(i));
            if (state.Plays(P4Timeline.Generates[i])) Fact($"{(i == 0 ? "First" : "Second")} orbs", r => orbs.Contains(r) ? $"on {You(orbs)}" : $"on {You(orbs)}, not on {You(r)}");
            if (state.Plays(P4Timeline.Quotes[i])) Fact($"{(i == 0 ? "First" : "Second")} quote", InWords(state.Quotes[i]));
            S("Plummet", P4Timeline.Plummets[i], "Small hits on both tanks at once, without a cast bar.");
            S("Liquid Hell", P4Timeline.LiquidHells[i], "Five pools on whoever is farthest from Twintania as the first one drops.");
            S("Generate", P4Timeline.Generates[i], "Three orbs, one for each neurolink.", r => orbs.Contains(r) ? $"{You(r)} had to take one." : $"{You(r)} had none.");
            S("Twister", P4Timeline.Twisters[i * 2] + P4Timeline.TwisterLocksAfterCast, "Twisters come up where four of the eight stand as the bar fills.");
            for (var m = 0; m < 3; m++) S(MoveName(state.Quotes[i].Moves[m]), P4Timeline.MoveAt(state.Quotes[i], i, m), $"The {Nth(m)} move of her quote.");
            S("Twister after the quote", P4Timeline.Twisters[i * 2 + 1] + P4Timeline.TwisterLocksAfterCast, "Twisters come up where four of the eight stand as the bar fills.");
            S("Megaflare", P4Timeline.Megaflares[i] + 3.97f, "One big hit on everyone.");
            S("Death Sentence and Ravensbeak", P4Timeline.DeathSentences[i] + P4Timeline.BusterLandsAfterCast, "A tank buster from each of them, and then the tanks trade.", r => r.IsTank() ? $"{You(r)} had {(state.TwintaniaHolder(P4Timeline.DeathSentences[loop]) == r ? "Twintania" : "Nael")}." : $"{You(r)} {Was(r)} {Ground(At(r, On(P4Timeline.DeathSentences[loop] + P4Timeline.BusterLandsAfterCast)))}.");
            foreach (var orb in orbs) Tag(On(P4Timeline.Generates[i]), On(P4Timeline.Generates[i]) + 9f, orb, Yellow, "orb");
        }
        foreach (var step in steps.OrderBy(s => s.At)) Step(step.Name, On(step.At), step.What, step.Result);
        foreach (var link in plan.Links) Circle(0f, float.MaxValue, link, 2f, Blue, "neurolink");
        foreach (var drop in Pull.HitsOf(ActionId.LiquidHell)) Circle(drop.Time, drop.Time + 11.8f, drop.Centre, PoolReach, Fire);
        foreach (var (name, swings) in new[] { ("Twintania", new[] { ActionId.TwintaniaAutoAttack, ActionId.Plummet, ActionId.DeathSentence }), ("Nael", [ActionId.NaelAutoAttack, ActionId.BahamutsClaw, ActionId.Ravensbeak, ActionId.LunarDynamo, ActionId.IronChariot]) })
        {
            var seen = Pull.HitsOf(swings).ToList();
            for (var i = 0; i < seen.Count; i++) Boss(i == 0 ? 0f : seen[i].Time, i + 1 < seen.Count ? seen[i + 1].Time : float.MaxValue, seen[i].Caster, name);
        }
    }

    private static string MoveName(NaelMove move) => move switch { NaelMove.LunarDynamo => "In", NaelMove.IronChariot => "Out", NaelMove.ThermionicBeam => "Stack", _ => "Spread" };
    private static string InWords(NaelMove move) => move switch
    {
        NaelMove.LunarDynamo => "in (“moon”)",
        NaelMove.IronChariot => "out (“iron”)",
        NaelMove.ThermionicBeam => "stack (“fire” or “burning”)",
        _ => "spread (“descend” or “descent”)",
    };
    private static string InWords(P4Quote quote) => $"{InWords(quote.First)}, then {InWords(quote.Second)}, then {InWords(quote.Third)}";

    // -- What went wrong --

    private const string TwintaniasPlace = "Then stand where the other tank stood, on the outside of the two of them, so she looks away from the party.";

    private Trade DeathSentences => new("Twintania", ActionId.TwintaniaAutoAttack, ActionId.DeathSentence, "Death Sentence", "Slashing Resistance Down", StatusId.SlashingResistanceDown, TwintaniasPlace);

    protected override Finding? ExplainPhase(Failure f)
    {
        var at = InPhase(f.HitTime);
        var loop = Loop(at);
        if (f.Is(ActionId.Plummet)) return InFront(f, "Here the two of them stay with their backs to the middle, so stand on the outside.", r => $"Your place is on the middle's side of her, {Ground(SpotOf(r, f.HitTime))}. Every time you go back to it, take the way around her back.", state.TwintaniaHolder(at), DeathSentences);
        if (f.Is(ActionId.TwisterBurst))
        {
            var cast = Math.Max(0, Array.FindLastIndex(P4Timeline.Twisters, t => t < at));
            return Twisted(f, On(P4Timeline.Twisters[cast]) + P4Timeline.TwisterLocksAfterCast, "Your signal is the Twister bar, just before it's full.",
                r => cast % 2 == 0 && state.Hatches(loop).Contains(r) ? IsFar(r, On(P4Timeline.Twisters[cast]) + 4f) ? $"You had an orb for the far neurolink, so wait about 5 yalms beside it, step in right before the bar is full, and stay until the orb has hit you." : "You had an orb for one of the near neurolinks. Leave it as soon as the orb has hit you, and be running when the bar finishes."
                    : $"{(cast % 2 == 0 ? "Before that, everyone without an orb goes to their own place with a lot of room around it" : "After her quote everyone runs out to their own place again")}. Walk about 5 yalms from there as the bar finishes.",
                "Twister takes the spots of four players right when its bar is full, and you can't know whose. You only see the twisters a moment later. So all eight are on the move when the bar fills, each with nobody close by. Touching one also throws everyone around you.");
        }
        if (f.Is(ActionId.LiquidHell)) return InThePools(f, loop);
        if (f.Is(ActionId.Hatch, ActionId.DeepHatch)) return WentOff(f, state.Hatches(loop), r => LinkOf(r, f.HitTime), r => OrbMove(r, loop, f.HitTime), r => OutOfTheOrb(r, loop, f.HitTime));
        if (f.Is(ActionId.LunarDynamo, ActionId.IronChariot)) return MoonOrIron(f);
        if (f.Is(ActionId.ThermionicBeam)) return SharedHit(f, 6, "the Thermionic Beam", r => QuoteMove(r, f.HitTime));
        if (f.Is(ActionId.RavenDive)) return Splashed(f, "Raven Dive", r => QuoteMove(r, f.HitTime));
        return Traded(f, DeathSentences)
            ?? Traded(f, new Trade("Nael", ActionId.NaelAutoAttack, ActionId.Ravensbeak, "Ravensbeak", "Piercing Resistance Down", StatusId.PiercingResistanceDown, "Both of you Provoke at once, each the one the other tank had.", ActionId.BahamutsClaw));
    }

    private Finding? InThePools(Failure f, int loop)
    {
        var (baiter, starts) = (Baiter(loop), On(P4Timeline.LiquidHells[loop]));
        if (Burned(f))
        {
            var own = f.Victims.Contains(baiter);
            return Blame(f.Time, f.Victims, own ? $"{You(f.Victims)} {(Vector2.Distance(At(baiter, f.Time - 1f), At(baiter, f.Time)) > 2f ? "walked back into" : "stood too long in")} one of {Their(f.Victims)} own Liquid Hell pools." : $"{You(f.Victims)} walked into a Liquid Hell pool.",
                "A pool is there for a moment before it burns, and then it kills.", f.Victims.Select(v => v == baiter ? PoolWalk(v, loop) : StayIn(v, loop, baiter)));
        }
        if (f.Hit.Aimed is not { } had) return null;
        if (had != baiter)
        {
            if (!Alive(baiter, starts)) return Follows([baiter], $"So Liquid Hell went to {You(had)}, and a pool dropped on {You(f.Victims)}.");
            var who = Off(baiter, starts) > OnSpot ? baiter : had;
            return Blame(starts, [who], who == baiter ? $"{You(baiter)} {Verb(baiter, "weren't", "wasn't")} out at the edge when Liquid Hell began." : $"{You(had)} {Was(had)} farther from Twintania than {You(baiter)} when Liquid Hell began.",
                $"It follows whoever is farthest from her at that moment. That was {You(had)}, and a pool dropped on {You(f.Victims)}.", who == baiter ? PoolWalk(baiter, loop) : StayIn(had, loop, baiter));
        }
        var close = WhoseFault(f.HitTime, f.Victims.Append(had), p => f.Victims.Any(v => Vector2.Distance(p(v), p(had)) <= f.Hit.Radius + Edge));
        return close.Count == 0 ? null : Blame(f.HitTime, close, close.Contains(had) ? $"{You(had)} brought Liquid Hell to {You(f.Victims)}." : $"{You(close)} {Was(close)} too close to {You(had)} for Liquid Hell.",
            "Each drop kills everyone but the one it follows, 6 yalms around them.", close.Select(c => c == had ? PoolWalk(c, loop) : StayIn(c, loop, had)));
    }

    private (int Loop, int Move) MoveAt(float pullTime)
        => (from loop in Enumerable.Range(0, 2) from move in Enumerable.Range(0, 3) select (loop, move)).MinBy(m => MathF.Abs(P4Timeline.MoveAt(state.Quotes[m.loop], m.loop, m.move) - InPhase(pullTime)));

    private Finding? MoonOrIron(Failure f)
    {
        var moon = f.Is(ActionId.LunarDynamo);
        var name = moon ? "Lunar Dynamo" : "Iron Chariot";
        return Stood(f, by => Paced(by, f.HitTime, moon ? $"{You(by)} left before {name} had hit." : $"{You(by)} {Was(by)} too close to Nael for {name}.", $"{You(by)} {Was(by)} still on {Their(by)} way {(moon ? "in" : "out")} when {name} hit.",
            $"{You(by)} {Was(by)} too {(moon ? "far from" : "close to")} Nael for {name}.", $"{You(by)} {Was(by)} too {(moon ? "far from" : "close to")} Nael for {name}."),
            r => QuoteMove(r, f.HitTime), moon ? "Only the circle of 6 yalms right around her is safe from it." : "It hits everything within a bit more than 8 yalms of her, tanks too.");
    }

    // -- What to do instead --

    private Fix PoolWalk(PartyRole role, int loop)
    {
        var from = On(P4Timeline.LiquidHells[loop]);
        var spots = Enumerable.Range(0, P4Timeline.LiquidHellDrops).Select(i => SpotOf(role, from + i * P4Timeline.LiquidHellInterval)).ToList();
        return Do(role, from, $"Liquid Hell was yours, so go out toward the edge alone before it starts: {Ground(spots[0])}. From the first drop on, keep going {ByRegion("clockwise", "counterclockwise", "clockwise")} along the edge, a few steps for every drop. When the fifth one has dropped, go straight on from where you are, {Ground(spots[^1])}. Never turn in toward the middle before that.",
            $"{Seats(role)} takes the pools here. Liquid Hell has no cast bar, so you have to know when it comes: {(loop == 0 ? "the first time, soon after the tanks have both of them in place" : "the second time, right after Plummet and Bahamut's Claw")}. It follows whoever is farthest from Twintania when it starts, and a pool in the wrong place covers a neurolink you need next.")
            with { Pictures = [WholeFloor("The way along the edge", "One drop after the other, and you're never in the same place for two.", spots[0], spots.Zip(spots.Skip(1)).Where(s => Vector2.Distance(s.First, s.Second) > 1f).SelectMany(s => StepFrom(s.First, s.Second)))] };
    }

    private Fix StayIn(PartyRole role, int loop, PartyRole baiter)
    {
        var from = On(P4Timeline.LiquidHells[loop]);
        return Do(role, from, $"{You(baiter)} had the pools, at the edge {TrueDir(SpotOf(baiter, from))}. Stay with Twintania and Nael until they've dropped, {Ground(SpotOf(role, from))}, and keep away from that stretch of the edge.", "Liquid Hell goes to whoever is farthest from Twintania when it starts. So one player goes out alone, and everyone else stays closer to her than they are.");
    }

    private Fix OrbMove(PartyRole role, int loop, float at)
    {
        var order = ByRegion("M1 takes the one on waymark 1, M2 the one on waymark 3, R1 the one on waymark 2, and R2 the one of whoever has no marker.", "M1 takes the one on waymark 1, R2 the one on waymark 2 and R1 the one on waymark 3, every time.", "M1 takes the one on waymark A, M2 the one on waymark B, R1 the one on waymark C, and R2 the one of whoever has no marker.");
        var why = $"Three DPS get an orb, and there are three neurolinks, one for each. {order} An orb that goes off on somebody outside of one kills the whole party, and a second one in the same neurolink does too.";
        return IsFar(role, at)
            ? Do(role, at, $"The Generate marker was yours, and yours is {LinkOf(role, at)}, the far one. Twister comes first there, so wait about 5 yalms beside it. Right before the Twister bar is full, step in, and stay until the orb has hit you.", why)
            : Do(role, at, $"The Generate marker was yours, so go straight to {LinkOf(role, at)}. Stay in it until the orb has hit you, and only then run for Twister. You don't have to get far, you just have to be running when that bar is full.", why);
    }

    private Fix OutOfTheOrb(PartyRole role, int loop, float at)
        => Do(role, at, $"The orbs were for {You(state.Hatches(loop))}. Keep out of the straight lines from Twintania to the three neurolinks, and 8 yalms from each of them until its orb has gone off. Your place was {Ground(SpotOf(role, at))}.",
            "The orbs start at Twintania and each flies to its marked player, one in every neurolink. They go off on the first person they touch, and they hit everyone within 8 yalms.");

    private Fix QuoteMove(PartyRole role, float pullTime)
    {
        var (loop, hit) = MoveAt(pullTime);
        var quote = state.Quotes[loop];
        string Part(int move) => quote.Moves[move] switch
        {
            NaelMove.LunarDynamo => IsJp && role == PartyRole.PhysRangedDps ? "stand far in the south, behind waymark 3, where it doesn't reach" : "go right under her, to the middle of the ring on the floor around her",
            NaelMove.IronChariot => "go to the middle of the arena",
            NaelMove.ThermionicBeam => $"stack {Ground(Vector2.Distance(SpotOf(role, On(P4Timeline.MoveAt(quote, loop, move))), Vector2.Zero) < 2.5f ? Vector2.Zero : SpotOf(role, On(P4Timeline.MoveAt(quote, loop, move))))}",
            _ => "go to your own place",
        };
        return Do(role, pullTime, $"The quote was {InWords(quote)}. So first {Part(0)}. When that has hit, {Part(1)}. And when the second one has hit, {Part(2)}. This time you died on the {Nth(hit)} one.",
            "These quotes have three moves, in the order of the words, and none of them has a cast bar. “Moon” is in, “iron” is out, “fire” and “burning” are a stack, “descend” and “descent” are a spread. Work out all three before you go. In and out are for the tanks too. One of the two quotes in this phase starts with in and the other one with out.");
    }
}

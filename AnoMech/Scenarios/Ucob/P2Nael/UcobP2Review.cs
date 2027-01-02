using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P2Nael;

public sealed class UcobP2Review(Pull pull, UcobP2State state, P2Plan plan) : UcobReview(pull, plan.Region, -state.Origin)
{
    private const float PoolReach = 5f;
    private static readonly uint[] Lines = [ActionId.CauterizeFire, ActionId.CauterizeIce, ActionId.CauterizeThunder, ActionId.CauterizeTail, ActionId.CauterizeFang];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Nael, Twintania,
        Name("Heavensfall", "The hit in the middle that starts the phase. It throws everyone 11 yalms straight away from the middle and kills whoever is within 4 yalms of it."),
        Name("slices", "Thermionic Burst. Eight slices from the middle to the edge, with eight narrow gaps between them. The floor shows them before they go off.", "slice", "Thermionic Burst"),
        Name("Meteor Stream", "A hit on one player, 4 yalms around them. That player survives it. Anyone else in it dies."),
        Name("Dalamud Dive", "Nael drops onto the tank who has her, 5 yalms around. Only tanks survive it."),
        Name("Bahamut's Claw", "Five quick hits on the tank who has Nael. It has no cast bar."),
        Name("Bahamut's Favor", "Nael's cast that brings the five dragons. They stay outside the arena until they dive."),
        Name("Lunar Dynamo", "“Moon” in her quote. It hits everything except a circle of 6 yalms around her. It reaches 22 yalms."),
        Name("Iron Chariot", "“Iron” in her quote. A circle around her, a bit over 8 yalms."),
        Name("Thermionic Beam", "“Fire”, “blazing” or “scorch” in her quote. A stack on one player, 4 yalms around them. It needs six people."),
        Name("Raven Dive", "“Descend” in her quote. She jumps to one player, never the tank who has her, and hits everyone within 3 yalms of them."),
        Name("Chain Lightning", "It puts Thunderstruck on two players. It has no cast bar."),
        Name("Thunderstruck", "A short debuff. When it runs out, lightning hits everyone within 5 yalms of you. You survive it yourself."),
        Name("Doom", "A debuff that kills you when it runs out, unless the white circle has taken it off."),
        Name("Wings of Salvation", "A circle that appears on the floor where one player stands, 4 yalms around. It kills everyone who is in it when it goes off."),
        Name("white circle", "The small circle that Wings of Salvation leaves on the floor. It takes Doom off one player, once."),
        Name("Fireball", "The fire tether. A moment later a fireball hits that player and everyone within 4 yalms.", "fire tether"),
        Name("Iceball", "Ice that hits one player after the other, everyone in turn. You can't see it coming or dodge it."),
        Name("Firescorched", "The debuff a fireball leaves. Another fireball while you have it kills you. Ice takes it off."),
        Name("Icebitten", "The debuff an ice hit leaves. Another ice hit while you have it kills you. A fireball takes it off."),
        Name("Cauterize", "A dragon flies in a straight line, 20 yalms wide, across the whole arena. The marked player survives it. Anyone else in the line dies."),
        Name("Hypernova", "A hit on the marked player that leaves a pool, 5 yalms around. The pool starts to burn a moment later."),
        Name("Ravensbeak", "Nael's big tank buster. It leaves Piercing Resistance Down."),
        Name("Piercing Resistance Down", "The debuff from Ravensbeak. Anything from Nael kills you while you have it."),
    ];

    private PartyRole HolderAt(float pullTime) => state.HolderAt(InPhase(pullTime));
    private IReadOnlyList<PartyRole> Marks => state.Marks(state.HolderAt(P2Timeline.DivebombQuote));
    private static string MarkOrder(int wave) => $"{Nth(wave)} marker";

    // -- The pull --

    protected override void Describe()
    {
        void S(string name, float at, string what, Func<PartyRole, string> result)
        {
            if (state.Plays(at)) Step(name, On(at), what, result);
        }

        string At2(PartyRole r, float at) => $"{You(r)} {Was(r)} {Ground(At(r, On(at)))}.";
        if (state.Plays(P2Timeline.DivebombMarks[0]))
        {
            Fact("Dragons", $"clockwise from north: {Join(state.Dragons.Select(d => TrueDir(d.Spot)).ToList())}");
            Fact("Markers", $"{You(Marks[0])}, then {You(Marks[1])}, then {You(Marks[2])}");
        }
        foreach (var (quote, yell) in state.Yells().Where(y => state.Plays(y.Yell))) Fact("Quote", $"{InWords(quote.First)}, then {InWords(quote.Second)}");

        S("Heavensfall", P2Timeline.Heavensfall, "It throws everyone away from the middle.", r => At2(r, P2Timeline.Heavensfall));
        for (var i = 0; i < 2; i++)
        {
            var hits = P2Timeline.ThermionicBursts[i] + P2Timeline.BurstLandsAfterCast;
            S($"{(i == 0 ? "First" : "Second")} slices", hits, "Eight slices, and a hit on four players who each need room.", r => At2(r, hits));
        }
        S("Dalamud Dive", P2Timeline.DalamudDive, "Nael drops onto her tank, and only tanks survive it.", r => At2(r, P2Timeline.DalamudDive));
        foreach (var at in P2Timeline.ChainLightnings.Select((chain, i) => (Hits: chain + P2Timeline.SplashAfterChain, Who: state.Thunderstruck(i))))
        {
            S("Lightning", at.Hits, "Thunderstruck runs out on two players.", r => $"{You(r)} {(at.Who.Contains(r) ? "had" : "didn't have")} it, {Ground(At(r, On(at.Hits)))}.");
            foreach (var who in at.Who) Tag(On(at.Hits - P2Timeline.ThunderstruckSeconds), On(at.Hits), who, Purple, "lightning");
        }
        for (var i = 0; i < P2Timeline.Fireballs.Length; i++)
        {
            var (at, target) = (P2Timeline.Fireballs[i], state.FireTarget(i));
            S($"Fire {i + 1}", at, i == UcobP2State.AloneFire ? "The one fireball its player takes alone." : "A fireball everyone without Firescorched takes together.", r => Around(On(at), ActionId.NaelFireball).FirstOrDefault()?.Hits.Contains(r) == true ? $"The fire hit {You(r)}." : $"The fire didn't hit {You(r)}.");
            Tag(On(at - P2Timeline.TetherBeforeFireball), On(at), target, Orange, "fire");
        }
        for (var d = 0; d < P2Timeline.Deathstorms.Length; d++)
        {
            var doomed = state.Doomed(d).ToList();
            for (var w = 0; w < P2Timeline.Wings[d].Length; w++)
            {
                var (lands, turn) = (P2Timeline.Wings[d][w] + P2Timeline.WingsLandsAfterCast, w);
                S($"Wings {w + 1}", lands, "It kills everyone in it and leaves a white circle that takes one Doom off.", r => turn < doomed.Count && doomed[turn] == r ? $"This circle was for {You(r)}, who {Was(r)} {Ground(At(r, On(lands)))}." : At2(r, lands));
            }
            for (var i = 0; i < doomed.Count; i++) Tag(On(P2Timeline.Deathstorms[d] + P2Timeline.DoomAfterDeathstorm), On(P2Timeline.Deathstorms[d] + P2Timeline.DoomAfterDeathstorm + P2Timeline.DoomSeconds[d][i]), doomed[i], White, $"Doom {i + 1}");
        }
        foreach (var move in state.Moves) S(MoveName(move.Move), move.At, $"Her quote said {InWords(move.Move)}.", r => At2(r, move.At));
        foreach (var beak in P2Timeline.Ravensbeaks) S("Ravensbeak", beak + P2Timeline.RavensbeakLandsAfterCast, "A tank buster on whoever has her. The other tank takes her right after it.", r => r.IsTank() ? $"{You(r)} {(state.HolderAt(beak) == r ? "had her" : "took her after it")}." : At2(r, beak + P2Timeline.RavensbeakLandsAfterCast));
        for (var wave = 0; wave < 3; wave++)
        {
            var (locks, mark, which) = (P2Timeline.Cauterizes[wave], Marks[wave], wave);
            S($"Cauterize {wave + 1}", locks, $"{(wave == 1 ? "One dragon aims" : "Two dragons aim")} at the {MarkOrder(wave)}, and from here on the line stays.", r => $"{You(r)} {(r == mark ? "had it" : "didn't have it")}, {Ground(At(r, On(locks)))}.");
            Tag(On(P2Timeline.DivebombMarks[which]), On(locks), mark, Green, $"{which + 1}");
        }

        foreach (var hit in Pull.Hits)
        {
            if (hit.ActionId == ActionId.Hypernova) Circle(hit.Time, hit.Time + P2Timeline.HypernovaPuddleLasts, hit.Centre, PoolReach, Purple);
            if (hit.ActionId == ActionId.WingsOfSalvation) Circle(hit.Time + P2Timeline.CleanseAfterLanding, hit.Time + P2Timeline.CleanseAfterLanding + P2Timeline.CleanseLasts, hit.Centre, UcobP2NaelScenario.CleanseReach, White, "white circle");
        }
        var seen = Pull.HitsOf(ActionId.NaelAutoAttack, ActionId.LunarDynamo, ActionId.IronChariot, ActionId.Ravensbeak, ActionId.BahamutsClaw, ActionId.DalamudDive).ToList();
        for (var i = 0; i < seen.Count; i++) Boss(i == 0 ? MathF.Max(0f, On(P2Timeline.NaelPlaced)) : seen[i].Time, i + 1 < seen.Count ? seen[i + 1].Time : float.MaxValue, seen[i].Caster, "Nael");
        foreach (var dragon in state.Dragons) Text(MathF.Max(0f, On(P2Timeline.DragonsArrive)), On(P2Timeline.Cauterizes[2] + 2f), dragon.Spot * 0.88f, Green, "dragon");
    }

    private static string MoveName(NaelMove move) => move switch
    {
        NaelMove.LunarDynamo => "In",
        NaelMove.IronChariot => "Out",
        NaelMove.ThermionicBeam => "Stack",
        NaelMove.RavenDive => "Spread",
        NaelMove.MeteorStream => "Stars",
        _ => "Dive",
    };

    private static string InWords(NaelMove move) => move switch
    {
        NaelMove.LunarDynamo => "in (“moon”)",
        NaelMove.IronChariot => "out (“iron”)",
        NaelMove.ThermionicBeam => "stack (“fire”, “blazing” or “scorch”)",
        NaelMove.RavenDive => "spread (“descend”)",
        NaelMove.MeteorStream => "spread (the rain of stars)",
        _ => "away from her tank (“red moon”)",
    };

    // -- What went wrong --

    private Trade Beaks => new("Nael", ActionId.NaelAutoAttack, ActionId.Ravensbeak, "Ravensbeak", "Piercing Resistance Down", StatusId.PiercingResistanceDown,
        "Keep her where she is, with her back to the party.", ActionId.BahamutsClaw);

    protected override Finding? ExplainPhase(Failure f)
    {
        if (f.Is(0)) return ThrownTooFar(f);
        if (f.Is(ActionId.Heavensfall)) return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} too close to the middle for Heavensfall.", "The closer you are to the middle, the harder it hits, and within about 4 yalms it kills.", f.Victims.Select(ThrowSpot));
        if (f.Is(ActionId.ThermionicBurst)) return InASlice(f);
        if (plan.LimitBreakForLastWave && f.Is(ActionId.DalamudDive, ActionId.MeteorStream, ActionId.ThermionicBeam) && Divebombs(f.HitTime) && InPhase(f.HitTime) > P2Timeline.LimitBreakLands && !LimitBreakUp(f.HitTime))
            return NoLimitBreak(f, "her quote", "Everyone stays together for it here, and without the limit break that kills.");
        if (f.Is(ActionId.MeteorStream)) return InPhase(f.HitTime) < 0f ? Splashed(f, "Meteor Stream", r => Gap(r, InPhase(f.HitTime) > -6.5f ? 1 : 0)) : Splashed(f, "Meteor Stream", DragonPart);
        if (f.Is(ActionId.DalamudDive)) return Dived(f);
        if (f.Is(ActionId.LunarDynamo, ActionId.IronChariot)) return MoonOrIron(f);
        if (f.Is(ActionId.ThermionicBeam)) return Beam(f, r => Divebombs(f.HitTime) ? DragonPart(r) : QuoteMove(r, f.HitTime, ""));
        if (f.Is(ActionId.RavenDive)) return Splashed(f, "Raven Dive", r => QuoteMove(r, f.HitTime, "Your place for a spread is assigned. "));
        if (f.Is(ActionId.ChainLightningSplash)) return Splashed(f, "the lightning", r => r == f.Hit.Aimed ? Ear(r, f.HitTime) : AwayFromTheEars(r, f.HitTime, f.Hit.Aimed!.Value));
        if (f.Is(ActionId.NaelFireball)) return Burnt(f);
        if (f.Is(ActionId.Iceball)) return Frozen(f);
        if (f.Is(ActionId.Deathstorm)) return Doomed(f);
        if (f.Is(ActionId.WingsOfSalvation)) return InTheWings(f);
        if (f.Is(ActionId.Hypernova)) return InThePool(f);
        if (f.Is(Lines)) return InTheLine(f);
        return Traded(f, Beaks);
    }

    private bool Divebombs(float pullTime) => InPhase(pullTime) is > P2Timeline.DivebombQuote and < P2Timeline.AttacksResumeAfterDive;

    private Finding? ThrownTooFar(Failure f)
    {
        if (Pull.HitsOf(ActionId.Heavensfall).LastOrDefault(h => h.Time < f.Time && f.Time - h.Time < 2.5f) is not { } push) return null;
        return Blame(push.Time, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} too far from the middle when Heavensfall threw everyone.", "It throws you 11 yalms straight away from the middle, and touching the edge of the arena kills.", f.Victims.Select(ThrowSpot));
    }

    private Finding? InASlice(Failure f)
    {
        var second = InPhase(f.HitTime) > P2Timeline.ThermionicBursts[0] + P2Timeline.BurstLandsAfterCast + 1f;
        return Stood(f, by => second
                ? Paced(by, f.HitTime, $"{You(by)} left {Their(by)} second gap too early.", $"{You(by)} {Was(by)} still on {Their(by)} way to the next gap when the second slices went off.", $"{You(by)} {Was(by)} in one of the second slices.", $"{You(by)} {Was(by)} in one of the second slices.")
                : Paced(by, f.HitTime, $"{You(by)} moved on to the next gap before the first slices had gone off.", $"{You(by)} didn't get to {Their(by)} gap before the first slices went off.", $"{You(by)} {Was(by)} in one of the first slices.", $"{You(by)} {Was(by)} in one of the first slices."),
            r => Gap(r, second ? 1 : 0), "The slices reach from the middle to the edge, and they kill.");
    }

    private Finding? Dived(Failure f)
    {
        if (f.Victims.All(v => v.IsTank())) return TooLittleUp(f, "Dalamud Dive", hasBar: false);
        return Splashed(f, "Dalamud Dive", r => Divebombs(f.HitTime) ? DragonPart(r) : DiveMove(r), "Tanks with a cooldown up can take it too.");
    }

    private (P2Move Move, P2Quote Quote, bool First) MoveAt(float pullTime)
    {
        var at = Enumerable.Range(0, state.Moves.Count).MinBy(i => MathF.Abs(state.Moves[i].At - InPhase(pullTime)));
        var quotes = state.Yells().Select(y => y.Quote).ToList();
        return (state.Moves[at], quotes[at / 2], at % 2 == 0);
    }

    private Finding? MoonOrIron(Failure f)
    {
        var (_, quote, first) = MoveAt(f.HitTime);
        var moon = f.Is(ActionId.LunarDynamo);
        var struck = state.Thunderstruck(0).Where(r => Has(r, StatusId.Thunderstruck, f.HitTime)).ToList();
        return Stood(f, by =>
            {
                var farEar = moon && by.All(struck.Contains);
                var spread = !first && quote.First == NaelMove.RavenDive;
                return farEar ? $"{You(by)} went too far out with Thunderstruck for Lunar Dynamo."
                    : spread && by.Any(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} too slow to get {(moon ? "to" : "away from")} Nael after her Raven Dive."
                    : spread ? $"{You(by)} didn't go by where Nael was after her Raven Dive."
                    : Paced(by, f.HitTime, moon ? $"{You(by)} left before Lunar Dynamo had hit." : $"{You(by)} {Was(by)} too close to Nael for Iron Chariot.", $"{You(by)} {Was(by)} still on {Their(by)} way {(moon ? "in" : "out")} when {(moon ? "Lunar Dynamo" : "Iron Chariot")} hit.",
                        moon ? $"{You(by)} {Was(by)} too far from Nael for Lunar Dynamo." : $"{You(by)} {Was(by)} too close to Nael for Iron Chariot.", moon ? $"{You(by)} {Was(by)} too far from Nael for Lunar Dynamo." : $"{You(by)} {Was(by)} too close to Nael for Iron Chariot.");
            },
            r => QuoteMove(r, f.HitTime, struck.Contains(r) && moon ? "You had Thunderstruck, so you were right to leave the party. But stay within about 5 yalms of her on the far side. " : ""), moon ? "Only the circle of 6 yalms right around her is safe from it." : "It hits everything within a bit more than 8 yalms of her.");
    }

    private Finding? Burnt(Failure f)
    {
        if (f.Hit.Aimed is not { } target) return null;
        var which = FireAt(f.HitTime);
        if (which == UcobP2State.AloneFire && target is var alone && f.Victims.Any(v => v != alone))
            return WhoseFault(f.HitTime, f.Victims.Append(alone), p => f.Victims.Any(v => v != alone && Vector2.Distance(p(v), p(alone)) <= f.Hit.Radius + Edge)) is { Count: > 0 } by
                ? Blame(f.HitTime, by, by.Contains(alone) ? $"{You(alone)} took the second fire tether into the party." : $"{You(by)} {Was(by)} next to {You(alone)} for the second fire tether.",
                    $"{You(f.Victims.Where(v => v != alone))} still had Firescorched from the first one, and another fireball kills with that on.", by.Select(r => FireMove(r, which, f.HitTime))) : null;
        var scorched = f.Victims.Where(v => v != target && Has(v, StatusId.Firescorched, f.HitTime - 0.05f)).ToList();
        return scorched.Count == 0 ? null : Blame(f.HitTime, scorched, $"{You(scorched)} stood in the fire stack with Firescorched.", "A second fireball kills while you still have it.", scorched.Select(r => FireMove(r, which, f.HitTime)));
    }

    private int FireAt(float pullTime) => Enumerable.Range(0, P2Timeline.Fireballs.Length).MinBy(i => MathF.Abs(P2Timeline.Fireballs[i] - InPhase(pullTime)));

    // The ice only shows who missed the fire before it.
    private Finding? Frozen(Failure f)
    {
        if (Pull.HitsOf(ActionId.NaelFireball).LastOrDefault(h => h.Time < f.HitTime && FireAt(h.Time) != UcobP2State.AloneFire) is not { Aimed: { } target } fire) return null;
        var missed = f.Victims.Where(v => !fire.Hits.Contains(v)).ToList();
        if (missed.Count == 0) return null;
        var which = FireAt(fire.Time);
        if (!Alive(target, fire.Time - 0.1f)) return Follows([target], $"{You(missed)} then missed the fire and died to the ice.");
        var by = WhoseFault(fire.Time, missed.Append(target), p => missed.Any(v => Vector2.Distance(p(v), p(target)) > fire.Radius - Edge));
        if (by.Count == 0) by = missed;
        return Blame(fire.Time, by, by.Contains(target) ? $"{You(target)} {Verb(target, "weren't", "wasn't")} in the stack with fire tether number {which + 1}." : $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack for fire tether number {which + 1}.",
            $"So {You(missed)} kept Icebitten, and the next ice killed {Them(missed)}.", by.Select(r => FireMove(r, which, fire.Time)));
    }

    private (int Storm, int Turn) DoomOf(PartyRole role, float pullTime)
    {
        var storm = Array.FindLastIndex(P2Timeline.Deathstorms, d => On(d) < pullTime);
        return (Math.Max(0, storm), storm < 0 ? -1 : state.Doomed(storm).ToList().IndexOf(role));
    }

    private Finding? Doomed(Failure f)
    {
        var who = f.Victim;
        var (storm, turn) = DoomOf(who, f.Time);
        if (turn < 0 || turn >= P2Timeline.Wings[storm].Length) return null;
        var circles = Pull.HitsOf(ActionId.WingsOfSalvation).Where(h => h.Time > On(P2Timeline.Wings[storm][0]) && h.Time < f.Time + 1f).Select(h => h.Centre).ToList();
        const string kills = "Doom kills as soon as its timer runs out.";
        if (turn < circles.Count)
        {
            var mine = circles[turn];
            var taken = state.Doomed(storm).Where(r => r != who).FirstOrDefault(r => Pull.Statuses.Any(s => s.Role == r && s.StatusId == StatusId.Doom && s.Stacks == 0 && s.Time < f.Time && Vector2.Distance(At(r, s.Time), mine) < UcobP2NaelScenario.CleanseReach + 0.6f), who);
            if (taken != who && DoomOf(taken, f.Time).Turn is var its && its != turn)
                return Blame(f.Time, [taken], $"{You(taken)} used the white circle that was for {You(who)}.", $"Each one only works for one person, and {Your(who)} Doom ran out.", DoomMove(taken, storm, its));
            if (Enumerable.Range(0, 20).Any(i => Vector2.Distance(At(who, f.Time - 0.2f * i), mine) < UcobP2NaelScenario.CleanseReach))
                return Blame(f.Time, [who], $"{You(who)} {(Vector2.Distance(At(who, f.Time), mine) < UcobP2NaelScenario.CleanseReach ? "got into" : "walked out of")} {Their(who)} white circle too {(Vector2.Distance(At(who, f.Time), mine) < UcobP2NaelScenario.CleanseReach ? "late" : "early")}.", kills, DoomMove(who, storm, turn));
        }
        return Blame(f.Time, [who], $"{You(who)} didn't get into the white circle for {Their(who)} Doom.", kills, DoomMove(who, storm, turn));
    }

    private Finding? InTheWings(Failure f)
    {
        var (storm, _) = DoomOf(f.Victim, f.HitTime);
        return Stood(f, by => by.All(r => f.Hit.Centre is var c && Vector2.Distance(At(r, f.HitTime - 2.5f), c) < f.Hit.Radius) ? $"{You(by)} didn't get out of Wings of Salvation." : by.All(r => Has(r, StatusId.Doom, f.HitTime)) ? $"{You(by)} went in before Wings of Salvation had gone off." : $"{You(by)} walked into Wings of Salvation.",
            r => DoomOf(r, f.HitTime).Turn is >= 0 and var turn && Has(r, StatusId.Doom, f.HitTime) ? DoomMove(r, storm, turn) : WingsMove(r, f.HitTime), "It kills everyone in it when it goes off. Only the small white circle it leaves behind is for standing in.");
    }

    private Finding InThePool(Failure f)
    {
        var who = f.Victims;
        var mark = who.All(r => Marks.Take(2).Contains(r));
        var still = mark && who.All(r => Vector2.Distance(At(r, f.Time - 1.5f), At(r, f.Time)) < 2f);
        return Blame(f.Time, who, still ? $"{You(who)} stayed in {Their(who)} own Hypernova pool." : mark ? $"{You(who)} ran through a Hypernova pool on the way back." : $"{You(who)} walked into a Hypernova pool.", "A pool comes up where the marked player was hit, and a moment later it burns.", who.Select(DragonPart));
    }

    private Finding NoLimitBreak(Failure f, string what, string why)
    {
        var tank = PressesInTheDives();
        return Alive(tank, f.HitTime - 3f) ? Blame(On(P2Timeline.LimitBreakLands), [tank], $"{You(tank)} didn't use {Their(tank)} limit break for {what}.", why, DragonPart(tank)) : Follows([tank], $"Nobody was left to use the limit break for {what}.");
    }

    private Finding? InTheLine(Failure f)
    {
        var wave = Enumerable.Range(0, 3).MinBy(w => MathF.Abs(P2Timeline.Cauterizes[w] + P2Timeline.CauterizeLandsAfterCast - InPhase(f.HitTime)));
        var (mark, locked) = (Marks[wave], On(P2Timeline.Cauterizes[wave]));
        if (plan.LimitBreakForLastWave && wave == 2)
        {
            if (f.Victims.Count > 2) return NoLimitBreak(f, "the last dragons", "Everyone stays together for the last dragons here, and without the limit break nobody survives them.");
        }
        Vector2 Where(PartyRole r) => r == mark ? At(r, locked) : At(r, f.HitTime);
        Vector2 Own(PartyRole r) => r == mark ? SpotOf(r, locked) : SpotOf(r, f.HitTime);
        var by = WhoseFault(Where, Own, f.Victims.Append(mark), p => f.Victims.Any(v => f.Hit.CoversFrom(p(mark), p(v))));
        if (by.Count == 0) return !Alive(mark, locked) ? Follows([mark], $"The dragons of the {MarkOrder(wave)} then went for somebody else, through {You(f.Victims)}.") : null;
        if (by.Contains(mark))
            return Blame(locked, [mark], LeftEarly(mark, locked) ? $"{You(mark)} came back with the {MarkOrder(wave)} before the dragons' cast bar had started." : $"{You(mark)} took the {MarkOrder(wave)} to the wrong place.",
                $"The dragons fly in a straight line through where {They(mark)} {Was(mark)} at that moment, and that line went over {You(f.Victims)}.", DragonPart(mark));
        return Blame(f.HitTime, by, $"{You(by)} {Was(by)} in the line of the {(wave == 0 ? "first two dragons" : wave == 1 ? "third dragon" : "last two dragons")}.", "A dragon's line is 20 yalms wide, and only the marked player survives it.", by.Select(DragonPart));
    }

    // Whoever doesn't have her, unless one of the first two markers is theirs.
    private PartyRole PressesInTheDives() => OtherTank(state.HolderAt(P2Timeline.Cauterizes[0])) is var free && Marks.Take(2).Contains(free) ? OtherTank(free) : free;

    // -- What to do instead --

    private Fix ThrowSpot(PartyRole role)
    {
        var at = On(P2Timeline.Heavensfall);
        return Do(role, at, $"Before the sky changes, everyone stands on one spot about halfway out. Yours is {Ground(SpotOf(role, at))}{(IsEu && role.IsTank() ? ", with the other tank" : ", with the others")}. Stand still there until it has thrown you.",
            "Heavensfall has no cast bar. It hits a moment after the sky and the music change, and it throws you straight away from the middle. So the spot you take it on decides where you land, and how close your gap is.");
    }

    private Fix Gap(PartyRole role, int which)
    {
        var (first, second) = (On(P2Timeline.ThermionicBursts[0] + P2Timeline.BurstLandsAfterCast - 0.2f), On(P2Timeline.ThermionicBursts[1] + P2Timeline.BurstLandsAfterCast - 0.2f));
        var (a, b) = (plan.FirstBursts[role], plan.SecondBursts[role]);
        var with = Everyone.Where(r => r != role && MathF.Abs(MathF.IEEERemainder(MathF.Atan2(a.X, -a.Y) - MathF.Atan2(plan.FirstBursts[r].X, -plan.FirstBursts[r].Y), MathF.Tau)) < 0.15f).ToList();
        var share = with.Count == 0 ? "You have that gap alone" : $"You share it with {You(with)}, and you stand {(a.Length() < plan.FirstBursts[with[0]].Length() ? "close in, with them at the edge" : "at the edge, with them close in")}";
        var turn = Turned(a, b) > 0f ? "clockwise" : "counterclockwise";
        return Do(role, which == 0 ? first : second, which == 0 ? $"When you land, go to your own gap between two slices: {Between16(a)}. {share}. Stay there until the first slices have gone off."
                : $"Your first gap was {Between16(a)}. As soon as the first slices go off, step sideways {turn}, to where the slice next to you just was: {Ground(b)}. Don't go before they have gone off.",
            $"The gaps are assigned. The first ones are halfway between the cardinals and the diagonals, and the second ones are right on them. {(IsJp ? "Everyone goes counterclockwise." : IsNa ? "Everyone goes clockwise, only M2 goes the other way, to the east." : "Everyone goes clockwise, only OT goes the other way.")} Meteor Stream hits four players during the first slices and the other four during the second ones, so nobody can come closer than 4 yalms to you.");
    }

    private static readonly string[] Sixteenths = ["north", "north-northeast", "northeast", "east-northeast", "east", "east-southeast", "southeast", "south-southeast", "south", "south-southwest", "southwest", "west-southwest", "west", "west-northwest", "northwest", "north-northwest"];
    private static string Between16(Vector2 at) => $"{Sixteenths[(int)MathF.Round(MathF.Atan2(at.X, -at.Y) / MathF.Tau * 16f + 32f) % 16]}{(at.Length() < 13f ? ", close to the middle" : ", near the edge")}";

    private Fix DiveMove(PartyRole role)
    {
        var at = On(P2Timeline.DalamudDive);
        return role == state.HolderAt(P2Timeline.DalamudDive)
            ? Do(role, at, $"The dive is yours, so when the second slices have gone off, stand alone {Ground(SpotOf(role, at))} and take it there with a cooldown.", "Nael appears right after the second slices and drops onto the tank who is going to have her. It hits 5 yalms around that tank, and only tanks survive it. Bahamut's Claw comes right after it.")
            : Do(role, at, $"The dive was on {You(state.HolderAt(P2Timeline.DalamudDive))}. Stay away from that tank after the second slices, {Ground(SpotOf(role, at))}, and only go in when Nael has landed.", "Nael appears right after the second slices and drops onto the tank who is going to have her, 5 yalms around. Then the party stacks loosely at her ring, and her tank stands on the other side.");
    }

    private string PartySpot(float at) => at < P2Timeline.DivebombQuote ? ByRegion($"north of her, toward {Mark(Vector2.Zero)}", "south of her, toward the middle", "south of her, toward the middle") : "south of her";

    private Fix QuoteMove(PartyRole role, float pullTime, string first)
    {
        var (_, quote, isFirst) = MoveAt(pullTime);
        string Part(NaelMove move, bool afterSpread) => move switch
        {
            NaelMove.LunarDynamo => afterSpread ? "then run to where she is now, just inside the ring on the floor around her" : $"go just inside the ring on the floor around her, {PartySpot(InPhase(pullTime))}",
            NaelMove.IronChariot => afterSpread ? "then run straight away from where she is now" : IsJp && plan.OutSpot is { } out_ ? $"run out to {Mark(out_)}, or straight away from her if that's too far" : "run straight away from her, past the party's side",
            NaelMove.ThermionicBeam => $"stack just inside the ring on the floor around her, {PartySpot(InPhase(pullTime))}",
            NaelMove.RavenDive => $"go to your own place, {Ground(SpotOf(role, isFirst ? pullTime : On(state.Moves[state.Moves.Count - 1].At)))}",
            _ => "spread out",
        };
        var spreadFirst = quote.First == NaelMove.RavenDive;
        var start = quote.First == NaelMove.RavenDive && !isFirst ? "spread out around her" : Part(quote.First, false);
        return Do(role, pullTime, $"{first}The quote was {InWords(quote.First)}, then {InWords(quote.Second)}. So {start}. When that has hit, {Part(quote.Second, spreadFirst)}.",
            $"The words in her quote come in the order of the moves, and neither move has a cast bar. “Moon” is in, “iron” is out, “fire”, “blazing” and “scorch” are a stack, and “descend” is a spread. Work out both before you go. {(InPhase(pullTime) < P2Timeline.DivebombQuote ? "The first quote always starts with in, the second with a stack and the third with a spread." : "From here on it can be any of the six, so don't go by the order of the first three.")}{(spreadFirst ? " After Raven Dive she stands next to the player she jumped to, so look where she is before you run." : "")}");
    }

    private Fix Ear(PartyRole role, float at)
        => Do(role, at, $"You had Thunderstruck, so go to the far side of Nael from the party until it runs out: {Ground(SpotOf(role, at))}. Stay about 5 yalms from her. Go back to the party when the lightning has hit.{(HolderAt(at) == role ? " You had her too, so stay close to her, or she walks along with you." : "")}",
            $"Chain Lightning always gives it to two people, and one goes to her left and one to her right. Which is which goes by a fixed order: {Seats(plan.ThunderPriority)}. The first of the two takes the {ByRegion("southeast", "northwest", "northwest")}, the other one the {ByRegion("southwest", "northeast", "northeast")}, as long as the party is on its usual side. Later, when the party moves around her, it's always across from wherever the party is.");

    private Fix AwayFromTheEars(PartyRole role, float at, PartyRole had)
        => Do(role, at, $"{You(had)} had Thunderstruck, on the far side of Nael. Stay with the party, {Ground(SpotOf(role, at))}, and keep 7 yalms from that side until the lightning has hit.", "Two people get Thunderstruck each time. They go to the far side of her, and the party stays on its own side, so she's always between you.");

    private Fix FireMove(PartyRole role, int which, float at)
    {
        var scorched = Has(role, StatusId.Firescorched, at - 0.05f);
        var tether = state.FireTarget(which) == role;
        var struck = Pull.Stacks(role, StatusId.Thunderstruck, at) > 0;
        var spot = Ground(SpotOf(role, at));
        const string why = "Ice and fire take turns here. Ice hits everyone one after the other, and you can't dodge it. It leaves Icebitten, which only a fireball takes off, and a second ice hit with it on kills. A fireball leaves Firescorched, and a second fireball with that on kills. So the first tether is for everyone, the second one for its player alone, and for the third and fourth you look at your debuffs: no Firescorched, go in.";
        if (which == UcobP2State.AloneFire)
            return Do(role, at, tether ? $"The second fire tether was yours, and that one you take alone. Run out past the party, away from Nael, {spot}, and come back when it has hit." : $"The second fire tether was on {You(state.FireTarget(which))}, and it's theirs alone. Stay with the party, {spot}.", why);
        if (scorched && !tether) return Do(role, at, $"You still had Firescorched when fire tether number {which + 1} came, so stay out of the stack: {spot}, about 6 yalms from the others.", why);
        return Do(role, at, $"{(tether ? $"Fire tether number {which + 1} was yours, so bring it into the stack" : $"You didn't have Firescorched when fire tether number {which + 1} came, so go into the stack")}: {spot}.{(struck ? " You had Thunderstruck as well. The fire hits first, so take it in the stack and run out right after." : "")} Stay until it has hit.", why);
    }

    private Fix DoomMove(PartyRole role, int storm, int turn)
    {
        var lands = On(P2Timeline.Wings[storm][Math.Min(turn, P2Timeline.Wings[storm].Length - 1)] + P2Timeline.WingsLandsAfterCast);
        var count = state.Doomed(storm).Count;
        return Do(role, lands + P2Timeline.CleanseAfterLanding + P2Timeline.CleanseWorksAfterShowing, $"Your Doom was the {(turn == 0 ? "shortest" : turn == count - 1 ? "longest" : "second shortest")}, so the {Nth(turn)} circle was yours. Wait right outside Wings of Salvation. When it has gone off, a small white circle comes up in its middle. Walk onto that one and stand there until Doom is gone.",
            $"{(count == 2 ? "Two" : "Three")} people had Doom, with different timers. The shortest takes the first circle, the next one the second{(count > 2 ? ", and the longest the third" : "")}. Each one works for one person only, and it needs a moment before it does.");
    }

    private Fix WingsMove(PartyRole role, float at)
        => Do(role, at, $"The circle that appears under the party is Wings of Salvation. Walk out of it with everyone else and stay close to Nael: {(IsJp ? "to the next waymark" : "a quarter of the way around her, clockwise")}. Here that was {Ground(SpotOf(role, at))}.",
            $"It appears where one player stands, and it's the party that decides where that is. {(IsJp ? "So everyone goes from waymark to waymark together." : "So everyone goes around her together, and every circle ends up in a new place.")} If it isn't under you, stay where you are. Only someone with Doom goes back to it, after it has gone off.");

    private Fix DragonPart(PartyRole role)
    {
        var wave = Marks.ToList().IndexOf(role);
        var stars = state.DivebombQuote.First == NaelMove.MeteorStream;
        var counting = $"Count the dragons clockwise from north. The first two go for the first marker, the third for the second, and the last two for the third. Here they were {Join(state.Dragons.Select(d => TrueDir(d.Spot)).ToList())}. The line goes through where the marked player is when the Cauterize bar starts, and it's 20 yalms wide.";
        var tank = plan.LimitBreakForLastWave ? PressesInTheDives() : (PartyRole?)null;
        if (wave is 0 or 1 || wave == 2 && !plan.LimitBreakForLastWave && stars)
        {
            var spot = SpotOf(role, On(P2Timeline.Cauterizes[wave]));
            var place = IsNa ? $"at the edge on the side of your dragons, and the east if you can choose: {Ground(spot)}" : plan.MarkSpots[wave] is { } fixedSpot ? $"{Mark(fixedSpot)}, or the edge near it if the line from there would cut through the middle. Here that was {Ground(spot)}" : $"at the edge on the side of your dragons: {Ground(spot)}";
            return Do(role, On(P2Timeline.Cauterizes[wave]), $"You had the {MarkOrder(wave)}. Take it to {place}. {(wave < 2 ? "Take the first Hypernova about 7 yalms to the side, then step over to your spot for the second. " : "")}Stay until the dragons' cast bar starts, and then run back {(wave < 2 ? "around your pool, " : "")}out of the line to the others.", counting);
        }
        if (tank is { } presses)
            return role == presses ? Do(role, On(P2Timeline.LimitBreakLands - 1.2f), $"The limit break was yours. Everyone stands on {Mark(plan.DiveStack)}, and you press it just before the first two dragons come through.", "It has to cover both moves of her quote and the last two dragons. The tank who doesn't have her uses it. If that tank has one of the first two markers, the other one does.")
                : Do(role, On(P2Timeline.Cauterizes[2]), $"Stay on {Mark(plan.DiveStack)} with everyone else until the last two dragons are through. {(wave == 2 ? "The third marker stays there too." : "Only the first two markers go out, and they come back as soon as their dragons start.")}", $"One tank's limit break covers the quote and the last two dragons for everyone in the middle. {counting}");
        if (wave == 2)
            return Do(role, On(P2Timeline.Cauterizes[2]), $"You had the last marker, and her quote had a stack in it. So stay close to the stack, about 5 yalms out: {Ground(SpotOf(role, On(P2Timeline.Cauterizes[2])))}. When the Cauterize bar starts, run back in for the Thermionic Beam, and then get out of the line with everyone.", $"The beam needs six people, so you can't be far away. {counting}");
        if (role == state.HolderAt(P2Timeline.DivebombQuote))
            return Do(role, On(P2Timeline.DivebombQuoteFirstMove), $"You had Nael, so Dalamud Dive comes to you when she's back. Take it alone {Ground(SpotOf(role, On(stars ? P2Timeline.DivebombQuoteSecondMove(state.DivebombQuote) : P2Timeline.DivebombQuoteFirstMove)))}, with a cooldown.{(stars ? " Until the rain of stars has hit, keep away from everyone." : " Then run into the stack for the Thermionic Beam.")}", $"Her quote was {InWords(state.DivebombQuote.First)}, then {InWords(state.DivebombQuote.Second)}. The dive kills everyone but tanks within 5 yalms of you. {counting}");
        return stars
            ? Do(role, On(P2Timeline.DivebombQuoteFirstMove), $"Her quote started with the rain of stars, so spread out in the west and northwest until it has hit. Your spot was {Ground(SpotOf(role, On(P2Timeline.DivebombQuoteFirstMove)))}. Then go to the middle with everyone, and stay away from her tank.", $"Meteor Stream hits four people, 4 yalms around each. The east stays free for the markers. {counting}")
            : Do(role, On(P2Timeline.DivebombQuoteSecondMove(state.DivebombQuote)), $"Her quote had “red moon” and “scorch” in it, so stack in the middle: {Ground(SpotOf(role, On(P2Timeline.DivebombQuoteSecondMove(state.DivebombQuote))))}. Her tank stands alone north of you until she has landed. After the Thermionic Beam, everyone gets out of the last two lines.", $"The beam needs six people. The dive before it kills everyone but tanks within 5 yalms of her tank. {counting}");
    }
}

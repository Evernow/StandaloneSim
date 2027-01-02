using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

public sealed class UcobP1Review(Pull pull, UcobP1State state, P1Plan plan) : UcobReview(pull, plan.Region, P1Timeline.OpeningLead)
{
    private const float TwisterTakesSpots = P1Timeline.TwisterSnapshotAfterCast, PoolReach = 6f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Twintania, Plummet, TwisterName, LiquidHellName, OrbName, HatchName, NeurolinkName, GenerateName, HypersensitivityName, DeathSentenceName, SlashingName,
        Name("Fireball", "A stack on one player, 4 yalms around them. It needs five people."),
    ];

    private Vector2 BossAt(float pullTime) => UcobP1TwintaniaScenario.Parked(plan, state, InPhase(pullTime)).Spot;
    private int BandAt(float pullTime) => P1Timeline.BandAt(state.Pace, InPhase(pullTime));
    private P1Step? Last(P1Kind kind, float pullTime) => state.Steps.LastOrDefault(s => s.Kind == kind && On(s.At) <= pullTime + 0.1f);

    // All her places but the last have a neurolink once she has left them.
    private Vector2 Link(int which) => plan.Spots[which];
    private IReadOnlyList<PartyRole> InLinkOrder(P1Step generate) => [.. state.GenerateTargets(generate).OrderBy(r => plan.HatchOrder.ToList().IndexOf(r))];
    private int LinkOf(PartyRole role, P1Step generate) => generate.Count == 1 ? 0 : Math.Max(0, InLinkOrder(generate).ToList().IndexOf(role));
    private string LinkName(PartyRole role, P1Step generate) => $"the neurolink on {Mark(Link(LinkOf(role, generate)))}";

    // Whoever the strat has farthest out as the pools begin.
    private PartyRole Baiter(P1Step chain) => Everyone.MaxBy(r => Vector2.Distance(SpotOf(r, On(chain.At)), BossAt(On(chain.At))));

    protected override void Describe()
    {
        Fact("Fireballs", $"in this order on {Join(state.Steps.Where(s => s.Kind == P1Kind.Fireball).Select(s => You(state.FireballTarget(s))).ToList())}");
        Fact("First Fireball", r => r.IsTank() || r == state.FireballHealer && r != state.FireballTarget(state.Steps.First(s => s.Kind == P1Kind.Fireball)) ? "you stay out of it" : null);
        Fact("Orbs", r => state.Steps.Where(s => s.Kind == P1Kind.Generate && state.GenerateTargets(s).Contains(r)).ToList() is { Count: > 0 } mine
            ? $"yours {(mine.Count == 1 ? "is" : "are")} the {Join(mine.Select(s => Nth(s.Index)).ToList())} Generate, in {Join(mine.Select(s => LinkName(r, s)).Distinct().ToList())}" : "none of them are yours");
        Fact("Liquid Hell", $"{Seats(plan.Baiters[0])} takes it out to the edge. If they have to take an orb, {Seats(plan.Baiters[1])} does.");

        foreach (var step in state.Steps)
        {
            var at = On(step.At);
            switch (step.Kind)
            {
                case P1Kind.Twister:
                    Step("Twister", at + TwisterTakesSpots, "Twisters come up where four of the eight stand as the bar fills.", r => $"{You(r)} {Was(r)} {(Vector2.Distance(At(r, at + TwisterTakesSpots - 0.7f), At(r, at + TwisterTakesSpots)) > 1f ? "on the move" : "standing still")} {Ground(At(r, at + TwisterTakesSpots))}.");
                    foreach (var r in state.TwisterTargets(step))
                        if (Pull.End > at + TwisterTakesSpots) Circle(at + TwisterTakesSpots + 0.7f, at + TwisterTakesSpots + P1Timeline.TwistersStand, At(r, at + TwisterTakesSpots), 1f, Purple, "twister");
                    break;
                case P1Kind.Fireball:
                    var lands = at + P1Timeline.FireballLandsAfterMark(step.Band);
                    Step("Fireball", lands, "A stack that needs five people.", r => Around(lands + 0.3f, ActionId.Fireball).FirstOrDefault() is { } stack ? $"{You(r)} {(stack.Hits.Contains(r) ? "took it with the others" : "stayed out of it")}." : $"{You(r)} {Was(r)} {Ground(At(r, lands))}.");
                    Tag(at, lands, state.FireballTarget(step), Orange, "Fireball");
                    break;
                case P1Kind.DeathSentence:
                    Step("Death Sentence", at + P1Timeline.DeathSentenceLandsAfterCast, "A tank buster on whoever has her. The other tank takes her right after it.",
                        r => r.IsTank() ? $"{You(r)} {(state.HolderAt(step.At) == r ? "had her" : "took her after it")}." : $"{You(r)} {Was(r)} {Ground(At(r, at + P1Timeline.DeathSentenceLandsAfterCast))}.");
                    break;
                case P1Kind.LiquidHell:
                    Step("Liquid Hell", at, "Five pools on whoever is farthest from her as the first one drops.", r => $"{You(r)} {Was(r)} {Yalms(Vector2.Distance(At(r, at), BossAt(at)))} from her.");
                    break;
                case P1Kind.Generate:
                    Step("Generate", at, step.Count == 1 ? "One orb, for the neurolink she left first." : "Two orbs, one for each neurolink.", r => state.GenerateTargets(step).Contains(r) ? $"{You(r)} had to take one in {LinkName(r, step)}." : $"{You(r)} had none.");
                    foreach (var r in state.GenerateTargets(step)) Tag(at, at + 9f, r, Yellow, "orb");
                    break;
                case P1Kind.Neurolink:
                    Step(step.Band == 2 ? "She leaves" : $"To the {Nth(step.Band + 1)} spot", at, "She drops a neurolink where she is.", r => $"{You(r)} {Was(r)} {Ground(At(r, at))}.");
                    Circle(at + P1Timeline.LinkAfterTimeline, float.MaxValue, Link(step.Band), 2f, Blue, "neurolink");
                    break;
            }
        }
        for (var band = 0; band < 3; band++)
            Boss(band == 0 ? 0f : On(band == 1 ? state.Pace.SeventyFour : state.Pace.FortyFour), band == 2 ? On(P1Timeline.PushAt) : On(band == 0 ? state.Pace.SeventyFour : state.Pace.FortyFour), plan.Spots[band], "Twintania");
        foreach (var drop in Pull.HitsOf(ActionId.LiquidHell)) Circle(drop.Time, drop.Time + 11.8f, drop.Centre, PoolReach, Fire);
    }



    // -- What went wrong --

    private Trade DeathSentences => new("Twintania", ActionId.TwintaniaAutoAttack, ActionId.DeathSentence, "Death Sentence", "Slashing Resistance Down", StatusId.SlashingResistanceDown,
        "Then stand where the other tank stood: in front of her, with the edge behind you. That way she doesn't turn to the party.");

    protected override Finding? ExplainPhase(Failure f)
    {
        if (f.Is(ActionId.Plummet)) return InFront(f, HerPlace(f.HitTime), Home, state.HolderAt(InPhase(f.HitTime)), DeathSentences);
        if (f.Is(ActionId.TwisterBurst) && Last(P1Kind.Twister, f.HitTime) is { } twister) return Twisted(f, On(twister.At) + TwisterTakesSpots, "Your signal is the Twister bar, most of the way full.", TwisterWalk, TwisterRule);
        if (f.Is(ActionId.Fireball) && Last(P1Kind.Fireball, f.HitTime) is { } fireball) return SharedHit(f, P1Timeline.FireballStackSize, "the Fireball", r => FireballMove(r, fireball, f.HitTime));
        if (f.Is(ActionId.LiquidHell)) return InThePools(f);
        if (f.Is(ActionId.Hatch, ActionId.DeepHatch) && Last(P1Kind.Generate, f.HitTime) is { } generate)
            return WentOff(f, InLinkOrder(generate), r => LinkName(r, generate), r => OrbMove(r, generate, f.HitTime), r => OutOfTheOrb(r, generate, f.HitTime));
        return Traded(f, DeathSentences);
    }

    private Finding? InThePools(Failure f)
    {
        if (Last(P1Kind.LiquidHell, f.HitTime) is not { } chain) return null;
        var baiter = Baiter(chain);
        if (Burned(f))
        {
            var by = f.Victims;
            if (Pull.HitsOf(ActionId.LiquidHell).LastOrDefault(h => h.Time < f.Time && Vector2.Distance(h.Centre, At(f.Victim, f.Time)) < PoolReach) is { Aimed: { } dropped } drop && !by.Contains(dropped)
                && Off(dropped, drop.Time) > OnSpot && Vector2.Distance(SpotOf(dropped, drop.Time), drop.Centre) > PoolReach)
                return Blame(drop.Time, [dropped], $"{You(dropped)} left a Liquid Hell pool in the way of {You(by)}.", "A pool is there for a moment before it burns, and then it kills.", dropped == baiter ? PoolWalk(dropped, chain) : StayIn(dropped, chain, baiter));
            var own = by.Contains(baiter);
            return Blame(f.Time, by, own ? $"{You(by)} {(Vector2.Distance(At(baiter, f.Time - 1f), At(baiter, f.Time)) > 2f ? "walked back into" : "stood too long in")} one of {Their(by)} own Liquid Hell pools." : $"{You(by)} walked into a Liquid Hell pool.",
                "A pool is there for a moment before it burns, and then it kills.", by.Select(v => v == baiter ? PoolWalk(v, chain) : StayIn(v, chain, baiter)));
        }
        if (f.Hit.Aimed is not { } had) return null;
        if (had != baiter && Alive(baiter, On(chain.At)))
        {
            var early = Off(baiter, On(chain.At)) > OnSpot ? baiter : had;
            return Blame(On(chain.At), [early], early == baiter ? $"{You(baiter)} {Verb(baiter, "weren't", "wasn't")} out at the edge when Liquid Hell began." : $"{You(had)} {Was(had)} farther from Twintania than {You(baiter)} when Liquid Hell began.",
                $"It follows whoever is farthest from her at that moment. That was {You(had)}, and a pool dropped on {You(f.Victims)}.", early == baiter ? PoolWalk(baiter, chain) : StayIn(had, chain, baiter));
        }
        if (had != baiter) return Follows([baiter], $"So Liquid Hell went to {You(had)}, and a pool dropped on {You(f.Victims)}.");
        var close = WhoseFault(f.HitTime, f.Victims.Append(had), p => f.Victims.Any(v => Vector2.Distance(p(v), p(had)) <= f.Hit.Radius + Edge));
        if (close.Count == 0) return null;
        return Blame(f.HitTime, close, close.Contains(had) ? $"{You(had)} brought Liquid Hell to {You(f.Victims)}." : $"{You(close)} {Was(close)} too close to {You(had)} for Liquid Hell.",
            "Each drop kills everyone but the one it follows, 6 yalms around them.", close.Select(c => c == had ? PoolWalk(c, chain) : StayIn(c, chain, had)));
    }

    // -- What to do instead --

    private static readonly string[][] LooksAt = [["north", "southwest", "southeast"], ["northwest", "east", "south"], ["north-northeast", "east", "south"]];
    private string HerPlace(float time) => $"She belonged on {Mark(BossAt(time))}, looking {LooksAt[IsNa ? 0 : IsJp ? 1 : 2][BandAt(time)]}.";
    private string Home(PartyRole role) => $"Your place around her is assigned and turns with her: {Side(role)}. Every time you go back to it, take the way around her back.";

    private string Side(PartyRole role)
    {
        var (right, back) = plan.Spread.TryGetValue(role, out var spot) ? (spot.X, spot.Y) : (3.9f, -1.6f);
        var far = spot.Length() > 11f ? "far " : "";
        var side = right < -2.6f ? "left" : right > 2.6f ? "right" : "";
        return back < 3.5f ? $"beside her, on her {(right < 0f ? "left" : "right")}" : side.Length == 0 || far.Length > 0 ? $"{far}behind her" : $"behind her and to her {side}";
    }

    private const string TwisterRule = "Twister takes the spots of four players right when its bar is full, and you can't know whose. You only see the twisters a moment later. So all eight walk before the bar is full and don't stop until they're up. Touching one also throws everyone around you.";

    private string TwisterWalk(PartyRole role) => role.IsTank()
        ? "Step about 5 yalms sideways along the ring on the floor around her, and come back as soon as you see them. If you stay next to the ring, she only turns and doesn't follow you."
        : $"Walk about 7 yalms toward the place you need next, or straight away from Twintania if you're already there. You had to be {Ground(SpotOf(role, MathF.Min(Pull.End, TwisterEnd)))} after this one.";

    private float TwisterEnd => Last(P1Kind.Twister, Pull.Deaths.Where(d => d.ActionId == ActionId.TwisterBurst).Select(d => d.Time).FirstOrDefault(Pull.End)) is { } last ? On(last.At) + 5f : Pull.End;

    private Fix FireballMove(PartyRole role, P1Step fireball, float at)
    {
        var target = state.FireballTarget(fireball);
        var spot = Ground(SpotOf(role, at));
        if (fireball.Band == 2)
        {
            var chain = state.Steps.LastOrDefault(s => s.Kind == P1Kind.LiquidHell && s.At < fireball.At + 5f);
            var pools = chain is null ? (PartyRole?)null : Baiter(chain);
            if (pools == target)
                return role == target ? Do(role, at, $"You had the Fireball marker and the Liquid Hell pools at once. Drop all five pools first. After the fifth one, run straight in toward Twintania. The others come out to meet you, {spot}.", "The marker stays on you long enough for both. Going in before the fifth pool puts the rest of them on the party, and alone you don't survive the Fireball.")
                    : Do(role, at, $"The Fireball marker was on {You(target)}, who was dropping the pools. So go out to meet them: {spot}, on the straight line from their last pool to Twintania.", "The one with the pools can't come in before the fifth one has dropped. When they have the Fireball too, the stack goes to them.");
            return Do(role, at, $"When a Fireball marker comes up while the pools are dropping, go right behind Twintania, just outside the ring on the floor around her: {spot}. That goes for everyone but the tank who has her and the one with the pools, even if an orb has just hit you.", "A Fireball needs five people. In this part two are always away, the tank who has her and whoever drops the pools, so all the others have to come.");
        }
        var first = fireball.Index == 0;
        var outs = Everyone.Where(r => Vector2.Distance(SpotOf(r, at), SpotOf(target, at)) > 4f).ToList();
        return Do(role, at, $"The marker on {You(target)} is the stack. {(first ? "Walk for Twister first. When you see the twisters, go around them and into the stack" : "Go in as soon as you see it, around any twisters")}: right behind Twintania, just outside the ring on the floor around her. That was {spot}.",
            $"A Fireball needs five people. {(outs.Count == 0 ? "Everyone takes this one." : $"This one is for everyone except {You(outs)}, so nobody else can stay out.")}{(first ? " Don't wait in the stack while the Twister bar fills, or the twisters come up in the middle of it." : "")}");
    }

    private string WayOut => ByRegion("counterclockwise", "clockwise", "clockwise");

    private Fix PoolWalk(PartyRole role, P1Step chain)
    {
        var from = On(chain.At);
        var spots = Enumerable.Range(0, P1Timeline.LiquidHellDrops).Select(i => SpotOf(role, from + i * P1Timeline.LiquidHellInterval)).ToList();
        IEnumerable<MapMark> Walk() => spots.Zip(spots.Skip(1)).Where(s => Vector2.Distance(s.First, s.Second) > 1f).SelectMany(s => StepFrom(s.First, s.Second));
        return Do(role, from, $"Liquid Hell was yours, so be out at the edge alone before it starts: {Ground(spots[0])}. Stand still for the first two drops. Then take a few steps {WayOut} along the edge after each drop, and never turn in toward the middle. When the fifth one has dropped, go straight in from where you are.",
            $"{Seats(plan.Baiters[0])} takes the pools here, and {Seats(plan.Baiters[1])} if {Seats(plan.Baiters[0])} has to take an orb. It has no cast bar, so you have to know when it comes: {WhenPoolsCome(chain)} The pools go to whoever is farthest from her when it starts, and all five follow that player.")
            with { Pictures = [WholeFloor("The way along the edge", "Two drops on the first spot, then one on each of the next.", spots[0], Walk())] };
    }

    private static string WhenPoolsCome(P1Step chain) => chain.Count % 2 == 0 ? "the first ones start soon after she's on her new spot, just before the markers for Generate." : "the second ones start a few moments after the orbs from Generate have gone off.";

    private Fix StayIn(PartyRole role, P1Step chain, PartyRole baiter)
        => Do(role, On(chain.At), $"{You(baiter)} had the pools this time, at the edge {TrueDir(SpotOf(baiter, On(chain.At)))}. Stay at your place around Twintania, {Ground(SpotOf(role, On(chain.At)))}, and keep away from that stretch of the edge until the pools are gone.",
            "Liquid Hell goes to whoever is farthest from her when it starts. So one player goes out alone, and everyone else stays closer to her than they are and well away from where they walk.");

    private bool WithTwister(P1Step generate) => state.Steps.Any(s => s.Kind == P1Kind.Twister && s.At > generate.At && s.At < generate.At + 6f);

    private Fix OrbMove(PartyRole role, P1Step generate, float at)
    {
        var order = InLinkOrder(generate);
        var mine = LinkName(role, generate);
        var whose = generate.Count == 1 ? $"With one marker, it's always the circle she left first, on {Mark(Link(0))}."
            : $"With two markers, the order is {Seats(plan.HatchOrder)}. The first of the two takes the circle on {Mark(Link(0))}, the other one the circle on {Mark(Link(1))}. Here that was {You(order[0])} and {You(order[^1])}.";
        return WithTwister(generate)
            ? Do(role, at, $"You had the Generate marker and Twister at the same time, so don't wait inside. Wait about 5 yalms outside {mine}, on the side away from Twintania. When the Twister bar is most of the way full, walk in and through to the other side of the circle, and stay there until the orb has hit you.", $"{whose} The twister comes up where you are when the bar is full. If you're walking into the circle at that moment, it ends up behind you, and the orb still finds you inside.")
            : Do(role, at, $"The Generate marker was yours, so go into {mine} right away. Stand in the middle of it and don't leave until the orb has hit you.", $"{whose} The orb is slow, but it goes off on whoever it touches first, and only inside a neurolink does that kill nobody.");
    }

    private Fix OutOfTheOrb(PartyRole role, P1Step generate, float at)
        => Do(role, at, $"The orb was for {You(state.GenerateTargets(generate))}. Stay out of the straight line from Twintania to {(generate.Count == 1 ? "that player" : "each of them")}, and at least 10 yalms from {(generate.Count == 1 ? $"the neurolink on {Mark(Link(0))}" : "both neurolinks")} until it has gone off. {(role.IsTank() && state.HolderAt(InPhase(at)) == role ? "If you have her and an orb comes past you, step around her." : $"Your place was {Ground(SpotOf(role, at))}.")}",
            "The orb starts at Twintania and flies slowly to the marked player. It goes off on the first person it touches, and it hits everyone within 8 yalms.");
}

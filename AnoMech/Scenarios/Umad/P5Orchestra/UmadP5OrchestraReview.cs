using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Orchestra;

// `swingsAt`: when the Fell Forces after it hit. The first two are for one tank alone. `lastOneEndedAt`: on the
// run's clock, when the one before it was over, if the run played it.
public sealed class UmadP5OrchestraReview(Pull pull, UmadP5OrchestraState state, IOrchestraStrat strat, AggroRecord aggro, IReadOnlyList<float> swingsAt, float? lastOneEndedAt) : UmadP5Review(pull)
{
    private const float FirstHitAt = UmadP5Orchestra.FirstHitAt, SecondHitAt = UmadP5Orchestra.SecondHitAt, MarksAt = UmadP5Orchestra.MarksAt, MarksGoOffAt = UmadP5Orchestra.MarksGoOffAt;
    private const float SameHits = 0.4f, BlastReach = 5f, DiffusionReach = 25f, HolyMarkReach = 6f;
    private const int Holies = 3, SwingsForOne = 2;

    private static readonly uint[] FirstHits = [ActionId.Flare, ActionId.Holy];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Maddening Orchestra", "A cast bar on Kefka. When it's over he hits everybody twice, one person at a time with circles around them, and leaves a mark on each tank."),
        Name("Flare", "A circle around a tank. Anyone else in it dies.", "Flares"),
        Name("Holy", "A circle around one person. It leaves everyone in it weak to the next hit for a few seconds.", "Holies"),
        Name("Surprise Flare", "A mark on the tank Kefka is on. When it runs out it explodes over more than half the arena, and only tanks live through it."),
        Name("Surprise Holy", "A mark on the other tank. When it runs out, only an invulnerability saves them, and nobody else in it lives."),
        FellForcesName,
        KefkaName,
    ];

    private bool At(PullHit hit, float time) => MathF.Abs(hit.Time - time) < SameHits;
    private IReadOnlyList<PullHit> First => Pull.HitsOf(FirstHits).Where(h => At(h, FirstHitAt)).ToList();
    private IReadOnlyList<PullHit> Second => Pull.HitsOf(ActionId.Holy).Where(h => At(h, SecondHitAt)).ToList();
    private bool TookFirst(PartyRole role) => First.Any(h => h.ActionId == ActionId.Holy && h.Hits.Contains(role));
    private bool TookSecond(PartyRole role) => Second.Any(h => h.Hits.Contains(role));
    private bool HadFirst(PartyRole role) => First.Any(h => h.ActionId == ActionId.Holy && h.Aimed == role);

    private PartyRole? Marked(ushort status) => Pull.Statuses.Where(s => s.StatusId == status && s.Stacks > 0).Select(s => (PartyRole?)s.Role).FirstOrDefault();
    private PartyRole FlareTank => Marked(StatusId.SurpriseFlare) ?? state.FlareTank;
    private PartyRole HolyTank => Marked(StatusId.SurpriseHoly) ?? state.HolyTank;

    protected override Vector2? Planned(PartyRole role, float time)
        => time <= FirstHitAt + 0.05f ? Flat(strat.FirstSpot(role))
            : time <= SecondHitAt + 0.05f ? Flat(strat.SecondSpot(role))
            : time <= MarksGoOffAt + 0.05f ? Flat(strat.LastSpot(role)) : SwingSpot(role);

    protected override void Describe()
    {
        DrawKefka();
        Fact("First hits", r => r.IsTank() ? "Flare" : HadFirst(r) ? "Holy" : "nothing");
        Fact("Second hits", r => r.IsTank() ? "the shared Flare" : HadFirst(r) ? "stay away" : "Holy");
        Fact("Mark", r => r == Marked(StatusId.SurpriseFlare) ? "Surprise Flare" : r == Marked(StatusId.SurpriseHoly) ? "Surprise Holy" : null);
        Step("First hits", FirstHitAt, "A Flare on each tank and a Holy on three of the others. Everybody is spread out.",
            r => $"{You(r)} had {(r.IsTank() ? "a Flare" : HadFirst(r) ? "a Holy" : "nothing")}, {Place(base.At(r, FirstHitAt))}.");
        Step("Second hits", SecondHitAt, "One Flare that both tanks share, and a Holy on the three people closest to Kefka.",
            r => Second.Any(h => h.Aimed == r) ? $"{You(r)} had a Holy." : r.IsTank() ? $"{You(r)} {Was(r)} {Place(base.At(r, SecondHitAt))}." : $"{You(r)} had no Holy, {Place(base.At(r, SecondHitAt))}.");
        Step("Surprise Flare and Surprise Holy", MarksGoOffAt, $"Both marks go off. {You(FlareTank)} {Was(FlareTank)} to be at the north wall, {You(HolyTank)} invulnerable, and everyone else in the south.",
            r => r == FlareTank ? $"{You(r)} had Surprise Flare, {Place(base.At(r, MarksGoOffAt))}." : r == HolyTank ? $"{You(r)} had Surprise Holy, {Place(base.At(r, MarksGoOffAt))}."
                : $"{You(r)} {Was(r)} {Yalms(Vector2.Distance(base.At(r, MarksGoOffAt), base.At(FlareTank, MarksGoOffAt)))} from Surprise Flare.");
        for (var i = 0; i < swingsAt.Count; i++)
            SwingStep($"Fell Forces {i + 1}", swingsAt[i], i < SwingsForOne ? $"{You(HolyTank)} takes the tank stack alone, still invulnerable. The other two are shared as always." : "Three stacks at once, with both tanks in theirs again.");
        TagWhileHeld(StatusId.SurpriseFlare, Orange, _ => "Flare");
        TagWhileHeld(StatusId.SurpriseHoly, Light, _ => "Holy");
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.Flare or ActionId.ChaoticFlare or ActionId.FlareDiffusion => Fire,
        ActionId.Holy or ActionId.ChaoticHoly => Light,
        _ => IsFellForces(hit) ? Yellow : null,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(FirstHits) && At(f.Hit, FirstHitAt)) return InTheFirstHits(f);
        if (f.Is(ActionId.Holy)) return InTheSecondHits(f);
        if (f.Is(ActionId.ChaoticFlare)) return InTheSharedFlare(f);
        if (f.Is(ActionId.FlareDiffusion)) return TooCloseToTheFlare(f);
        if (f.Is(ActionId.ChaoticHoly)) return InSurpriseHoly(f);
        return SwungAtTheWrongTank(f) ?? FellForces(f, r => BackToTheStacks(r, f.HitTime));
    }

    private Finding? InTheFirstHits(Failure f)
    {
        IReadOnlyList<PullHit> On(PartyRole v, Func<PartyRole, Vector2> p) => First.Where(h => h.Aimed is { } on && Vector2.Distance(p(on), p(v)) <= h.Radius + Edge).ToList();
        bool Dies(PartyRole v, Func<PartyRole, Vector2> p) => On(v, p) is var hits && (hits.Count > 1 || !v.IsTank() && hits.Any(h => h.ActionId == ActionId.Flare));
        var by = WhoseFault(f.HitTime, First.Select(h => h.Aimed!.Value).Concat(f.Victims), p => f.Victims.Any(v => Dies(v, p)));
        if (by.Count == 0) return null;
        var near = f.Victims.SelectMany(v => On(v, r => base.At(r, f.HitTime)).Select(h => h.Aimed!.Value)).Concat(f.Victims).Except(by).OrderBy(r => Apart(by[0], r, f.HitTime)).Cast<PartyRole?>().FirstOrDefault();
        return Blame(f.HitTime, by, near is { } other ? $"{You(by)} {Was(by)} too close to {You(other)} for the first hits." : $"{You(by)} {Was(by)} too close to each other for the first hits.",
            $"{(f.Is(ActionId.Flare) && f.Victims.Any(v => !v.IsTank()) ? "Only a tank lives through a Flare." : "Two of these circles at once kill.")} Each one reaches {Yalms(BlastReach)}.", by.Select(r => FirstMove(r)));
    }

    private IReadOnlyList<PartyRole> NearestThree(Func<PartyRole, Vector2> p) => Living(SecondHitAt).OrderBy(r => p(r).LengthSquared()).Take(Holies).ToList();

    private Finding? InTheSecondHits(Failure f)
    {
        bool Dies(PartyRole v, Func<PartyRole, Vector2> p, IReadOnlyList<PartyRole> on)
            => on.Count(r => Vector2.Distance(p(r), p(v)) <= BlastReach + Edge) is var hits && (hits > 1 || hits == 1 && (v.IsTank() || TookFirst(v)));
        var by = WhoseFault(f.HitTime, Living(f.HitTime), p => NearestThree(p) is var on && Living(f.HitTime).Any(v => Dies(v, p, on)));
        if (by.Count == 0 && InSomebodyElsesFirstHoly(f) is { } before) return before;
        if (by.Count == 0) return DeadBy(f.HitTime) is { Count: > 0 } dead ? Follows(dead, "That left too few people to go in for the second Holies, so they went to somebody who couldn't take one.") : null;
        var wrong = by[0];
        var got = f.Hit.Aimed;
        if (by.All(TookFirst))
            return Blame(f.HitTime, by, $"{You(by)} {Was(by)} too close to Kefka for the second Holies.",
                $"They go to the three people closest to him{(got is { } on && by.Contains(on) ? $", and {You(on)} {Was(on)} one of them" : "")}. The first Holy had left {You(by)} weak to another one, so it killed {You(f.Victims)}.", by.Select(r => SecondMove(r)));
        if (by.All(r => !TookFirst(r) && !r.IsTank()) && by.Any(r => !NearestThree(who => base.At(who, f.HitTime)).Contains(r)))
            return Blame(f.HitTime, by, by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} {Was(by)} still on {Their(by)} way in when the second Holies came." : $"{You(by)} didn't go in to Kefka for the second Holies.",
                $"They go to the three people closest to him, and {(got is { } instead ? $"{You(instead)} got one instead" : "somebody else got one instead")}. {(f.Victims.Any(v => v.IsTank()) ? "On top of the shared Flare that kills." : "After the first one that kills.")}", by.Select(r => SecondMove(r)));
        return TwoOnOne(f, "the second Holies", r => SecondMove(r))
            ?? Blame(f.HitTime, by, $"{You(by)} {Was(by)} in the wrong place for the second Holies.", $"They go to the three people closest to Kefka and reach {Yalms(BlastReach)} around each. One of them hit {You(f.Victims)}.", by.Select(r => SecondMove(r)));
    }

    // One Holy more than it should be, which nobody dies of until the second ones are one person short.
    private Finding? InSomebodyElsesFirstHoly(Failure f)
    {
        var holies = First.Where(h => h.ActionId == ActionId.Holy && h.Aimed is not null).ToList();
        var extra = Everyone.Where(r => TookFirst(r) && !HadFirst(r)).ToList();
        if (extra.Count == 0) return null;
        var by = WhoseFault(FirstHitAt, holies.Select(h => h.Aimed!.Value).Concat(extra), p => extra.Any(v => holies.Any(h => Vector2.Distance(p(h.Aimed!.Value), p(v)) <= h.Radius + Edge)));
        if (by.Count == 0) return null;
        var near = holies.Where(h => h.Hits.Any(extra.Contains)).Select(h => h.Aimed!.Value).Concat(extra).Except(by).OrderBy(r => Apart(by[0], r, FirstHitAt)).Cast<PartyRole?>().FirstOrDefault();
        return Blame(FirstHitAt, by, near is { } other ? $"{You(by)} {Was(by)} too close to {You(other)} for the first hits." : $"{You(by)} {Was(by)} too close to each other for the first hits.",
            $"One Holy hit both, and that left one person too few who could still take a second one. So a second Holy went to {You(f.Hit.Aimed ?? f.Victim)} instead.", by.Select(FirstMove));
    }

    private Finding? InTheSharedFlare(Failure f)
    {
        if (f.Hit.Aimed is not { } holder) return null;
        if (!holder.IsTank()) return Follows(DeadBy(f.HitTime), $"With both tanks gone, the shared Flare went to {You(holder)}.");
        var others = f.Victims.Where(v => !v.IsTank()).ToList();
        if (others.Count == 0) return SharedHit(f, 2, "the shared Flare", r => SecondMove(r));
        var by = WhoseFault(f.HitTime, others.Append(holder), p => others.Any(v => Vector2.Distance(p(v), p(holder)) <= f.Hit.Radius + Edge));
        return by.Count == 0 ? null : Blame(f.HitTime, by, by.Contains(holder) ? $"{You(by)} brought the shared Flare onto {You(others)}." : $"{You(by)} {Was(by)} in the tanks' shared Flare.",
            "Only tanks live through it.", by.Select(r => SecondMove(r)));
    }

    private Finding? TooCloseToTheFlare(Failure f)
    {
        if (f.Hit.Aimed is not { } tank) return null;
        if (f.Victims.Contains(tank) && TookSecond(tank)) return WeakFromASecondHoly(f, tank);
        var by = WhoseFault(f.HitTime, f.Victims.Append(tank), p => f.Victims.Any(v => Vector2.Distance(p(v), p(tank)) <= DiffusionReach + Edge));
        if (by.Count == 0) return null;
        return Blame(f.HitTime, by, by.Contains(tank)
                ? OnTheWay(tank, f.HitTime) ? $"{You(tank)} {Was(tank)} still on {Their(tank)} way north when Surprise Flare went off." : $"Surprise Flare went off while {You(tank)} {Was(tank)} {Ground(base.At(tank, f.HitTime))}."
                : $"{You(by)} {Was(by)} too far north when Surprise Flare went off.",
            $"It explodes around {You(tank)} over more than half the arena, and it hit {You(f.Victims)}. Only tanks live through it.", by.Select(r => LastMove(r)));
    }

    private Finding WeakFromASecondHoly(Failure f, PartyRole tank)
        => DeadBy(f.HitTime) is { Count: > 0 } dead ? Follows(dead, $"One of the second Holies hit {You(tank)} as well, and that left {Them(tank)} too weak for {Their(tank)} own Surprise Flare.")
            : Blame(SecondHitAt, [tank], $"{You(tank)} {Was(tank)} too close to Kefka for the second Holies.", $"They go to the three people closest to him. The one that hit {You(tank)} left {Them(tank)} too weak for {Their(tank)} own Surprise Flare.", SecondMove(tank));

    private Finding? InSurpriseHoly(Failure f)
    {
        if (f.Hit.Aimed is not { } tank) return null;
        if (f.Victims.Contains(tank))
            return MarkedTwice(tank, $"It takes an invulnerability, and that killed {Them(tank)}.") ?? Blame(f.HitTime, [tank], $"{You(tank)} had no invulnerability up when Surprise Holy went off.", "Nothing else is enough for it.", LastMove(tank));
        var by = WhoseFault(f.HitTime, f.Victims.Append(tank), p => f.Victims.Any(v => Vector2.Distance(p(v), p(tank)) <= f.Hit.Radius + Edge));
        return by.Count == 0 ? null : Blame(f.HitTime, by, by.Contains(tank) ? $"{You(tank)} took Surprise Holy to {You(f.Victims.Except(by).ToList())}." : $"{You(by)} {Was(by)} right next to {You(tank)} when Surprise Holy went off.",
            "It kills everyone in it who isn't invulnerable.", by.Select(r => LastMove(r)));
    }

    // -- The tank swap --

    private Finding? SwungAtTheWrongTank(Failure f)
    {
        if (!f.Is(ActionId.FellForcesTanks) || f.Hit.Aimed is not { } on || !on.IsTank() || !f.Victims.Contains(on) || f.HitTime > swingsAt[SwingsForOne - 1] + SameHits || Marked(StatusId.SurpriseHoly) is not { } holy) return null;
        var swing = f.HitTime < (swingsAt[0] + swingsAt[1]) / 2f ? "first" : "second";
        if (on == holy)
            return MarkedTwice(holy, $"The {swing} Fell Forces then hit {Them(holy)} alone.") ?? Blame(f.HitTime, [holy], $"{You(holy)} took the {swing} Fell Forces alone without enough on {Them(holy)}.", "Two tanks share it at any other time. Alone it takes an invulnerability or nearly everything else a tank has.", LastMove(holy));
        if (!Alive(holy, f.HitTime)) return Follows([holy], $"So the {swing} Fell Forces came to {You(on)}, who had no invulnerability for it.");
        var alone = $"so the {swing} Fell Forces hit {Them(on)} alone and without an invulnerability.";
        if (Provoked(on, SecondHitAt, f.HitTime) is { } back && back > (Provoked(holy, 0f, f.HitTime) ?? 0f))
            return Blame(back, [on], $"{You(on)} provoked Kefka back too early.", $"He turned back to {You(on)}, {alone}", Do(on, f.HitTime,
                $"Leave Kefka to {You(holy)} after you've had Surprise Flare. When it has gone off at the north wall, come back in but stay beside {You(holy)}, not in the stack. {ComeBackIn}", WhyTheTanksSwap));
        return Provoked(holy, MarksAt, f.HitTime) is { } late
            ? Blame(late, [holy], $"{You(holy)} provoked Kefka too late.", $"He needs a moment to turn. He was still on {You(on)}, {alone}", LastMove(holy, "You were right to provoke Kefka, but do it sooner: as soon as you see Surprise Holy on you."))
            : Blame(MarksGoOffAt, [holy], $"{You(holy)} didn't provoke Kefka.", $"He was still on {You(on)}, {alone}", LastMove(holy, "Provoke Kefka as soon as you see Surprise Holy on you."));
    }

    // Surprise Holy on the same tank as in the last one, because the other took Kefka back in between.
    private Finding? MarkedTwice(PartyRole holy, string how)
        => lastOneEndedAt is { } ended && FlareTank is var other && other != holy && aggro.LastProvoke(other, ended, state.StartsAt + MarksAt) is not null
            ? Blame(MarksAt, [other], $"{You(other)} provoked Kefka back before this Maddening Orchestra.",
                $"The marks go by who he's on, so {You(holy)} got Surprise Holy a second time, with no invulnerability left for it. {how}",
                Do(other, MarksGoOffAt, $"Leave Kefka to {You(holy)} from one Maddening Orchestra to the next. The next marks then come the other way around: {You(holy)} {Verb(holy, "get", "gets")} Surprise Flare, you get Surprise Holy and still have your invulnerability for it, and that's when you provoke him.", WhyTheTanksSwap))
            : null;

    private float? Provoked(PartyRole tank, float after, float until) => aggro.LastProvoke(tank, state.StartsAt + after, state.StartsAt + until) - state.StartsAt;

    private string ComeBackIn => swingsAt.Count > SwingsForOne ? "After the second swing, go back into the stack for the third." : "After the second swing the next mechanic starts, and you can share stacks again.";
    private const string WhyTheTanksSwap = "The marks go by who Kefka is on: Surprise Flare to the tank he's looking at, Surprise Holy to the other. Surprise Holy needs an invulnerability, and that lasts long enough for the next two Fell Forces as well. So the tank with Surprise Holy provokes and takes those two alone, while the one with Surprise Flare is still on the way back from the wall. In the next Maddening Orchestra the roles are the other way around.";

    // -- What to do instead --

    private Fix FirstMove(PartyRole role)
    {
        var spot = Flat(strat.FirstSpot(role));
        return Do(role, FirstHitAt, role.IsTank()
                ? $"Stand {Ground(spot)}, with the other tank on the other side of north. Go there when you see the cast bar for Maddening Orchestra, and only move together when the first two circles have gone off."
                : $"Your own place for the first hits is {Ground(spot)}. Go there when you see the cast bar for Maddening Orchestra, and don't leave it until the first circles have gone off.",
            $"When the cast bar is over, each tank gets a Flare and three of the other six get a Holy. Nobody can see who it will be, so all eight need their own place, more than {Yalms(BlastReach)} from the next one. The tanks have the north to themselves, because nobody else lives through a Flare. Which place is whose is just agreed on beforehand.")
            with { Pictures = [Places("The first hits", "Everybody in a place of their own.", role, r => Flat(strat.FirstSpot(r)), FirstHitAt)] };
    }

    private Fix SecondMove(PartyRole role)
    {
        var spot = Flat(strat.SecondSpot(role));
        var start = role.IsTank() ? $"When the two Flares have gone off, step together: {Ground(spot)}. One more Flare comes to the tank Kefka is on, and you share it. Keep clear of the middle, because the second Holies go to whoever is closest to him."
            : TookFirst(role) ? $"You had been hit by a Holy, so run away from Kefka right after it, out to {Ground(spot)}. The second Holies go to the three people closest to him, and the first one leaves you weak to another."
            : $"You got no Holy the first time, so the second one is yours. When the first circles have gone off, go in to Kefka, {Ground(spot)}, with the other two who had none on either side of you and well apart from them.";
        return Do(role, SecondHitAt, role.IsTank() ? start : $"{start} When it has gone off, everyone goes south together.",
            "Of the six who aren't tanks, three get a Holy in the first hits and the other three in the second. The second ones go to whoever is closest to Kefka, so it's in your hands: hit once means out, not hit means in. The three who go in also need their distance from each other, because two Holies at once kill.")
            with { Pictures = [Places("The second hits", "Not hit yet: in. Already hit: out.", role, r => Flat(strat.SecondSpot(r)), SecondHitAt)] };
    }

    private Fix LastMove(PartyRole role, string? first = null)
    {
        var spot = Flat(strat.LastSpot(role));
        var text = role == Marked(StatusId.SurpriseFlare)
                ? $"You had Surprise Flare, so when the shared Flare has gone off, run straight to the north wall and stay there until the mark has gone off. Then come back in, but stay beside {You(HolyTank)}, not in the stack. {ComeBackIn}"
            : role == Marked(StatusId.SurpriseHoly)
                ? $"{first ?? "Have your invulnerability up before Surprise Holy goes off."} Share the next Flare with {You(FlareTank)}, stay {Ground(spot)} when {They(FlareTank)} run north, and use your invulnerability{(first is null ? "" : " before Surprise Holy goes off")}. Stay in front of Kefka with it and take the next two Fell Forces alone."
            : $"When the second Holies have gone off, run away from Kefka and the tanks, to {Ground(spot)}, close to everyone else who isn't a tank. Stay there until Surprise Flare has gone off in the north, and then go to your role's stack for Fell Forces.";
        return Do(role, MarksGoOffAt, text, role.IsTank() ? WhyTheTanksSwap
            : $"After the first hits each tank gets a mark. The one with Surprise Flare runs to the north wall, and it explodes {Yalms(DiffusionReach)} far, more than half the arena. So everyone else has to be all the way south, and the tank with Surprise Holy stays alone in between.")
            with { Pictures = [Places("The two marks", "Surprise Flare as far from the party as it gets.", role, r => Flat(strat.LastSpot(r)), MarksGoOffAt)] };
    }

    private Fix BackToTheStacks(PartyRole role, float hits)
        => Do(role, hits, role.IsTank() ? $"Be back in the stack for the third swing, {WhereTheyStack(role)}. The first two are for {You(HolyTank)} alone. When he has swung twice, step in."
                : $"When Surprise Flare and Surprise Holy have gone off, go straight back in from the south and stand {WhereTheyStack(role)}. Stay until he has swung {(swingsAt.Count == 3 ? "three times" : "twice")}.",
            HowFellForcesGo) with { Pictures = [SwingPicture(role, hits)] };

    private Picture Places(string title, string caption, PartyRole role, Func<PartyRole, Vector2> spot, float time)
        => WholeFloor(title, caption, spot(role), Everyone.Where(r => r != role).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, spot(r), r.IsTank() ? Fire : White) { Size = 0.9f, Label = ShortName(r) }), [BigX(base.At(role, time))]);
}

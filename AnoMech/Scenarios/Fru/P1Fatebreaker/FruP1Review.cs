using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// Whom he was on, who provoked him and whom each trail marked. Zero: where the phase's clock starts on the run's.
public sealed class FruP1TankRecord(Pull whole, FruTargets targets, float zero)
{
    public PartyRole? On(float time) => targets.On(time + zero);
    public float? LastProvoke(PartyRole by, float after, float until) => targets.LastProvoke(by, after + zero, until + zero) - zero;
    public PartyRole? Marked(float landsAt) => whole.HitsOf(ActionId.PowderMarkTrail).FirstOrDefault(h => MathF.Abs(h.Time - zero - landsAt) < 1f)?.Aimed;
}

// What more than one of the phase's mechanics has. Every time is the phase's.
public abstract class FruP1Review(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruP1TankRecord tanks) : FruReview(pull)
{
    protected const float Soon = 0.6f;
    private const float ConesEvery = 2.06f, ConeTurn = MathF.PI / 8f;
    private const float VulnerableFor = 14f;

    protected static readonly ReviewName Fatebreaker = Name("Fatebreaker", "The boss of this phase.");
    protected static readonly ReviewName Image = Name("image", "A see-through copy of the Fatebreaker. It can't be hit, but it attacks.");
    protected static readonly ReviewName CyclonicBreakName = Name("Cyclonic Break", "Eight cones, one at each player. They hit the same places again, then turn twice. In between, everyone takes a stack for two if the sword was red, or a spread if it was purple.");
    protected static readonly ReviewName PowderMarkTrailName = Name("Powder Mark Trail", "A tank buster on whoever has the Fatebreaker. It makes them weak to his swings and leaves a mark on them that explodes later.");
    protected static readonly ReviewName BurnMarkName = Name("Burn Mark", "The explosion of the mark that Powder Mark Trail leaves. It hits the tank who has it and whoever is closest to them, with a circle around each.");

    protected FruP1FatebreakerState State => state;
    protected FruP1FatebreakerMovementAi Strat => strat;
    protected Core.Scenarios.Rolls.Rolls<FruP1FatebreakerRolls> Rolls => state.Rolls;

    protected static PartyRole OtherTank(PartyRole tank) => tank == PartyRole.MainTank ? PartyRole.OffTank : PartyRole.MainTank;
    protected static Vector2 Bearing(float degrees) => TurnedBy(-Vector2.UnitY, float.DegreesToRadians(degrees));
    protected static string Word(FatebreakerElement element) => element == FatebreakerElement.Fire ? "fire" : "lightning";
    protected bool WeakToMagic(PartyRole role, float time) => Pull.Stacks(role, StatusId.MagicVulnerabilityUp, time) > 0;
    protected IReadOnlyList<PullHit> Around(float time, params uint[] actions) => Pull.HitsOf(actions).Where(h => MathF.Abs(h.Time - time) < Soon).ToList();

    protected void DrawHim() => Draw(new MapMark(MarkKind.Diamond, Pull.Frames.Count > 0 ? Pull.Frames[0].Time : 0f, Pull.End, Vector2.Zero, White) { Label = "Fatebreaker" });

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.FatebreakerAutoAttack or ActionId.PowderMarkTrail or ActionId.Blastburn or ActionId.BlastburnTowers => null,
        ActionId.CyclonicBreakSinsmoke or ActionId.SinboundFire or ActionId.BoundOfFaithSinsmoke => Yellow,
        ActionId.CyclonicBreakSinsmite or ActionId.SinboundThunder or ActionId.FallOfFaithSinsmite => Purple,
        ActionId.BurnMark => Red,
        _ => Orange,
    };

    // -- Cyclonic Break --

    protected static float ConesAt(float first, int wave) => first + ConesEvery * wave;

    protected void DescribeTheCones(CyclonicBreakKind kind, float first, string which)
    {
        var pairs = kind == CyclonicBreakKind.Pairs;
        Fact(which, pairs ? "stacks for two" : "a spread");
        Fact("Your direction for it", r => TrueDir(Bearing(strat.Clock(r))));
        if (pairs) Fact("Your partner for it", r => You(PartnerOf(r)));
        Step("Cones 1", ConesAt(first, 0), "One cone at each player. Nobody may stand in two.", r => ConesResult(r, first, 0));
        Step("Cones 2", ConesAt(first, 1), $"The same eight places again, and at the same time {(pairs ? "the stacks for two" : "the spread")}.", r => $"{ConesResult(r, first, 1)} {SharedResult(r, pairs, first)}");
        Step("Cones 3", ConesAt(first, 2), "All eight have turned clockwise, into the gaps from before.", r => ConesResult(r, first, 2));
        Step("Cones 4", ConesAt(first, 3), "They have turned once more, back onto the first places.", r => ConesResult(r, first, 3));
    }

    // Supports stand on cardinals and step back toward whoever stands before them.
    protected PartyRole PartnerOf(PartyRole role)
        => Everyone.First(r => r.IsDps() != role.IsDps() && MathF.Abs(MathF.IEEERemainder(strat.Clock(r) - strat.Clock(role) - (role.IsDps() ? 45f : -45f), 360f)) < 1f);

    private string ConesResult(PartyRole role, float first, int wave)
        => Around(ConesAt(first, wave), wave == 0 ? ActionId.CyclonicBreakFirst : ActionId.CyclonicBreakRest).Count(h => h.Hits.Contains(role)) switch
        {
            0 => $"No cone hit {You(role)}.",
            1 => $"One cone hit {You(role)}.",
            var n => $"{n} cones hit {You(role)}.",
        };

    private string SharedResult(PartyRole role, bool pairs, float first)
    {
        var on = Around(ConesAt(first, 1), ActionId.CyclonicBreakSinsmoke, ActionId.CyclonicBreakSinsmite).Where(h => h.Hits.Contains(role)).ToList();
        var with = on.SelectMany(h => h.Hits).Where(r => r != role).Distinct().ToList();
        return on.Count == 0 ? "" : with.Count > 0 ? $"{You(role)} shared {(pairs ? "a stack" : "the spread")} with {You(with)}." : pairs ? $"{You(role)} took a stack alone." : $"{You(role)} took the spread alone.";
    }

    protected Finding? CyclonicBreakMistake(Failure f, float first)
    {
        if (f.Is(ActionId.CyclonicBreakFirst)) return ConesOverlap(f, "the first cones", r => ConesMove(r, first, 0));
        if (f.Is(ActionId.CyclonicBreakRest)) return InALaterCone(f, first);
        if (f.Is(ActionId.CyclonicBreakSinsmoke)) return SharedHit(f, 2, "the stack for two", r => ConesMove(r, first, 1));
        return f.Is(ActionId.CyclonicBreakSinsmite) ? TwoOnOne(f, "the spread", r => ConesMove(r, first, 1)) : null;
    }

    private Finding? InALaterCone(Failure f, float first)
    {
        var wave = Math.Clamp((int)MathF.Round((f.HitTime - first) / ConesEvery), 1, 3);
        var name = $"the {Nth(wave)} cones";
        const string how = "The second cones hit the same places as the first, and after that they all turn clockwise by half a gap each time.";
        if (Stood(f, by => Paced(by, f.HitTime, $"{You(by)} moved before {name} had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way when {name} hit.", $"{You(by)} stood in one of {name}.", $"{You(by)} {Was(by)} in {name}."),
                r => ConesMove(r, first, wave), how) is { } stood) return stood;
        // On their own spot, so somebody else brought a cone there.
        var turns = wave - 1;
        if (OwnerOf(f.Hit, first, turns) is not { } owner) return null;
        var by = WhoseFault(first, [owner], p => f.Victims.Any(v => ConeFrom(f.Hit, p(owner), turns, At(v, f.HitTime))));
        return by.Count == 0 ? null : Blame(first, by, $"{You(by)} {Was(by)} {Ground(At(owner, first))} for the first cones, and that wasn't {Their(by)} direction.",
            $"Each cone goes where somebody stood at the start and turns from there. This one came around to {You(f.Victims)}.", by.Select(r => ConesMove(r, first, 0)));
    }

    // Whoever stood in that cone's direction when they were all aimed.
    private PartyRole? OwnerOf(PullHit cone, float first, int turns)
        => Living(first).Where(r => Pull.At(r, first).Alive).OrderBy(r => MathF.Abs(Aside(cone, TurnedFrom(cone.Centre, At(r, first), turns)))).Cast<PartyRole?>().FirstOrDefault();

    private static Vector2 TurnedFrom(Vector2 middle, Vector2 at, int turns) => middle + TurnedBy(at - middle, turns * ConeTurn);
    private static float Aside(PullHit cone, Vector2 point) => cone.Area is { } area ? MathF.IEEERemainder(MathF.Atan2(point.X - cone.Centre.X, point.Y - cone.Centre.Y) - area.Source.Rotation, MathF.Tau) : MathF.PI;
    private static bool ConeFrom(PullHit cone, Vector2 aim, int turns, Vector2 target) => cone.CoversFrom(TurnedFrom(cone.Centre, aim, turns), target);

    // -- Powder Mark Trail --

    protected void TrailStep(float landsAt)
        => Step("Powder Mark Trail", landsAt, "A tank buster on whoever has him. It leaves a mark that explodes later.", r => tanks.Marked(landsAt) is not { } marked ? "It hit nobody."
            : marked == r ? $"It hit {You(r)}, and {You(r)} had the mark." : $"It hit {You(marked)}.");

    protected void BurnMarkStep(float landsAt, float explodesAt)
        => Step("Burn Mark", explodesAt, "The mark explodes on whoever has it and on whoever is closest to them. Both have to be tanks.", r =>
            Around(explodesAt, ActionId.BurnMark).Count(h => h.Hits.Contains(r)) switch
            {
                0 => tanks.Marked(landsAt) is { } marked && marked != r && Alive(marked, explodesAt) ? $"{You(r)} {Was(r)} {Yalms(Apart(r, marked, explodesAt))} from {You(marked)}." : $"It didn't hit {You(r)}.",
                1 => $"One explosion hit {You(r)}.",
                _ => $"Both explosions hit {You(r)}.",
            });

    protected void DrawTheMark(float landsAt, float explodesAt)
    {
        if (tanks.Marked(landsAt) is { } marked) Tag(landsAt, explodesAt + Soon, marked, Red, "mark");
    }

    protected Finding? TankMistake(Failure f, float landsAt, float explodesAt)
    {
        if (f.Is(ActionId.PowderMarkTrail)) return NotEnoughForTheTrail(f, landsAt);
        if (f.Is(ActionId.FatebreakerAutoAttack)) return NoSwap(f, landsAt);
        return f.Is(ActionId.BurnMark) ? BadBurnMark(f, landsAt, explodesAt) : null;
    }

    private Finding? NotEnoughForTheTrail(Failure f, float landsAt)
    {
        if (!f.Victim.IsTank()) return NoTanksLeft(f, "Powder Mark Trail");
        return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} took Powder Mark Trail with too little up.", "It hits harder than a tank can take without a big cooldown.", f.Victims.Select(r => TrailMove(r, landsAt)));
    }

    private static Finding? NoTanksLeft(Failure f, string what)
        => new Finding.Follows([PartyRole.MainTank, PartyRole.OffTank], $"With no tank left, {what} went to {You(f.Victims)}.");

    // They were to go invulnerable for that trail and keep him.
    private bool WasToKeepHim(PartyRole role, float landsAt)
        => tanks.Marked(landsAt) == role && role == (landsAt < 60f ? PartyRole.MainTank : State.Tanks.HasHimBetween) && (landsAt < 60f ? State.Tanks.First : State.Tanks.Second) == P1Trail.InvulnerableAndKeepsHim;

    // His swings kill a tank who still has the vulnerability from the trail.
    private Finding? NoSwap(Failure f, float landsAt)
    {
        var victim = f.Victim;
        if (!victim.IsTank()) return NoTanksLeft(f, "his next swing");
        var other = OtherTank(victim);
        if (!Alive(other, f.HitTime) && !WasToKeepHim(victim, landsAt)) return Follows([other], $"That left nobody to take him off {You(victim)} after Powder Mark Trail, and his next swing killed {Them(victim)}.");
        var how = $"Powder Mark Trail makes a tank weak to his swings for a while, and the next one killed {You(victim)}.";
        var (back, pressed) = (tanks.LastProvoke(victim, landsAt, f.HitTime), tanks.LastProvoke(other, landsAt - 5f, f.HitTime));
        if (back is { } again && again > (pressed ?? float.MinValue) && f.HitTime - landsAt < VulnerableFor)
            return Blame(again, [victim], $"{You(victim)} took him back too soon after Powder Mark Trail.", how, SwapMove(victim, landsAt));
        if (WasToKeepHim(victim, landsAt))
            return FruInvulnerability.WasUp(Pull, victim, landsAt)
                ? Blame(landsAt, [victim], $"{You(victim)} went invulnerable too early for Powder Mark Trail.", $"The trail makes a tank weak to his swings for a while. {Your(victim)} invulnerability ran out before his next ones came, and one of them killed {You(victim)}.", TrailMove(victim, landsAt))
                : Blame(landsAt, [victim], $"{You(victim)} didn't go invulnerable for Powder Mark Trail.", $"The plan was that {You(victim)} would, and then keep him. The trail makes a tank weak to his swings for a while, and the next one killed {You(victim)}.", TrailMove(victim, landsAt));
        return pressed is { } late && tanks.On(f.HitTime) == victim
            ? Blame(late, [other], $"{You(other)} provoked him too late after Powder Mark Trail.", how, SwapMove(other, landsAt))
            : Blame(landsAt, [other], $"{You(other)} didn't provoke him after Powder Mark Trail.", how, SwapMove(other, landsAt));
    }

    private Finding? BadBurnMark(Failure f, float landsAt, float explodesAt)
    {
        if (tanks.Marked(landsAt) is not { } marked) return null;
        var living = Living(f.HitTime);
        PartyRole? Closest(Func<PartyRole, Vector2> p) => living.Where(r => r != marked).OrderBy(r => Vector2.Distance(p(r), p(marked))).Cast<PartyRole?>().FirstOrDefault();
        bool Reaches(Func<PartyRole, Vector2> p, PartyRole? on, PartyRole who) => on is { } centre && Vector2.Distance(p(who), p(centre)) <= f.Hit.Radius + Edge;
        var hurt = f.Victims.Where(v => !v.IsTank()).ToList();
        if (hurt.Count == 0)
        {
            if (!Alive(OtherTank(f.Victim), f.HitTime)) return Follows([OtherTank(f.Victim)], $"That left {You(f.Victim)} alone with the mark.");
            return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} took both explosions of the mark with nothing up.", "One of them is fine for a tank, but two at once need a cooldown.", f.Victims.Select(r => BurnMarkMove(r, explodesAt)));
        }
        var by = WhoseFault(f.HitTime, living, p => hurt.Any(v => Reaches(p, marked, v) || Reaches(p, Closest(p), v)));
        if (by.Count == 0) return DeadBy(f.HitTime).Where(r => r.IsTank()).ToList() is { Count: > 0 } dead ? Follows(dead, $"That left no second tank for the mark, so it exploded on {You(hurt)}.") : null;
        var closest = Closest(r => At(r, f.HitTime));
        var what = by.Contains(marked) ? $"{You(marked)} took the mark too close to {You(hurt)}."
            : closest is { } near && !near.IsTank() ? by.All(r => r.IsTank()) ? $"{You(by)} {Verb(by, "weren't", "wasn't")} the closest to {You(marked)} when the mark exploded." : $"{You(by)} {Was(by)} closer to {You(marked)} than {You(OtherTank(marked))} when the mark exploded."
            : by.All(r => r.IsTank()) ? $"{You(by)} stood too close to {You(hurt)} when the mark exploded." : $"{You(by)} {Was(by)} too close to the tanks when the mark exploded.";
        return Blame(f.HitTime, by, what, $"It explodes on {You(marked)} and on whoever is closest to {Them(marked)}, {Yalms(f.Hit.Radius)} around each, and only a tank lives through it.", by.Select(r => BurnMarkMove(r, explodesAt)));
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    // What tells everyone to take their direction for these cones.
    protected abstract string ConesSignal { get; }

    protected const string ConesRule = "The cones come four times. First there's one at each player, then the same eight places get hit again, and then all of them turn clockwise by half a gap, twice. So it's in your direction, into the gap, back, and into the gap again, each time as soon as the cones have hit.";

    protected Fix ConesMove(PartyRole role, float first, int wave)
    {
        var (start, spot) = (SpotOf(role, ConesAt(first, 0)), SpotOf(role, ConesAt(first, wave)));
        var pairs = Around(ConesAt(first, 1), ActionId.CyclonicBreakSinsmoke).Count > 0;
        var second = SpotOf(role, ConesAt(first, 1));
        var shares = Everyone.Where(r => r != role && MathF.Abs(Turned(second, SpotOf(r, ConesAt(first, 1)))) < MathF.PI / 12f).ToList();
        var alone = shares is [var other, ..] ? $", and stay {(SpotOf(other, ConesAt(first, 1)).Length() > second.Length() ? "close in" : "far out")}. {You(other)} comes to the same gap and stays {(SpotOf(other, ConesAt(first, 1)).Length() > second.Length() ? "far out" : "close in")}, so the spreads don't touch" : ", and be alone there for the spread";
        var gap = $"the gap on your {(Turned(start, SpotOf(role, ConesAt(first, 1))) > 0f ? "left" : "right")} as you look at the middle";
        return Do(role, ConesAt(first, wave), wave switch
        {
            0 => $"{ConesSignal}, go {Ground(start)}, and stand still until the first cones have hit. That direction is yours alone, so none of the other seven should be in it.",
            1 => $"Your direction was {Dir(start)}. As soon as the first cones have hit, step into {gap}{(pairs ? $". {You(PartnerOf(role))} comes to the same gap, and you share the stack there" : alone)}. Stay until the second cones have hit.",
            2 => $"You were in the gap for the second cones. As soon as they have hit, step out of it again: {Ground(spot)}. The third ones go through all the gaps from before.",
            _ => $"As soon as the third cones have hit, step into the next gap: {Ground(spot)}. The last ones hit the first eight places again.",
        }, ConesRule);
    }

    private const string TrailRule = "Powder Mark Trail makes the tank it hits weak to his swings, so the other tank takes him over. It also leaves a mark that explodes when the debuff runs out, on whoever has it and on whoever is closest to them. That's why both tanks stand together for it, away from everyone else.";

    private const string KeepRule = "Powder Mark Trail makes the tank it hits weak to his swings, but nothing gets through an invulnerability. One that covers the trail and his next two swings means nobody has to take him over. The trail also leaves a mark that explodes when the debuff runs out, on whoever has it and on whoever is closest to them. That's why both tanks stand together for it, away from everyone else.";

    protected Fix TrailMove(PartyRole role, float landsAt)
        => WasToKeepHim(role, landsAt) ? Do(role, landsAt, "Keep your invulnerability for Powder Mark Trail. Press it when the cast bar is about half full, so it's up when the bar finishes and still there for his next two swings.", KeepRule)
            : Do(role, landsAt, "When you see the cast bar for Powder Mark Trail, press your big cooldown together with a smaller one, or your invulnerability. It has to be up when the bar finishes.", TrailRule);

    protected Fix SwapMove(PartyRole role, float landsAt)
        => Do(role, landsAt, tanks.LastProvoke(role, landsAt, landsAt + VulnerableFor) is not null && tanks.Marked(landsAt) == role
            ? $"Leave him to {You(OtherTank(role))} after Powder Mark Trail. Only take him back once the vulnerability has run out."
            : $"When you see the cast bar for Powder Mark Trail, provoke him. It still hits {You(OtherTank(role))}, because he picks his target when the bar starts, and the swings after it go to you.", TrailRule);

    protected Fix BurnMarkMove(PartyRole role, float explodesAt)
    {
        var place = Ground(SpotOf(role, explodesAt));
        var marked = Around(explodesAt, ActionId.BurnMark).FirstOrDefault()?.Aimed ?? PartyRole.MainTank;
        return Do(role, explodesAt, !role.IsTank() ? $"Watch which tank has the mark. Until it has exploded, stay at your own place, {place}, and let the other tank be the one closest to them."
            : role == marked ? $"You had the mark. Before its debuff runs out, be {place}, with {You(OtherTank(role))} close by and nobody else. Have a cooldown up if the two of you stand together."
            : $"{You(marked)} had the mark. Before its debuff runs out, be the closest one to them: {place}. Everyone else stays away from both of you.", TrailRule);
    }
}

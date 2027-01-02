using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob;

// What more than one of the phases has. `Zero`: where the phase's clock starts on the run's.
public abstract class UcobReview(Pull pull, string region, float zero) : MechanicReview(pull)
{
    protected const float Soon = 0.6f;
    private const float OnAMark = 1.8f, NextToAMark = 5.5f, AtTheEdge = 3.5f, StoodStill = 1.5f, Left = 2.5f;

    protected static readonly ReviewName Twintania = Name("Twintania", "The dragon you fight in the first phase. She comes back later with the others.");
    protected static readonly ReviewName Nael = Name("Nael", "The boss of the second phase. She comes back later with the others.");
    protected static readonly ReviewName Plummet = Name("Plummet", "Twintania's wide cone, straight in front of her, about 12 yalms long. It has no cast bar, and only tanks survive it.");
    protected static readonly ReviewName TwisterName = Name("Twister", "Tornadoes that come up right where some of the players stand at one moment. You only see them a moment later, and whoever touches one dies.", "twister");
    protected static readonly ReviewName LiquidHellName = Name("Liquid Hell", "Five pools, one after another, all at the feet of the same player. Each one reaches 6 yalms. It starts to burn a moment after you see it.");
    protected static readonly ReviewName OrbName = Name("orb", "It flies slowly at the player it belongs to and goes off on the first person it touches, 8 yalms around.");
    protected static readonly ReviewName HatchName = Name("Hatch", "What an orb does when it touches somebody.");
    protected static readonly ReviewName NeurolinkName = Name("neurolink", "A circle Twintania drops on the floor under herself, 2 yalms around. Inside one you survive an orb.", "Neurolink");
    protected static readonly ReviewName GenerateName = Name("Generate", "Twintania's cast that makes an orb for each marked player.");
    protected static readonly ReviewName HypersensitivityName = Name("Mana Hypersensitivity", "The debuff an orb leaves on everyone it hits in a neurolink. Another orb before it runs out is deadly.");
    protected static readonly ReviewName DeathSentenceName = Name("Death Sentence", "Twintania's big tank buster. It leaves Slashing Resistance Down.");
    protected static readonly ReviewName SlashingName = Name("Slashing Resistance Down", "The debuff from Death Sentence. Anything from Twintania kills you while you have it.");

    protected bool IsNa => region == "NA";
    protected bool IsJp => region == "JP";
    protected bool IsEu => region == "EU";
    protected string ByRegion(string na, string jp, string eu) => IsNa ? na : IsJp ? jp : eu;

    protected override float ArenaRadius => Geometry.P5ArenaRadius;

    // On the pull's clock.
    protected float On(float phaseTime) => phaseTime + zero;
    protected float InPhase(float pullTime) => pullTime - zero;

    private IReadOnlyList<(Vector2 At, string Name)> floorMarks = [];

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        floorMarks = placed.Select(w => (new Vector2(w.X, w.Z), $"waymark {MarkName(w.Slot)}")).ToList();
        return base.Build(scenario, strat, placed);
    }

    // Three of each region's waymarks are close in, one may be in the middle, and none of them are on a circle.
    protected override string Ground(Vector2 at)
    {
        var near = floorMarks.OrderBy(m => Vector2.Distance(m.At, at)).FirstOrDefault();
        var away = near.Name is null ? float.MaxValue : Vector2.Distance(near.At, at);
        if (away < OnAMark) return $"on {near.Name}";
        if (at.Length() < 1.5f) return "in the middle";
        if (at.Length() > ArenaRadius - AtTheEdge) return $"at the edge, {TrueDir(at)}{(away < NextToAMark ? $", next to {near.Name}" : "")}";
        if (away < NextToAMark) return $"{(away < 3f ? "right" : "a few steps")} {TrueDir(at - near.At)} of {near.Name}";
        return at.Length() < 6f ? $"a few steps {TrueDir(at)} of the middle" : $"{TrueDir(at)} of the middle, {(at.Length() > 14f ? "most of the way" : "about halfway")} to the edge";
    }

    // The waymark there, for a spot that is one.
    protected string Mark(Vector2 at) => floorMarks.Where(m => Vector2.Distance(m.At, at) < 2.5f).OrderBy(m => Vector2.Distance(m.At, at)).Select(m => m.Name).FirstOrDefault() ?? $"the spot {Ground(at)}";

    protected static Vector2 Flat(Vector3 at) => new(at.X, at.Z);
    protected static PartyRole OtherTank(PartyRole tank) => UcobTanks.Other(tank);
    protected bool Has(PartyRole role, ushort status, float time) => Pull.Stacks(role, status, time) > 0;
    protected IReadOnlyList<PullHit> Around(float time, params uint[] actions) => Pull.HitsOf(actions).Where(h => MathF.Abs(h.Time - time) < Soon).ToList();
    protected static string Seats(params IEnumerable<PartyRole> roles) => Join(roles.Select(ShortName).ToList());

    protected void Boss(float from, float until, Vector2 at, string name) => Draw(new MapMark(MarkKind.Diamond, from, until, at, White) { Label = name });

    protected sealed override Finding? Explain(Failure f)
    {
        if (f.Is(0, ActionId.TwisterBurst, ActionId.LiquidHell) && ThrownByATwister(f) is { } thrown) return thrown;
        var found = ExplainPhase(f) ?? (f.Is(0) ? Wall(f) : null);
        return found is null || MadeRoom(found, f) ? Aftermath(f) ?? found : found;
    }

    protected static readonly ushort[] LimitBreaks = [StatusId.LastBastion, StatusId.LandWaker, StatusId.DarkForce, StatusId.GunmetalSoul];
    protected bool LimitBreakUp(float pullTime) => Everyone.Any(r => LimitBreaks.Any(s => Has(r, s, pullTime)));

    // What a tank does wrong here often has nothing to do with where anyone stands.
    private static readonly uint[] OnATank =
        [ActionId.TwintaniaAutoAttack, ActionId.NaelAutoAttack, ActionId.AutoAttack, ActionId.Plummet, ActionId.DeathSentence, ActionId.BahamutsClaw, ActionId.Ravensbeak, ActionId.DalamudDive, ActionId.FlareBreath, ActionId.Flatten, ActionId.TempestWing,
            ActionId.CalamitousBlaze, ActionId.AkhMorn, ActionId.AkhMornAgain];
    private const float FarAway = 4f;

    // Whoever it blames stood where they should, and somebody else was far off right before or is missing.
    private bool MadeRoom(Finding found, Failure f)
        => !f.Is(OnATank) && found is Finding.Blame { Mistake.By: { Count: > 0 } by }
            && (by.All(r => FarthestOff(r, f.HitTime).Off <= 2f * OnSpot) && Strayed(Everyone, f.HitTime, FarAway) is [var other] && !by.Contains(other)
                || by.All(r => f.Victims.Contains(r) && Off(r, f.HitTime) <= OnSpot) && DeadBy(f.HitTime).Except(f.Victims).Any());

    private const float LooksBack = 12f;

    // The bots make room for whoever is off their place, so by the time it hits nobody may look wrong anymore.
    protected IReadOnlyList<PartyRole> Strayed(IEnumerable<PartyRole> involved, float time, float least = 2f * OnSpot)
        => involved.Distinct().Where(r => Alive(r, time)).Select(r => (Role: r, Off: FarthestOff(r, time).Off)).Where(r => r.Off > least).OrderByDescending(r => r.Off).Select(r => r.Role).Take(1).ToList();

    private (float At, float Off) FarthestOff(PartyRole role, float time)
        => Enumerable.Range(0, (int)(LooksBack / 0.25f)).Select(i => MathF.Max(0f, time - i * 0.25f)).Select(t => (t, Off(role, t))).MaxBy(x => x.Item2);

    private Finding? Aftermath(Failure f)
    {
        if (DeadBy(f.HitTime).Except(f.Victims).ToList() is { Count: > 0 } dead) return Follows(dead, $"The others had to go on without {(dead.Count > 1 ? "them" : Them(dead[0]))}, and that killed {You(f.Victims)}.");
        if (Strayed(Everyone, f.HitTime, OnSpot) is not [var by]) return null;
        var (at, _) = FarthestOff(by, f.HitTime);
        return Blame(at, [by], $"{You(by)} {Verb(by, "weren't", "wasn't")} on {Their(by)} own place, and the others had to work around {Them(by)}.", $"A moment later that killed {You(f.Victims)}.",
            Do(by, at, $"As soon as you notice that you're off your place, go back to it. At that moment it was {Ground(SpotOf(by, at))}.", "Everyone's place here depends on where the others are. When one of you is somewhere else, the next hit often lands on somebody who did nothing wrong."));
    }

    // Whoever is in something that lands where it lands is the one who stood wrong, also when their own place moved into it.
    protected new Finding Stood(Failure f, Func<IReadOnlyList<PartyRole>, string> what, Func<PartyRole, Fix> fix, string how = "")
    {
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        if (by.Count == 0) by = f.Victims.ToList();
        return Blame(f.HitTime, by, what(by), how, by.Select(fix));
    }

    protected new Finding Stood(Failure f, string what, Func<PartyRole, Fix> fix, string how = "") => Stood(f, by => what.Replace("$", You(by)).Replace("#", Was(by)), fix, how);

    protected abstract Finding? ExplainPhase(Failure f);

    // -- Twisters --

    // Whoever touches one is dead already, and everyone near them was thrown.
    private Finding? ThrownByATwister(Failure f) => ThrownByATwister(f.Victims, f.HitTime, f.Is(0) ? "into the edge of the arena" : f.Is(ActionId.LiquidHell) ? "into a pool" : "into another one");

    private Finding? ThrownByATwister(IReadOnlyList<PartyRole> who, float time, string into)
        => Pull.HitsOf(ActionId.TwisterBurst).LastOrDefault(h => h.Time < time && time - h.Time < 2.5f && h.Aimed is { } touched && !who.Contains(touched) && who.Any(h.Hits.Contains)) is { Aimed: { } by }
            ? Follows([by], $"It threw {You(who)} {into}.") : null;

    // `locked`: when the spots were taken, which is when the bar is full. `signal`: what tells them to walk. `walk`: where to.
    protected Finding Twisted(Failure f, float locked, string signal, Func<PartyRole, string> walk, string rule)
    {
        var (who, at) = (f.Victim, f.Hit.Caster);
        var mine = Vector2.Distance(At(who, locked), at) < 1.2f;
        var wentAway = mine && Enumerable.Range(0, 30).Select(i => locked + i * 0.2f).Where(t => t < f.HitTime).Any(t => Vector2.Distance(At(who, t), at) > Left);
        var walked = Vector2.Distance(At(who, locked - 1f), At(who, locked)) > StoodStill;
        var where = Ground(at);
        Fix Tip(string first) => Do(who, locked, $"{first} {signal} {walk(who)}", rule);
        if (wentAway)
            return Blame(f.HitTime, [who], $"{You(who)} went back into {Their(who)} own twister, {where}.", "Whoever touches one dies.",
                Tip("Once you've walked away, don't go back the same way. Go around the spot where you were when the bar was full, because that's where yours is."));
        if (mine && walked)
            return Blame(locked, [who], $"{You(who)} stopped walking as soon as Twister was done.", $"A twister came up right where {They(who)} stopped.",
                Tip("You walked at the right time. Keep walking until you see the twisters, even though the bar is already gone."));
        if (mine)
            return Blame(locked, [who], $"{You(who)} stood still when Twister finished.", $"A twister came up right under {Them(who)}.", Tip("Be on the move when the bar is full, and keep going until you see the twisters."));
        return Blame(f.HitTime, [who], $"{You(who)} walked into a twister, {where}.", "Whoever touches one dies.",
            Tip("After the bar, look for the twisters first and then walk between them, with about 3 yalms on each side. They disappear after a while, so you can also just wait."));
    }

    // -- Tanks --

    protected sealed record Trade(string Boss, uint Swing, uint Buster, string BusterName, string Debuff, ushort Status, string Place, uint Claw = 0);

    // An auto-attack or a buster on the tank the last one left weak, or on somebody else with no tank left.
    protected Finding? Traded(Failure f, Trade trade)
    {
        if (!f.Is(trade.Swing, trade.Buster) && !(trade.Claw != 0 && f.Is(trade.Claw))) return null;
        var others = f.Victims.Where(v => !v.IsTank()).ToList();
        if (others.Count > 0)
            return DeadBy(f.HitTime).Where(r => r.IsTank()).ToList() is { Count: > 0 } gone ? Follows(gone, $"With no tank on her, {trade.Boss} went after {You(others)}.") : null;
        var weak = f.Victim;
        var other = OtherTank(weak);
        if (!Has(weak, trade.Status, f.HitTime)) return f.Is(trade.Buster) ? TooLittleUp(f, trade.BusterName) : f.Is(trade.Swing) ? null : TooLittleUp(f, "Bahamut's Claw", hasBar: false);
        if (!Alive(other, f.HitTime)) return Follows([other], $"Nobody was left to take {trade.Boss} from {You(weak)} after {trade.BusterName}.");
        return Blame(f.HitTime, [other], $"{You(other)} didn't take {trade.Boss} from {You(weak)} after {trade.BusterName}.",
            $"{You(weak)} still had {trade.Debuff}, and her next hit killed {Them(weak)}.", TakesHer(other, f.HitTime, trade));
    }

    private Fix TakesHer(PartyRole tank, float time, Trade trade)
        => Do(tank, time, $"When {trade.BusterName} has hit the other tank, Provoke right away. Don't wait to see her turn first. {trade.Place}",
            $"{trade.BusterName} leaves {trade.Debuff} on whoever takes it, and everything she does to that tank kills until it's gone. It runs out before the next {trade.BusterName}, so the two of you trade after every one.");

    protected Finding TooLittleUp(Failure f, string buster, bool hasBar = true, string her = "her")
        => Blame(f.HitTime, f.Victims, $"{You(f.Victims)} took {buster} without enough mitigation.", "It takes more than a tank's whole HP if nothing is up.",
            f.Victims.Select(v => Do(v, f.HitTime, $"{buster} was on you because you had {her}. {(hasBar ? "Press a big cooldown while the cast bar is still running, so it's up before the bar is full." : "It has no cast bar, so your cooldown has to be up before it comes.")}",
                hasBar ? $"It's on whoever has {her} when the bar starts. Taking {her} away during the bar doesn't change that. So when it's your turn, keep a big cooldown for it."
                    : "It always comes at the same point of the phase. Learn what comes right before it, and press your cooldown then.")));

    // Her cone: turned in by the tank, or walked into.
    protected Finding? InFront(Failure f, string place, Func<PartyRole, string> home, PartyRole meant, Trade trade)
    {
        var others = f.Victims.Where(v => !v.IsTank()).ToList();
        if (others.Count == 0) return TooLittleUp(f, Plummet.Name, hasBar: false);
        if (f.Hit.Aimed is not { } tank) return null;
        if (tank.IsTank() && tank != meant && Alive(meant, f.HitTime) && !others.Any(v => f.Hit.CoversFrom(SpotOf(meant, f.HitTime), At(v, f.HitTime))))
            return Blame(f.HitTime, [meant], $"{You(meant)} hadn't taken Twintania from {You(tank)} after {trade.BusterName}.", $"So she was still turned toward {You(tank)}, and {You(others)} {Was(others)} in front of her for Plummet.", TakesHer(meant, f.HitTime, trade));
        var by = WhoseFault(f.HitTime, others.Append(tank), p => others.Any(v => f.Hit.CoversFrom(p(tank), p(v))));
        if (by.Count == 0) by = Strayed(others.Append(tank), f.HitTime);
        if (by.Count == 0) return null;
        if (by.Contains(tank))
            return Blame(f.HitTime, [tank], $"{You(tank)} had Twintania turned toward {You(others)} for Plummet.", "It hits everything in a wide cone in front of her, and only tanks survive it.",
                Do(tank, f.HitTime, $"When you have her, stand between her and the edge the whole time. {place}", "She always looks at the tank who has her, and Plummet has no cast bar. So she has to look away from the party all the time, also while you step out of something or move her."));
        return Blame(f.HitTime, others, $"{You(others)} {Was(others)} in front of Twintania when she used Plummet.", "It hits everything in a wide cone in front of her, and only tanks survive it.",
            others.Select(v => Do(v, f.HitTime, $"Cross behind Twintania, never in front of her. {home(v)}", "Plummet has no cast bar, so there's nothing to react to. The side she looks at, where the tank is, is never safe for you.")));
    }

    // -- Orbs --

    // `mine`: who the orbs belonged to, in the order of their neurolinks.
    protected Finding? WentOff(Failure f, IReadOnlyList<PartyRole> mine, Func<PartyRole, string> link, Func<PartyRole, Fix> intoTheLink, Func<PartyRole, Fix> outOfTheWay)
    {
        // Whoever it goes off on inside a neurolink lives through it.
        PartyRole Touched(PullHit orb) => Everyone.Where(r => Alive(r, orb.Time - 0.1f)).MinBy(r => Vector2.Distance(At(r, orb.Time), orb.Caster));
        var outside = f.Is(ActionId.Hatch) && f.Victims.Contains(Touched(f.Hit));
        if (f.Is(ActionId.Hatch) && !outside)
        {
            var near = f.Victims.Where(v => !mine.Contains(v)).ToList();
            if (near.Count == 0 || near.Count < f.Victims.Count) near = f.Victims.ToList();
            return Blame(f.HitTime, near, $"{You(near)} {Was(near)} too close to a neurolink when the orb went off in it.", "The orb hits everyone within 8 yalms, and only those inside the circle survive it.", near.Select(outOfTheWay));
        }
        if ((outside ? f.Hit : Pull.HitsOf(ActionId.Hatch).LastOrDefault(h => h.Time < f.HitTime && f.HitTime - h.Time < 1.2f && Vector2.Distance(h.Caster, f.Hit.Caster) < 2f)) is not { } orb)
        {
            var late = mine.Where(r => Alive(r, f.HitTime)).OrderBy(r => Vector2.Distance(At(r, f.HitTime), f.Hit.Caster)).Take(1).ToList();
            return late.Count == 0 ? Follows(mine.Where(r => !Alive(r, f.HitTime)).ToList(), "Nobody was left to take the orb, and then it goes off on everyone.")
                : Blame(f.HitTime, late, $"{You(late)} ran from {Their(late)} orb until it went off by itself.", "An orb that nobody takes kills the whole party.", late.Select(intoTheLink));
        }
        var touched = Touched(orb);
        if (ThrownByATwister([touched], orb.Time, "into an orb") is { } thrown) return thrown;
        if (!mine.Contains(touched) && Off(touched, orb.Time) <= OnSpot && mine.Where(r => Alive(r, orb.Time) && Off(r, orb.Time) > 2f * OnSpot).OrderByDescending(r => Off(r, orb.Time)).Take(1).ToList() is { Count: > 0 } missing)
            return Blame(orb.Time, missing, $"{You(missing)} {Verb(missing, "weren't", "wasn't")} in {Their(missing)} neurolink, and {Their(missing)} orb reached {You(touched)} first.", "An orb goes off on the first person it touches. Outside a neurolink, that kills the whole party.", missing.Select(intoTheLink));
        if (!mine.Contains(touched))
            return Blame(orb.Time, [touched], $"{You(touched)} got in the way of somebody else's orb.", "An orb goes off on the first person it touches. Outside a neurolink, that kills the whole party.", outOfTheWay(touched));
        if (Has(touched, StatusId.ManaHypersensitivity, orb.Time - 0.05f) && Vector2.Distance(At(touched, orb.Time), SpotOf(touched, orb.Time)) > OnSpot)
            return Blame(orb.Time, [touched], $"{You(touched)} {Was(touched)} in the same neurolink as the other orb.", $"The first one left Mana Hypersensitivity on {Them(touched)}, and the second one then killed everybody.", intoTheLink(touched));
        var spot = $"{link(touched)}";
        return Blame(orb.Time, [touched], LeftEarly(touched, orb.Time) ? $"{You(touched)} left {spot} before the orb reached {Them(touched)}." : OnTheWay(touched, orb.Time) ? $"The orb reached {You(touched)} before {They(touched)} were in {spot}."
            : $"{You(touched)} took {Their(touched)} orb outside of {spot}.", "An orb that goes off on somebody outside a neurolink kills the whole party.", intoTheLink(touched));
    }

    // -- The beam six have to share --

    protected Finding? Beam(Failure f, Func<PartyRole, Fix> fix)
    {
        const int needs = 6;
        const string name = "the Thermionic Beam";
        // Whoever it was on went away from a stack that was there.
        if (f.Hit.Aimed is { } on && f.Hit.Hits.Count < needs / 2 && Off(on, f.HitTime) > 2f * OnSpot && Everyone.Count(r => r != on && Alive(r, f.HitTime) && Off(r, f.HitTime) <= 2f * OnSpot) >= needs - 1)
            return Blame(f.HitTime, [on], $"{You(on)} {Verb(on, "weren't", "wasn't")} in the stack for {name}, and it was on {Them(on)}.", $"It needs {needs} people and got {f.Hit.Hits.Count}.", fix(on));
        return SharedHit(f, needs, name, fix);
    }

    // -- Hits only one person survives --

    // `also`: what else has to be said about it.
    protected Finding? Splashed(Failure f, string name, Func<PartyRole, Fix> fix, string also = "")
    {
        if (f.Hit.Aimed is not { } on) return null;
        var near = f.Victims.Where(v => v != on).ToList();
        var by = WhoseFault(f.HitTime, near.Append(on), p => near.Any(v => Vector2.Distance(p(v), p(on)) <= f.Hit.Radius + Edge));
        if (by.Count == 0) by = Strayed(near.Append(on), f.HitTime);
        if (by.Count == 0) return null;
        var rest = near.Except(by).ToList();
        return Blame(f.HitTime, by, !by.Contains(on) ? $"{You(by)} {Was(by)} too close to {You(on)} for {name}." : rest.Count == 0 ? $"{You(by)} {Was(by)} too close to each other for {name}." : $"{You(by)} brought {name} to {You(rest)}.",
            $"It hits everyone within {Yalms(f.Hit.Radius)} of whoever it's on, and only that player survives it.{(also.Length > 0 ? $" {also}" : "")}", by.Select(fix));
    }

    // -- Pools --

    protected bool Burned(Failure f) => f.Hits.Count == 0 || !f.Hit.Hits.Contains(f.Victim);
}

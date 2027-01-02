using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Ucob.P5Exaflares;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Scenarios.Ucob.P5Golden;

public sealed class UcobP5Review(Pull pull, UcobP5State state, P5Plan plan) : UcobExaflareReview(pull, plan.Region, -state.Origin)
{
    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Bahamut", "The boss of the last phase, golden and right in the middle of the arena."),
        Name("Morn Afah", "A stack right under Bahamut that needs all eight. The last one is the enrage."),
        Name("Akh Morn", "Several hits on the tank who has Bahamut, 4 yalms around them. Each time he uses it, there's one more hit than before."),
        Name("enrage", "Bahamut's last cast. It's called Morn Afah too, but the bar is much longer. Then he hits one player after another, 4 yalms around each, until he falls or nobody is left."),
        .. ExaflareNames,
    ];

    private static readonly string[] AfterTheSet =
    [
        "His next bar is Akh Morn, so go behind him after the last explosion, or in front of him if you take it.",
        "His next bar is Morn Afah, so run right under him after the last explosion.",
    ];

    private string Middle => Mark(Vector2.Zero);
    private TankWay Way(int akhMorn) => state.Tanks.Ways[akhMorn];
    private static string HitsOf(int akhMorn) => Count(P5Timeline.FirstAkhMornHits + akhMorn);
    private string TakenBy(int akhMorn) => Way(akhMorn) switch { TankWay.Together => "both tanks", TankWay.MainTank => "MT alone", _ => "OT alone" };
    private PartyRole Alone(int akhMorn) => Way(akhMorn) == TankWay.MainTank ? PartyRole.MainTank : PartyRole.OffTank;

    protected override void Describe()
    {
        var steps = new List<(float At, Action Add)>();
        void S(string name, float at, string what, Func<PartyRole, string> result)
        {
            if (state.Plays(at)) steps.Add((at, () => Step(name, On(at), what, result)));
        }

        for (var i = 0; i < P5Timeline.MornAfahs.Length; i++)
        {
            var lands = P5Timeline.MornAfahs[i] + P5Timeline.MornAfahLandsAfterCast;
            S($"Morn Afah {i + 1}", lands, "A stack right under him that needs all eight.", r => Around(On(lands), ActionId.MornAfah).FirstOrDefault() is { } stack ? $"{You(r)} {Was(r)} {(stack.Hits.Contains(r) ? "in it" : "outside of it")}." : $"{You(r)} {Was(r)} {Ground(At(r, On(lands)))}.");
        }
        for (var i = 0; i < P5Timeline.AkhMorns.Length; i++)
        {
            var lands = P5Timeline.AkhMorns[i] + P5Timeline.AkhMornLandsAfterCast;
            if (state.Plays(lands)) Fact($"Akh Morn {i + 1}", $"{HitsOf(i)} hits for {TakenBy(i)}");
            S($"Akh Morn {i + 1}", lands, $"{char.ToUpperInvariant(HitsOf(i)[0])}{HitsOf(i)[1..]} hits in front of him, for {TakenBy(i)}.", r => Around(On(lands), ActionId.AkhMorn).FirstOrDefault()?.Hits.Contains(r) == true ? $"It hit {You(r)}." : $"{You(r)} {Was(r)} out of it, {Ground(At(r, On(lands)))}.");
        }
        for (var i = 0; i < P5Timeline.Exaflares.Length; i++)
        {
            var (set, starts) = (state.ExaflareSets[i], P5Timeline.SetStarts(i));
            if (!state.Plays(P5Timeline.Exaflares[i])) continue;
            var name = $"Exaflares {i + 1}";
            steps.Add((P5Timeline.Exaflares[i], () => DescribeSet(set, On(starts), name)));
        }
        S("Enrage", P5Timeline.Enrage + P5Timeline.EnrageLandsAfterCast, "He hits one player after another until he falls.", r => $"{You(r)} {Was(r)} {Ground(At(r, On(P5Timeline.Enrage + P5Timeline.EnrageLandsAfterCast)))}.");
        foreach (var (_, add) in steps.OrderBy(s => s.At)) add();
        var seen = Pull.HitsOf(ActionId.MornAfah, ActionId.AkhMorn, ActionId.AkhMornAgain, ActionId.AutoAttack).ToList();
        for (var i = 0; i < seen.Count; i++) Boss(i == 0 ? 0f : seen[i].Time, i + 1 < seen.Count ? seen[i + 1].Time : float.MaxValue, seen[i].Caster, "Bahamut");
    }

    // -- What went wrong --

    protected override Finding? ExplainPhase(Failure f)
    {
        if (f.Is(ActionId.MornAfah)) return SharedHit(f, 8, "Morn Afah", r => UnderHim(r, f.HitTime));
        if (f.Is(ActionId.AkhMorn, ActionId.AkhMornAgain)) return InAkhMorn(f);
        if (f.Is(ActionId.ExaflareFirst, ActionId.ExaflareRest))
        {
            var set = Math.Max(0, Array.FindLastIndex(P5Timeline.Exaflares, at => On(at) < f.HitTime));
            return Rolled(f, state.ExaflareSets[set], On(P5Timeline.SetStarts(set)), AfterTheSet[set == 0 ? 0 : 1]);
        }
        if (f.Is(ActionId.MornAfahEnrage, ActionId.MornAfahEnrageAgain)) return InTheEnrage(f);
        if (f.Is(ActionId.AutoAttack) && f.Victims.All(v => !v.IsTank()) && DeadBy(f.HitTime).Where(r => r.IsTank()).ToList() is { Count: > 0 } gone) return Follows(gone, $"With no tank left, he went after {You(f.Victims)}.");
        return null;
    }

    private Finding? InTheEnrage(Failure f)
        => f.Hit.Aimed is { } on && f.Victims.All(v => v == on)
            ? Blame(f.HitTime, [], $"{You(f.Victims)} {Was(f.Victims)} next in Bahamut's enrage.", "It hits one player after another, and nothing saves whoever it's on. That's nobody's mistake, he just has to fall before everyone is down.")
            : Splashed(f, "the enrage", r => Do(r, f.HitTime, $"The enrage looks like another Morn Afah, but its bar is much longer, so don't stack for it. Go to your own place around him and stay there until he falls: {Ground(SpotOf(r, f.HitTime))}.", "After the fifth Morn Afah comes one more with the same name. That one hits one player after another, the tank who has him first, then the other tank, then everyone else by enmity. Next to somebody else, two go down at once."));

    private Finding? InAkhMorn(Failure f)
    {
        var which = P5Timeline.AkhMornAt(InPhase(f.HitTime));
        if (f.Hit.Aimed is not { } holder) return null;
        var others = f.Victims.Where(v => !v.IsTank()).ToList();
        if (Way(which) != TankWay.Together && holder != Alone(which) && Alive(Alone(which), f.HitTime))
            return Blame(f.HitTime, [Alone(which)], $"{You(Alone(which))} hadn't taken Bahamut for the {Nth(which)} Akh Morn.", $"{You(holder)} still had him, and it hit {You(f.Victims)}.", AkhMornMove(Alone(which), which, f.HitTime));
        if (others.Count > 0)
        {
            var by = WhoseFault(f.HitTime, others.Append(holder), p => others.Any(v => Vector2.Distance(p(v), p(holder)) <= f.Hit.Radius + Edge));
            if (by.Count == 0) return null;
            return by.Contains(holder) ? Blame(f.HitTime, [holder], $"{You(holder)} took Akh Morn right next to {You(others)}.", "It hits 4 yalms around the tank who has him, and only tanks survive it.", AkhMornMove(holder, which, f.HitTime))
                : Blame(f.HitTime, by, $"{You(by)} {Was(by)} in front of Bahamut for Akh Morn.", "It hits 4 yalms around the tank who has him, and only tanks survive it.", by.Select(r => AkhMornMove(r, which, f.HitTime)));
        }
        if (Way(which) != TankWay.Together)
        {
            var had = StatusId.Invulnerabilities.Any(s => Pull.Statuses.Any(p => p.Role == holder && p.StatusId == s && p.Stacks > 0 && p.Time > f.HitTime - 15f && p.Time < f.HitTime));
            return Blame(f.HitTime, [holder], had ? $"{Your(holder)} invulnerability ran out before the last hit of Akh Morn." : $"{You(holder)} took Akh Morn alone without going invulnerable.", $"This one had {HitsOf(which)} hits, and one tank alone doesn't survive any of them without it.",
                Do(holder, f.HitTime, had ? "You had the right idea. Press it later, when his cast bar is almost full, so it lasts through every hit." : "This Akh Morn was yours alone. Stand in front of him, and press your invulnerability when his cast bar is almost full.", $"{Sharing} Each Akh Morn has one more hit than the one before, and this one had {HitsOf(which)}. Count them, and stay in front until the last one."));
        }
        var other = OtherTank(holder);
        if (!Alive(other, f.HitTime)) return Follows([other], $"{You(holder)} had to take Akh Morn alone.");
        if (Apart(holder, other, f.HitTime) <= f.Hit.Radius) return TooLittleUp(f, "Akh Morn", her: "him");
        var away = WhoseFault(f.HitTime, [holder, other], p => Vector2.Distance(p(holder), p(other)) > f.Hit.Radius - Edge);
        if (away.Count == 0) return null;
        return Blame(f.HitTime, away, LeftEarly(away[0], f.HitTime) ? $"{You(away)} left before the last hit of Akh Morn." : $"{You(away)} {Verb(away, "weren't", "wasn't")} next to {You(OtherTank(away[0]))} for Akh Morn.", $"Both tanks had to share this one, and {You(f.Victims)} took it alone.", away.Select(r => AkhMornMove(r, which, f.HitTime)));
    }

    // -- What to do instead --

    private string Sharing => $"In this run, {Join(Enumerable.Range(0, 4).Select(i => $"the {Nth(i)} one was for {TakenBy(i)}").ToList())}.";

    private Fix UnderHim(PartyRole role, float at)
    {
        var which = Math.Max(0, Array.FindLastIndex(P5Timeline.MornAfahs, cast => On(cast) < at));
        var signal = which == 0 ? "His cast bar says Morn Afah, so stand right under him" : which == 1 ? "After the last hit of the second Akh Morn, go back right under him" : "When the last Exaflares go off, his bar for Morn Afah is already up. Run right under him then";
        return Do(role, at, $"{signal}: the middle of the ring on the floor around him, {(Middle.StartsWith("waymark") ? $"on {Middle}" : "in the middle of the arena")}.{(role.IsTank() ? " That goes for the tanks too. He walks after the one who has him, so that tank runs to the middle first." : "")}",
            "Morn Afah needs all eight, every time. It's always in the same place, right under him, and it always comes after the same things. So look at his cast bar as soon as what came before is over.");
    }

    private Fix AkhMornMove(PartyRole role, int which, float at)
    {
        var mine = role.IsTank() && (Way(which) == TankWay.Together || Alone(which) == role);
        var signal = which switch { 0 => "His cast bar says Akh Morn.", 1 => "When the last Exaflares go off, his bar for Akh Morn is already up.", _ => "Right after Morn Afah comes his bar for Akh Morn." };
        var turn = which > 0 && mine && Way(which) != TankWay.Together ? $" If {You(OtherTank(role))} still {Verb(OtherTank(role), "have", "has")} him, Provoke right after the last hit of the Akh Morn before." : "";
        return Do(role, at, mine ? $"{signal} This one was for {TakenBy(which)}, so go in front of him, one step outside the ring on the floor around him{(Way(which) == TankWay.Together ? ", right next to the other tank" : "")}, and stay there for all {HitsOf(which)} hits.{turn}" : $"{signal} This one was for {TakenBy(which)}, so get behind him, at the back edge of the ring on the floor around him, and stay there until the last of its {HitsOf(which)} hits.",
            $"{Sharing} {(plan.AlwaysNorth ? "The tank who has him turns him north for it, so everyone else is south of him." : "You take it wherever he's already looking, so everyone else goes to his back.")}");
    }
}

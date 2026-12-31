using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Fru;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Double Sobat, for each of the three parts it comes in.
public abstract partial class M12sReview
{
    private static readonly uint[] FirstKicks = [ActionId.DoubleSobatThenAhead, ActionId.DoubleSobatThenLeft, ActionId.DoubleSobatThenBehind, ActionId.DoubleSobatThenRight];

    // Its orange names, for the part's own.
    protected static IReadOnlyList<ReviewName> DoubleSobatNames { get; } =
    [
        DoubleSobatName,
        Name("first kick", "The first half of Double Sobat. It goes at the tank with the marker and hits the whole half of the stage in front of him."),
        Name("second kick", "The second half of Double Sobat. He may turn before it, and it hits the whole half in front of him again."),
        Name("Esoteric Finisher", "The end of Double Sobat: a tank buster on each of the two with the most enmity, in a big circle around them."),
        Name("Arcadia Aflame", "His big hit on everyone at the start of the phase. He casts it again before the second Double Sobat."),
        Name("Idyllic Dream", "A big hit on everyone, and the start of the longest part of the phase. He casts it again at the end of that part, before the third Double Sobat."),
    ];

    // The marker comes a moment before the bar, and he turns to whoever provoked him a moment after the press.
    private const float NoLaterThan = 0.99f, TurnsRound = 8.7f, HisRing = 5f;

    private float? sobatAt;
    private int WhichSobat => played.Part switch { M12sPart.Replication1 => 0, M12sPart.MutatingCells => 1, _ => 2 };
    private (PartyRole? Alone, PartyRole Holder) Kicks => State.Plans.DoubleSobat(WhichSobat);
    private bool IsKicked(PartyRole role) => role.IsTank() && (Kicks.Alone ?? role) == role;
    private SobatTurn Turn => Rolls.DoubleSobat(WhichSobat);
    private float FirstAt => sobatAt!.Value + M12sDoubleSobat.FirstKickAt;
    private float SecondAt => sobatAt!.Value + M12sDoubleSobat.SecondKick;
    private float FinisherAt => sobatAt!.Value + M12sDoubleSobat.Finisher;

    private PullHit? FirstKick => Around(FirstAt, FirstKicks).FirstOrDefault();
    private PartyRole Marked => FirstKick?.Aimed ?? Kicks.Holder;
    // He doesn't leave his place before Double Sobat is over.
    private Vector2 Stands => FirstKick?.Caster ?? Pull.HitsOf(ActionId.LindwurmIIAutoAttack).LastOrDefault(h => h.Time < FinisherAt)?.Caster ?? Vector2.Zero;
    private Vector2 LooksFirst => Vector2.Normalize(At(Marked, FirstAt) - Stands);
    // The boss's left is counterclockwise from above.
    private Vector2 LooksThen => TurnedBy(LooksFirst, -float.DegreesToRadians(Turn.Degrees));
    private bool InFront(Vector2 at, Vector2 marked) => Vector2.Dot(at - Stands, Vector2.Normalize(marked - Stands)) > -Edge;

    protected uint? KickColor(PullHit hit) => hit.ActionId == ActionId.EsotericFinisher ? Red : hit.ActionId == ActionId.DoubleSobatSecond || FirstKicks.Contains(hit.ActionId) ? Orange : null;

    // -- What it was --

    // Its facts, steps and marks, for the part's Describe. `at`: when it begins, on the phase's clock.
    protected void DescribeDoubleSobat(float at)
    {
        sobatAt = at;
        Fact("Who takes Double Sobat", Kicks.Alone is { } alone ? $"{You(alone)} alone, invulnerable" : $"{You(PartyRole.MainTank, PartyRole.OffTank)} together");
        if (FirstKick is not null) Fact("After the first kick", TurnedHow);
        Step("Double Sobat", at, "The cast bar came up, with a marker on the tank who had him.", r => FirstKick?.Aimed == r ? $"The marker was on {You(r)}." : $"The marker wasn't on {You(r)}.");
        Step("First kick", FirstAt, "Double Sobat's first half: a kick at the tank with the marker, over the whole half in front of him.", r => FirstKick is not { } kick ? "He didn't kick."
            : kick.Aimed == r ? $"{You(r)} had the marker and took it {(kick.Hits.Where(h => h != r).ToList() is { Count: > 0 } with ? $"with {You(with)}" : "alone")}."
            : kick.Hits.Contains(r) ? $"It hit {You(r)} too." : $"{You(r)} {Was(r)} behind him.");
        Step("Second kick", SecondAt, $"{TurnedHow} and kicked the half in front of him again.", r => Around(SecondAt, ActionId.DoubleSobatSecond).Any(h => h.Hits.Contains(r)) ? $"It hit {You(r)}." : $"{You(r)} {Was(r)} behind him.");
        Step("Esoteric Finisher", FinisherAt, "A tank buster on each of the two with the most enmity.", r => Around(FinisherAt, ActionId.EsotericFinisher).Where(h => h.Hits.Contains(r)).ToList() switch
        {
            [] => $"Neither hit {You(r)}.",
            [var one] => one.Aimed == r ? $"One was on {You(r)}." : $"The one on {You(one.Aimed ?? r)} hit {You(r)} too.",
            _ => $"Both hit {You(r)}.",
        });

        if (FirstKick?.Aimed is not { } marked) return;
        Tag(at - 0.1f, FirstAt + Soon, marked, Red, "marker");
        Arrow(FirstAt - 1.2f, FirstAt + 0.8f, Stands, Stands + LooksFirst * 7f, Orange);
        Arrow(at + TurnsRound, SecondAt + 0.8f, Stands, Stands + LooksThen * 7f, Orange);
        foreach (var hit in Around(FinisherAt, ActionId.EsotericFinisher)) if (hit.Aimed is { } on) Circle(SecondAt + 0.8f, FinisherAt, on, hit.Radius, Red);
    }

    private string TurnedHow => Turn.Degrees switch { 0f => "He didn't turn", 90f => "He turned to his left", -90f => "He turned to his right", _ => "He turned all the way around" };

    // -- What went wrong --

    private Finding? Kicked(Failure f)
    {
        if (sobatAt is null || !f.Is([ActionId.DoubleSobatSecond, ActionId.EsotericFinisher, .. FirstKicks])) return null;
        if (f.Is(ActionId.DoubleSobatSecond)) return BadSecondKick(f);
        // A tank who pays for someone else's hit has none of their own.
        var hits = Around(f.Is(FirstKicks) ? FirstAt : FinisherAt, f.ActionId!.Value);
        if (f.Hits.Count == 0 && (hits.FirstOrDefault(h => h.Aimed == f.Victim) ?? hits.FirstOrDefault()) is { } hit)
            f = f with { Hits = [hit], Deaths = Pull.Deaths.Where(d => d.ActionId == f.ActionId && MathF.Abs(d.Time - f.Time) < Soon).ToList() };
        return f.Hits.Count == 0 ? null : f.Is(FirstKicks) ? BadFirstKick(f) : BadFinisher(f);
    }

    private IReadOnlyList<PartyRole> DeadTanks(float time) => DeadBy(time).Where(r => r.IsTank()).ToList();

    private Finding? BadFirstKick(Failure f)
    {
        if (f.Hit.Aimed is not { } marked) return null;
        if (!marked.IsTank()) return Follows(DeadTanks(f.HitTime), $"With no tank left, the first kick of Double Sobat went at {You(marked)}.");
        if (!Alive(marked, f.HitTime)) return Follows([marked], $"{You(marked)} already had the marker of Double Sobat, so he kicked at the place where {They(marked)} died, and that hit {You(f.Victims)}.");
        var others = f.Victims.Where(v => f.Hit.Hits.Contains(v) && (!v.IsTank() || Kicks.Alone is not null && v != marked)).ToList();
        if (Kicks.Alone is { } meant && marked != meant && (others.Count == 0 || Alive(meant, FirstAt) || others.Any(v => InFront(SpotOf(v, f.HitTime), At(marked, f.HitTime))))) return WrongTankHadHim(f, marked, meant);
        if (others.Count == 0) return Kicks.Alone is { } taker ? NotInvulnerable(f, taker) : NotShared(f, marked);

        // Where they really stood it did hit, however close to the line.
        var by = WhoseFault(f.HitTime, others.Append(marked), p => others.Any(v => p(v) == At(v, f.HitTime) && p(marked) == At(marked, f.HitTime) || InFront(p(v), p(marked))));
        // The others go by where the tank is, so with a tank who wandered they don't stand where they'd belong either.
        if (by.Count == 0 && new[] { FirstAt, FirstAt - 1f, FirstAt - 2f }.Any(t => Off(marked, t) > OnSpot)) by = [marked];
        if (by.Count == 0) return null;
        // Nobody but another tank takes half of it.
        var alone = Kicks.Alone == marked && f.Victims.Contains(marked) && !by.Contains(marked);
        const string whole = "It hits the whole half of the stage on that side, and only a tank lives through it.";
        return by.Contains(marked)
            ? Blame(f.HitTime, by, $"{You(marked)} stood {ByHim(At(marked, f.HitTime))} for the first kick of Double Sobat, with {You(others)} on the same side.", $"{You(marked)} had the marker, and that's where he kicks. {whole}{(f.Victims.Contains(marked) ? " A tank who brings it to everyone else dies too, invulnerable or not." : "")}", by.Select(FirstKickMove))
            : Blame(f.HitTime, alone ? [.. by, marked] : by, Paced(by, f.HitTime, $"{You(by)} walked back in front of him before the first kick of Double Sobat.", $"{You(by)} {Was(by)} too slow to get behind him for the first kick of Double Sobat.",
                $"{You(by)} {Was(by)} in front of him for the first kick of Double Sobat.", $"{You(by)} {Was(by)} in front of him for the first kick of Double Sobat."), $"He kicked at {You(marked)}, who had the marker. {whole}{(alone ? $" {You(marked)} took it without {Their(marked)} invulnerability, and that kills a tank who is alone with it." : "")}",
                alone ? by.Select(FirstKickMove).Append(InvulnerabilityMove(marked, RanOut(marked, f.HitTime))) : by.Select(FirstKickMove));
    }

    // Whoever was to take it didn't have him when the marker came.
    private Finding WrongTankHadHim(Failure f, PartyRole marked, PartyRole meant)
    {
        var hit = f.Victims.Where(v => v != marked && f.Hit.Hits.Contains(v)).ToList();
        var so = $"The marker of Double Sobat goes to whoever has him when the cast bar comes up. That was {You(marked)}{(hit.Count > 0 ? $", standing with the others, so the first kick hit {You(hit)} too" : "")}.";
        var at = sobatAt!.Value;
        if (!Alive(meant, at)) return Follows([meant], $"So the marker of Double Sobat went to {You(marked)}{(hit.Count > 0 ? $", who stood with the others, and the first kick hit {You(hit)} too" : ", who had no invulnerability planned for it")}.");
        if (M12sDoubleSobat.TakenAway(Played.Targets, Played.Zero, WhichSobat, at, from: meant, by: marked) is { } took)
            return Blame(took - Played.Zero, [marked], $"{You(marked)} took him from {You(meant)} before Double Sobat.", $"{so} It was {Your(meant)} turn, and a tank who takes it out of turn dies, invulnerable or not.", LeaveHimMove(marked, meant));
        so += f.Hit.Hits.Contains(meant) ? "" : " And a tank who leaves their own to the other one dies as well.";
        return Played.LastProvoke(meant, at - NoLaterThan, f.HitTime) is { } late
            ? Blame(late, [meant], $"{You(meant)} provoked him too late for Double Sobat.", so, TakeHimMove(meant, tooLate: true))
            : Blame(at, [meant], $"{You(meant)} {(WhichSobat == 0 ? "didn't have him when Double Sobat began" : "didn't provoke him before Double Sobat")}.", so, TakeHimMove(meant, tooLate: false));
    }

    private Finding NotInvulnerable(Failure f, PartyRole taker)
    {
        var ranOut = RanOut(taker, f.HitTime);
        return Blame(f.HitTime, [taker], ranOut ? $"{Your(taker)} invulnerability had already run out when the first kick of Double Sobat came." : $"{You(taker)} took the first kick of Double Sobat without {Their(taker)} invulnerability.",
            f.Hit.Hits.Contains(OtherTank(taker)) ? $"The tank settings have {Them(taker)} take it invulnerable, and nothing less is enough then, not even with {You(OtherTank(taker))} in it too." : "It's meant for two tanks. For one alone no cooldown is enough, only an invulnerability.", InvulnerabilityMove(taker, ranOut));
    }

    private bool RanOut(PartyRole tank, float time) => Enumerable.Range(1, 24).Any(i => FruInvulnerability.WasUp(Pull, tank, time - 0.5f * i));

    private Finding? NotShared(Failure f, PartyRole marked)
    {
        var other = OtherTank(marked);
        if (!Alive(other, f.HitTime)) return Follows([other], $"That left {You(marked)} alone for the first kick of Double Sobat, and it takes both tanks.");
        if (f.Hit.Hits.Contains(other)) return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} took the first kick of Double Sobat with too little up.", "Even with both tanks in it, each of them needs a big cooldown.", f.Victims.Select(FirstKickMove));
        var by = WhoseFault(f.HitTime, [marked, other], p => !InFront(p(other), p(marked)));
        return by.Count == 0 ? null : Blame(f.HitTime, by, by.Contains(other) ? $"{You(other)} {Verb(other, "weren't", "wasn't")} in front of him with {You(marked)} for the first kick of Double Sobat." : $"{You(marked)} had the marker and {Verb(marked, "weren't", "wasn't")} where {You(other)} stood for the first kick of Double Sobat.",
            $"Both tanks were going to share it, and {You(marked)} took it alone. {(by.Contains(other) ? "A tank who leaves the other one alone with it dies." : "")}".TrimEnd(), by.Select(FirstKickMove));
    }

    private Finding? BadSecondKick(Failure f)
    {
        bool StoodStill(PartyRole role) => Vector2.Distance(At(role, sobatAt!.Value + TurnsRound), At(role, f.HitTime)) < 1.5f;
        const string kick = "the second kick of Double Sobat";
        string In(IReadOnlyList<PartyRole> by) => !by.All(StoodStill) || by.Any(IsKicked) && by.Count > 1 ? $"{You(by)} {Was(by)} in front of him for {kick}."
            : IsKicked(by[0]) ? $"{You(by)} stayed in front of him after the first kick of Double Sobat." : Turn.Degrees == 0f ? $"{You(by)} stood in front of him for {kick}." : $"{You(by)} stayed where {They(by)} were when he turned for {kick}.";
        return Stood(f, by => Paced(by, f.HitTime, $"{You(by)} walked back in front of him before {kick} had hit.", $"{You(by)} {Was(by)} too slow to get behind him for {kick}.", In(by), $"{You(by)} {Was(by)} in front of him for {kick}."),
            SecondKickMove, $"{TurnedHow} after the first one. The second one hits the whole half in front of him again, this time the {TrueDir(LooksThen)}, and nobody lives through it.");
    }

    private Finding? BadFinisher(Failure f)
    {
        var on = Around(f.HitTime, ActionId.EsotericFinisher).Where(h => h.Aimed is not null).Select(h => h.Aimed!.Value).Distinct().ToList();
        if (f.Hit.Aimed is { } picked && !picked.IsTank())
            return Follows(DeadTanks(f.HitTime), $"That left one tank too few for Esoteric Finisher, so one of the tank busters went to {You(picked)}{(f.Victims.Where(v => v != picked).ToList() is { Count: > 0 } near ? $" and hit {You(near)} too" : "")}.");
        IReadOnlyList<PartyRole> Over(PartyRole who, Func<PartyRole, Vector2> p) => on.Where(o => o != who && Vector2.Distance(p(o), p(who)) <= f.Hit.Radius + Edge).ToList();
        var hurt = Living(f.HitTime).Where(v => (f.Victims.Contains(v) || v.IsTank()) && Over(v, r => At(r, f.HitTime)).Count > 0).ToList();
        if (hurt.Any(v => !v.IsTank())) hurt.RemoveAll(v => !f.Victims.Contains(v));
        if (hurt.Count == 0) return TooLittleForTheFinisher(f);
        var by = WhoseFault(f.HitTime, on.Concat(hurt), p => hurt.Any(v => Over(v, p).Count > 0));
        if (by.Count == 0) return null;
        var close = hurt.SelectMany(v => Over(v, r => At(r, f.HitTime))).Concat(hurt).Except(by).Distinct().ToList();
        var how = $"Each of its two tank busters hits everyone within {Yalms(f.Hit.Radius)} of its tank. {(hurt.All(v => v.IsTank()) ? $"{You(by)} {Was(by)} in both, and two at once are too much for any cooldown." : $"{You(hurt.Where(v => !v.IsTank()))} {Was(hurt.Where(v => !v.IsTank()))} that close, and only a tank lives through one.{(by.Any(r => r.IsTank() && f.Victims.Contains(r)) ? " A tank who brings theirs to the others dies too." : "")}")}";
        var what = close.Count == 0 ? $"{You(by)} {Was(by)} too close to each other for Esoteric Finisher."
            : by.All(r => r.IsTank()) ? Paced(by, f.HitTime, $"{You(by)} came back to {You(close)} before Esoteric Finisher had hit.", $"{You(by)} {Was(by)} too slow to get away from {You(close)} for Esoteric Finisher.",
                $"{You(by)} took {Their(by)} Esoteric Finisher too close to {You(close)}.", $"{You(by)} took {Their(by)} Esoteric Finisher too close to {You(close)}.")
            : Paced(by, f.HitTime, $"{You(by)} went back to {You(close)} before Esoteric Finisher had hit.", $"{You(by)} {Was(by)} too close to {You(close)} for Esoteric Finisher.", $"{You(by)} {Was(by)} too close to {You(close)} for Esoteric Finisher.", $"{You(by)} {Was(by)} too close to {You(close)} for Esoteric Finisher.");
        return Blame(f.HitTime, by, what, how, by.Select(FinisherMove));
    }

    private Finding TooLittleForTheFinisher(Failure f)
    {
        var ranOut = f.Victims.All(v => Enumerable.Range(1, 16).Any(i => FruInvulnerability.WasUp(Pull, v, f.HitTime - 0.5f * i)));
        return Blame(f.HitTime, f.Victims, $"{You(f.Victims)} took Esoteric Finisher with too little up.", ranOut ? $"{Your(f.Victims)} invulnerability from the first kick had run out by then, and the tank buster still takes a cooldown." : "It's a tank buster on both tanks, and each of them needs a cooldown for it.",
            f.Victims.Select(FinisherMove));
    }

    // -- What to do instead --

    private const string SobatRule = "The marker comes up with the cast bar for Double Sobat, on the tank who has him. He kicks at that tank, over the whole half of the stage. Then he may turn left, right or all the way around, and kicks the half in front of him once more. That's why everyone else stays close behind him, and goes behind him again when he turns. Right after that, Esoteric Finisher puts a tank buster on both tanks.";

    // By his target ring, the only thing on the floor that comes along with him.
    private string ByHim(Vector2 at)
    {
        var way = TrueDir(at - Stands);
        return Vector2.Distance(at, Stands) switch
        {
            < 1.5f => "right under him",
            < HisRing - 0.8f => $"inside his target ring, on the {way} side",
            < HisRing + 0.9f => $"on the {way} edge of his target ring",
            < HisRing + 3.5f => $"just outside his target ring, on the {way} side",
            _ => $"{way} of him, well outside his target ring",
        };
    }

    // Why it's this tank's: they go by turns.
    private string WhoseTurn
        => Enumerable.Range(0, 3).Select(i => State.Plans.DoubleSobat(i).Alone).ToList() is [{ } first, { } second, { } third] && first == third && first != second
            ? $"An invulnerability takes minutes to come back, so the tanks take turns: {You(first)} the first Double Sobat and the third, {You(second)} the second."
            : "An invulnerability takes minutes to come back, so agree before the pull which tank takes which Double Sobat.";

    private const string PressWhen = "press your invulnerability when the cast bar is almost full. Then it's up for the first kick and mostly still there for Esoteric Finisher";

    private Fix FirstKickMove(PartyRole role)
    {
        var place = ByHim(SpotOf(role, FirstAt));
        return Do(role, FirstAt, !IsKicked(role)
            ? $"When the cast bar for Double Sobat comes up, look which tank has the marker and go to the other side of him: {place}. Stay that close, right behind him. He may turn before the second kick, and from there it's only a few steps to any side."
            : Kicks.Alone is null ? $"When the cast bar for Double Sobat comes up, both tanks stand in front of him, {place}, with everyone else behind him. You share the first kick, so have a big cooldown up before the bar is full."
            : $"He kicks at you, so take it away from the others. When the cast bar for Double Sobat comes up, stand in front of him, {place}, and {PressWhen}.", SobatRule)
            with { Pictures = IsKicked(role) ? [] : [WholeFloor("The first kick", "He kicks at the tank with the marker. You were at the X.", SpotOf(role, FirstAt), KickedHalf(Vector2.Normalize(SpotOf(Marked, FirstAt) - Stands)), [BigX(At(role, FirstAt))])] };
    }

    // What he kicks and him, for a small picture.
    private IEnumerable<MapMark> KickedHalf(Vector2 looks)
        => [new MapMark(MarkKind.Cone, 0f, 0f, Stands, Orange) { Size = 40f, Angle = MathF.Atan2(looks.X, looks.Y), Width = MathF.PI / 2f, Filled = true }, Him];
    private MapMark Him => new(MarkKind.Diamond, 0f, 0f, Stands, White) { Label = "Lindwurm II" };

    private Fix InvulnerabilityMove(PartyRole role, bool ranOut)
        => Do(role, FirstAt, $"{(ranOut ? "You had the right button, just too soon. " : "This one was yours to take alone. ")}When the cast bar for Double Sobat comes up, stand in front of him, {ByHim(SpotOf(role, FirstAt))}, away from everyone else, and {PressWhen}.", WhoseTurn);

    // What a tank can see before each of them.
    private string TakeHimWhen => WhichSobat switch
    {
        0 => "from the start of the phase",
        1 => "while he casts Arcadia Aflame, the big hit on everyone right before it",
        _ => "once the second Double Sobat is over, and at the latest while he casts Idyllic Dream for the second time",
    };

    private Fix TakeHimMove(PartyRole role, bool tooLate)
        => Do(role, FirstAt, $"{(tooLate ? "You were right to provoke him, but it takes him a moment to turn, and once the cast bar is up it's too late. " : "This Double Sobat was yours to take. ")}{(WhichSobat == 0 ? $"Have him {TakeHimWhen}, and if he's on {You(OtherTank(role))}, provoke him before the cast bar for Double Sobat comes up" : $"Provoke him {TakeHimWhen}")}. Then stand in front of him, {ByHim(SpotOf(role, FirstAt))}, and {PressWhen}.", WhoseTurn);

    private Fix LeaveHimMove(PartyRole role, PartyRole meant)
        => Do(role, FirstAt, $"This one was for {You(meant)}, so leave him to them until Esoteric Finisher has hit. For the first kick, stand behind him with the others: {ByHim(SpotOf(role, FirstAt))}.", WhoseTurn);

    private Fix SecondKickMove(PartyRole role)
    {
        var (from, to) = (SpotOf(role, FirstAt) - Stands, SpotOf(role, SecondAt) - Stands);
        var place = ByHim(SpotOf(role, SecondAt)) + (Vector2.Dot(Vector2.Normalize(to), LooksThen) > -0.38f ? $", a step {TrueDir(-LooksThen)} of his middle" : "");
        var stays = MathF.Abs(Turned(from, to)) < MathF.PI / 4f;
        var front = IsKicked(role);
        return Do(role, SecondAt, Turn.Degrees switch
        {
            0f when front => $"This time he didn't turn, so his back was still on the other side of him. As soon as the first kick has hit, go through him to his back: {place}. Stay there until he has kicked again.",
            0f => $"This time he didn't turn, so his back was where you already were for the first kick. Stay there, {place}, until he has kicked again.",
            180f when front => $"This time he turned all the way around, so his back came to you. Stay on your side of him, {place}, until he has kicked again. If he turns any other way, go to his back as soon as you see it.",
            _ => $"This time he {TurnedHow[3..]}, and that put his back in the {TrueDir(-LooksThen)}. {(stays ? "Stay close to him" : "As soon as you see him turn, go there right along his target ring")}: {place}. Stay until he has kicked again.",
        }, SobatRule) with { Pictures = [WholeFloor("The second kick", "His back is the safe side. You were at the X.", SpotOf(role, SecondAt), KickedHalf(LooksThen), [BigX(At(role, SecondAt))])] };
    }

    private Fix FinisherMove(PartyRole role)
    {
        var spot = SpotOf(role, FinisherAt);
        if (!role.IsTank()) return Do(role, FinisherAt, $"When the second kick has hit, stay behind him: {ByHim(spot)}. Both tanks run out to the front, and their circles reach {Yalms(10f)} around them. Go back in once you've seen both hit.", SobatRule) with { Pictures = [TheTwoCircles(role)] };
        var left = Turned(LooksThen, spot - Stands) < 0f;
        var other = OtherTank(role);
        var quarter = Played.Region == M12sRegion.Eu && MathF.Abs(Turn.Degrees) == 90f;
        var side = quarter ? $"After a quarter turn, the tank who had the marker keeps to the side they took the first kick on, and that was {(Marked == role ? "you" : $"{You(other)}, so yours is the other one")}." : "The Main Tank always goes to his left and the Off Tank to his right.";
        return Do(role, FinisherAt, $"The moment the second kick has hit, run past him into the half he just kicked, ahead of him and to his {(left ? "left" : "right")}: {TrueDir(spot - Stands)} of him, about halfway from his target ring to the edge. {You(other)} {Verb(other, "go", "goes")} to his {(left ? "right" : "left")}, and everyone else stays behind him. Have a cooldown up for it{(Kicks.Alone == role ? " too, because your invulnerability may just have run out" : "")}. Go back in once both circles have hit.", $"{side} {SobatRule}") with { Pictures = [TheTwoCircles(role)] };
    }

    private Picture TheTwoCircles(PartyRole role)
    {
        var wasOff = Off(role, FinisherAt) > OnSpot;
        return WholeFloor("Esoteric Finisher", $"{(role.IsTank() ? "Your circle and the other tank's" : "The tanks' two circles")}.{(wasOff ? " You were at the X." : "")}", SpotOf(role, FinisherAt),
            new[] { PartyRole.MainTank, PartyRole.OffTank }.Select(tank => new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(tank, FinisherAt), Red) { Size = 10f }), wasOff ? [Him, BigX(At(role, FinisherAt))] : [Him]);
    }
}

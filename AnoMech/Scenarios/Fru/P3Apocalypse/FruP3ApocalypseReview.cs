using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P3Apocalypse.FruP3ApocalypseState;

namespace AnoMech.Scenarios.Fru.P3Apocalypse;

public interface IApocalypseStrat
{
    // The seat whose place `role` takes once the waters are out: its own, or whom it swapped with.
    PartyRole PlaceOf(PartyRole role);
    // Which of the two safe lines each group takes for the explosions, and who stands where on it.
    string WhichLine { get; }
    string SpreadRule { get; }
    // Out on the safe lines, for the Dark Eruption circles.
    Vector3? EruptionSpot(PartyRole role);
}

public sealed class FruP3ApocalypseReview(Pull pull, FruP3ApocalypseState state, IApocalypseStrat strat) : FruReview(pull)
{
    private const float SpiritTakerAt = 24.8f, EruptionAt = 36f, DanceAt = 44f, LandedAt = DanceLandsAt, KnockbackAt = 46.8f, ExplosionRadius = 9f;
    private const PartyRole DanceBait = PartyRole.OffTank;

    protected override Vector2? Planned(PartyRole role, float time) => time == EruptionAt ? Flat(strat.EruptionSpot(role)) : null;

    private static bool Support(PartyRole role) => (int)role < 4;
    private bool SupportGroup(PartyRole role) => Support(strat.PlaceOf(role));
    private static string WaterName(int duration) => $"{Nth(duration - 1)} Dark Water";
    private string Turning => state.Clockwise ? "clockwise" : "counterclockwise";
    private string FirstSpokes => $"{TrueDir(Flat(SpokePosition(state.Spoke(0))))} and {TrueDir(Flat(SpokePosition(state.Spoke(0) + 4)))}";
    private bool LightsOnCardinals => state.Spoke(0) % 2 == 0;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Dark Water", "A debuff on two people at a time, with a short, a medium or a long timer. When it runs out, it's a stack for four. A countdown marker shows over them for the last few seconds.", "water", "Water"),
        Name("Spirit Taker", "A cast bar on the boss. She jumps on one person at random and throws everyone close to them. Spread out."),
        Name("Apocalypse", "Explosions that start in the middle and on two opposite sides, then turn around the arena one step at a time. Two white lights start on opposite sides and walk around the arena the way it will turn, with two more in the middle.", "explosion"),
        Name("white light", "Two of them start on opposite sides and walk around the arena, with two more in the middle. They show where the explosions start and which way they turn."),
        Name("safe line", "The two opposite directions one step back from where the explosions start, against the way they turn. The explosions get there last."),
        Name("Dark Eruption", "A spread marker on everyone. It hits a circle around each person when it goes off."),
        Name("Darkest Dance", "A cast bar on the boss. She jumps on whoever is farthest from her and hits them hard. That should be a tank. Then she knocks everyone back from where she landed."),
        Name("Oracle", "The boss of this phase."),
    ];

    protected override void Describe()
    {
        Fact("Your Dark Water", r => state.WaterDuration(r) switch { 1 => "short", 2 => "medium", 3 => "long", _ => "none" });
        Fact("Swap", r => strat.PlaceOf(r) is var place && place != r ? $"with {You(place)}, because you and {You(Twin(r)!.Value)} had the same water"
            : Twin(r) is { } twin ? $"{You(twin)} had the same water and swapped" : "not needed");
        Fact("Explosions", $"middle, then {FirstSpokes}, turning {Turning}");

        for (var d = 1; d <= 3; d++)
        {
            var duration = d;
            if (d == 2) DescribeSpread();
            if (d == 3) DescribeDance();
            Step($"Water {d}", WaterAt(d), $"The {WaterName(d)}: two stacks for four.", r => WaterResult(r, duration));
        }
        DrawGroups();
        DrawExplosions();
        DrawDance();
    }

    private void DescribeSpread()
    {
        Step("Spirit Taker", SpiritTakerAt, "She jumps on one person at random and throws everyone close to them. Spread out.",
            r => r == state.SpiritTakerTarget ? $"She jumped on {You(r)}, {Ground(At(r, SpiritTakerAt))}."
                : $"She jumped on {You(state.SpiritTakerTarget)}. {You(r)} {Was(r)} {Yalms(Apart(r, state.SpiritTakerTarget, SpiritTakerAt))} away.");
        Step("Explosions", WaveAt(0), $"The middle goes first, then {FirstSpokes}, and it turns {Turning}.",
            r => Pull.HitsOf(ActionId.Apocalypse).FirstOrDefault(h => h.Hits.Contains(r)) is { } hit ? $"{You(r)} {Was(r)} in the {ExplosionName(hit)} one."
                : $"{You(r)} waited {Ground(At(r, WaveAt(0)))}.");
        Step("Dark Eruption", EruptionAt, "A circle on everyone.",
            r => Pull.HitsOf(ActionId.DarkEruption).Where(h => h.Aimed == r).SelectMany(h => h.Hits).Where(o => o != r).Distinct().ToList() is { Count: > 0 } others
                ? $"{Your(r)} circle hit {You(others)} too." : $"{You(r)} had nobody else in {Their(r)} circle.");
    }

    private void DescribeDance()
    {
        Step("Darkest Dance", DanceAt, $"She hits whoever is farthest from her, which should be {You(DanceBait)}.",
            r => DanceHit?.Aimed is not { } target ? "It didn't come out." : target == r ? $"{You(r)} {Was(r)} the farthest, so it hit {Them(r)}."
                : $"It hit {You(target)}. {You(r)} {Was(r)} {Ground(At(r, DanceAt))}.");
        Step("Knockback", KnockbackAt, "From where she landed. Stand between her and the middle.",
            r => $"She landed {TrueDir(Landed)}, and it threw {You(r)} {TrueDir(At(r, KnockbackAt + 1.6f))}.");
    }

    private PullHit? DanceHit => Pull.HitsOf(ActionId.DarkestDance).FirstOrDefault();
    private Vector2 Landed => DanceHit is { Aimed: { } target } dance
        ? Flat(DanceLanding(new Vector3(dance.Caster.X, 0f, dance.Caster.Y), new Vector3(At(target, LandedAt).X, 0f, At(target, LandedAt).Y)))
        : Vector2.Zero;

    // The other of the same half with the same water.
    private PartyRole? Twin(PartyRole role)
        => Everyone.Where(r => r != role && Support(r) == Support(role) && state.WaterDuration(r) == state.WaterDuration(role)).Cast<PartyRole?>().FirstOrDefault();

    private IReadOnlyList<PullHit> WatersAt(int duration) => Pull.HitsOf(ActionId.DarkWater).Where(h => MathF.Abs(h.Time - WaterAt(duration)) < 0.5f).ToList();

    private string WaterResult(PartyRole role, int duration)
    {
        var stacks = WatersAt(duration).Where(h => h.Hits.Contains(role)).ToList();
        return stacks.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack.",
            1 => $"{You(role)} {Was(role)} in {Their(role, stacks[0].Aimed!.Value)} stack with {You(stacks[0].Hits.Where(r => r != role))}.",
            _ => $"{You(role)} {Was(role)} in both stacks.",
        };
    }

    // -- The map --

    private const uint SupportColor = Blue, DpsColor = Fire;

    private void DrawGroups()
    {
        foreach (var role in Everyone)
        {
            Circle(WaterAppliedAt + 1f, WaterAt(3) + 0.6f, role, 1.3f, SupportGroup(role) ? SupportColor : DpsColor);
            if (state.WaterDuration(role) is > 0 and var d) Tag(WaterAppliedAt, WaterAt(d), role, Blue, $"water {d}");
        }
    }

    private void DrawExplosions()
    {
        for (var wave = 0; wave < WaveCount; wave++)
            foreach (var at in state.Explosions(wave).Distinct())
                Circle(WaveAt(wave) - (wave == 0 ? 5f : 1.9f), WaveAt(wave), Flat(at), ExplosionRadius, Orange, $"{wave + 1}");
    }

    private void DrawDance()
    {
        if (DanceHit is null) return;
        Draw(new MapMark(MarkKind.Diamond, LandedAt, WaterAt(3), Landed, White) { Label = "Oracle" });
        foreach (var role in Everyone.Where(r => Alive(r, KnockbackAt)))
            Arrow(LandedAt, KnockbackAt + 1f, role, At(role, KnockbackAt + 1.6f), White);
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.DarkWater => Blue,
        ActionId.DarkEruption => Purple,
        ActionId.DarkestDanceKnockback or ActionId.ShockwavePulsar or ActionId.SpellInWaitingRefrain => null,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return ThrownBySpiritTaker(f, SpreadMove) ?? ThrownByTheDance(f) ?? Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.DarkWater)) return Water(f);
        if (f.Is(ActionId.Apocalypse)) return In("Explosions", InAnExplosion(f));
        if (f.Is(ActionId.DarkEruption)) return TwoOnOne(f, "Dark Eruption", r => SafeLineMove(r, EruptionAt, Slip.TooClose));
        if (f.Is(ActionId.DarkestDance)) return NotTheFarthest(f);
        return null;
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    private IReadOnlyList<PartyRole> GroupOf(PartyRole role) => Everyone.Where(o => o != role && SupportGroup(o) == SupportGroup(role)).ToList();

    private string WhichGroup(PartyRole role)
        => strat.PlaceOf(role) is var place && place != role
            ? $"You had the same Dark Water timer as {You(Twin(role)!.Value)}, so you had to swap with {You(place)}. From then on your group was {You(GroupOf(role))}."
            : $"Your group was {You(GroupOf(role))}.";

    private string WhyGroup(PartyRole role)
    {
        const string rule = "In each group of four, everyone's timer has to be different, and having none counts as one of them. Of two people with the same, whoever comes first in MT, OT, H1, H2 or M1, M2, R1, R2 swaps with the person from the other group who has to do the same.";
        if (Twin(role) is not { } twin) return $"{rule} Nobody in your group had yours, so you stay.";
        return strat.PlaceOf(role) != role ? $"{rule} Between you and {You(twin)}, that was you." : $"{rule} Between you and {You(twin)}, that was {Them(twin)}, so you stay.";
    }

    private Fix WaterMove(PartyRole role, int duration)
    {
        var at = SpotOf(role, WaterAt(duration));
        return Do(role, WaterAt(duration), duration switch
        {
            1 => $"{WhichGroup(role)} When the countdown marker shows over the two people with the short Dark Water, stack with your group {Ground(at)}, and stay there until it goes off.",
            2 => $"{WhichGroup(role)} When the Dark Eruption circles go off, go back in along your side of the safe line and stack with your group {Ground(at)}. Stay there until the second Dark Water goes off.",
            _ => $"{WhichGroup(role)} As soon as you land from the knockback, run back toward Oracle, who stays where she landed, {TrueDir(Landed)}. Stop just past the middle, and stack with your group a few steps to the {(LeftOf(Landed, at) ? "left" : "right")} of it as you look at her.",
        }, WhyGroup(role));
    }

    private static bool LeftOf(Vector2 facing, Vector2 point) => facing.X * point.Y - facing.Y * point.X < 0f;

    private Fix SpreadMove(PartyRole role) => Do(role, SpiritTakerAt,
        $"Her Spirit Taker cast bar is already up during the first Dark Water stack. The moment that stack goes off, spread out: your place is {Ground(SpotOf(role, SpiritTakerAt))}. Stay there until she lands on someone.", $"She jumps on one person at random, so everyone needs space around them. {strat.SpreadRule}");

    // The spokes the explosions reach last: one step back from the first ones, against the turn.
    private IReadOnlyList<Vector2> SafeLine => new[] { 0, 4 }.Select(across => Flat(SpokePosition(state.Spoke(0) + (state.Clockwise ? -1 : 1) + across))).ToList();

    // Not on the line yet when the explosions started, back in before Dark Eruption, too close to somebody for it, still out after it, or lost on the way back.
    private enum Slip { NotThere, BackTooSoon, TooClose, StayedOut, LostOnTheWayBack }

    private Fix SafeLineMove(PartyRole role, float time, Slip slip)
    {
        NoteKind(role, slip);
        bool AtTheWall(PartyRole r) => SpotOf(r, EruptionAt).Length() > ArenaRadius - 3.5f;
        var spot = SpotOf(role, EruptionAt);
        var line = MySide(role);
        var aside = spot - line * Vector2.Dot(spot, line);
        var other = Everyone.Where(r => r != role && AtTheWall(r) == AtTheWall(role) && Vector2.Dot(SpotOf(r, EruptionAt), line) > 1f).Take(1).ToList();
        var place = AtTheWall(role) ? $"the end of the safe line, {Toward(line)}, at the wall. Stand two or three notches {TrueDir(aside)} of the spike behind the waymark{(other.Count > 0 ? $", with {You(other)} on its other side" : "")}"
            : aside.Length() < 2f ? $"your place halfway out on the safe line, {Ground(spot)}"
            : $"your place halfway out, one waymark further back than the safe line: {Ground(spot)}{(other.Count > 0 ? $". {You(other)} stands on the line itself" : "")}";
        var goOut = $"When Spirit Taker lands, go to {place}.";
        const string goIn = "straight back in along your side of the safe line, and stop just off the middle, where nothing lands any more";
        return Do(role, time, slip switch
            {
                Slip.BackTooSoon => $"Don't go back in before the Dark Eruption circles have gone off, because the middle gets hit twice. {goOut} Wait there until the circles go off. Then go {goIn}.",
                Slip.TooClose => $"Keep to your own place for Dark Eruption, so nobody else is in your circle. {goOut} Wait there until the circles go off. Then go {goIn}.",
                Slip.StayedOut => $"You were right to wait out there, but go back in the moment the Dark Eruption circles go off. Go {goIn}.",
                Slip.LostOnTheWayBack => $"The moment the Dark Eruption circles go off, go {goIn}. Don't step to either side of it, because the explosions are still going around there.",
                _ => $"Be out on the safe line before the explosions start. {goOut} Wait there until the Dark Eruption circles go off. Then go {goIn}.",
            },
            $"The explosions do what the white lights showed you. During the first Dark Water stack, two lights start on opposite sides and walk around the arena, one waymark at a time. The explosions start in the middle and in those same two places, and then go around the same way. So the last place they reach is one waymark back from where the lights started, against the way they walk. That's the safe line, and by the time they reach it, the middle is free again. "
            + $"This time the lights started {FirstSpokes} and walked {Turning}, so the safe line was {Join(SafeLine.Select(TrueDir).ToList())}. Lights on {(LightsOnCardinals ? "cardinals" : "intercardinals")} always means it's on {(LightsOnCardinals ? "intercardinals" : "cardinals")}. If you missed the start, look when Spirit Taker lands: it's the waymark with no light on it. {strat.WhichLine}")
            with { Pictures = [.. SafeLinePictures(role, time, slip)] };
    }

    // Out along the end of the safe line `role` goes to.
    private Vector2 MySide(PartyRole role) => Vector2.Normalize(SafeLine.MaxBy(l => Vector2.Dot(l, SpotOf(role, EruptionAt))));

    // -- The pictures --

    private const float JustOffTheMiddle = 3.7f;

    private IEnumerable<Picture> SafeLinePictures(PartyRole role, float time, Slip slip)
    {
        var you = slip switch { Slip.StayedOut => "You were still at the X.", Slip.BackTooSoon => "You were already back at the X.", _ => "You were at the X." };
        var (place, back, x) = (SpotOf(role, EruptionAt), MySide(role) * JustOffTheMiddle, BigX(At(role, time)));
        var onTheWayBack = slip is Slip.StayedOut or Slip.LostOnTheWayBack;
        yield return WholeFloor("Watch the white lights", $"They walk {Turning}. The green line is the safe line.", SpotOf(role, WaterAt(1)), Lights, TheSafeLine);
        yield return WholeFloor("Spirit Taker lands: go out", onTheWayBack ? "The explosions start in the middle and where the lights did." : you, place,
            ExplosionsAt(onTheWayBack ? 0 : WaveBy(time)), StepFrom(SpotOf(role, SpiritTakerAt), place), onTheWayBack ? [] : [x]);
        yield return WholeFloor("Dark Eruption goes off: back in", onTheWayBack ? you : "Now they get to the safe line.", back,
            ExplosionsAt(onTheWayBack ? WaveBy(time) : 3), StepFrom(place, back), onTheWayBack ? [x] : []);
    }

    // The last one that had gone off.
    private static int WaveBy(float time) => Enumerable.Range(0, WaveCount).LastOrDefault(w => WaveAt(w) <= time + 0.1f);

    private IEnumerable<MapMark> ExplosionsAt(int wave)
        => state.Explosions(wave).Select(Flat).Distinct().Select(at => new MapMark(MarkKind.Circle, 0f, 0f, at, Orange) { Size = ExplosionRadius, Filled = true });

    private IEnumerable<MapMark> Lights => new[] { 0, 4 }.SelectMany(across => LightFrom(Flat(SpokePosition(state.Spoke(0) + across)), Flat(SpokePosition(state.Spoke(1) + across))));
    private static IEnumerable<MapMark> LightFrom(Vector2 at, Vector2 to)
        => [new MapMark(MarkKind.Circle, 0f, 0f, at, White) { Size = 1.6f, Filled = true }, new MapMark(MarkKind.Arrow, 0f, 0f, at, White) { To = to }];

    private IEnumerable<MapMark> TheSafeLine
        => [new MapMark(MarkKind.Line, 0f, 0f, Vector2.Normalize(SafeLine[0]) * ArenaRadius, Green) { To = Vector2.Normalize(SafeLine[1]) * ArenaRadius }];

    private Fix DanceMove(PartyRole role) => role == DanceBait
        ? Do(role, DanceAt, $"You take Darkest Dance, so you have to be the farthest from her. Her cast bar is already up during the second Dark Water stack. The moment that stack goes off, run out to the wall, {Toward(SpotOf(role, DanceAt))}, while everyone else goes to the middle. When she has landed in front of you, run past her and stop a few steps in front of her, on the side toward the middle.",
            $"She jumps on whoever is farthest from her. Your place is one more step back from your group's safe line, a quarter turn from where the lights started. They were on {(LightsOnCardinals ? "cardinals, so it's one of the other two cardinals" : "intercardinals, so it's one of the other two intercardinals")}, whichever is closer to you.")
        : Do(role, DanceAt, $"{You(DanceBait)} takes Darkest Dance at the wall, so everyone else has to stay close to her. When the second Dark Water goes off, go to the middle, and don't leave it until she jumps. Then run to where she landed for the knockback.", "She jumps on whoever is farthest from her, and only a tank lives through the hit.");

    private Fix KnockbackMove(PartyRole role) => Do(role, KnockbackAt,
        $"As soon as Oracle lands next to {(role == DanceBait ? "you" : You(DanceBait))}, run to her and stop a few steps in front of her, on the side toward the middle. She landed {Toward(Landed)}. Don't wait for a cast bar, because there isn't one: the knockback comes right after she lands. It should throw you across the arena, and then you run back to her for the third Dark Water.",
        "She throws everyone straight away from where she landed. With her between you and the middle, that's into the wall.");

    // -- Which mistake it was --

    private Finding? Water(Failure f)
    {
        var duration = Enumerable.Range(1, 3).MinBy(d => MathF.Abs(WaterAt(d) - f.HitTime));
        var found = SharedHit(f, 4, $"the {WaterName(duration)}", r => WaterMove(r, duration));
        if (found is not Finding.Blame { Mistake: { By: [var who], Time: var time } mistake } blame || Twin(who) is not { } twin) return found;
        // Standing with the group they'd be in if it had been the other one's turn.
        var swapped = strat.PlaceOf(who) != who;
        if (!WatersAt(duration).Any(h => h.Hits.Contains(who) && h.Hits.Count(r => r != who && SupportGroup(r) != SupportGroup(who)) > 1)) return found;
        return blame with { Mistake = mistake with { What = swapped ? $"{You(who)} had the same Dark Water timer as {You(twin)} and didn't swap." : $"{You(who)} swapped groups, and it was {Your(twin)} turn." } };
    }

    private string ExplosionName(PullHit hit) => hit.Centre.Length() < 1f ? "middle" : TrueDir(hit.Centre);

    private Finding? InAnExplosion(Failure f)
    {
        var wave = Enumerable.Range(0, WaveCount).MinBy(w => MathF.Abs(WaveAt(w) - f.HitTime));
        var name = ExplosionName(f.Hit);
        bool StayedOut(PartyRole r) => f.HitTime > EruptionAt && Vector2.Distance(At(r, f.HitTime), SpotOf(r, EruptionAt)) < 4f;
        Slip SlipOf(PartyRole r) => StayedOut(r) ? Slip.StayedOut : f.HitTime > EruptionAt ? Slip.LostOnTheWayBack : wave > 0 && name == "middle" ? Slip.BackTooSoon : Slip.NotThere;
        return Stood(f, by => wave == 0
                ? name == "middle" ? $"{You(by)} {Was(by)} still in the middle when the explosions started." : $"{You(by)} waited {name}, where the explosions start."
                : by.All(StayedOut) ? $"{You(by)} stayed out on the safe line after Dark Eruption."
                : $"{You(by)} {Was(by)} {(name == "middle" ? "in the middle" : name)} when the explosions got there.",
            r => SafeLineMove(r, f.HitTime, SlipOf(r)), wave == 0 ? $"The first ones hit the middle and {FirstSpokes}, all at once." : $"They started {FirstSpokes} and turned {Turning}, one waymark at a time. They reach the safe line last.");
    }

    private Finding? ThrownByTheDance(Failure f)
    {
        if (Thrown(f, ActionId.DarkestDanceKnockback, KnockbackId.DarkestDance, fromTarget: false) is not { } thrown) return null;
        // She landed on whoever took the dance, so with the wrong person out there's nowhere to stand.
        if (thrown.By.Count == 0)
            return Pull.HitsOf(ActionId.DarkestDance).LastOrDefault(h => h.Time < thrown.Push.Time) is not { Aimed: { } on } dance || on == DanceBait ? null
                : dance.Killed.Count > 0 ? Follows(dance.Killed, "She landed there, and her knockback threw the rest into the wall.")
                : TakenByAnother(dance, $"She lands on whoever takes it, and her knockback threw {You(f.Victims)} into the wall.");
        return Blame(thrown.Push.Time, thrown.By, $"{You(thrown.By)} {Was(thrown.By)} on the wrong side of Oracle for her knockback.",
            $"She landed {TrueDir(Landed)} and it threw {You(f.Victims)} into the wall.", thrown.By.Select(KnockbackMove));
    }

    private Finding? DanceOnTheGroup(Failure f)
    {
        var by = WhoseFault(f.HitTime, f.Victims.Append(DanceBait), p => f.Victims.Any(v => v != DanceBait && Vector2.Distance(p(v), p(DanceBait)) <= f.Hit.Radius + Edge));
        return by.Count == 0 ? null : Blame(f.HitTime, by, by.Contains(DanceBait) ? $"{You(by)} took Darkest Dance too close to {You(f.Victims)}." : $"{You(by)} {Was(by)} too close to {You(DanceBait)} for Darkest Dance.",
            $"It hits everyone within {Yalms(f.Hit.Radius)} of whoever is farthest from her, and only a tank lives through it.",
            by.Select(DanceMove));
    }

    private Finding? NotTheFarthest(Failure f)
        => TakenByAnother(f.Hit, $"Only a tank lives through it, and it hit {You(f.Victims)}.")
           ?? (Alive(DanceBait, f.HitTime) ? DanceOnTheGroup(f) : Follows([DanceBait], "That left nobody to take Darkest Dance."));

    private Finding? TakenByAnother(PullHit dance, string then)
    {
        var living = Living(dance.Time);
        var by = WhoseFault(dance.Time, living, p => living.MaxBy(r => Vector2.Distance(p(r), dance.Caster)) != DanceBait);
        return by.Count == 0 ? null : Blame(dance.Time, by,
            !by.Contains(DanceBait) ? $"{You(by)} {Was(by)} farther from Oracle than {You(DanceBait)}."
                : OnTheWay(DanceBait, dance.Time) ? $"{You(by)} {Was(by)} still running out when Darkest Dance went off." : $"{You(by)} {Verb(by, "weren't", "wasn't")} far enough out to take Darkest Dance.",
            $"Darkest Dance goes to whoever is farthest from her. {then}", by.Select(DanceMove));
    }
}

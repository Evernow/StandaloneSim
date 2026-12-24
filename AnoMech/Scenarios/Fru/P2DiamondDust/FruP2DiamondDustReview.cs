using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P2DiamondDust.FruP2DiamondDustScenario;

namespace AnoMech.Scenarios.Fru.P2DiamondDust;

public interface IDiamondDustStrat
{
    // Octant clockwise from north for the kick, the cones and the stones.
    int ClockOf(PartyRole role);
    string WhyClock(PartyRole role);
    // The octant its group is thrown to.
    int KnockbackOctant(PartyRole role);
    // Which group is thrown to which of the first ice circles.
    string WhichIcicle { get; }
    // What the mirror's place changes, if the strat looks at it.
    string? MirrorNote { get; }
    // The way round the edge its group walks, and why.
    bool WalksClockwise(PartyRole role);
    string WhyThatWay { get; }
}

public sealed class FruP2DiamondDustReview(Pull pull, Rolls<FruP2DiamondDustRolls> rolls, IDiamondDustStrat strat) : FruReview(pull)
{
    private const float KickAt = 20.7f, ConesAt = 21.7f, StonesAt = 23.3f, StrikeAt = 27.6f, StarsAt = 30.1f, GazeAt = 40.05f, FirstTwinAt = 46.2f, SecondTwinAt = 48.67f;
    private const float FirstSlideAt = 44.2f, SecondSlideAt = 46.6f;
    private const float KickOut = 16f, KickIn = 4f, IcicleReach = 10f, StarReach = 5f, MirrorShowsAt = 25.15f;
    private static readonly float[] IciclesAt = [23.38f, 27.43f, 31.43f];

    private bool Axe => rolls.Kick == DiamondDustKick.Axe;
    private bool Stillness => rolls.Twin == DiamondDustTwin.Stillness;
    private bool Marked(PartyRole role) => rolls.FrigidStones.Contains(role);
    private string Direction(PartyRole role) => Toward(Flat(Point(strat.ClockOf(role), 10f)));
    private static string NameOf(uint actionId) => Natives.Data.ActionName(actionId);
    private string TwinName => NameOf(rolls.Twin.First.ActionId);
    private Vector2 Mirror => Flat(rolls.MirrorPosition);
    private Vector2 Gaze => Flat(rolls.GazePosition);
    private IReadOnlyList<PartyRole> HolyGroup(PartyRole role) => Everyone.Where(o => o != role && strat.KnockbackOctant(o) == strat.KnockbackOctant(role)).ToList();
    private static bool BehindFirst(bool stillness, bool first) => stillness == first;
    private static string SideOfTheMirror(bool behind) => behind ? "behind the mirror copy" : "in front of the mirror copy";

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Frigid Stone", "A spread marker on four people: either both tanks and both healers, or all four DPS. When it goes off, it hits a circle around each of them and leaves an ice star on the floor there.", "stone"),
        Name("Axe Kick", "A cast bar on the mirror copy, in the middle. When it finishes, it hits a big circle around her, out to the outer black ring on the floor. Get out. She says \"Cleave!\" as it starts."),
        Name("Scythe Kick", "A cast bar on the mirror copy, in the middle. When it finishes, it hits everywhere except right next to her (a donut). Stay in. She says \"Reap!\" as it starts."),
        Name("mirror copy", "The boss's reflection. It does the kick in the middle, then stands on a waymark and casts the last two cleaves."),
        Name("ice circle", "Big AoE circles around the edge. The first set is two of them, across from each other, and it decides which directions are safe and where your group goes for the knockback. Then come a set of four and one more set of two."),
        Name("House of Light", "Cones from the middle at the four people closest to it. It has no cast bar: it goes off about a second after the kick."),
        Name("Heavenly Strike", "A knockback that throws everyone from the middle to the wall. It has no cast bar, but it lands at the same moment as the second set of ice circles."),
        Name("ice star", "What a Frigid Stone leaves on the floor. It bursts right after the knockback: a small circle and eight straight lines, one in each direction."),
        Name("Sinbound Holy", "A stack for four on each healer, four times in a row. Every hit leaves a puddle that kills whoever stands in it.", "Holy"),
        Name("Shining Armor", "A gaze from the boss at the edge of the arena. Anyone facing her when it goes off gets hit.", "Gaze"),
        Name("Twin Stillness", "A cast bar on the mirror copy: two cleaves, one right after the other. In front of her first, then behind her. So you start behind her. She says \"In stillness, freeze!\""),
        Name("Twin Silence", "A cast bar on the mirror copy: two cleaves, one right after the other. Behind her first, then in front of her. So you start in front of her. She says \"Sink into silence!\""),
        Name("Twin", "Twin Stillness or Twin Silence, a cast bar on the mirror copy: two cleaves, one in front of her and one behind her. The name tells you which comes first."),
        Name("floor freezes", "From then on, any step slides you in a straight line almost all the way across the arena. You can't stop or turn until it ends.", "frozen floor"),
    ];

    protected override void Describe()
    {
        Fact("Kick", $"{NameOf(rolls.Kick.Action.ActionId)}, {(Axe ? "out" : "in")}");
        Fact("First ice circles", Join(rolls.Icicles(0).Select(i => TrueDir(Flat(i))).ToList()));
        Fact("Frigid Stone markers", rolls.FrigidStones == RoleGroup.Supports ? "tanks and healers" : "DPS");
        Fact("Your direction", Direction);
        Fact("Your stack", r => $"with {You(HolyGroup(r))}");
        Fact("Mirror copy", $"{Toward(Mirror)}{(strat.MirrorNote is { } note ? $", {note}" : "")}");
        Fact("Boss at the edge", TrueDir(Gaze));
        Fact("Twin", $"{TwinName}, so {SideOfTheMirror(BehindFirst(Stillness, first: true))} first");

        Step("Kick", KickAt, Axe ? "Axe Kick: out, past the outer black ring on the floor." : "Scythe Kick: in, inside the points of the small star on the floor.", r => $"{You(r)} {Was(r)} {Ground(At(r, KickAt))}.");
        Step("House of Light", ConesAt, "Cones at the four people closest to the middle, who should be the four without a Frigid Stone marker.",
            r => Pull.HitsOf(ActionId.HouseOfLightDiamondDust).Count(h => h.Hits.Contains(r)) switch { 0 => $"No cone hit {You(r)}.", 1 => $"One cone hit {You(r)}.", var n => $"{Count(n)} cones hit {You(r)}." });
        Step("Frigid Stone", StonesAt, "Each of the four markers leaves an ice star where its player stands.", r => $"{You(r)} {(Marked(r) ? "dropped an ice star" : Verb(r, "were", "was"))} {Ground(At(r, StonesAt))}.");
        Step("Knockback", StrikeAt, "Heavenly Strike throws everyone straight away from the middle.", r => $"{You(r)} flew {Toward(At(r, StrikeAt + 1.8f))}.");
        Step("Ice stars", StarsAt, "Each ice star bursts: a small circle, and lines in all eight directions.", r => $"{You(r)} {Was(r)} {Ground(At(r, StarsAt))}.");
        for (var wave = 0; wave < HolyWaves; wave++)
        {
            var w = wave;
            Step($"Holy {w + 1}", HolyAt(w), "A stack for four on each healer. It leaves a puddle, so walk on along the wall after every hit.", r => HolyResult(r, w));
        }
        Step("Gaze", GazeAt, "Look away from the boss at the edge. The floor freezes right after.", r => Pull.HitsOf(ActionId.ShiningArmor).Any(h => h.Killed.Contains(r)) ? $"{You(r)} {Was(r)} facing her." : $"{You(r)} {Was(r)} looking away.");
        Step("First Twin", FirstTwinAt, $"{TwinName}: be {SideOfTheMirror(BehindFirst(Stillness, first: true))}.", r => $"{You(r)} {Was(r)} {SideOfTheMirror(BehindMirror(At(r, FirstTwinAt)))}.");
        Step("Second Twin", SecondTwinAt, $"The other side: be {SideOfTheMirror(BehindFirst(Stillness, first: false))}.", r => $"{You(r)} {Was(r)} {SideOfTheMirror(BehindMirror(At(r, SecondTwinAt)))}.");

        DrawKickAndIcicles();
        DrawStars();
        DrawHolies();
        DrawMirrorAndGaze();
    }

    private bool BehindMirror(Vector2 at) => at != Mirror && Vector2.Dot(Vector2.Normalize(at - Mirror), Vector2.Normalize(Mirror)) > MathF.Sqrt(0.5f);
    private IReadOnlyList<PullHit> HoliesAt(int wave) => Pull.HitsOf(ActionId.SinboundHoly).Where(h => MathF.Abs(h.Time - HolyAt(wave)) < 0.5f).ToList();

    private string HolyResult(PartyRole role, int wave)
    {
        var stacks = HoliesAt(wave).Where(h => h.Hits.Contains(role)).ToList();
        return stacks.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack.",
            1 => $"{You(role)} {Was(role)} in {Your(stacks[0].Aimed!.Value)} stack, {Ground(At(role, HolyAt(wave)))}.",
            _ => $"{You(role)} {Was(role)} in both stacks.",
        };
    }

    // -- The map --

    private void DrawKickAndIcicles()
    {
        if (Axe) Circle(15f, KickAt, Vector2.Zero, KickOut, Orange);
        else Ring(15f, KickAt, Vector2.Zero, KickIn, ArenaRadius, Orange);
        for (var wave = 0; wave < IciclesAt.Length; wave++)
            foreach (var icicle in rolls.Icicles(wave)) Circle(IciclesAt[wave] - 4f, IciclesAt[wave], Flat(icicle), IcicleReach, Blue, $"{wave + 1}");
    }

    private void DrawStars()
    {
        foreach (var role in Everyone.Where(Marked)) Tag(15.1f, StonesAt, role, Blue, "stone");
        foreach (var star in Pull.HitsOf(ActionId.FrigidStone))
        {
            Draw(new MapMark(MarkKind.Diamond, StonesAt, StarsAt, star.Centre, Blue));
            Circle(StonesAt + 2f, StarsAt + 0.5f, star.Centre, StarReach, Blue, filled: true);
            for (var way = 0; way < 4; way++)
            {
                var facing = way * MathF.PI / 4f;
                var back = star.Centre - new Vector2(MathF.Sin(facing), MathF.Cos(facing)) * 40f;
                Rect(StarsAt - 1.5f, StarsAt + 0.5f, back, facing, 5f, 80f, Blue, filled: true);
            }
        }
    }

    private IReadOnlyList<HolyPuddle> Puddles => HolyPuddles(Pull.HitsOf(ActionId.SinboundHoly), PuddleShowsAfterHoly, PuddleArmsAfterHoly, PuddleShowsAfterHoly + PuddleFadesAfterShowing);

    private void DrawHolies()
    {
        foreach (var puddle in Puddles) Circle(puddle.Shows, puddle.Fades, puddle.At, HolyPuddle.Radius, Light);
        foreach (var healer in new[] { PartyRole.RegenHealer, PartyRole.ShieldHealer }) Tag(25.8f, HolyAt(HolyWaves - 1), healer, Yellow, "stack");
        foreach (var role in Everyone)
            Circle(StarsAt - 1f, HolyAt(HolyWaves - 1) + 0.5f, role, 1.3f, role == PartyRole.RegenHealer || HolyGroup(role).Contains(PartyRole.RegenHealer) ? Green : Purple);
    }

    private void DrawMirrorAndGaze()
    {
        Draw(new MapMark(MarkKind.Diamond, MirrorShowsAt, Pull.End, Mirror, Blue) { Label = "Mirror copy" });
        Draw(new MapMark(MarkKind.Diamond, 32.8f, GazeAt + 0.5f, Gaze * 0.97f, Light) { Label = "Gaze" });
        var inward = MathF.Atan2(-Mirror.X, -Mirror.Y);
        foreach (var (first, from, at) in new[] { (true, 43f, FirstTwinAt), (false, FirstTwinAt + 0.1f, SecondTwinAt) })
        {
            var hitsTheFront = BehindFirst(Stillness, first);
            Draw(new MapMark(MarkKind.Cone, from, at, Mirror, Orange)
                { Angle = hitsTheFront ? inward : inward + MathF.PI, Width = hitsTheFront ? 3f * MathF.PI / 4f : MathF.PI / 4f, Size = 40f, Filled = true });
        }
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.SinboundHoly => Yellow,
        ActionId.HouseOfLightDiamondDust => Light,
        ActionId.IcicleImpact or ActionId.FrigidStone => Blue,
        ActionId.DiamondDust or ActionId.HeavenlyStrike or ActionId.ShiningArmor or ActionId.FrigidNeedleCircle or ActionId.FrigidNeedleCross => null,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.StatusId == StatusId.Bleeding) return Bled(f, Puddles, "Sinbound Holy", PuddleFix, StackMove);
        if (f.Is(0)) return ThrownIntoTheWall(f) ?? Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.AxeKick, ActionId.ScytheKick)) return Kicked(f);
        if (f.Is(ActionId.IcicleImpact)) return UnderAnIcicle(f);
        if (f.Is(ActionId.HouseOfLightDiamondDust)) return TwoCones(f);
        if (f.Is(ActionId.FrigidStone)) return OnTopOfAStone(f) ?? ConeBeforeTheStone(f);
        if (f.Is(ActionId.FrigidNeedleCircle, ActionId.FrigidNeedleCross)) return ThrownTheWrongWay(f) ?? OutsideTheGap(f) ?? StarOnTheWrongSpot(f);
        if (f.Is(ActionId.SinboundHoly)) return SharedHit(f, 4, $"the {Nth(WaveAt(f.HitTime))} Sinbound Holy", r => StackMove(r, f.HitTime));
        if (f.Is(ActionId.ShiningArmor)) return LookedAtTheGaze(f);
        if (f.Is(rolls.Twin.First.ActionId)) return OnTheWrongSideOfTheMirror(f, first: true);
        return f.Is(rolls.Twin.Second.ActionId) ? OnTheWrongSideOfTheMirror(f, first: false) : null;
    }

    private static int WaveAt(float time) => Enumerable.Range(0, HolyWaves).MinBy(w => MathF.Abs(HolyAt(w) - time));

    // -- What to do instead: one movement each, from where it starts to where it ends --

    private string Marker(PartyRole role) => Marked(role) ? "You had a Frigid Stone marker" : "You didn't have a Frigid Stone marker";

    private Fix KickMove(PartyRole role) => Do(role, KickAt, (Axe, Marked(role)) switch
    {
        (true, true) => $"{Marker(role)}. As soon as you see Axe Kick on the mirror copy's cast bar, run out {Direction(role)}, past the outer black ring on the floor, all the way to the wall. The four without a marker stop right past the ring, because they have to get back in. Stay at the wall until your marker disappears, then go to the middle for the knockback.",
        (true, false) => $"{Marker(role)}. As soon as you see Axe Kick on the mirror copy's cast bar, run out {Direction(role)}, and stop right past the outer black ring on the floor. The four with a marker go past you to the wall. The moment the cast bar finishes, run straight back in, stop just short of the middle on that same side, and take one House of Light cone.",
        (false, true) => $"{Marker(role)}. As soon as you see Scythe Kick on the mirror copy's cast bar, go in, {Direction(role)}: a couple of steps farther out than the four without a marker, but still inside the points of the small star on the floor. The moment the cast bar finishes, go straight out to the inner black ring, just in front of the waymarks, and stand still there. When your marker disappears, go back to the middle for the knockback.",
        _ => $"{Marker(role)}. As soon as you see Scythe Kick on the mirror copy's cast bar, go in and stand right next to the middle, on its {TrueDir(SpotOf(role, KickAt))} side. The four with a marker stand a couple of steps behind you. When the cast bar finishes they go out, and you stay there and take one House of Light cone.",
    }, strat.WhyClock(role));

    // From the kick until the markers are gone.
    private string AfterTheKick(PartyRole role) => (Axe, Marked(role)) switch
    {
        (true, true) => $"{Marker(role)}, so the House of Light cones weren't yours. Stay at the wall, {Direction(role)}, while the other four run in for them. When your marker disappears, go to the middle for the knockback.",
        (true, false) => $"{Marker(role)}, so you take a House of Light cone. The moment Axe Kick's cast bar finishes, run straight in from the outer black ring, stop just short of the middle on its {TrueDir(SpotOf(role, KickAt))} side, and stay there. The four with a marker stay at the wall.",
        (false, true) => $"{Marker(role)}, so the House of Light cones weren't yours. The moment Scythe Kick's cast bar finishes, go straight out to the inner black ring, {Direction(role)}, and stand still there, just in front of the waymarks. When your marker disappears, go back to the middle for the knockback.",
        _ => $"{Marker(role)}, so you take a House of Light cone. When Scythe Kick's cast bar finishes, stay where you are, right next to the middle on its {TrueDir(SpotOf(role, KickAt))} side. The four with a marker go out past you.",
    };

    private Fix ConeMove(PartyRole role) => Do(role, ConesAt, AfterTheKick(role), $"The cones go to the four people closest to the middle, so those have to be the four without a marker, each in a direction of their own. {strat.WhyClock(role)}");
    private Fix StoneMove(PartyRole role) => Do(role, StonesAt, AfterTheKick(role), strat.WhyClock(role));

    private Fix KnockbackMove(PartyRole role) => Do(role, StrikeAt,
        $"When the Frigid Stone markers disappear, everyone goes to the middle. Stand right next to it, {Toward(SpotOf(role, StrikeAt))}, just inside the points of the small star on the floor. {You(HolyGroup(role))} stand there with you, and the other four straight across. Heavenly Strike hits when the next ice circles land.",
        $"Heavenly Strike throws you straight away from the middle, so where you stand decides where you land. {strat.WhichIcicle}");

    private Fix GapMove(PartyRole role) => Do(role, StarsAt,
        $"The ice stars are on the floor before the knockback, so pick your gap while you wait in the middle. Each one sends lines in all eight directions. This time the gap was {Toward(SpotOf(role, StarsAt))}, at the wall. The moment you land from Heavenly Strike, step along the wall into it and stay there with your group for the first Sinbound Holy.",
        "The lines go exactly north, northeast, east and so on from every ice star. They burst about a second after you land, so there's only time for one short step.");

    private Fix StackMove(PartyRole role, float time)
    {
        var wave = WaveAt(time);
        var place = Ground(SpotOf(role, HolyAt(wave)));
        return Do(role, HolyAt(wave), wave == 0
                ? $"When the ice stars have burst, stack with {You(HolyGroup(role))} where the knockback put you, {place}. Don't start walking before the first Sinbound Holy hits you."
                : $"Your stack is with {You(HolyGroup(role))}. Each time a Sinbound Holy hits you, walk on {Way(role)} along the wall together, about half the way to the next waymark, and stop for the next one. The {Nth(wave)} one was {place}.",
            wave == 0 ? strat.WhichIcicle : WhyWay);
    }

    private string Way(PartyRole role) => strat.WalksClockwise(role) ? "clockwise" : "counterclockwise";
    private string WhyWay => $"The mirror copy was {TrueDir(Mirror)}. {strat.WhyThatWay}";

    private Fix PuddleFix(PartyRole role, float time)
        => time < IceStart
            ? Do(role, time, $"Every Sinbound Holy leaves a puddle where your group stood. So each time one hits you, walk on {Way(role)} along the wall with {You(HolyGroup(role))}, about half the way to the next waymark, and never turn back. After the fourth one, keep going the same way until you're clear of its puddle too.", WhyWay)
            : Do(role, time, $"The puddles are still there when the floor freezes, and a slide goes straight ahead almost all the way across. Before each slide, look at where it ends, and aim past the puddles. This time {Ground(SpotOf(role, time))} was clear.", "The puddles disappear one at a time, in the order they were dropped, so the last ones are the ones to look out for.");

    private string AroundTheMirror(bool behind) => behind ? $"behind the mirror copy: aim just past its side, so you stop between it and the wall. It stood {Toward(Mirror)}" : $"in front of the mirror copy, away from the wall behind it. It stood {Toward(Mirror)}";

    private Fix TwinMove(PartyRole role, bool first)
    {
        var behind = BehindFirst(Stillness, first);
        var nextToIt = first && Vector2.Distance(SpotOf(role, IceStart), SpotOf(role, FirstSlideAt - 0.2f)) > 10f;
        return Do(role, first ? FirstTwinAt : SecondTwinAt, first
                ? (nextToIt ? "Your group's walk ended next to the mirror copy, so slide across the arena once, right after the floor freezes. " : "")
                    + (BehindMirror(SpotOf(role, FirstSlideAt - 0.2f)) == behind
                        ? $"{(nextToIt ? "Then watch" : "Watch")} the mirror copy's cast bar. It said {TwinName}, so you stay {AroundTheMirror(behind)}. When that cast bar finishes, slide to its other side."
                        : $"{(nextToIt ? "Then watch" : "Watch")} the mirror copy's cast bar. It said {TwinName}, so as soon as you've read it, slide {AroundTheMirror(behind)}. When that cast bar finishes, slide back to the other side.")
                : $"{TwinName} hits twice. The moment its cast bar finishes and the first cleave hits, slide {AroundTheMirror(behind)}. Everyone goes at the same time.",
            $"Twin Stillness hits in front of the mirror copy first and then behind it. Twin Silence is the other way around. {(first ? "A slide takes about half of the cast bar, so go as soon as you've read it." : "The second cleave comes soon after the first, so that slide can't wait.")}");
    }

    // -- Which mistake it was --

    private Finding? Kicked(Failure f)
        => Stood(f, by => Axe
                ? Paced(by, KickAt, $"{You(by)} went back in before Axe Kick's cast bar finished.", $"{You(by)} {Was(by)} still running out when Axe Kick's cast bar finished.",
                    $"{You(by)} stayed in for Axe Kick.", $"{You(by)} {Was(by)} inside the outer black ring when Axe Kick's cast bar finished.")
                : Paced(by, KickAt, $"{You(by)} left before Scythe Kick's cast bar finished.", $"{You(by)} {Was(by)} still running in when Scythe Kick's cast bar finished.",
                    $"{You(by)} stayed out for Scythe Kick.", $"{You(by)} {Was(by)} too far out when Scythe Kick's cast bar finished."),
            KickMove, Axe ? "It hits everything inside the outer black ring on the floor." : "It hits everything outside the points of the small star on the floor.");

    private Finding? UnderAnIcicle(Failure f)
    {
        var wave = Enumerable.Range(0, IciclesAt.Length).MinBy(w => MathF.Abs(IciclesAt[w] - f.HitTime));
        return Stood(f, $"$ stood under the {Nth(wave)} ice circles.", r => wave switch { 0 => StoneMove(r), 1 => KnockbackMove(r), _ => GapMove(r) },
            $"They landed {Join(rolls.Icicles(wave).Select(i => TrueDir(Flat(i))).ToList())}, and they're big: each one reaches from the wall to a few steps short of the middle.");
    }

    private Finding? TwoCones(Failure f)
    {
        var living = Living(f.HitTime);
        IReadOnlyList<PartyRole> Baits(Func<PartyRole, Vector2> p) => living.OrderBy(r => p(r).Length()).Take(4).ToList();
        IReadOnlyList<PartyRole> On(PartyRole victim, Func<PartyRole, Vector2> p) => Baits(p).Where(b => f.Hit.CoversFrom(p(b), p(victim))).ToList();
        var by = WhoseFault(f.HitTime, living, p => f.Victims.Any(v => On(v, p).Count > 1));
        if (by.Count == 0) return null;
        var who = by[0];
        var tookACone = Baits(r => At(r, f.HitTime));
        var instead = tookACone.Where(r => Marked(r) && !by.Contains(r)).ToList();
        var others = On(f.Victim, r => At(r, f.HitTime)).Append(f.Victim).Except(by).Distinct().ToList();
        return Blame(f.HitTime, by,
            Marked(who) && tookACone.Contains(who) ? $"{You(by)} had a Frigid Stone marker and {Was(by)} close enough to the middle to take a House of Light cone."
                : !by.Any(Marked) && !by.Any(tookACone.Contains) && instead.Count > 0 ? $"{You(by)} {(OnTheWay(who, f.HitTime) ? $"{Was(by)} still running in" : $"{Was(by)} too far out")} for House of Light, so {You(instead)} took {Their(by)} cone."
                : others.Count > 0 ? $"{You(by)} {Was(by)} in line with {You(others)} for House of Light." : $"{You(by)} {Was(by)} in line with each other for House of Light.",
            $"Two cones hit {You(f.Victims)}, and the second one kills.", by.Select(ConeMove));
    }

    private Finding? OnTopOfAStone(Failure f)
    {
        var found = TwoOnOne(f, "Frigid Stone", StoneMove, Everyone.Where(Marked).ToList());
        return found is Finding.Blame { Mistake: { By: var by } mistake } blame && !Axe && by.Count > 0 && by.All(r => Marked(r) && At(r, StonesAt).Length() < 5.5f)
            ? blame with { Mistake = mistake with { What = $"{You(by)} stayed in the middle with {Their(by)} Frigid Stone marker{(by.Count > 1 ? "s" : "")}." } } : found;
    }

    private Finding? ConeBeforeTheStone(Failure f)
    {
        if (Pull.HitsOf(ActionId.HouseOfLightDiamondDust).FirstOrDefault(h => h.Hits.Contains(f.Victim)) is not { } cone) return null;
        var living = Living(cone.Time);
        var by = WhoseFault(cone.Time, living, p => living.OrderBy(r => p(r).Length()).Take(4).Any(b => f.Victims.Any(v => cone.CoversFrom(p(b), p(v)))));
        if (by.Count == 0) return null;
        return Blame(cone.Time, by, by.Intersect(f.Victims).Any() ? $"{You(by)} had a Frigid Stone marker and stood in a House of Light cone." : $"{You(by)} took {Their(by)} House of Light cone through {You(f.Victims)}.",
            $"It left {You(f.Victims)} weak to {Their(f.Victims)} own Frigid Stone, which went off right after.", by.Select(ConeMove));
    }

    // Thrown this far from where the strat's own place would have sent them, one step doesn't reach the gap.
    private const float FarFromTheGap = 4f;

    private Finding? ThrownTheWrongWay(Failure f)
    {
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime)) && At(v, StrikeAt).Length() > 0.1f && SpotOf(v, StrikeAt).Length() > 0.1f
            && Vector2.Distance(Vector2.Normalize(At(v, StrikeAt)), Vector2.Normalize(SpotOf(v, StrikeAt))) * ArenaRadius > FarFromTheGap).ToList();
        return by.Count == 0 ? null : BlameIn("Knockback", StrikeAt, by, $"{You(by)} stood on the wrong side of the middle for Heavenly Strike.",
            $"It threw {You(by)} {Toward(At(by[0], f.HitTime))}, into an ice star's burst and too far from the gap to step into it.", by.Select(KnockbackMove));
    }

    private Finding? OutsideTheGap(Failure f)
        => Stood(f, "$ didn't step into the gap between the ice stars' lines.", GapMove, "They burst right after everyone landed.");

    private Finding? StarOnTheWrongSpot(Failure f)
    {
        var owner = Everyone.Where(Marked).MinBy(r => Vector2.Distance(At(r, StonesAt), f.Hit.Centre));
        var by = WhoseFault(StonesAt, [owner], p => f.Victims.Any(v => f.Hit.CoversFrom(p(owner), At(v, f.HitTime))));
        return by.Count == 0 ? null : Blame(StonesAt, by, $"{You(by)} dropped {Their(by)} Frigid Stone in the wrong place, {Ground(At(owner, StonesAt))}.", $"The ice star it left burst over the gap {You(f.Victims)} had to stand in.", by.Select(StoneMove));
    }

    private Finding? ThrownIntoTheWall(Failure f)
    {
        if (Thrown(f, ActionId.HeavenlyStrike, KnockbackId.HeavenlyStrike, fromTarget: false) is not { By.Count: > 0 } thrown) return null;
        return Blame(thrown.Push.Time, thrown.By, $"{You(thrown.By)} {Was(thrown.By)} too far from the middle for Heavenly Strike.",
            $"It threw {You(f.Victims)} into the wall. It only leaves enough room if you start right next to the middle.",
            thrown.By.Select(KnockbackMove));
    }

    private Finding LookedAtTheGaze(Failure f)
        => Blame(f.HitTime, f.Victims, $"{You(f.Victims)} {Was(f.Victims)} facing the boss when Shining Armor went off.", "It kills anyone who's looking at her.",
            f.Victims.Select(r => Do(r, f.HitTime, $"When the fourth Sinbound Holy hits, finish your walk along the wall with your group, then stop and turn your back to the boss at the edge. She was {TrueDir(Gaze)}. Don't move again after that, because the floor freezes right after Shining Armor.",
                "The boss and the mirror copy swap looks during the stacks. The one at the edge, now in her light form, does the gaze. The one inside the arena, now in ice form, does the two cleaves after it.")));

    private Finding? OnTheWrongSideOfTheMirror(Failure f, bool first)
    {
        var by = WhoseFault(f.HitTime, f.Victims, p => f.Victims.Any(v => f.Hit.Covers(p(v))));
        var slideAt = first ? FirstSlideAt : SecondSlideAt;
        if (by.Count == 0) return PuddleInTheWay(f, first, slideAt);
        var who = by[0];
        var moved = Vector2.Distance(At(who, slideAt - 0.1f), At(who, f.HitTime));
        var moving = Vector2.Distance(At(who, f.HitTime - 0.15f), At(who, f.HitTime)) > 0.8f;
        var cleave = $"{TwinName}'s {(first ? "first" : "second")} cleave";
        return Blame(f.HitTime, by,
            moving ? $"{You(by)} slid too late for {cleave}." : moved < 3f ? $"{You(by)} didn't slide for {cleave}." : $"{You(by)} slid to the wrong side for {cleave}.",
            BehindFirst(Stillness, first) ? "It hits everything except the strip of floor behind the mirror copy." : "It hits the strip of floor behind the mirror copy.",
            by.Select(r => TwinMove(r, first)));
    }

    // They couldn't slide, because a puddle that belonged somewhere else lay across the way.
    private Finding? PuddleInTheWay(Failure f, bool first, float slideAt)
    {
        var behind = BehindFirst(Stillness, first);
        var end = Vector2.Normalize(Mirror) * (behind ? 15f : -17f);
        bool Blocks(Vector2 puddle) => f.Victims.Any(v => FromTheLine(puddle, At(v, slideAt), end) < HolyPuddle.Radius + 0.35f);
        var inTheWay = Puddles.Where(p => p.Fades > slideAt && Blocks(p.At) && !Blocks(SpotOf(p.By, p.DroppedAt))).ToList();
        if (inTheWay.Count == 0) return null;
        var puddle = inTheWay[^1];
        var all = f.Victims.Count == Living(f.HitTime).Count;
        var others = f.Victims.Where(v => v != puddle.By).ToList();
        return Blame(puddle.DroppedAt, [puddle.By],
            $"{You(puddle.By)} dropped {Their(puddle.By)} {Nth(puddle.Drop)} Sinbound Holy puddle {(all ? "where everyone had to slide" : others.Count > 0 ? $"where {You(others)} had to slide" : $"in {Their(puddle.By)} own way")}.",
            $"You can't slide through a puddle, so {(all ? "nobody could" : $"{You(f.Victims)} couldn't")} get {SideOfTheMirror(behind)} for {TwinName}'s {(first ? "first" : "second")} cleave.",
            StackMove(puddle.By, puddle.DroppedAt));
    }

    private static float FromTheLine(Vector2 point, Vector2 from, Vector2 to)
        => Vector2.Distance(point, Vector2.Lerp(from, to, Math.Clamp(Vector2.Dot(point - from, to - from) / (to - from).LengthSquared(), 0f, 1f)));
}

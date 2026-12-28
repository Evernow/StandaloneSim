using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Fru.P5Pandora;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5ParadiseRegainedState;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

public interface IParadiseStrat
{
    string WhyTower(PartyRole role);
    // Where MT takes the first wing, looking at her from the first tower.
    string FirstWingPlace { get; }
    int? TowerOf(PartyRole role);
    int BaitsRound(PartyRole role);
    // West is the light line, or wherever her left is.
    bool StandsWest(PartyRole role, int round);
    // From when a tower is up until its wing and its tether have hit.
    Vector3? WingSpot(PartyRole role, int wing);
    // As a pair of lines is aimed, and from when it has hit until its echo has too.
    Vector3? LineSpot(PartyRole role, int round);
    Vector3? GapSpot(PartyRole role, int round);
    // Back to her front, instead of into the last gap.
    bool GoesRoundHer(PartyRole role);
}

public sealed class FruP5ParadiseRegainedReview(Pull pull, FruP5ParadiseRegainedState state, IParadiseStrat strat, FruP5PandoraTargets targets, bool linesOnly = false) : FruReview(pull)
{
    private const int Rounds = 4, LineNeeds = 4;
    private const float LinesHitAfter = 0.23f;
    private const float WingsCastAt = 8.3f;
    // Whoever took her longer ago than this did it for the wings before.
    private const float TimeToTakeHerBack = 60f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Paradise Regained", "A cast bar on the boss. Three towers appear one after another."),
        Name("tower", "Circles on the floor that each need two people when they go off. They go off in the order they came out."),
        Name("dark wing", "One of her two wings. It hits in front of her and to her right. Only behind her on her left is safe."),
        Name("light wing", "One of her two wings. It hits in front of her and to her left. Only behind her on her right is safe."),
        Name("Wings Dark and Light", "Her cast bar for the two wings. It names the one she does first."),
        Name("dark tether", "Goes to whoever is closest to her and hits them hard. The tank who isn't taking the wing stands right under her."),
        Name("light tether", "Goes to whoever is farthest from her and hits them hard. The tank who isn't taking the wing runs far out."),
        Name("Polarizing Strikes", "A cast bar on the boss. A light line and a dark line hit at the same time, one at each of the two people in front. You can't take the same colour twice in a row."),
        Name("light line", "One of the two lines from Polarizing Strikes. It's the one on her left, which is west while she faces north."),
        Name("dark line", "One of the two lines from Polarizing Strikes. It's the one on her right, which is east while she faces north."),
        Name("echo", "Each line hits its own place a second time, a couple of seconds later."),
        Name("Pandora", "The boss of this phase."),
    ];

    private static readonly uint[] Cleaves = [ActionId.WingsCleaveDark, ActionId.WingsCleaveLight];
    private static readonly uint[] Busters = [ActionId.WingsBusterDark, ActionId.WingsBusterLight];
    private static readonly uint[] LeaveMagicVuln = [.. Busters, ActionId.ParadiseTowerExplosion];
    private static readonly uint[] Lines = [ActionId.CruelPathOfLight, ActionId.CruelPathOfDarkness];
    private static readonly uint[] Echoes = [ActionId.CruelPathOfLightEcho, ActionId.CruelPathOfDarknessEcho];

    private static float WingAt(int wing) => wing == 0 ? TowerHitAt(0) : 19.4f;
    private static float TetherAt(int wing) => wing == 0 ? 16.5f : 20.2f;

    protected override Vector2? Planned(PartyRole role, float time)
    {
        for (var wing = 0; wing < 2; wing++)
            if (time == WingAt(wing) || time == TetherAt(wing)) return Flat(strat.WingSpot(role, wing));
        for (var round = 0; round < Rounds; round++)
            if (time == state.EchoAt(round)) return UsualGap(role, round);
        return null;
    }

    private float LinesHitAt(int round) => state.LinesAt(round) + LinesHitAfter;
    private static PartyRole WingTank(int wing) => wing == 0 ? PartyRole.MainTank : PartyRole.OffTank;
    private static string Colour(bool dark) => dark ? "dark" : "light";
    private Vector2 Tower(int tower) => Flat(state.TowerPosition(tower));
    private string TowerDir(int tower) => TrueDir(Tower(tower));

    private int? TowerOf(PartyRole role) => strat.TowerOf(role);
    private IReadOnlyList<PartyRole> SoakersOf(int tower) => Everyone.Where(r => TowerOf(r) == tower).ToList();
    private bool LightSide(PartyRole role, int round) => strat.StandsWest(role, round);

    // She keeps facing the way she cast Polarizing Strikes, and the lines are behind her: south, unless a tank had her turned.
    private Vector2 Behind => Vector2.Normalize(LineSpot(PartyRole.MainTank, 0) + LineSpot(PartyRole.OffTank, 0));
    private Vector2 ToTheLight => new(-Behind.Y, Behind.X);
    private bool SheWasTurned => Behind.Y < 0.999f;
    private string Side(bool light) => TrueDir(Behind + (light ? ToTheLight : -ToTheLight));
    private string StraightBehind => SheWasTurned ? $"straight behind her, {TrueDir(Behind)}" : "straight south of her";

    protected override void Describe()
    {
        if (!linesOnly) DescribeTheTowers();
        Fact("Your lines", r => $"start {Side(LightSide(r, 0))} ({Colour(!LightSide(r, 0))}), in front for the {Nth(strat.BaitsRound(r))} pair");
        for (var i = 0; i < Rounds; i++)
        {
            var n = i;
            Step($"Lines {n + 1}", LinesHitAt(n), $"Two lines of 4, at the two people closest to her: light {TrueDir(ToTheLight)}, dark {TrueDir(-ToTheLight)}. Then the echo hits the same two places again.", r => LinesResult(r, n));
        }
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Vector2.Zero, White) { Label = "Pandora" });
        if (!linesOnly) DrawWings();
        DrawLines();
    }

    private void DescribeTheTowers()
    {
        Fact("Towers", $"{TowerDir(0)}, then {TowerDir(1)}, then {TowerDir(2)}");
        Fact("Wings", $"{Colour(state.IsDark(0))}, then {Colour(state.IsDark(1))}");
        Fact("Your tower", r => TowerOf(r) is { } t ? $"{Nth(t)}, {TowerDir(t)}" : "none, you take a wing");
        for (var i = 0; i < 2; i++)
        {
            var n = i;
            Step($"Tower {n + 1}", TowerHitAt(n), $"Two people take the {TowerDir(n)} tower and {You(WingTank(n))} takes the {Colour(state.IsDark(n))} wing.", r => TowerResult(r, n));
            Step($"Tether {n + 1}", TetherAt(n), state.IsDark(n) ? "Dark: it hits whoever is closest to her." : "Light: it hits whoever is farthest from her.", r => TetherResult(r, n));
        }
        Step("Tower 3", TowerHitAt(2), $"Two people take the {TowerDir(2)} tower.", r => TowerResult(r, 2));
    }

    private PullHit? SoakOf(int tower) => Pull.HitsOf(ActionId.ParadiseTowerExplosion).FirstOrDefault(h => MathF.Abs(h.Time - TowerHitAt(tower)) < 0.6f);
    private IReadOnlyList<PullHit> LinesOf(int round) => Pull.HitsOf(Lines).Where(h => MathF.Abs(h.Time - LinesHitAt(round)) < 0.6f).ToList();
    private static bool InTheDark(PullHit hit) => hit.ActionId is ActionId.CruelPathOfDarkness or ActionId.CruelPathOfDarknessEcho or ActionId.WingsCleaveDark or ActionId.WingsBusterDark;

    private string TowerResult(PartyRole role, int tower)
    {
        if (SoakOf(tower)?.Hits.Contains(role) == true) return $"{You(role)} took the {TowerDir(tower)} tower.";
        return tower < 2 && Pull.HitsOf(Cleaves).Any(h => MathF.Abs(h.Time - WingAt(tower)) < 0.6f && h.Hits.Contains(role)) ? $"The cleave hit {You(role)}." : $"{You(role)} waited {Ground(At(role, TowerHitAt(tower)))}.";
    }

    private string TetherResult(PartyRole role, int wing)
        => Pull.HitsOf(Busters).FirstOrDefault(h => MathF.Abs(h.Time - TetherAt(wing)) < 0.6f) is not { Aimed: { } target } ? "It didn't come out."
            : target == role ? $"It hit {You(role)}." : $"{You(role)} {Was(role)} {Yalms(At(role, TetherAt(wing)).Length())} from her. It hit {You(target)}.";

    private string LinesResult(PartyRole role, int round)
    {
        var lines = LinesOf(round).Where(h => h.Hits.Contains(role)).ToList();
        return lines.Count switch
        {
            0 => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a line.",
            1 => $"{You(role)} {Was(role)} in the {Colour(InTheDark(lines[0]))} line{(strat.BaitsRound(role) == round ? ", in front" : "")}.",
            _ => $"{You(role)} {Was(role)} in both lines.",
        };
    }

    // -- The map --

    private void DrawWings()
    {
        for (var t = 0; t < 3; t++) Circle(TowerShowAt(t), TowerHitAt(t), Tower(t), TowerRadius, Yellow, $"{t + 1}");
        foreach (var cleave in Pull.HitsOf(Cleaves))
            if (Shape(cleave, cleave.Time - 1.5f, cleave.Time + 0.6f, InTheDark(cleave) ? Dark : Light) is { } mark) Draw(mark);
        foreach (var buster in Pull.HitsOf(Busters))
            if (buster.Aimed is { } target) Line(buster.Time - 1.5f, buster.Time + 0.6f, Vector2.Zero, target, InTheDark(buster) ? Dark : Light);
    }

    private void DrawLines()
    {
        foreach (var line in Pull.HitsOf(Lines))
        {
            var color = InTheDark(line) ? Dark : Light;
            if (Shape(line, line.Time - 0.8f, line.Time + 0.6f, color) is not { } mark) continue;
            Draw(mark);
            Draw(mark with { From = line.Time + 0.65f, Until = line.Time + 2.6f, Color = Orange, Filled = false });
        }
        TagWhileHeld(StatusId.LightResistanceDown, Light, _ => "had light");
        TagWhileHeld(StatusId.DarkResistanceDown, Dark, _ => "had dark");
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.ParadiseTowerExplosion => Yellow,
        ActionId.CruelPathOfLightEcho or ActionId.CruelPathOfDarknessEcho => Orange,
        _ => null,
    };

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(ActionId.ParadiseTowerFailure)) return TowerShort(f);
        if (f.Is(ActionId.ParadiseTowerExplosion)) return SecondTower(f);
        if (f.Is(Cleaves)) return WrongTankAtTheStart(f) ?? NoSwap(f) ?? InTheCleave(f) ?? WeakFromBefore(f) ?? OneTankLeft(f);
        if (f.Is(Busters)) return WrongTankAtTheStart(f) ?? TetherOnTheWrongPerson(f) ?? WeakFromBefore(f) ?? OneTankLeft(f);
        if (f.Is(Lines)) return BadLines(f);
        return f.Is(Echoes) ? InTheEcho(f) : null;
    }

    // -- What to do instead: one movement each, from where it starts to where it ends --

    // As you look at her from the first tower.
    private string Ahead(int tower)
    {
        var (first, at) = (Tower(0), Tower(tower));
        return Vector2.Dot(at, new Vector2(first.Y, -first.X)) > 0f ? "right" : "left";
    }

    private Fix TowerMove(PartyRole role, float time)
        => TowerOf(role) is not { } mine ? TankMove(role, time)
            : mine == 0 ? Do(role, TowerHitAt(0), $"When the first tower appears, {Toward(Tower(0))}, go to it. It's yours, so stay in it with {You(SoakersOf(0).Where(r => r != role))}. The others wait outside it. When it has gone off and the first tether has hit, go to the opposite side of her, between the other two towers, without standing in either.", $"{strat.WhyTower(role)}.")
            : Do(role, TowerHitAt(mine), $"Wait {Ground(SpotOf(role, WingAt(0)))}, outside the first tower, until the first tether has hit. Then go straight to your own tower, the {Nth(mine)} one to come out: {Toward(Tower(mine))}, ahead on your {Ahead(mine)} as you look at her from the first one. Take it with {You(SoakersOf(mine).Where(r => r != role))}, and stay out of the other two.", $"{strat.WhyTower(role)}. A tower makes you weak to the next one, so nobody can take two.");

    // Each tank takes one wing's cleave and the other wing's tether.
    private Fix TankMove(PartyRole role, float time)
    {
        var own = role == WingTank(0) ? 0 : 1;
        var (wing, tether) = (WingAt(own), TetherAt(1 - own));
        return MathF.Abs(wing - time) <= MathF.Abs(tether - time) ? WingMove(role, own) : TetherMove(role, 1 - own);
    }

    // Dark's cleave is centred 60 degrees to her right and light's to her left, and each covers 240, so what's left is behind her on the other side.
    private Vector2 SafeFrom(int wing)
        => Vector2.Transform(Vector2.Normalize(SpotOf(WingTank(wing), WingAt(wing))), Matrix3x2.CreateRotation((state.IsDark(wing) ? -2f : 2f) * MathF.PI / 3f));

    private string WingRule(int wing) => $"Light is her left wing and dark is her right one, and Wings Dark and Light names the one she does first. The {Colour(state.IsDark(wing))} wing hits in front of her and to her {(state.IsDark(wing) ? "right" : "left")}, so only behind her on the {(state.IsDark(wing) ? "left" : "right")} is safe.";

    private string WhenTheWing(int wing) => wing == 0 ? "When the second tower appears" : "When the first tether has hit";

    private string ForTheSecondWing => $"stand straight across from the tower ahead on your {(state.IsDark(0) ? "right" : "left")}, as you look at her from the first tower";

    private Fix WingMove(PartyRole role, int wing)
    {
        var (dark, tank) = (state.IsDark(wing), WingTank(wing));
        var spot = SpotOf(role, WingAt(wing));
        if (role == tank)
        {
            var place = wing == 0 ? $"stand {strat.FirstWingPlace}, as you look at her from the first tower" : ForTheSecondWing;
            return Do(role, WingAt(wing), $"The {Nth(wing)} wing was {Colour(dark)}, and it's yours. {WhenTheWing(wing)}, {place}: {Toward(spot)}. She turns to you, and that leaves the {TrueDir(SafeFrom(wing))} side safe for the others. Stay there until it hits{(wing == 0 ? ", then go take the second tether" : "")}.", WingRule(wing));
        }
        return Do(role, WingAt(wing), $"The {Nth(wing)} wing was {Colour(dark)}, and {You(tank)} turned her to the {TrueDir(SpotOf(tank, WingAt(wing)))}. That left the {TrueDir(SafeFrom(wing))} side safe. {WhenTheWing(wing)}, {(TowerOf(role) == wing ? $"{(wing == 0 ? "stay in" : "go to")} your tower, {Toward(Tower(wing))}, which is on that side" : $"go {Ground(spot)}")}. Stay there until the wing has hit.", WingRule(wing));
    }

    private Fix TetherMove(PartyRole role, int wing)
    {
        var (dark, tank) = (state.IsDark(wing), WingTank(1 - wing));
        var spot = SpotOf(role, TetherAt(wing));
        var when = wing == 0 ? "When the second tower appears" : "When the first tether has hit";
        var goesTo = $"The {Nth(wing)} tether was a {Colour(dark)} tether, which goes to whoever is {(dark ? "closest to" : "farthest from")} her.";
        return Do(role, TetherAt(wing), role == tank
                ? $"{goesTo} It's yours. {when}, {(dark ? "go stand right under her" : $"run far out, {Ground(spot)}")}, and stay there until it has hit you. It hits right after the wing."
                : $"{goesTo} {You(tank)} takes it {(dark ? "right under her, so everyone else stays farther out" : "far out, so everyone else stays closer in")}. You belonged {Ground(spot)}. Stay there until it has hit, which is right after the wing.",
            $"The two tanks swap: {ShortName(WingTank(0))} takes the first wing and the second tether, {ShortName(WingTank(1))} takes the first tether and the second wing. Whichever tank isn't taking the wing takes the tether that comes with it.");
    }

    private string Out(PartyRole role, int round) => Side(LightSide(role, round));
    private string WaymarkOut(PartyRole role, int round) => WaymarkBy(Behind + (LightSide(role, round) ? ToTheLight : -ToTheLight));
    private PartyRole InFrontOf(PartyRole role, int round) => Everyone.First(r => strat.BaitsRound(r) == round && LightSide(r, round) == LightSide(role, round));

    private string LinesRule => $"Two lines hit at the same time, four times in a row: a light one {(SheWasTurned ? $"on Pandora's left and a dark one on her right. She faced {TrueDir(-Behind)} when she started, so everyone goes {TrueDir(Behind)}, behind her." : "to the west of Pandora and a dark one to the east.")} They go to the two people closest to her, and each one needs four people in it. A moment later the same two places get hit again, which is the echo, so everyone waits that out in the gap between them. "
        + "Whoever was in front can't take that colour again right away, so they come out of the gap on the other side, and the next two go in front: tanks first, then melee, ranged and healers. MT, H1, M1 and R1 start " + $"{Side(light: true)}, and OT, H2, M2 and R2 {Side(light: false)}.";

    // `when`: the moment they stood in the wrong place.
    private Fix LineMove(PartyRole role, int round, float when)
    {
        var turn = strat.BaitsRound(role);
        var place = turn == round ? $"This pair was yours, so stand in front on the {Out(role, round)} side: about halfway between Pandora and {WaymarkOut(role, round)}, closer to her than anyone else there."
            : turn > round ? $"Your turn in front hadn't come yet, so stay on the side you started on: {Out(role, round)}, toward {WaymarkOut(role, round)}, a step or two behind {You(InFrontOf(role, round))}."
            : $"You had already been in front, so you belong on the other side now: {Out(role, round)}, toward {WaymarkOut(role, round)}, at the back, behind {You(InFrontOf(role, round))}.";
        var go = round == 0 ? "Go there when the last tower has gone off." : "Go there when the echo of the pair before has hit.";
        return Do(role, LinesHitAt(round), $"{place} {go} The moment the lines hit, {IntoTheGap(role, round)}", LinesRule)
            with { Pictures = [.. LinePictures(role, round, At(role, when), inTheEcho: false)] };
    }

    // They were on their own side, but ahead of whoever's turn it was.
    private Fix StayBehind(PartyRole role, int round, float when)
    {
        var place = $"{Out(role, round)}, toward {WaymarkOut(role, round)}, {(strat.BaitsRound(role) > round ? "a step or two" : "at the back,")} behind {You(InFrontOf(role, round))}";
        var fix = LeftEarly(role, when) ? $"You were already in the right spot, so stay there: {place}. Don't cross in front of them until the lines have hit."
            : $"You had the correct side, but you were too far forward. {(round == 0 ? "When the last tower has gone off" : "When the echo of the pair before has hit")}, go all the way out: {place}. Stay behind them until the lines have hit.";
        return LineMove(role, round, when) with { Instead = $"{fix} The moment they hit, {IntoTheGap(role, round)}" };
    }

    // Whoever has her can skip the last gap.
    private bool GoesRound(PartyRole role, int round) => round + 1 == Rounds && strat.GoesRoundHer(role);
    private string RoundHerSide(PartyRole role) => $"run around her {TrueDir(LightSide(role, Rounds - 1) ? ToTheLight : -ToTheLight)} side toward her front";
    private string IntoTheGap(PartyRole role, int round) => GoesRound(role, round)
        ? $"{RoundHerSide(role)}. That gets you clear of the last echo, and you turn her north again."
        : $"step into the gap between them, {StraightBehind}. {AfterTheEcho(role, round)}";

    private string AfterTheEcho(PartyRole role, int round) => round + 1 == Rounds ? "Wait there until the echo has hit too."
        : strat.BaitsRound(role) == round ? "When the echo has hit too, step out on the other side, at the back."
        : strat.BaitsRound(role) == round + 1 ? "The next pair is yours, so be the closest one to her in the gap, and when the echo has hit too, step out in front."
        : "When the echo has hit too, step back out to the same side, behind whoever is in front.";

    // `crooked`: the line that went through where they stood, which a straight pair leaves free.
    private Fix EchoMove(PartyRole role, int round, string? crooked)
    {
        var spot = SpotOf(role, state.EchoAt(round));
        var place = Ground(spot);
        var fix = crooked is not null ? $"You were right to step into the gap, but this time {crooked} came in crooked and covered part of it. Look at where the two lines hit, and stand clear of both. This time that was a step or two farther {Dir(spot - At(role, state.EchoAt(round)))}: {place}."
            : GoesRound(role, round) ? $"That was the last pair, and she's on you, so don't wait in the line. The moment the two lines hit, {RoundHerSide(role)}. The echo only hits the two lines again, so you're clear of it there, and you turn her north again."
            : LeftEarly(role, state.EchoAt(round)) ? $"You were right to step into the gap, but don't leave it before the echo. It's {place}."
            : $"The moment the two lines hit, step into the gap between them: {place}.";
        return Do(role, state.EchoAt(round), GoesRound(role, round) ? fix : $"{fix} {AfterTheEcho(role, round)}", LinesRule) with { Pictures = [.. LinePictures(role, round, At(role, state.EchoAt(round)), inTheEcho: true)] };
    }

    // -- The pictures --

    private Vector2 LineSpot(PartyRole role, int round) => Flat(strat.LineSpot(role, round)) ?? Vector2.Zero;
    private Vector2 UsualGap(PartyRole role, int round) => Flat(strat.GapSpot(role, round)) ?? Vector2.Zero;

    private IEnumerable<Picture> LinePictures(PartyRole role, int round, Vector2 stoodAt, bool inTheEcho)
    {
        const string you = "You were at the X.";
        // The echo hits where the lines really went.
        var (line, gap) = (LineSpot(role, round), inTheEcho ? SpotOf(role, state.EchoAt(round)) : UsualGap(role, round));
        IEnumerable<MapMark> Both(uint? color = null) => inTheEcho ? LinesOf(round).Select(h => Shape(h, 0f, 0f, color ?? (InTheDark(h) ? Dark : Light))).OfType<MapMark>() : BothLines(round, color);
        yield return BehindHer(stoodAt, "The lines hit", inTheEcho ? "Four people in each." : you, line, Both(), Others(role, round), inTheEcho ? [] : [X(stoodAt)]);
        yield return BehindHer(stoodAt, GoesRound(role, round) ? "Around her side" : "Into the gap", inTheEcho ? you : "The echo hits the same two places.", gap, Both(Orange), StepFrom(line, gap), inTheEcho ? [X(stoodAt)] : []);
        if (round + 1 < Rounds)
            yield return BehindHer(stoodAt, "Then step out", strat.BaitsRound(role) == round ? "To the other side, at the back." : strat.BaitsRound(role) == round + 1 ? "In front, for the next pair." : "To the same side, at the back.",
                LineSpot(role, round + 1), Others(role, round + 1), StepFrom(gap, LineSpot(role, round + 1)));
    }

    // Close up, unless where they stood wouldn't be on it.
    private Picture BehindHer(Vector2 stoodAt, string title, string caption, Vector2 you, params IEnumerable<IEnumerable<MapMark>> marks)
    {
        const float across = 18f;
        var middle = Behind * 5f;
        var (off, her) = (Vector2.Abs(stoodAt - middle), new MapMark(MarkKind.Diamond, 0f, 0f, Vector2.Zero, White) { Label = "Pandora" });
        return MathF.Max(off.X, off.Y) > across / 2f - 1f ? WholeFloor(title, caption, you, [.. marks, [her]])
            : new Picture(title, caption, you, middle, across, [.. marks.SelectMany(m => m), her]);
    }

    private IEnumerable<MapMark> BothLines(int round, uint? color = null)
        => from bait in Everyone
           where strat.BaitsRound(bait) == round
           let dark = !LightSide(bait, round)
           let line = Natives.Data.Action(dark ? ActionId.CruelPathOfDarkness : ActionId.CruelPathOfLight)
           where line is not null
           let aim = LineSpot(bait, round)
           select new MapMark(MarkKind.Rect, 0f, 0f, Vector2.Zero, color ?? (dark ? Dark : Light)) { Angle = MathF.Atan2(aim.X, aim.Y), Width = line.XAxisModifier, Size = line.EffectRange, Filled = true };

    // Whoever is in front by name, and the rest of each side as one.
    private IEnumerable<MapMark> Others(PartyRole role, int round)
        => Everyone.Where(r => r != role).GroupBy(r => LineSpot(r, round))
            .Select(g => new MapMark(MarkKind.Circle, 0f, 0f, g.Key, White) { Size = 0.9f, Label = g.Any(r => strat.BaitsRound(r) == round) ? ShortName(g.First()) : null });

    // -- The tank swap --

    private const string OneWingEach = "A wing makes a tank weak to the next one, so each tank takes one. The first goes to whoever has her when the cast bar for Wings Dark and Light starts, and the second to whoever has her when it goes off. So the other tank provokes in between.";

    private float? Provoked(PartyRole tank, float after, float until) => targets.LastProvoke(tank, state.StartsAt + after, state.StartsAt + until) - state.StartsAt;

    private Fix SwapMove(PartyRole tank, string first)
        => Do(tank, WingAt(1), $"{first} The first wing still goes to {You(WingTank(0))}, because she picks that one when the bar starts. Take the first tether {(state.IsDark(0) ? "right under her" : "far out")}. When it has hit, {ForTheSecondWing}: {Toward(SpotOf(tank, WingAt(1)))}. She turns to you there for the second wing.", OneWingEach);

    // The second wing went to the tank who had just taken the first.
    private Finding? NoSwap(Failure f)
    {
        var (first, second) = (WingTank(0), WingTank(1));
        if (!StartedOn(first) || f.HitTime < (WingAt(0) + WingAt(1)) / 2f || targets.On(state.StartsAt + WingAt(1)) != first || !Alive(second, WingAt(1))) return null;
        var others = f.Victims.Where(v => v != first).ToList();
        var both = $"so {You(first)} took both, and nobody lives through two in a row.{(others.Count > 0 ? $" It hit {You(others)} too." : "")}";
        var pressed = Provoked(second, WingsCastAt - FruP5PandoraAggro.ProvokeTakes, WingAt(1));
        var back = Provoked(first, WingsCastAt, WingAt(1));
        return In("Tower 2", back > (pressed ?? WingAt(1))
            ? Blame(back.Value, [first], $"{You(first)} provoked her back before the second wing.", $"It goes to whoever has her, {both}",
                Do(first, WingAt(1), $"After the first wing, leave her to {You(second)}. Take the second tether {(state.IsDark(1) ? "right under her" : "far out")}, and provoke her back only once the second wing has hit. Then face her north for Polarizing Strikes.", OneWingEach))
            : pressed is not null
                ? Blame(pressed.Value, [second], $"{You(second)} provoked her too late for the second wing.", $"She takes a moment to turn to a new tank, and the wing went off before she had, {both}",
                    SwapMove(second, "You were right to provoke her, but do it sooner: when you see the cast bar for Wings Dark and Light, and not after the first wing has hit."))
                : Blame(WingAt(1), [second], $"{You(second)} didn't provoke her for the second wing.", $"It goes to whoever has her, {both}",
                    SwapMove(second, "When you see the cast bar for Wings Dark and Light, provoke her. That's what gives you the second wing.")));
    }

    // The first wing went to the off tank: they provoked her before the cast, or the main tank never took her back.
    private Finding? WrongTankAtTheStart(Failure f)
    {
        var (first, second) = (WingTank(0), WingTank(1));
        if (!StartedOn(second) || !Alive(first, WingsCastAt) || TradedPlaces) return null;
        var wing = f.HitTime < (TetherAt(0) + WingAt(1)) / 2f ? 0 : 1;
        var others = f.Victims.Where(v => !v.IsTank()).ToList();
        var how = $"The first wing goes to whoever has her when that cast bar starts, so {You(second)} got it and not {You(first)}."
            + (f.Is(Busters) ? $" That left the {Colour(InTheDark(f.Hit))} tether to {You(f.Victims)}."
                : wing == 0 && others.Count > 0 ? $" She turned to {You(second)}, and it hit {You(others)}."
                : wing == 1 && f.Victims.Contains(second) ? " The second one went there too, and nobody lives through two in a row." : "");
        var tookHerAt = targets.Since(state.StartsAt + WingsCastAt) - state.StartsAt;
        if (tookHerAt > WingsCastAt - TimeToTakeHerBack)
            return In($"Tower {wing + 1}", Blame(tookHerAt - FruP5PandoraAggro.ProvokeTakes, [second], $"{You(second)} provoked her before Wings Dark and Light had started.", how,
                Do(second, f.HitTime, $"Leave her to {You(first)} until you see the cast bar for Wings Dark and Light, and provoke her then. That way {You(first)} takes the first wing, and you take the first tether and the second wing.", OneWingEach)));
        var takeHerBack = $"once the second wing has hit in the first Paradise Regained, provoke her back from {You(second)}, and face her north for Polarizing Strikes. Any time before the next cast bar for Wings Dark and Light still works. The first wing is then yours again. {WhenTheWing(0)}, stand {strat.FirstWingPlace}, as you look at her from the first tower: {Toward(SpotOf(first, WingAt(0)))}.";
        return In($"Tower {wing + 1}", Provoked(first, WingsCastAt - FruP5PandoraAggro.ProvokeTakes, f.HitTime) is { } late
            ? Blame(late, [first], $"{You(first)} provoked her back too late for the first wing.", how, Do(first, f.HitTime, $"You were right to provoke her back, but do it sooner: {takeHerBack}", OneWingEach))
            : Blame(WingsCastAt, [first], $"{You(first)} hadn't provoked her back when Wings Dark and Light started.", how, Do(first, f.HitTime, takeHerBack, OneWingEach)));
    }

    private bool StartedOn(PartyRole tank) => targets.On(state.StartsAt + WingsCastAt) == tank;

    // Two tanks who agreed on it, each in the other's place.
    private bool TradedPlaces => targets.On(state.StartsAt + WingAt(1)) == WingTank(0)
        && Vector2.Distance(At(WingTank(1), WingAt(0)), SpotOf(WingTank(0), WingAt(0))) <= 2f * OnSpot;

    // -- Which mistake it was --

    private Finding? TowerShort(Failure f)
    {
        var tower = Enumerable.Range(0, 3).LastOrDefault(t => SoakOf(t) is { } h && h.Time < f.HitTime && h.Hits.Count < 2, -1);
        if (tower < 0) return null;
        var living = Living(TowerHitAt(tower));
        var by = WhoseFault(TowerHitAt(tower), living, p => living.Count(r => Vector2.Distance(p(r), Tower(tower)) <= TowerRadius - Edge) < 2);
        if (by.Count == 0) return DeadBy(TowerHitAt(tower)) is { Count: > 0 } dead ? Follows(dead, $"That left the {Nth(tower)} tower short.") : null;
        return In($"Tower {tower + 1}", Blame(TowerHitAt(tower), by, $"{You(by)} {(by.All(r => OnTheWay(r, TowerHitAt(tower))) ? $"{Was(by)} still on {Their(by)} way to the {Nth(tower)} tower when it went off" : by.All(r => LeftEarly(r, TowerHitAt(tower))) ? $"left the {Nth(tower)} tower before it went off" : $"{Verb(by, "weren't", "wasn't")} in the {Nth(tower)} tower")}.", $"It needs 2 people and got {SoakOf(tower)!.Hits.Count}, which kills everyone.",
            by.Select(r => TowerMove(r, TowerHitAt(tower)))));
    }

    private Finding? SecondTower(Failure f)
    {
        var earlier = Enumerable.Range(0, 3).Where(t => SoakOf(t) is { } h && h.Time < f.HitTime - 0.5f && h.Hits.Contains(f.Victim)).ToList();
        // On the tower that's theirs, so the mistake is the one they took before it.
        if (TowerOf(f.Victim) is { } mine && f.Hit.Centre == Tower(mine) && earlier.Count > 0 && f.Victims.Count == 1)
            return In($"Tower {earlier[0] + 1}", Blame(TowerHitAt(earlier[0]), f.Victims, $"{You(f.Victims)} {Was(f.Victims)} in the {Nth(earlier[0])} tower, and {Their(f.Victims)} own is the {Nth(mine)}.",
                "A tower makes you weak to the next one for a few seconds, so the second one killed.", TowerMove(f.Victim, f.HitTime)));
        return Stood(f, earlier.Count > 0 ? $"$ took the {TrueDir(f.Hit.Centre)} tower after already taking the {Nth(earlier[^1])}." : $"$ # in the {TrueDir(f.Hit.Centre)} tower right after taking a wing.",
            r => TowerMove(r, f.HitTime), "A tower or a wing makes you weak to the next tower for a few seconds, and it kills.");
    }

    private Finding? InTheCleave(Failure f)
    {
        var wing = f.HitTime < (WingAt(0) + WingAt(1)) / 2f ? 0 : 1;
        var tank = WingTank(wing);
        var colour = Colour(InTheDark(f.Hit));
        // It turns with the tank it's aimed at.
        var by = WhoseFault(f.HitTime, f.Victims.Where(v => v != tank).Append(tank), p =>
        {
            var turned = MathF.Atan2(p(tank).Y, p(tank).X) - MathF.Atan2(At(tank, f.HitTime).Y, At(tank, f.HitTime).X);
            return f.Victims.Any(v => v != tank && f.Hit.Covers(Vector2.Transform(p(v), Matrix3x2.CreateRotation(-turned))));
        });
        if (by.Count == 0) return Alive(tank, f.HitTime) || f.Victims.All(v => v == WingTank(1 - wing)) ? null : Follows([tank], $"That turned Pandora to somebody else, and the {colour} wing's cleave hit {You(f.Victims)}.");
        if (by.Contains(tank) && !f.Victims.Contains(tank))
            return Blame(f.HitTime, by, $"{You(tank)} aimed the {colour} wing's cleave at {You(f.Victims)}{(by.Except([tank]).ToList() is { Count: > 0 } also ? $", and {You(also)} {Was(also)} in the wrong place too" : "")}.", "Pandora turns to the tank, and the cleave covers the side of her that wing is on.", by.Select(r => WingMove(r, wing)));
        var tookTheFirst = wing == 1 && by.All(r => r == WingTank(0));
        return Blame(f.HitTime, by, tookTheFirst ? $"{You(by)} took the first wing and {Was(by)} in the second one's cleave too." : $"{You(by)} {Was(by)} in the {colour} wing's cleave.",
            tookTheFirst ? "The first cleave makes a tank weak to the second." : "Only a tank lives through it.",
            by.Select(r => WingMove(r, wing)));
    }

    // A cleave leaves whoever it hits weak to the next cleave, and a tether or a tower to the next of those, so the mistake is the one they shouldn't have been in.
    private Finding? WeakFromBefore(Failure f)
        => Pull.HitsOf(f.Is(Cleaves) ? Cleaves : LeaveMagicVuln).Where(h => h.Time < f.HitTime && h.Hits.Contains(f.Victim)).Reverse()
            .Select(h => Cleaves.Contains(h.ActionId) ? InTheCleave(f with { Hits = [h] }) : Busters.Contains(h.ActionId) ? InTheTether(f.Victim, h) : InTheTower(f.Victim, h))
            .OfType<Finding.Blame>().Select(b => new Finding.Blame(b.Mistake with { How = $"{b.Mistake.How} It left {You(f.Victims)} weak to the next one." })).FirstOrDefault();

    private Finding? InTheTower(PartyRole victim, PullHit tower)
    {
        var number = Enumerable.Range(0, 3).MinBy(n => Vector2.Distance(Tower(n), tower.Centre));
        return TowerOf(victim) == number ? null : Blame(tower.Time, [victim], $"{You(victim)} {Was(victim)} in the {Nth(number)} tower, which belongs to {You(SoakersOf(number))}.",
            "Only its own two people should be in it.", TowerMove(victim, tower.Time));
    }

    private Finding? InTheTether(PartyRole victim, PullHit tether)
    {
        if (tether.Aimed is not { } on) return null;
        var dark = InTheDark(tether);
        var by = WhoseFault(tether.Time, Living(tether.Time), p => Vector2.Distance(p(victim), p(Tethered(p, dark, tether.Time))) <= tether.Radius + Edge);
        return by.Count == 0 ? null : Blame(tether.Time, by,
            by.Contains(victim) ? $"{You(by)} {Was(by)} {Yalms(At(victim, tether.Time).Length())} from Pandora for the {Colour(dark)} tether, and it hit {You(victim)}."
                : $"{You(by)} took the {Colour(dark)} tether {AwayFrom(Apart(on, victim, tether.Time), victim)}.",
            $"It goes to whoever is {(dark ? "closest to" : "farthest from")} her and hits everyone within {Yalms(tether.Radius)}.", by.Select(r => TetherMove(r, tether.Time < (TetherAt(0) + TetherAt(1)) / 2f ? 0 : 1)));
    }

    private PartyRole Tethered(Func<PartyRole, Vector2> p, bool dark, float time)
        => dark ? Living(time).MinBy(r => p(r).Length()) : Living(time).MaxBy(r => p(r).Length());

    private Finding? TetherOnTheWrongPerson(Failure f)
    {
        var wing = f.HitTime < (TetherAt(0) + TetherAt(1)) / 2f ? 0 : 1;
        var dark = state.IsDark(wing);
        var living = Living(f.HitTime);
        PartyRole Taken(Func<PartyRole, Vector2> p) => Tethered(p, dark, f.HitTime);
        var tank = Everyone.Where(living.Contains).Aggregate((a, b) => SpotOf(a, f.HitTime).Length() <= SpotOf(b, f.HitTime).Length() == dark ? a : b);
        var by = WhoseFault(f.HitTime, living, p => !Taken(p).IsTank() || living.Any(r => r != Taken(p) && (!r.IsTank() || f.Victims.Contains(r)) && Vector2.Distance(p(r), p(Taken(p))) <= f.Hit.Radius + Edge));
        if (by.Count == 0) return living.Count(r => r.IsTank()) == 2 || f.Victim.IsTank() ? null : Follows(DeadBy(f.HitTime).Where(r => r.IsTank()).ToList(), "That left nobody to take the tether.");
        var most = dark ? "closest to" : "farthest from";
        if (Taken(r => At(r, f.HitTime)) is var on && on.IsTank())
        {
            var near = by.Contains(on) ? f.Victims.Except(by).DefaultIfEmpty(on).ToList() : [on];
            return Blame(f.HitTime, by, $"{You(by)} {Was(by)} {AwayFrom(Apart(by[0], near[0], f.HitTime), near)} for the {Colour(dark)} tether.",
                $"It hits everyone within {Yalms(f.Hit.Radius)} of whoever it goes to, and only a tank who hasn't just taken the other one lives through it.", by.Select(r => TetherMove(r, wing)));
        }
        return Blame(f.HitTime, by,
            by.All(r => r == tank) ? $"{You(tank)} {Verb(tank, "weren't", "wasn't")} the {most} Pandora for the {Colour(dark)} tether." : $"{You(by.Except([tank]))} {Was(by.Except([tank]))} {(dark ? "closer to" : "farther from")} Pandora than {You(tank)} for the {Colour(dark)} tether.",
            $"It hits whoever is {most} her, and only a tank lives through it. It hit {You(f.Victims)}.",
            by.Select(r => TetherMove(r, wing)));
    }

    private Finding? OneTankLeft(Failure f)
        => f.Victims.FirstOrDefault(v => v.IsTank(), f.Victim) is var left && left.IsTank() && DeadBy(f.HitTime).Where(r => r.IsTank()).ToList() is { Count: > 0 } dead
            ? Follows(dead, $"That left {You(left)} to take both {(f.Is(Cleaves) ? "wings" : "tethers")}, and nobody lives through two in a row.") : null;

    private Finding? BadLines(Failure f)
    {
        var round = Enumerable.Range(0, Rounds).MinBy(n => MathF.Abs(LinesHitAt(n) - f.HitTime));
        var living = Living(f.HitTime);
        bool Had(PartyRole role, bool dark) => Pull.Stacks(role, dark ? StatusId.DarkResistanceDown : StatusId.LightResistanceDown, f.HitTime - 0.05f) > 0;
        (IReadOnlyList<PartyRole> Light, IReadOnlyList<PartyRole> Dark) Inside(Func<PartyRole, Vector2> p)
        {
            var baits = living.OrderBy(r => p(r).Length()).Take(2).OrderByDescending(r => Vector2.Dot(p(r), ToTheLight)).ToList();
            return baits.Count < 2 ? ([], []) : (living.Where(r => f.Hit.CoversFrom(p(baits[0]), p(r))).ToList(), living.Where(r => f.Hit.CoversFrom(p(baits[1]), p(r))).ToList());
        }
        var by = WhoseFault(f.HitTime, living, p =>
        {
            var (light, dark) = Inside(p);
            return light.Count < LineNeeds || dark.Count < LineNeeds || light.Intersect(dark).Any() || light.Any(r => Had(r, dark: false)) || dark.Any(r => Had(r, dark: true));
        });
        var step = $"Lines {round + 1}";
        if (by.Count == 0)
            return Enumerable.Range(0, round).Where(n => f.Victims.Any(v => strat.BaitsRound(v) != n && InFront(n, r => At(r, AimedAt(n))).Contains(v)))
                    .Select(n => WrongPersonInFront(n, $"Whoever is in front can't take that colour again right away, so the {Nth(round)} pair killed {You(f.Victims)}.")).FirstOrDefault(found => found is not null)
                ?? InFrontAsItHit(f, round)
                ?? WrongPersonInFront(round, f.Hit.Hits.Count < LineNeeds ? $"Each line goes toward whoever is in front, and this one got {People(f.Hit.Hits.Count)} and needs {LineNeeds}." : "Each line goes toward whoever is in front.")
                ?? AimedBeforeGettingThere(f, round)
                ?? (DeadBy(f.HitTime) is { Count: > 0 } dead ? Follows(dead, $"That left too few people for the {Nth(round)} pair of lines, which need 4 each.") : null);
        if (f.Hit.Hits.Count >= LineNeeds && f.Victims.Where(r => f.Hit.Hits.Contains(r) && Had(r, InTheDark(f.Hit))).Cast<PartyRole?>().FirstOrDefault() is { } had
            && WrongPersonInFront(round, $"{You(had)} had already been in front for that colour, and nobody can take it twice in a row.") is { } instead) return instead;
        var who = by[0];
        var hits = LinesOf(round).Where(h => h.Hits.Contains(who)).ToList();
        var again = hits.FirstOrDefault(h => Had(who, InTheDark(h)));
        var mine = Colour(!LightSide(who, round));
        int? got = LinesOf(round).FirstOrDefault(h => Colour(InTheDark(h)) == mine)?.Hits.Count;
        // One sentence has to fit everyone it's about.
        var alike = by.All(r => LightSide(r, round) == LightSide(who, round) && LinesOf(round).Where(h => h.Hits.Contains(r)).SequenceEqual(hits));
        var (what, how) = !alike ? ($"{You(by)} were in the wrong place for the lines.", $"Each line needs {LineNeeds} people, and nobody can be in both.")
            : hits.Count > 1 ? ($"{You(by)} stood where both lines cross.", $"{You(by)} {Was(by)} hit twice, and the second one kills.")
            : again is not null ? ($"{You(by)} stood in the {Colour(InTheDark(again))} line again after being in front of it.", "Whoever is in front of a line can't take that colour again right away.")
            : hits.Count == 1 && Colour(InTheDark(hits[0])) != mine ? ($"{You(by)} {Was(by)} in the {Colour(InTheDark(hits[0]))} line and belonged in the {mine} one.", $"Each line needs 4 people. The other one got {LinesOf(round).Where(h => h != hits[0]).Select(h => h.Hits.Count).FirstOrDefault()}.")
            : hits.Count == 0 ? ($"{You(by)} {Verb(by, "weren't", "wasn't")} in the {mine} line.", got < LineNeeds ? $"Each line needs {LineNeeds} people, and it got {got}." : $"Each line needs {LineNeeds} people.")
            : ($"{You(by)} {Was(by)} in the wrong place for the lines.", "The two people closest to her aim them, and each line needs 4 people.");
        return In(step, Blame(f.HitTime, by, what, how, by.Select(r => LineMove(r, round, f.HitTime))));
    }

    private float AimedAt(int round) => state.LinesAt(round) - 0.1f;

    private IReadOnlyList<PartyRole> InFront(int round, Func<PartyRole, Vector2> p) => Living(AimedAt(round)).OrderBy(r => p(r).Length()).Take(2).ToList();

    private Finding? WrongPersonInFront(int round, string how)
    {
        var aimedAt = AimedAt(round);
        var turn = Everyone.Where(r => strat.BaitsRound(r) == round).ToList();
        var by = WhoseFault(aimedAt, Everyone, p => InFront(round, p).Except(turn).Any());
        if (by.Count == 0) return null;
        var instead = InFront(round, r => At(r, AimedAt(round))).Except(turn).ToList();
        var (early, late) = (by.Where(instead.Contains).ToList(), by.Except(instead).ToList());
        return In($"Lines {round + 1}", Blame(AimedAt(round), by,
            early.Count > 0 && late.Count > 0 ? $"{You(early)} {Was(early)} in front for the {Nth(round)} pair of lines instead of {You(late)}."
                : early.Count > 0 ? $"{You(by)} {Was(by)} in front for the {Nth(round)} pair of lines, and it wasn't {Their(by)} turn."
                : $"{You(by)} {Verb(by, "weren't", "wasn't")} in front for the {Nth(round)} pair of lines, so one went to {You(instead)}.", how, by.Select(r => LineMove(r, round, aimedAt))));
    }

    // Who a line is aimed at is settled a moment before it hits. Who can't take that colour again is whoever is in front in it when it does.
    private Finding? InFrontAsItHit(Failure f, int round)
    {
        var dark = InTheDark(f.Hit);
        for (var n = round - 1; n >= 0; n--)
        {
            if (LinesOf(n).FirstOrDefault(h => InTheDark(h) == dark) is not { Hits: [var front, ..] } line || !f.Victims.Contains(front)
                || strat.BaitsRound(front) == n || LightSide(front, n) == dark || Off(front, line.Time) <= OnSpot) continue;
            var (turn, which) = (InFrontOf(front, n), $"the {Nth(n)} {Colour(dark)} line");
            var forward = Vector2.Normalize(At(turn, AimedAt(n)));
            var already = Vector2.Dot(At(front, AimedAt(n)), forward) < Vector2.Dot(At(turn, AimedAt(n)), forward);
            return In($"Lines {n + 1}", Blame(line.Time, [front], already ? $"{You(front)} {Was(front)} in front of {You(turn)} when {which} hit." : $"{You(front)} stepped in front of {You(turn)} just as {which} hit.",
                $"Whoever is in front when a line hits can't take that colour again right away, so the {Nth(round)} {Colour(dark)} line killed {You(front)}. It goes by how far along the line {You(front)} {Was(front)}, so you can be in front even from off to the side.", StayBehind(front, n, line.Time)));
        }
        return null;
    }

    // A line goes where its bait stood just before it hit, however they stand when it does.
    private Finding? AimedBeforeGettingThere(Failure f, int round)
    {
        var aimedAt = AimedAt(round);
        var living = Living(f.HitTime);
        var by = WhoseFault(aimedAt, living, p => living.OrderBy(r => p(r).Length()).Take(2)
            .Any(bait => living.Count(r => f.Hit.CoversFrom(p(bait), At(r, f.HitTime))) < LineNeeds));
        return by.Count == 0 ? null : In($"Lines {round + 1}", Blame(aimedAt, by, $"{You(by)} aimed the {Colour(InTheDark(f.Hit))} line from the wrong spot.",
            $"A line goes where whoever is in front stands just before it hits. This one got {People(f.Hit.Hits.Count)} and needs {LineNeeds}.", by.Select(r => LineMove(r, round, aimedAt))));
    }

    private static string People(int n) => $"{n} {(n == 1 ? "person" : "people")}";

    private Finding? InTheEcho(Failure f)
    {
        var round = Enumerable.Range(0, Rounds).MinBy(n => MathF.Abs(state.EchoAt(n) - f.HitTime));
        var line = $"the {Colour(InTheDark(f.Hit))} line";
        var aimedAt = AimedAt(round);
        var front = InFront(round, r => At(r, aimedAt)).MaxBy(r => Vector2.Dot(At(r, aimedAt), InTheDark(f.Hit) ? -ToTheLight : ToTheLight));
        var aimed = strat.BaitsRound(front) == round ? $"{You(front)} aimed that one from the wrong spot." : $"{You(front)} {Was(front)} in front for that one, and it wasn't {Their(front)} turn.";
        var crooked = f.Victims.Where(r => f.Hit.Covers(UsualGap(r, round)) && Vector2.Distance(At(r, f.HitTime), UsualGap(r, round)) < 1f).ToList();
        return Stood(f, by => by.All(crooked.Contains) ? $"{You(by)} went to the usual gap, but {line} had gone through it, and its echo hit {Them(by)}."
            : by.Any(crooked.Contains) ? $"{You(by)} were where {line} had been when its echo hit."
            : by.All(r => OnTheWay(r, f.HitTime)) ? $"{You(by)} stepped out of {line} too late, and its echo hit {Them(by)}."
            : by.All(r => LeftEarly(r, f.HitTime)) ? $"{You(by)} stepped back into {line} before its echo had hit."
            : $"{You(by)} {Was(by)} still where {line} had been when its echo hit.",
            r => EchoMove(r, round, crooked.Contains(r) ? line : null), $"Both lines hit a second time in the same place.{(crooked.Count > 0 ? $" {aimed}" : "")}");
    }
}

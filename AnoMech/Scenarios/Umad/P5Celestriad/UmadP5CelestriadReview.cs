using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Celestriad;

public interface ICelestriadStrat
{
    CelestriadTower TowerOf(PartyRole role, int set);
    Vector3 HalfOf(PartyRole role, int set, bool outer);
}

public sealed class UmadP5CelestriadReview(Pull pull, UmadP5CelestriadState state, ICelestriadStrat strat) : UmadReview(pull)
{
    private const int Sets = 3, Needs = 2;
    private const float Reach = 3f, HalfwayOut = 10f;
    private static readonly float[] TowersAt = [15.06f, 21.11f, 27.10f];
    private static readonly float[] LitFrom = [9.05f, 15.06f, 21.01f];

    private static readonly uint[] TowerHits = [ActionId.CelestriadFireIII, ActionId.CelestriadBlizzardIII, ActionId.CelestriadThunderIII];
    private static readonly uint[] Choices = [ActionId.CatastrophicChoiceAero_Resolve, ActionId.CatastrophicChoiceEarth_Resolve];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Celestriad", "A cast bar on Kefka. Nine towers appear in a ring: three fire, three ice and three lightning, each three next to each other. Four of them light up at a time, three times in a row."),
        Name("fire", "One of the three elements of the towers. The three fire towers stand next to each other."),
        Name("ice", "One of the three elements of the towers. The three ice towers stand next to each other."),
        Name("lightning", "One of the three elements of the towers. The three lightning towers stand next to each other."),
        Name("debuff", "Six people get one for fire, ice or lightning, two of each. A tower of that element kills them until it runs out. Every tower you take also leaves you weak to its own element."),
        Name("lit", "A tower that goes off next. Each needs two people in it.", "light up", "lights up"),
        Name("Catastrophic Choice", "A cast bar on Kefka while the first and the third towers are lit. Green is wind and hits the outer half of the towers, brown is earth and hits the inner half."),
        Name("Kefka", "The boss of this phase."),
    ];

    private static string ElementName(CelestriadElement element) => element == CelestriadElement.Fire ? "fire" : element == CelestriadElement.Ice ? "ice" : "lightning";
    private CelestriadElement? DebuffOf(PartyRole role) => state.PlayerDebuffElement[role];
    private CelestriadTower TowerOf(PartyRole role, int set) => strat.TowerOf(role, set);
    private IReadOnlyList<PartyRole> Partner(PartyRole role) => Everyone.Where(r => r != role && DebuffOf(r) == DebuffOf(role)).ToList();
    private IReadOnlyList<CelestriadTower> Lit(int set) => state.SetActiveTowers[set].Select(i => state.AllTowers[i]).ToList();
    private bool IsDoubled(CelestriadElement element, int set) => state.DoubleElement[set] == element;
    private string PlaceOf(CelestriadTower tower) => Toward(Flat(tower.Position));
    private string Elements(PartyRole role) => string.Join(", then ", Enumerable.Range(0, Sets).Select(set => ElementName(TowerOf(role, set).Element)));
    private bool IsEarth(int set) => state.AeroVariant[set] == CatastrophicChoice.Earth;
    private static int SetOf(float time) => Enumerable.Range(0, Sets).MinBy(set => MathF.Abs(TowersAt[set] - time));

    private CelestriadTower? TowerAt(Vector2 at, int set)
        => Lit(set).Where(t => Vector2.Distance(Flat(t.Position), at) <= Reach + Edge).MinBy(t => Vector2.Distance(Flat(t.Position), at));

    protected override Vector2? Planned(PartyRole role, float time)
    {
        var set = Enumerable.Range(0, Sets).FirstOrDefault(s => time <= TowersAt[s] + 0.4f, Sets - 1);
        return Flat(strat.HalfOf(role, set, state.AeroVariant[set] is not null && IsEarth(set)));
    }

    protected override void Describe()
    {
        Fact("Debuff", r => DebuffOf(r) is { } own ? $"{ElementName(own)}, with {You(Partner(r))}" : $"None, with {You(Partner(r))}");
        Fact("Towers", Elements);
        for (var i = 0; i < Sets; i++)
        {
            var set = i;
            Step($"Towers {set + 1}", TowersAt[set], $"Two people in each of the four lit towers. Two of them are {ElementName(state.DoubleElement[set])}.",
                r => TowerAt(At(r, TowersAt[set]), set) is not { } stood ? $"{You(r)} {Verb(r, "weren't", "wasn't")} in a lit tower."
                    : $"{You(r)} {Was(r)} in the {ElementName(stood.Element)} tower {PlaceOf(stood)}{(stood == TowerOf(r, set) ? "" : $", not in {Their(r)} own")}.");
            if (state.AeroVariant[set] is null) continue;
            Step($"Catastrophic Choice {(set == 0 ? 1 : 2)}", TowersAt[set] + 0.2f, IsEarth(set) ? "Brown: the inner half is hit, the outer half is safe." : "Green: the outer half is hit, the inner half is safe.",
                r => $"{You(r)} {Was(r)} on the {(At(r, TowersAt[set] + 0.2f).Length() > HalfwayOut ? "outer" : "inner")} half.");
        }
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End, Vector2.Zero, White) { Label = "Kefka" });
        for (var set = 0; set < Sets; set++)
            foreach (var tower in Lit(set))
                Circle(LitFrom[set], TowersAt[set] + 0.3f, Flat(tower.Position), Reach, ColorOf(tower.Element), string.Join(" ", Everyone.Where(r => TowerOf(r, set) == tower).Select(ShortName)));
    }

    private static uint ColorOf(CelestriadElement element) => element == CelestriadElement.Fire ? Fire : element == CelestriadElement.Ice ? Blue : Purple;

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return Wall(f);
        if (f.Hits.Count == 0) return null;
        if (f.Is(Choices)) return WrongHalf(f);
        return f.Is(TowerHits) ? InATower(f) : null;
    }

    private Finding? WrongHalf(Failure f)
    {
        var set = SetOf(f.HitTime);
        // In another tower or none, the half they were on is what killed them and not what they got wrong.
        if (f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime)) && TowerAt(At(v, TowersAt[set]), set) != TowerOf(v, set)).ToList() is [var first, ..] astray)
        {
            astray = astray.Where(v => TowerOf(v, set) == TowerOf(first, set) && TowerAt(At(v, TowersAt[set]), set) == TowerAt(At(first, TowersAt[set]), set)).ToList();
            return Blame(TowersAt[set], astray, NotInTheirTower(astray, set), $"{(IsEarth(set) ? "Brown" : "Green")} Catastrophic Choice then hit the {(IsEarth(set) ? "inner" : "outer")} half of the arena, and {You(astray)} {Was(astray)} standing there.", astray.Select(r => TowerMove(r, set, SlipOf(r, set))));
        }
        return Stood(f, by => $"{You(by)} {Was(by)} on the {(IsEarth(set) ? "inner" : "outer")} half of the tower for a {(IsEarth(set) ? "brown" : "green")} Catastrophic Choice.",
            r => HalfMove(r, set), $"That half was hit right after the towers went off.");
    }

    private Finding? InATower(Failure f)
    {
        var set = SetOf(f.HitTime);
        if (TowerAt(f.Hit.Centre, set) is not { } tower) return null;
        var strangers = f.Victims.Where(v => TowerOf(v, set) != tower).ToList();
        if (strangers.Count > 0) return Blame(f.HitTime, strangers, WrongTower(strangers, tower, set), WhyItKilled(strangers, tower, set), strangers.Select(r => TowerMove(r, set, SlipOf(r, set))));
        var pair = Everyone.Where(r => TowerOf(r, set) == tower).ToList();
        if (pair.Where(r => !Alive(r, f.HitTime)).ToList() is { Count: > 0 } dead) return Follows(dead, $"That left {You(f.Victims)} alone in {Their(f.Victims)} next tower, and each one needs two.");
        var by = WhoseFault(f.HitTime, pair, p => pair.Count(r => Vector2.Distance(p(r), Flat(tower.Position)) <= f.Hit.Radius - Edge) < Needs);
        if (by.Count == 0) return null;
        return Blame(f.HitTime, by, NotInTheirTower(by, set), $"Every lit tower needs two people, so it killed {You(f.Victims)}.", by.Select(r => TowerMove(r, set, SlipOf(r, set))));
    }

    private string NotInTheirTower(IReadOnlyList<PartyRole> by, int set)
    {
        if (TowerAt(At(by[0], TowersAt[set]), set) is { } other) return WrongTower(by, other, set);
        var never = $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} {ElementName(TowerOf(by[0], set).Element)} tower when it went off.";
        return Paced(by, TowersAt[set], $"{You(by)} left {Their(by)} tower before it went off.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} tower when it went off.", never, never);
    }

    private string WrongTower(IReadOnlyList<PartyRole> by, CelestriadTower stood, int set)
    {
        var own = TowerOf(by[0], set);
        return stood.Element == own.Element ? $"{You(by)} took the other lit {ElementName(stood.Element)} tower, {PlaceOf(stood)} instead of {PlaceOf(own)}."
            : by.All(r => DebuffOf(r) == stood.Element) && set < Sets - 1 ? $"{You(by)} took a {ElementName(stood.Element)} tower with the {ElementName(stood.Element)} debuff still on."
            : $"{You(by)} took the {ElementName(stood.Element)} tower {PlaceOf(stood)} instead of {Their(by)} {ElementName(own.Element)} one.";
    }

    private string WhyItKilled(IReadOnlyList<PartyRole> by, CelestriadTower stood, int set)
        => by.All(r => DebuffOf(r) == stood.Element) && set < Sets - 1 ? "The debuff makes you weak to that element, and its towers kill you until it runs out."
            : Enumerable.Range(0, set).Any(before => by.All(r => TowerOf(r, before).Element == stood.Element)) ? "Every tower leaves you weak to its element, so taking the same one again kills."
            : "It needs two people who can both take that element.";

    private enum Slip { OtherOfThePair, WrongElement, NotThere }

    private Slip SlipOf(PartyRole role, int set)
    {
        var stood = TowerAt(At(role, TowersAt[set]), set);
        var slip = stood is null ? Slip.NotThere : stood.Element == TowerOf(role, set).Element ? Slip.OtherOfThePair : Slip.WrongElement;
        NoteKind(role, slip);
        return slip;
    }

    // -- What to do instead --

    private Fix TowerMove(PartyRole role, int set, Slip slip)
    {
        var own = TowerOf(role, set);
        var name = ElementName(own.Element);
        var doubled = IsDoubled(own.Element, set);
        var where = $"the {name} tower {PlaceOf(own)}";
        var start = slip switch
        {
            Slip.OtherOfThePair => $"The element was right. Two {name} towers lit up, and yours is the {(DebuffOf(role) is null ? "second" : "first")} one clockwise, {PlaceOf(own)}. {(DebuffOf(role) is null ? "The two with a debuff take the first." : "The two without a debuff take the second.")}",
            Slip.WrongElement => $"For the {Nth(set)} towers you go to {where}{(doubled ? $". Two {name} towers lit up, and yours is the {(DebuffOf(role) is null ? "second" : "first")} one clockwise" : "")}.",
            _ => $"As soon as the {Nth(set)} towers light up, go to {where} and stay in it until it goes off.",
        };
        return Do(role, TowersAt[set], $"{start} Stand on the half closer to Kefka with {You(Partner(role))}, and leave when it has gone off and the next ones light up.", HowToFindIt(role)) with { Pictures = [TowerPicture(role, set)] };
    }

    private string HowToFindIt(PartyRole role) => DebuffOf(role) is { } own
        ? $"The three towers of an element stand next to each other. You had the {ElementName(own)} debuff, so you can't take {ElementName(own)} until it runs out. Start from the {ElementName(own)} towers and go clockwise: the next element for the first towers, the one after that for the second, and {ElementName(own)} itself for the third. This time that was {Elements(role)}. If two towers of yours light up, take the first one clockwise."
        : $"You didn't get a debuff, so you go wherever an element lights up two towers, and you take the second of the two clockwise. The pair with a debuff takes the first. Every element does that once, so you never take the same one twice. This time that was {Elements(role)}.";

    private Fix HalfMove(PartyRole role, int set) => Do(role, TowersAt[set] + 0.2f, IsEarth(set)
            ? "It was brown this time, so step across to the outer half of your tower, the one closer to the wall. You start on the inner half. When Kefka casts Catastrophic Choice, look at the color, and move as soon as you see brown."
            : "It was green this time, so stay on the inner half of your tower, the one closer to Kefka. That's where you wait anyway, so you don't have to move at all.",
        "Kefka casts Catastrophic Choice while the first and the third towers are lit, and it hits right after they go off. Green is wind and hits everything far from him, so the inner half is safe. Brown is earth and hits everything close to him, so the outer half is safe. Either way you stay inside your tower.")
        with { Pictures = [HalfPicture(role, set)] };

    private IEnumerable<MapMark> LitTowers(int set) => Lit(set).Select(t => new MapMark(MarkKind.Circle, 0f, 0f, Flat(t.Position), ColorOf(t.Element)) { Size = Reach, Filled = true, Label = ElementName(t.Element) });

    private Picture TowerPicture(PartyRole role, int set)
        => WholeFloor($"The {Nth(set)} towers", $"Yours was the {ElementName(TowerOf(role, set).Element)} one {Dir(Flat(TowerOf(role, set).Position))}.", Flat(strat.HalfOf(role, set, false)), LitTowers(set), [BigX(At(role, TowersAt[set]))]);

    private Picture HalfPicture(PartyRole role, int set)
    {
        var hit = IsEarth(set) ? new MapMark(MarkKind.Circle, 0f, 0f, Vector2.Zero, Orange) { Size = HalfwayOut, Filled = true }
            : new MapMark(MarkKind.Ring, 0f, 0f, Vector2.Zero, Orange) { Size = ArenaRadius, Inner = HalfwayOut, Filled = true };
        return WholeFloor(IsEarth(set) ? "Brown: the outer half" : "Green: the inner half", "You were at the X.", Flat(strat.HalfOf(role, set, IsEarth(set))),
            [hit, new MapMark(MarkKind.Circle, 0f, 0f, Flat(TowerOf(role, set).Position), ColorOf(TowerOf(role, set).Element)) { Size = Reach }], [BigX(At(role, TowersAt[set] + 0.2f))]);
    }
}

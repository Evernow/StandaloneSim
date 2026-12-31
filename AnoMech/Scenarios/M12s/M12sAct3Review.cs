using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

// Act 3 from its platforms on, and Curtain Call until Ravenous Reach: the floor has holes where the other layout's platforms would be.
public abstract class M12sHoledFloorReview(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    protected const float HalfAPlatform = Geometry.PlatformHalfWidth;
    private const float RightBeside = 3f;

    protected bool CardinalsStay => Rolls.CardinalsStay;
    protected IReadOnlyList<Vector2> Holes => M12sFloors.Platforms(!CardinalsStay).Select(Flat).ToList();
    protected static bool IsOn(Vector2 at, Vector2 square, float beside = 0f) => MathF.Abs(at.X - square.X) <= HalfAPlatform + beside && MathF.Abs(at.Y - square.Y) <= HalfAPlatform + beside;
    // Who a hit killed, and what to add when whoever caused it wasn't in it and dies all the same.
    protected static IReadOnlyList<PartyRole> Caught(Failure f) => f.Victims.Where(v => f.Hits.Any(h => h.Killed.Contains(v))).ToList() is { Count: > 0 } caught ? caught : f.Victims;
    protected static string DiesToo(Failure f, IReadOnlyList<PartyRole> by, string who) => by.Any(r => f.Victims.Contains(r) && !Caught(f).Contains(r)) ? $" {who} dies as well." : "";
    protected static float ReachOf(uint action) => Natives.Data.Action(action)?.EffectRange ?? 0f;

    protected static MapMark Square(Vector2 middle, uint color) => new(MarkKind.Rect, 0f, 0f, middle - new Vector2(0f, HalfAPlatform), color) { Angle = 0f, Width = HalfAPlatform * 2f, Size = HalfAPlatform * 2f };
    protected void DrawHoles(float from, float until)
    {
        foreach (var hole in Holes) Draw(Square(hole, Grey) with { From = from, Until = until });
    }

    private Vector2? HoleAt(Vector2 at) => Holes.Where(h => IsOn(at, h, 0.3f)).Cast<Vector2?>().FirstOrDefault();
    private string WhereTheyAre => CardinalsStay ? "in the four corners" : "north, east, south and west";

    // `leg`: where the strat had them, and where it sent them from there.
    protected Finding IntoAHole(Failure f, Func<PartyRole, (Vector2 From, Vector2 To)> leg)
    {
        var into = f.Victims.Where(v => HoleAt(At(v, f.Time)) is not null).ToList();
        if (into.Count == 0) return OverTheEdge(f);
        return Blame(f.Time, into, $"{You(into)} walked into the {TrueDir(HoleAt(At(into[0], f.Time))!.Value)} hole in the floor.", $"Only the middle of the floor has grown back. It's still open {WhereTheyAre}, and whoever steps in falls.",
            into.Select(v => HoleMove(v, f.Time, HoleAt(At(v, f.Time))!.Value, leg(v))));
    }

    // Every turn of it, both ends too.
    protected IReadOnlyList<Vector2> RoundTheHoles(Vector2 from, Vector2 to)
    {
        var way = new List<Vector2> { from };
        while (way.Count < 8 && Vector2.Distance(way[^1], to) > 0.5f) way.Add(Flat(M12sPlatforms.RoundTheHoles(new Vector3(way[^1].X, 0f, way[^1].Y), new Vector3(to.X, 0f, to.Y), CardinalsStay)));
        return way;
    }

    private Fix HoleMove(PartyRole role, float time, Vector2 hole, (Vector2 From, Vector2 To) leg)
    {
        var (way, name) = (RoundTheHoles(leg.From, leg.To), $"the {TrueDir(hole)} hole");
        var around = way.Count > 2;
        var off = MathF.Max(MathF.Abs(leg.To.X - hole.X), MathF.Abs(leg.To.Y - hole.Y)) - HalfAPlatform;
        var instead = around ? $"To get to your place, {Ground(leg.To)}, go around the hole, not across it. Run along its edge until you're past the corner, and only then turn."
            : $"Your place was {Ground(leg.To)}. {(off < RightBeside ? $"That's right beside {name}, so use its edge to line up, and stop a step before it." : $"There's no hole on the way there, so go straight, and keep a step away from {name}.")}";
        return Do(role, time, instead, "The holes are where the other four platforms would have been. If you stood north, east, south and west in Act 3, the corners are open, and the other way round. The middle is whole again, so when in doubt go through there. The holes stay until his head has breathed over the arena in Curtain Call.")
            with { Pictures = [WholeFloor("The holes", around ? "Around it, along the edge." : "The grey squares are open.", leg.To, Holes.Select(h => Square(h, Grey)), around ? [.. StepFrom(leg.From, way[1]), .. way.Skip(2).Zip(way.Skip(1), (to, from) => new MapMark(MarkKind.Arrow, 0f, 0f, from, Green) { To = to })] : StepFrom(leg.From, leg.To), [BigX(At(role, time))])] };
    }
}

public sealed class M12sAct3Review(Pull pull, M12sPlayed played) : M12sHoledFloorReview(pull, played)
{
    private const float ArrowsShow = 196.95f, FloorBreaks = 205.93f, Held = 206.93f, CellsBurst = 208.58f, FloorIsBack = 209.92f, HeadsRise = 211.3f, HeadsAim = 217.57f, LinesHit = 218.68f, CirclesHit = 221.15f;
    private static readonly uint[] SnakeCircles = [ActionId.GrandEntranceA, ActionId.GrandEntranceB, ActionId.GrandEntranceC, ActionId.GrandEntranceRise];
    private static readonly uint[] Breaking = [ActionId.BringDownTheHouse20, ActionId.BringDownTheHouse15, ActionId.BringDownTheHouse10];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Lindwurm,
        Name("arrow", "The mark on you that shows which way your cells will fly. It points the same way on the map however you turn.", "arrows"),
        Name("cells", "What flies off everyone in the direction of their arrow. It goes 20 yalms north or south, or 30 yalms east or west."),
        Name("platform", "One of the four squares of the floor that stay when the rest breaks away. They're either north, east, south and west, or in the four corners.", "platforms"),
        Name("snake", "One of his arms. Five of them dive into the floor and come up again, and there's a small circle at both ends.", "snakes"),
        Name("head", "The two snake heads that come up out of the holes in the floor, one west and one east.", "heads"),
        Name("Split Scourge", "A line from each head at whoever is closest to it, and on through them. Only a tank lives through it."),
        Name("Venomous Scourge", "Circles on the three people farthest from each head, so six in all. Each reaches 5 yalms."),
        Name("The Fixer", "A hit on everyone."),
    ];

    private bool Jp => Played.Region == M12sRegion.Jp;
    private HeadsPlan Plan => State.Plans.Heads;
    private bool RunsIn => Plan != HeadsPlan.StayOutInvulnerable;

    // -- Where --

    private Vector2 Throw(PartyRole role) => Flat(M12sPlatforms.Throw(Rolls.Arrow(role)));
    private string ArrowOf(PartyRole role) => TrueDir(Throw(role));
    private Vector2 PlatformOf(PartyRole role, bool cardinals) => Flat(M12sPlatforms.ThrownFrom(Rolls.Arrow(role), cardinals));
    private Vector2 PlatformOf(PartyRole role) => PlatformOf(role, CardinalsStay);
    private PartyRole PartnerOf(PartyRole role) => Everyone.First(r => r != role && Rolls.Arrow(r) == Rolls.Arrow(role));
    private string CornerOf(PartyRole role) => Corner(SpotOf(role, Held) - PlatformOf(role));
    private static string Corner(Vector2 off) => $"{(off.Y < 0f ? "north" : "south")}{(off.X < 0f ? "west" : "east")}";
    private static Vector2? PlatformAt(Vector2 at, bool cardinals, float beside = 0f) => M12sFloors.Platforms(cardinals).Select(Flat).Where(p => IsOn(at, p, beside)).Cast<Vector2?>().FirstOrDefault();

    private static IReadOnlyList<Vector2> HeadsAt(bool cardinals) => M12sPlatforms.Heads(cardinals).Select(h => Flat(h.Position)).ToList();
    private static string SideOf(Vector2 at) => at.X < 0f ? "west" : "east";
    private PartyRole Closest(Vector2 head, float time, Func<PartyRole, Vector2> p) => Living(time).MinBy(r => Vector2.Distance(p(r), head));
    private PartyRole TankAt(Vector2 head) => Vector2.Distance(SpotOf(PartyRole.MainTank, HeadsAim), head) <= Vector2.Distance(SpotOf(PartyRole.OffTank, HeadsAim), head) ? PartyRole.MainTank : PartyRole.OffTank;

    protected override void Describe()
    {
        Fact("Platforms that stayed", CardinalsStay ? "north, east, south and west" : "the four in the corners");
        Fact("Your arrow", r => $"{ArrowOf(r)}, so the {TrueDir(PlatformOf(r))} platform with {You(PartnerOf(r))}");
        Step("Floor breaks", FloorBreaks, "Everything but the four platforms falls away.", r => PlatformAt(At(r, FloorBreaks), CardinalsStay) is { } on
            ? $"{You(r)} {Was(r)} on the {TrueDir(on)} platform." : $"{You(r)} {Was(r)} on none of them, {Ground(At(r, FloorBreaks))}.");
        Step("Cells", CellsBurst, "Everyone's cells fly the way their arrow points and land on the platform across. What's left of them bursts around everyone.", r =>
        {
            var others = Bursts.Where(h => h.Hits.Contains(r) && h.Aimed != r).ToList();
            return others.Count == 0 ? $"Only {Their(r)} own burst hit {You(r)}." : others[0].Aimed is { } from ? $"The burst of {You(from)} hit {You(r)} too." : $"The burst of someone dead hit {You(r)} too.";
        });
        Step("Split Scourge", LinesHit, "A line from each head at whoever is closest to it.", r => Around(LinesHit, ActionId.SplitScourge).Any(h => h.Hits.Contains(r)) ? $"A line hit {You(r)}." : $"{You(r)} {Was(r)} clear of both, {Ground(At(r, LinesHit))}.");
        Step("Venomous Scourge", CirclesHit, "Circles on the three people farthest from each head.", r => Around(CirclesHit, ActionId.VenomousScourge).Where(h => h.Hits.Contains(r)).ToList() is var on && on.Count == 0 ? $"None hit {You(r)}."
            : on.Any(h => h.Aimed == r) ? on.Count == 1 ? $"{You(r)} had one." : $"{You(r)} had one, and {Was(r)} hit by {(on.Count == 2 ? "another" : $"{Count(on.Count - 1)} more")}." : $"The one on {You(on[0].Aimed!.Value)} hit {You(r)}.");

        var dives = M12sPlatforms.Dives(CardinalsStay);
        foreach (var platform in M12sFloors.Platforms(CardinalsStay).Select(Flat)) Draw(Square(platform, Green) with { From = dives[0].At + FloorSnakeDive.ComesOut, Until = FloorIsBack });
        foreach (var dive in dives)
        {
            Circle(dive.At, dive.At + FloorSnakeDive.GoesIn, Flat(dive.In), ReachOf(SnakeCircles[0]), Orange);
            Circle(dive.At, dive.At + FloorSnakeDive.ComesOut, Flat(dive.Out), ReachOf(SnakeCircles[0]), Orange);
        }
        DrawHoles(FloorIsBack, Pull.End + 1f);
        foreach (var role in Everyone)
        {
            Tag(ArrowsShow, Held, role, Yellow, ArrowOf(role));
            if (Pull.End > Held) Arrow(Held, CellsBurst, At(role, Held), At(role, Held) + Throw(role), Yellow);
        }
        foreach (var head in HeadsAt(CardinalsStay)) Draw(HeadMark(head) with { From = HeadsRise, Until = 222.3f });
    }

    private static MapMark HeadMark(Vector2 at) => new(MarkKind.Diamond, 0f, 0f, at, White) { Label = "Head" };

    protected override uint? HitColor(PullHit hit) => hit.ActionId is ActionId.UnmitigatedExplosionTower or ActionId.TheFixer or ActionId.MetamitosisArrow ? null : hit.ActionId == ActionId.Metamitosis ? Yellow : hit.ActionId == ActionId.SplitScourge ? Red : Orange;

    private IReadOnlyList<PullHit> Bursts => Around(CellsBurst, ActionId.DramaticLysisMetamitosis);

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(SnakeCircles)) return OnASnake(f);
        if (f.Is(Breaking)) return OnWhatBroke(f, f.Victims);
        if (f.Is(ActionId.DramaticLysisMetamitosis)) return TwoBursts(f);
        if (f.Is(ActionId.UnmitigatedExplosionTower)) return NobodyUnderThem(f);
        if (f.Is(ActionId.SplitScourge)) return InALine(f);
        return f.Is(ActionId.VenomousScourge) ? TwoCircles(f) : null;
    }

    protected override Finding? Fell(Failure f)
    {
        if (f.Time < FloorIsBack) return f.Time < FloorBreaks ? OverTheEdge(f) : OnWhatBroke(f, f.Victims);
        return IntoAHole(f, v => (SpotOf(v, f.Time - 1.5f), f.Time < HeadsAim ? SpotOf(v, HeadsAim - 1f) : f.Time < CirclesHit ? SpotOf(v, CirclesHit) : new Vector2(0f, -1f)));
    }

    private Finding? OnASnake(Failure f) => Stood(f, by => $"{You(by)} walked through a snake's small circle.", r => ToThePlatform(r, fromTheStart: true), "It hits right as the snake goes in or comes out, and whoever is on it dies.");

    // -- The platforms --

    private enum Slip { OtherSet, OtherPlatform, OtherCorner, TooFarIn, OnTheWay, Left, NotThere }

    private Slip SlipOf(PartyRole role, float time)
    {
        var (at, mine) = (At(role, time), PlatformOf(role));
        var slip = IsOn(at, mine) ? (at - mine).Length() > 2.5f && Corner(at - mine) != CornerOf(role) ? Slip.OtherCorner : Slip.TooFarIn
            : LeftEarly(role, time) ? Slip.Left : OnTheWay(role, time) ? Slip.OnTheWay
            : PlatformAt(at, CardinalsStay) is not null ? Slip.OtherPlatform : PlatformAt(at, !CardinalsStay) is not null && !IsOn(at, mine, 2.5f) ? Slip.OtherSet : Slip.NotThere;
        NoteKind(role, slip);
        return slip;
    }

    private Finding? OnWhatBroke(Failure f, IReadOnlyList<PartyRole> by)
    {
        var time = MathF.Min(f.Hits.Count > 0 ? f.HitTime : f.Time, FloorIsBack);
        var slips = by.Select(r => SlipOf(r, time)).Distinct().ToList();
        var mine = by.Select(PlatformOf).Distinct().ToList();
        var platform = mine.Count == 1 ? $"the {TrueDir(mine[0])} platform" : $"{Their(by)} platforms";
        var what = slips.Count > 1 || slips[0] is Slip.NotThere or Slip.TooFarIn or Slip.OtherCorner or Slip.OtherPlatform ? $"{You(by)} {Verb(by, "weren't", "wasn't")} on {platform} when the rest of the floor fell away."
            : slips[0] switch
            {
                Slip.OtherSet => by.Count == 1 ? $"{You(by)} {Was(by)} {(PlatformAt(At(by[0], time), !CardinalsStay) is { } wrong ? $"in the {TrueDir(wrong)}" : "on the wrong ones")}, where the floor falls away. The platforms that stayed were {(CardinalsStay ? "north, east, south and west" : "the four in the corners")}."
                    : $"{You(by)} {Was(by)} on the wrong set of platforms. The ones that stayed were {(CardinalsStay ? "north, east, south and west" : "the four in the corners")}.",
                Slip.OnTheWay => $"{You(by)} {Was(by)} still on {Their(by)} way to {platform} when the rest of the floor fell away.",
                _ => $"{You(by)} walked off {platform}.",
            };
        return Blame(time, by, what, "Only the four platforms stay. Everything else goes down, with everyone on it.", by.Select(r => ToThePlatform(r)));
    }

    private string WhereInstead(IReadOnlyList<PartyRole> by)
    {
        if (by.Count > 1) return $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} places on the platforms.";
        var (role, at) = (by[0], At(by[0], CellsBurst));
        return SlipOf(role, CellsBurst) switch
        {
            Slip.OtherCorner => $"{You(by)} {Was(by)} on the {Corner(at - PlatformOf(role))} corner of the {TrueDir(PlatformOf(role))} platform, and {Their(by)} own was the {CornerOf(role)} one.",
            Slip.OtherPlatform when PlatformAt(at, CardinalsStay) is { } other => $"{You(by)} {Was(by)} on the {TrueDir(other)} platform, and {Their(by)} own was the {TrueDir(PlatformOf(role))} one.",
            _ => $"{You(by)} {Verb(by, "weren't", "wasn't")} far enough out on the {CornerOf(role)} corner of the {TrueDir(PlatformOf(role))} platform.",
        };
    }

    // Everyone's burst, the fallen ones' where they lie, that reaches someone standing there.
    private int BurstsOver(PartyRole victim, Func<PartyRole, Vector2> p)
        => Bursts.Count(h => Vector2.Distance(h.Aimed is { } from ? p(from) : h.Centre, p(victim)) <= ReachOf(ActionId.DramaticLysisMetamitosis) + Edge);

    private Finding? TwoBursts(Failure f)
    {
        var over = Bursts.Where(h => h.Hits.Any(f.Victims.Contains)).ToList();
        var by = WhoseFault(CellsBurst, over.Where(h => h.Aimed is not null).Select(h => h.Aimed!.Value).Concat(f.Victims), p => f.Victims.Any(v => BurstsOver(v, p) > 1));
        var fallen = DeadBy(CellsBurst).Where(d => over.Any(h => h.Aimed is null && Vector2.Distance(h.Centre, At(d, Held)) < 1f)).ToList();
        if (by.Count == 0) return fallen.Count > 0 ? Follows(fallen, $"The cells of the dead burst too, right where they lie, and that reached {You(f.Victims)}.") : null;
        var near = over.Where(h => h.Aimed is not null).Select(h => h.Aimed!.Value).Concat(f.Victims).Except(by).OrderBy(r => Apart(by[0], r, CellsBurst)).Cast<PartyRole?>().FirstOrDefault();
        return BlameIn("Cells", Held, by, WhereInstead(by), $"What's left of the cells bursts {Yalms(ReachOf(ActionId.DramaticLysisMetamitosis))} around everyone, and a second burst kills. "
            + (near is { } close ? $"{You(close)} {Was(close)} only {Yalms(Apart(by[0], close, CellsBurst))} away." : $"{You(by)} {Was(by)} only {Yalms(Apart(by[0], by[^1], CellsBurst))} apart."), by.Select(r => ToThePlatform(r)));
    }

    private Finding? NobodyUnderThem(Failure f)
    {
        var empty = Pull.HitsOf(ActionId.Metamitosis).Where(h => h.Hits.Count == 0).ToList();
        if (empty.Count == 0) return null;
        // Thrown from where they were held, onto whoever is there when they come down.
        var down = empty[0].Time;
        Vector2 ThrownFrom(PartyRole thrower, Func<PartyRole, Vector2> p) => p(thrower) == SpotOf(thrower, down) ? SpotOf(thrower, Held) : At(thrower, Held);
        bool Lands(PartyRole thrower, Func<PartyRole, Vector2> p) => Living(down).Any(r => Vector2.Distance(p(r), ThrownFrom(thrower, p) + Throw(thrower)) <= ReachOf(ActionId.Metamitosis) + Edge);
        var throwers = empty.Select(h => Everyone.MinBy(r => Vector2.Distance(At(r, Held) + Throw(r), h.Centre))).Distinct().ToList();
        // One that hit nobody is on whoever of the two is off, two of them are on whoever they come from.
        var alone = f.Hits.Count == 0;
        if (alone && throwers.Where(t => t == f.Victim || Across(t) == f.Victim).ToList() is { Count: > 0 } theirs) throwers = theirs;
        var by = WhoseFault(down, Living(down), p => throwers.Any(t => !Lands(t, p)));
        var gone = DeadBy(down);
        if (by.Count == 0) return gone.Count > 0 ? Follows(gone, "With someone missing, cells came down with nobody under them and exploded on everyone.") : alone
            ? BlameIn("Cells", Held, [f.Victim], WhereInstead([f.Victim]), MissedHow([f.Victim], throwers), ToThePlatform(f.Victim)) : null;
        return BlameIn("Cells", Held, by, WhereInstead(by), MissedHow(by, throwers), by.Select(r => ToThePlatform(r)));
    }

    private PartyRole Across(PartyRole thrower) => Everyone.First(r => RoleGroupOf(r) == RoleGroupOf(thrower) && Throw(r) == -Throw(thrower));
    private static bool RoleGroupOf(PartyRole role) => role.IsTank() || role is PartyRole.RegenHealer or PartyRole.ShieldHealer;

    private string MissedHow(IReadOnlyList<PartyRole> by, IReadOnlyList<PartyRole> throwers)
    {
        var (own, others) = (throwers.Where(by.Contains).ToList(), throwers.Except(by).ToList());
        return (own.Count > 0 && others.Count > 0 ? $"{Your(by)} own cells came down with nobody under them, and so did the ones from {You(others)}." : own.Count > 0 ? $"{Your(own)} own cells came down with nobody under them." : $"The cells from {You(others)} came down with nobody under them.")
            + " Then they explode on everyone, and two of those kill.";
    }

    // -- The heads --

    private Finding? InALine(Failure f)
    {
        var (victim, head) = (f.Victim, f.Hit.Centre);
        var (tank, target) = (TankAt(head), Closest(head, HeadsAim, r => At(r, HeadsAim)));
        var name = $"the {SideOf(head)} head";
        if (!target.IsTank())
        {
            var whose = WhoseFault(HeadsAim, [tank, target], p => !Closest(head, HeadsAim, p).IsTank());
            if (whose.Count == 0) return DeadBy(HeadsAim).Where(r => r.IsTank()).ToList() is { Count: > 0 } dead ? Follows(dead, $"With a tank missing, the line of {name} went to {You(target)}.") : null;
            const string lethal = "It goes to whoever is closest, and nobody but a tank lives through it.";
            return whose.Contains(tank) ? BlameIn("Split Scourge", HeadsAim, whose, Paced(whose, HeadsAim, $"{You(whose)} left {name} before it shot its line, and it went to {You(target)}.", $"{You(whose)} {Was(whose)} still on {Their(whose)} way to {name} when it shot its line, and it went to {You(target)}.",
                    $"{You(whose)} {Verb(whose, "weren't", "wasn't")} at {name}, and its line went to {You(target)}.", $"{You(whose)} {Verb(whose, "weren't", "wasn't")} at {name}, and its line went to {You(target)}."), lethal + DiesToo(f, whose, "A tank who leaves it to someone else"), whose.Select(AtTheHeads))
                : BlameIn("Split Scourge", HeadsAim, whose, $"{You(whose)} {Was(whose)} closer to {name} than {You(tank)}, and it shot its line at {Them(whose)}.", lethal, whose.Select(AtTheHeads));
        }
        if (target == victim && Around(LinesHit, ActionId.SplitScourge).Count(h => h.Hits.Contains(victim)) == 1)
            return Blame(LinesHit, [victim], IsInvulnerable(victim) ? $"{You(victim)} took the line of {name} without {Their(victim)} invulnerability." : $"{You(victim)} took the line of {name} with too little up.",
                RunsIn && IsInvulnerable(victim) ? $"The tank settings have {Them(victim)} invulnerable for it, and nothing less is enough then." : "Split Scourge is a tank buster, and it's more than a tank can take without a big cooldown.", AtTheHeads(victim));
        Vector2 Standing(PartyRole r) => At(r, r == target ? HeadsAim : LinesHit);
        Vector2 Meant(PartyRole r) => SpotOf(r, r == target ? HeadsAim : LinesHit);
        var by = WhoseFault(Standing, Meant, new[] { target, victim }.Where(r => Alive(r, HeadsAim)), p => f.Hit.CoversFrom(p(target), p(victim)));
        if (by.Count == 0) return null;
        return by.Contains(victim) && by.Count == 1
            ? Blame(LinesHit, by, $"{You(victim)} stood in the line that {name} shot at {You(target)}.", $"It goes on through whoever it's at, and it's 10 yalms wide.{(victim.IsTank() ? "" : " Nobody but a tank lives through it.")}", AtTheHeads(victim))
            : BlameIn("Split Scourge", HeadsAim, by, $"{You(target)} turned the line of {name} toward {You(victim)}.", "It goes from the head through whoever is closest to it, and on across the arena." + DiesToo(f, by, "Whoever turns it onto someone"), by.Select(AtTheHeads));
    }

    // Whom each head puts its three on, and who stands in more of them than they live through.
    private IReadOnlyList<PartyRole> CirclesOver(PartyRole victim, Func<PartyRole, Vector2> p)
        => HeadsAt(CardinalsStay).SelectMany(head => Living(CirclesHit).OrderByDescending(r => Vector2.Distance(p(r), head)).Take(3)).Where(t => Vector2.Distance(p(t), p(victim)) <= ReachOf(ActionId.VenomousScourge) + Edge).ToList();

    private Finding? TwoCircles(Failure f)
    {
        if (f.Hits.Count == 0) return SomebodyElsesCircle(f);
        bool IsWeak(PartyRole r) => RunsIn && r.IsTank() && Around(LinesHit, ActionId.SplitScourge).Any(h => h.Hits.Contains(r));
        var by = WhoseFault(CirclesHit, Living(CirclesHit), p => f.Victims.Any(v => CirclesOver(v, p).Count > (IsWeak(v) ? 0 : 1)));
        var victim = f.Victim;
        var weak = IsWeak(victim) ? $"{You(victim)} {Was(victim)} still weak from the line, and any circle kills then." : $"{You(Caught(f))} {Was(Caught(f))} hit by two, and the second one kills.";
        if (by.Count == 0) return DeadBy(CirclesHit) is { Count: > 0 } dead ? Follows(dead, "With someone missing, the circles of Venomous Scourge went to the wrong people.") : null;
        var on = CirclesOver(victim, r => At(r, CirclesHit));
        if (by.Count == 1 && by[0].IsTank() && by[0] == victim && RunsIn)
            return Blame(CirclesHit, by, on.Contains(victim) ? Paced(by, CirclesHit, $"{You(by)} left the middle before the circles came, and one went to {Them(by)}.", $"{You(by)} {Was(by)} too slow to get to the middle after the line, and a circle went to {Them(by)}.", $"{You(by)} stayed out after the line, and a circle went to {Them(by)}.", "")
                : $"{You(by)} stood too close to {You(on[0])}, who had one of the circles.", weak, by.Select(AtTheHeads));
        var other = f.Victims.Concat(on).Except(by).OrderBy(r => Apart(by[0], r, CirclesHit)).Cast<PartyRole?>().FirstOrDefault();
        var near = other is { } n && Apart(by[0], n, CirclesHit) <= ReachOf(ActionId.VenomousScourge) + Edge;
        return Blame(CirclesHit, by, near ? $"{You(by)} stood too close to {You(other!.Value)} for the circles."
            : Paced(by, CirclesHit, $"{You(by)} left before the circles had hit, and they went to other people than they should.", $"{You(by)} {Was(by)} still on {Their(by)} way out, and one of the circles went to someone else.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} out there for {Their(by)} circle, so it went to someone else.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} places for the circles, so they went to other people."), weak + DiesToo(f, by, "Whoever caused it"), by.Select(AtTheHeads));
    }

    // Nobody has to have been hit for it: who gets them has changed.
    private Finding? SomebodyElsesCircle(Failure f)
    {
        List<PartyRole> GoTo(Vector2 head, Func<PartyRole, Vector2> p) => Living(CirclesHit).OrderByDescending(r => Vector2.Distance(p(r), head)).Take(3).ToList();
        var heads = HeadsAt(CardinalsStay).Select(head => (Meant: GoTo(head, r => SpotOf(r, CirclesHit)), Went: GoTo(head, r => At(r, CirclesHit)))).ToList();
        var (by, got, lost) = (f.Victims, heads.SelectMany(h => h.Went.Except(h.Meant)).Distinct().ToList(), heads.SelectMany(h => h.Meant.Except(h.Went)).Distinct().ToList());
        const string farthest = "Each head puts them on the three people farthest from it";
        if (got.Count == 0 || lost.Count == 0) return null;
        return by.Any(lost.Contains)
            ? Blame(CirclesHit, by, Paced(by, CirclesHit, $"{You(by)} left before the circles had hit, and {Their(by)} own went to {You(got)}.", $"{You(by)} {Was(by)} still on {Their(by)} way out, and {Their(by)} circle went to {You(got)}.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} out there for {Their(by)} circle, so it went to {You(got)}.", $"{You(by)} {Verb(by, "weren't", "wasn't")} out there for {Their(by)} circles, so they went to {You(got)}."),
                $"{farthest}, and {You(by)} {Verb(by, "have", "has")} to be one of them.", by.Select(AtTheHeads))
            : RunsIn ? Blame(CirclesHit, by, $"{You(by)} stayed out after the line, and took the circle of {You(lost)}.", $"{farthest}. The tank settings have the tanks run into the middle, so that all six go to the others. A tank who stays out dies, invulnerable or not.", by.Select(AtTheHeads))
            : Blame(CirclesHit, by, $"{You(by)} went out, and took the circle of {You(lost)}.", $"{farthest}. The healers stay in the middle, so that all six go to the others.", by.Select(AtTheHeads));
    }

    // -- What to do instead --

    private string CornersRule => Jp
        ? "tanks and healers on the southwest one, DPS on the northeast one. Only on the north and the south platform it's the other two: tanks and healers southeast, DPS northwest"
        : "tanks and healers on the southwest one, DPS on the northeast one. Only on the north and the south platform it's the other two: tanks and healers northwest, DPS southeast";

    private string PlatformsRule => "Your cells fly the way your arrow points, and they have to come down on someone. So you stand on the side it points away from, and they land on the side across. Then look where the first snake goes in. If it's right in the northwest corner, the platforms north, east, south and west stay. "
        + "If no corner has a small circle, the four corners stay, and everyone goes one platform clockwise from there. A tank or healer and a DPS always have the same arrow, and their bursts reach 9 yalms, so they stand on two opposite corners of the platform: " + CornersRule + ".";

    private Fix ToThePlatform(PartyRole role, bool fromTheStart = false)
    {
        var (first, mine) = (PlatformOf(role, true), PlatformOf(role));
        var at = At(role, MathF.Min(FloorBreaks, Pull.End));
        var start = !fromTheStart && IsOn(at, mine) && Alive(role, FloorBreaks - 0.1f)
            ? $"The {TrueDir(mine)} platform was the right one. On it, stand all the way out on the {CornerOf(role)} corner, {Ground(SpotOf(role, Held))}, and stay there until the cells have burst. {You(PartnerOf(role))} {Verb(PartnerOf(role), "have", "has")} the {Corner(PlatformOf(role) - SpotOf(role, Held))} corner. It was yours because your arrow pointed {ArrowOf(role)}, and "
                + (CardinalsStay ? "the first snake went in right in the northwest corner, so nobody had to move over." : $"none of the snakes went into a corner, so everyone moved one platform clockwise from the {TrueDir(first)} one.")
            : $"Your arrow pointed {ArrowOf(role)}, so go {TrueDir(first)} as soon as you have it. From there it points straight across the arena. Then look at the snakes' small circles. "
                + (CardinalsStay ? $"The first one came up right in the northwest corner, so the platforms north, east, south and west stayed, and you could stay on that side." : $"None came up in a corner, so the corners stayed, and you go one platform clockwise, to the {TrueDir(mine)} one.")
                + $" Go around the circles, not through them, and be on the platform's {CornerOf(role)} corner before the floor falls away: {Ground(SpotOf(role, Held))}. That's a moment after the last snake has come up. {You(PartnerOf(role))} {Verb(PartnerOf(role), "have", "has")} the other corner. Stay until the cells have burst.";
        return Do(role, Held, start, PlatformsRule) with { Pictures = PlatformPictures(role) };
    }

    private IReadOnlyList<Picture> PlatformPictures(PartyRole role)
    {
        var (first, mine, spot) = (PlatformOf(role, true), PlatformOf(role), SpotOf(role, Held));
        var before = CardinalsStay ? spot : first + (Vector2.Dot(spot - mine, new Vector2(1f, -1f)) > 0f == (first.X == 0f && !Jp) ? new Vector2(-3.9f, -3.9f) : new Vector2(3.9f, 3.9f));
        if (first.X != 0f) before = first + (spot - mine);
        var was = At(role, MathF.Min(FloorBreaks, Pull.End));
        IEnumerable<MapMark> Platforms(bool cardinals, uint color) => M12sFloors.Platforms(cardinals).Select(p => Square(Flat(p), color));
        IEnumerable<MapMark> Snakes(int count) => M12sPlatforms.Dives(CardinalsStay).Take(count).Select(d => new MapMark(MarkKind.Circle, 0f, 0f, Flat(d.In), Orange) { Size = 2f, Filled = true });
        MapMark CellsFly(Vector2 from) => new(MarkKind.Arrow, 0f, 0f, from, Yellow) { To = from + Throw(role) };
        var x = Vector2.Distance(was, spot) > OnSpot ? new[] { BigX(was) } : [];
        if (CardinalsStay) return [WholeFloor("The first snake goes in", "A circle right in the northwest corner: these four stay. The yellow arrow is where your cells go.", spot, Platforms(true, Green), Snakes(1), [CellsFly(spot)], x)];
        return [WholeFloor("You have your arrow", "The side it points away from. The yellow arrow is where your cells would go.", before, [CellsFly(before)]),
            WholeFloor("The first snakes go in", "No circle in any corner: the corners stay. One platform clockwise.", spot, Platforms(false, Green), Snakes(3), StepFrom(before, spot), [CellsFly(spot)], x)];
    }

    private bool IsInvulnerable(PartyRole tank) => Plan switch
    {
        HeadsPlan.RunInMitigated => false,
        HeadsPlan.RunInMainTankInvulnerable => tank == PartyRole.MainTank,
        HeadsPlan.RunInOffTankInvulnerable => tank == PartyRole.OffTank,
        _ => true,
    };

    private string HeadsRule => "Each head shoots a line at whoever is closest to it, so a tank stands right at each of the two. A moment later each puts circles on the three people farthest from it. "
        + (RunsIn ? "The line leaves the tanks too weak for a circle, so they run to the middle after it. The other six go out far enough that all six circles are theirs: Melee 1, Healer 1 and Ranged 1 west, Melee 2, Healer 2 and Ranged 2 east."
            : "The tanks are invulnerable, so they stay out and take one each. The other four go to the melee and the ranged, Melee 1 and Ranged 1 west, Melee 2 and Ranged 2 east, and both healers stay in the middle, where none comes.");

    private Fix AtTheHeads(PartyRole role)
        => Do(role, role.IsTank() ? HeadsAim : CirclesHit, role.IsTank() ? TankMove(role) : PartyMove(role), HeadsRule) with { Pictures = HeadPictures(role) };

    private string TankMove(PartyRole tank)
    {
        var (line, after) = (SpotOf(tank, HeadsAim), SpotOf(tank, CirclesHit));
        var side = SideOf(line);
        var press = IsInvulnerable(tank) ? "Use your invulnerability once you've done two GCDs on him, so that it's up for the line" + (RunsIn ? "." : " and still up for the circle.") : "Press your big cooldown as soon as the heads are up, and your short one two GCDs later.";
        var then = RunsIn ? $"The moment the line has hit you, run in: {Ground(after)}. That way the circles go to the six others. Stay there until those have hit."
            : Vector2.Distance(line, after) > 3f ? $"When the line has hit you, go up to the north edge, {Ground(after)}, and take your circle there on your own." : "Stay there for the circle too. Nobody else comes near you.";
        return $"You had the {side} head. As soon as the heads come up, go to it: {Ground(line)}. It shoots at whoever is closest, and nothing warns you before it does, so be there early and stay. From there the line goes {(CardinalsStay ? "out over the north edge" : "north of everyone else")}. {press} {then}";
    }

    private string PartyMove(PartyRole role)
    {
        var (wait, circle) = (SpotOf(role, LinesHit - 0.1f), SpotOf(role, CirclesHit));
        var side = SideOf(circle);
        if (!RunsIn && role is PartyRole.RegenHealer or PartyRole.ShieldHealer) return "Stay right in the middle from when the heads come up until the circles have hit. There you're far from the lines, and everyone else is farther from the heads than you, so no circle comes to you.";
        var out_ = $"{Ground(circle)}. That's far enough from the {side} head to get one of its circles, and more than 5 yalms from everyone else";
        return (Vector2.Distance(wait, circle) < 3f ? $"You can go to your place as soon as the heads come up: {out_}. Don't go closer to the head than the tank is, or its line comes at you."
            : $"When the heads come up, wait {Ground(wait)}, where neither line goes. When the lines have hit the tanks, go straight out: {out_}.")
            + " Stay until your circle has hit you, then come back to the middle for The Fixer.";
    }

    private IReadOnlyList<Picture> HeadPictures(PartyRole role)
    {
        var heads = HeadsAt(CardinalsStay).Select(HeadMark).ToList();
        var holes = Holes.Select(h => Square(h, Grey)).ToList();
        var lines = HeadsAt(CardinalsStay).Select(head => (Head: head, To: SpotOf(TankAt(head), HeadsAim)))
            .Select(l => new MapMark(MarkKind.Rect, 0f, 0f, l.Head, Red) { Angle = MathF.Atan2(l.To.X - l.Head.X, l.To.Y - l.Head.Y), Width = 10f, Size = 45f, Filled = true });
        var circles = CirclesHitting().Where(t => t != role).Select(t => new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(t, CirclesHit), Orange) { Size = ReachOf(ActionId.VenomousScourge) });
        var (line, circle) = (SpotOf(role, LinesHit - 0.1f), SpotOf(role, CirclesHit));
        MapMark[] Was(float time) => Pull.End >= time && Vector2.Distance(At(role, time), SpotOf(role, time)) > OnSpot && Alive(role, time - 0.1f) ? [BigX(At(role, time))] : [];
        return [WholeFloor("Split Scourge", role.IsTank() ? "Your line and the other tank's." : "Clear of both lines.", line, holes, lines, heads, Was(LinesHit)),
            WholeFloor("Venomous Scourge", role.IsTank() && RunsIn ? "In the middle, away from all six." : "The circles are the other people's.", circle, holes, circles, heads, Vector2.Distance(line, circle) > 2f ? StepFrom(line, circle) : [], Was(CirclesHit))];

        IEnumerable<PartyRole> CirclesHitting() => HeadsAt(CardinalsStay).SelectMany(head => Everyone.OrderByDescending(r => Vector2.Distance(SpotOf(r, CirclesHit), head)).Take(3)).Distinct();
    }
}

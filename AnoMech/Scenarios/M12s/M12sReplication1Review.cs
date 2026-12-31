using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sReplication1Review(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float Reach = 5f, SobatAt = 54.02f, KickAt = 34.83f, SplitAt = 36.21f, LandedAt = 44.2f, WingsLandedAt = 45.25f;
    // Each set's, first and second.
    private static readonly float[] SlamAt = [29.18f, 50.63f], ConesAt = [29.97f, 51.42f], DarkAt = [30.28f, 51.73f], ComesAt = [23.9f, LandedAt], GoesAt = [SplitAt, 54.6f];
    private static readonly string[] Which = ["first", "second"];

    private IReadOnlyList<(Vector2 At, string Name)> marks = [];

    private sealed record Clone(CloneElement Element, Vector2 At, bool Outer);

    private Replication1Plan Plan => State.Plans.Replication1;
    private static bool IsInner(PartyRole role) => M12sCloneSets.IsInner(role);

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        LindwurmII, .. DoubleSobatNames,
        Name("Replication", "The cast that brings out the clones."),
        Name("fire clone", "The one that casts Top-Tier Slam. It jumps on whoever is closest to it, as a stack for two, and leaves them weak to fire.", "fire clones"),
        Name("dark clone", "The one that casts Mighty Magic. It puts a circle on each of the two players closest to it, and leaves them weak to dark.", "dark clones"),
        Name("cone clones", "The ones that cast Winged Scourge. Each sends out two cones, one to either side."),
        Name("Snaking Kick", "He turns to a random player and kicks the half of the stage in front of him."),
    ];

    private Clone[] ClonesOf(int set) => set == 0
        ? Direction.Cardinal.Select(side => new Clone(M12sCloneSets.ElementOf(Rolls, side), Flat(M12sCloneSets.FirstPlace(side)), true)).ToArray()
        : M12sCloneSets.Copies(Rolls).Select(copy => new Clone(copy.Element, Flat(copy.Place), copy.Outer)).ToArray();
    private static int SetAt(float time) => time < 40f ? 0 : 1;
    private bool ConesGoAcross => Rolls.WingedScourges == Direction.E;
    private string ConesGo => ConesGoAcross ? "east and west" : "north and south";
    private Vector2 OuterDark => ClonesOf(1).Single(c => c is { Element: CloneElement.Dark, Outer: true }).At;

    private CloneElement? TookFirst(PartyRole role)
        => Around(DarkAt[0], ActionId.MightyMagic).Any(h => h.Hits.Contains(role)) ? CloneElement.Dark : Around(SlamAt[0], ActionId.TopTierSlam).Any(h => h.Hits.Contains(role)) ? CloneElement.Fire : null;
    private bool TakesFireNext(PartyRole role) => TookFirst(role) == CloneElement.Dark;
    // The clone each takes the second time, whether they went there or not.
    private Clone Next(PartyRole role) => ClonesOf(1).Single(c => c.Element == (TakesFireNext(role) ? CloneElement.Fire : CloneElement.Dark) && c.Outer != IsInner(role));
    private static string Word(CloneElement element) => element switch { CloneElement.Fire => "fire", CloneElement.Dark => "dark", _ => "cones" };
    private static string CloneWord(CloneElement element) => element == CloneElement.Fire ? "fire clone" : "dark clone";
    private string NextWord(PartyRole role) => CloneWord(Next(role).Element);
    private static string Edgeward(Clone clone) => clone.Outer ? "outer" : "inner";

    private Vector2 CornerOf(PartyRole role) => Flat(M12sCloneSets.FirstPlace(Plan, role));

    private const float NearTheirCorner = 1.8f;

    // The strat's own, without the bots' scatter. For the first cones it lets everybody stay where they are, so its spot only counts close to the corner.
    private Vector2 PlaceOf(PartyRole role, int set, float time)
    {
        var spot = SpotOf(role, time);
        if (set == 1) return M12sCloneSets.SecondPlaces(Plan, Rolls, role, TakesFireNext(role)).Select(Flat).MinBy(place => Vector2.Distance(place, spot));
        var corner = OutOfTheCones(CornerOf(role));
        return Vector2.Distance(spot, corner) < NearTheirCorner ? spot : corner;
    }

    private static readonly float ConeSlope = MathF.Tan(MathF.PI / 12f);

    private Vector2 OutOfTheCones(Vector2 at)
    {
        var (aside, along) = ConesGoAcross ? (at.Y, at.X) : (at.X, at.Y);
        aside = MathF.Sign(aside) * MathF.Max(MathF.Abs(aside), ConeSlope * (14f + MathF.Abs(along)) + 0.4f);
        return ConesGoAcross ? new(along, aside) : new(aside, along);
    }

    private float OffPlace(PartyRole role, int set, float time) => Vector2.Distance(At(role, time), PlaceOf(role, set, time));
    private bool HadLeft(PartyRole role, int set, float time) => OffPlace(role, set, time) is > OnSpot and var off && Enumerable.Range(1, 10).Any(i => Vector2.Distance(At(role, time - 0.2f * i), PlaceOf(role, set, time)) <= MathF.Min(1.5f, off - 0.5f));
    private bool WasComing(PartyRole role, int set, float time) => OffPlace(role, set, time) is > OnSpot and var off && Vector2.Distance(At(role, time - 0.4f), PlaceOf(role, set, time)) - off > 0.8f;
    private IReadOnlyList<PartyRole> WhoseFault(int set, float time, Func<Func<PartyRole, Vector2>, bool> fails) => WhoseFault(r => At(r, time), r => PlaceOf(r, set, time), Living(time), fails);

    private PartyRole? InTheirCorner(PartyRole role) => Everyone.Where(r => r != role && Pull.Seats[(int)r] is not null && Vector2.Dot(CornerOf(r), CornerOf(role)) > 40f).Cast<PartyRole?>().FirstOrDefault();
    // The other one for the same clone the second time.
    private PartyRole? WithThem(PartyRole role) => Everyone.Where(r => r != role && Alive(r, SlamAt[1]) && Next(r) == Next(role)).Cast<PartyRole?>().FirstOrDefault();

    // -- What it was --

    protected override void Describe()
    {
        Fact("Your corner for the first clones", r => $"{TrueDir(CornerOf(r))}{(InTheirCorner(r) is { } with ? $", with {You(with)}" : "")}");
        if (Pull.End > DarkAt[0]) Fact("What hit you the first time", r => TookFirst(r) is { } element ? Word(element) : "nothing");
        if (Pull.End > DarkAt[0]) Fact("So the second time", r => $"{Word(Next(r).Element)}, from the {Edgeward(Next(r))} clone in the {TrueDir(Next(r).At)}");
        Fact("The cones go", ConesGo);
        for (var i = 0; i < 2; i++)
        {
            var set = i;
            Step($"Fire {set + 1}", SlamAt[set], set == 0 ? "The fire clone slams whoever is closest to it. It takes two." : "Both fire clones slam whoever is closest. Each takes two.", r => Around(SlamAt[set], ActionId.TopTierSlam).FirstOrDefault(h => h.Hits.Contains(r)) is not { } hit ? $"It didn't hit {You(r)}."
                : hit.Hits.Where(h => h != r).ToList() is { Count: > 0 } with ? $"{You(r)} took it with {You(with)}." : $"{You(r)} took it alone.");
            Step($"Cones {set + 1}", ConesAt[set], $"The cones went {ConesGo}.", r => Around(ConesAt[set], ActionId.WingedScourge).Any(h => h.Hits.Contains(r)) ? $"One hit {You(r)}." : $"None hit {You(r)}.");
            Step($"Dark {set + 1}", DarkAt[set], "Each dark clone puts a circle on the two players closest to it.", r => Around(DarkAt[set], ActionId.MightyMagic).Count(h => h.Hits.Contains(r)) switch
            {
                0 => $"No circle hit {You(r)}.",
                1 => $"One circle hit {You(r)}.",
                _ => $"Two circles hit {You(r)}.",
            });
            if (set == 0) Step("Snaking Kick", KickAt, "He kicked the half in front of him.", r => Around(KickAt, ActionId.SnakingKick).Any(h => h.Hits.Contains(r)) ? $"It hit {You(r)}." : $"{You(r)} {Was(r)} behind him.");
        }
        DescribeDoubleSobat(SobatAt);

        DrawHimByHisSwings(0f, 13.1f);
        Draw(new MapMark(MarkKind.Diamond, 13.1f, Pull.End, Vector2.Zero, White) { Label = "Lindwurm II" });
        for (var set = 0; set < 2; set++)
            foreach (var mark in Marked(set)) Draw(mark);
        // Once they're out from behind him, where the tags would cover each other.
        foreach (var role in Everyone)
            if (TookFirst(role) is { } took) Tag(LandedAt, DarkAt[1] + 1f, role, took == CloneElement.Dark ? Dark : Fire, took == CloneElement.Dark ? "had dark" : "had fire");
    }

    private IEnumerable<MapMark> Marked(int set)
    {
        foreach (var clone in ClonesOf(set))
        {
            var from = set == 1 && clone.Element == CloneElement.Wings ? WingsLandedAt : ComesAt[set];
            yield return new MapMark(MarkKind.Circle, from, GoesAt[set], clone.At, clone.Element switch { CloneElement.Fire => Fire, CloneElement.Dark => Dark, _ => Grey }) { Size = 1.3f, Filled = true, Label = Word(clone.Element) };
            if (clone.Element == CloneElement.Wings)
                foreach (var facing in ConesGoAcross ? new[] { MathF.PI / 2f, -MathF.PI / 2f } : [0f, MathF.PI])
                    yield return new MapMark(MarkKind.Cone, ConesAt[set] - 1.4f, ConesAt[set], clone.At, Orange) { Size = 40f, Angle = facing, Width = MathF.PI / 12f };
        }
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.TopTierSlam => Fire,
        ActionId.MightyMagic => Dark,
        ActionId.WingedScourge or ActionId.SnakingKick => Orange,
        _ => KickColor(hit),
    };

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(ActionId.SnakingKick))
            return Stood(f, by => Paced(by, f.HitTime, $"{You(by)} walked back in front of him before Snaking Kick.", $"{You(by)} {Was(by)} too slow to get behind him for Snaking Kick.", $"{You(by)} {Was(by)} in front of him for Snaking Kick.", $"{You(by)} {Was(by)} in front of him for Snaking Kick."),
                KickMove, "It hits the whole half in front of him.");
        var set = SetAt(f.HitTime);
        if (f.Hits.Count == 0) return f.Is(ActionId.TopTierSlam, ActionId.MightyMagic) ? WasMissing(f, set) : null;
        if (f.Is(ActionId.WingedScourge)) return InACone(f, set);
        return f.Is(ActionId.MightyMagic) ? BadDark(f, set) : f.Is(ActionId.TopTierSlam) ? BadSlam(f, set) : null;
    }

    private readonly List<(int Set, float Time, IReadOnlyList<PartyRole> By, IReadOnlyList<PartyRole> Died)> blamed = [];

    // One wrong place is one mistake, whatever else it leads to in the same set.
    private Finding BlameOnce(Failure f, int set, float decided, IReadOnlyList<PartyRole> by, string what, string how, IEnumerable<Fix> fixes)
    {
        if (blamed.FirstOrDefault(b => b.Set == set && b.Time < f.HitTime && by.All(b.By.Contains)) is { Died: { Count: > 0 } died })
            return Follows(died, f.Hits.Count == 0 ? "" : $"Then {(f.Is(ActionId.MightyMagic) ? "a dark circle" : f.Is(ActionId.TopTierSlam) ? "a slam" : "a cone")} killed {You(f.Victims)}.");
        blamed.Add((set, f.HitTime, by, f.Victims));
        return Blame(decided, by, what, how, fixes);
    }

    // Nothing hit them: the others got what was theirs.
    private Finding WasMissing(Failure f, int set)
    {
        var (by, isSlam) = (f.Victims, f.Is(ActionId.TopTierSlam));
        var time = (isSlam ? SlamAt : DarkAt)[set];
        if (isSlam)
        {
            var alone = Around(time, ActionId.TopTierSlam).Where(h => h.Hits.Count == 1).SelectMany(h => h.Hits).ToList();
            var left = alone.Except(by).ToList();
            return BlameOnce(f, set, time, by, What(by, set, time, CloneElement.Fire), $"A fire clone slams whoever is closest to it, and that takes two people.{(left.Count > 0 ? $" Without {You(by)}, {You(left)} {Was(left)} alone in it." : alone.Count > 0 ? $" {You(alone)} {Was(alone)} alone in it." : "")}",
                by.Select(r => set == 0 ? CornerMove(r, time) : PlaceMove(r, time)));
        }
        if (set == 0) return WrongNumber(f, by, "");
        var instead = Around(time, ActionId.MightyMagic).SelectMany(h => h.Hits).Distinct().Where(r => TakesFireNext(r) || IsInner(r) != IsInner(by[0])).Except(by).ToList();
        return BlameOnce(f, set, time, by, What(by, set, time, CloneElement.Dark), $"Each dark clone puts a circle on the two players closest to it.{(instead.Count > 0 ? $" Without {You(by)}, one went to {You(instead)}." : $" Without {You(by)}, one went to someone it wasn't for.")}", by.Select(r => PlaceMove(r, time)));
    }

    private Finding? InACone(Failure f, int set)
    {
        var time = f.HitTime;
        var by = f.Victims.Where(v => !f.Hit.Covers(PlaceOf(v, set, time))).ToList();
        if (by.Count == 0) return null;
        if (set == 1 && by.Count == 1 && SlipOf(by[0], set, time) is Slip.SameAgain or Slip.OtherElement or Slip.SomebodysPlace)
            return BlameOnce(f, set, time, by, What(by, set, time, CloneElement.Wings), $"On the way back {They(by)} ran into one of the second cones.", [PlaceMove(by[0], time)]);
        return BlameOnce(f, set, time, by, by.All(r => HadLeft(r, set, time)) ? $"{You(by)} left {Their(by)} {(set == 0 ? "corner" : by.Count > 1 ? "places" : "place")} and ran into one of the {Which[set]} cones."
            : by.All(r => WasComing(r, set, time)) ? $"{You(by)} {Was(by)} still on {Their(by)} way, and one of the {Which[set]} cones was in it." : $"{You(by)} stood in one of the {Which[set]} cones.",
            $"The cone clones send them {ConesGo}, {(set == 0 ? "through the middle" : "and the places for fire and dark are clear of them")}.",
            by.Select(r => set == 1 ? PlaceMove(r, time) : OffPlace(r, 0, time) < Clipped && !HadLeft(r, 0, time) ? StepOutMove(r) : CornerMove(r, time)));
    }

    private IReadOnlyList<PartyRole> Closest(Clone clone, Func<PartyRole, Vector2> p, float time, int count)
        => Living(time).OrderBy(r => Vector2.Distance(p(r), clone.At)).Take(count).ToList();

    private bool WasWeak(PartyRole role, ushort statusId, float time) => Has(role, statusId, time - 0.1f);

    private bool DiesToDark(PartyRole who, int set, float time, Func<PartyRole, Vector2> p)
    {
        var on = ClonesOf(set).Where(c => c.Element == CloneElement.Dark).SelectMany(c => Closest(c, p, time, 2)).Count(r => Vector2.Distance(p(r), p(who)) <= Reach + Edge);
        return on > 1 || on == 1 && WasWeak(who, StatusId.DarkResistanceDown, time);
    }

    private bool DiesToFire(PartyRole who, int set, float time, Func<PartyRole, Vector2> p)
    {
        var slams = ClonesOf(set).Where(c => c.Element == CloneElement.Fire).SelectMany(c => Closest(c, p, time, 1))
            .Select(r => Living(time).Where(o => Vector2.Distance(p(o), p(r)) <= Reach + Edge).ToList()).Where(hit => hit.Contains(who)).ToList();
        return slams.Count > 1 || slams.Count == 1 && (WasWeak(who, StatusId.FireResistanceDown, time) || slams[0].Count < 2 && !who.IsTank());
    }

    private Finding? BadDark(Failure f, int set)
    {
        var by = WhoseFault(set, f.HitTime, p => f.Victims.Any(v => DiesToDark(v, set, f.HitTime, p)));
        if (by.Count == 0) return DeadBy(f.HitTime) is { Count: > 0 } dead ? Follows(dead, $"That left too few for the dark clone{(set == 0 ? "" : "s")}, and a circle went to {You(f.Victims)}.") : set == 1 ? WrongFromTheStart(f) : null;
        var weak = f.Victims.Where(v => WasWeak(v, StatusId.DarkResistanceDown, f.HitTime)).ToList();
        var others = f.Victims.Except(by).ToList();
        var how = weak.Count == f.Victims.Count ? $"{(others.Count == 0 ? $"{You(by)} {Was(by)} still weak to it from the first circles" : $"A circle hit {You(others)}, still weak to dark from the first ones")}, and then one more kills."
            : $"Each dark clone puts a circle on the two players closest to it, {Yalms(Reach)} around each. {You(f.Victims)} {Was(f.Victims)} in two of them, and the second one kills.";
        return BlameOnce(f, set, f.HitTime, by, What(by, set, f.HitTime, CloneElement.Dark), how, by.Select(r => set == 0 ? CornerMove(r, f.HitTime) : PlaceMove(r, f.HitTime)));
    }

    private Finding? BadSlam(Failure f, int set)
    {
        var by = WhoseFault(set, f.HitTime, p => f.Victims.Any(v => DiesToFire(v, set, f.HitTime, p)));
        if (by.Count == 0) return DeadBy(f.HitTime) is { Count: > 0 } dead ? Follows(dead, $"That left {You(f.Victims)} without a second one for the slam.") : set == 1 ? WrongFromTheStart(f) : null;
        var how = f.Victims.All(v => WasWeak(v, StatusId.FireResistanceDown, f.HitTime))
            ? $"A fire clone slams whoever is closest to it. This one hit {You(f.Victims)}, still weak to fire from the first one, and then a second one kills."
            : f.Hit.Hits.Count < 2 ? $"A fire clone slams whoever is closest to it, and that takes two people. {You(f.Victims)} {Was(f.Victims)} alone in it." : $"{You(f.Victims)} {Was(f.Victims)} in both slams at once.";
        return BlameOnce(f, set, f.HitTime, by, What(by, set, f.HitTime, CloneElement.Fire), how, by.Select(r => set == 0 ? CornerMove(r, f.HitTime) : PlaceMove(r, f.HitTime)));
    }

    private IReadOnlyList<PartyRole> GotDark(bool inner, Func<PartyRole, Vector2> p)
        => Living(DarkAt[0]).Where(r => IsInner(r) == inner && ClonesOf(0).Where(c => c.Element == CloneElement.Dark).SelectMany(c => Closest(c, p, DarkAt[0], 2)).Any(o => Vector2.Distance(p(o), p(r)) <= Reach + Edge)).ToList();

    // Two of the four at the edge and two of the four in the middle have to come out of the first clones with dark, or the second ones can't work out.
    private Finding? WrongFromTheStart(Failure f)
    {
        var by = WhoseFault(0, DarkAt[0], p => GotDark(true, p).Count != 2 || GotDark(false, p).Count != 2);
        if (by.Count == 0) return null;
        var theirs = f.Is(ActionId.MightyMagic) ? $"{Was(f.Victims)} hit by a circle that wasn't for {Them(f.Victims)}" : f.Hit.Hits.Count < 2 ? $"{Was(f.Victims)} alone in a slam that takes two" : $"{Was(f.Victims)} hit by a slam that wasn't for {Them(f.Victims)}";
        return WrongNumber(f, by, $", and {You(f.Victims)} {theirs}");
    }

    private Finding WrongNumber(Failure f, IReadOnlyList<PartyRole> by, string then)
    {
        var inner = new[] { IsInner(by[0]), !IsInner(by[0]) }.FirstOrDefault(i => GotDark(i, r => At(r, DarkAt[0])).Count != 2, IsInner(by[0]));
        var got = GotDark(inner, r => At(r, DarkAt[0])).Count;
        return BlameOnce(f, 0, DarkAt[0], by, What(by, 0, DarkAt[0], CloneElement.Dark), $"So dark hit {(got == 0 ? "none" : got == 1 ? "only one" : Count(got))} of the {(inner ? "tanks and melees" : "healers and ranged")}, and it has to be two. Otherwise the second clones don't work out{then}.", by.Select(r => CornerMove(r, DarkAt[0])));
    }

    private enum Slip { SameAgain, OtherElement, SomebodysPlace, OtherCorner, Left, Late, TooClose, Away }

    // The corner they stood in, theirs or not.
    private string? CornerThey(PartyRole role, float time)
        => At(role, time) is var at && at.Length() > 5f && MathF.Min(MathF.Abs(at.X), MathF.Abs(at.Y)) > 0.45f * at.Length() ? TrueDir(new Vector2(MathF.Sign(at.X), MathF.Sign(at.Y))) : null;

    // Where they last stood still, for whoever noticed too late and is on the way.
    private Vector2 LastStood(PartyRole role, float time)
        => Enumerable.Range(0, 12).Select(i => time - 0.2f * i).Where(t => Vector2.Distance(At(role, t), At(role, t - 0.4f)) < 0.3f).Select(t => (Vector2?)At(role, t)).FirstOrDefault() ?? At(role, time);

    // Whose place they stood in, where that isn't their own.
    private PartyRole? InThePlaceOf(PartyRole role, float time)
    {
        var stood = LastStood(role, time);
        var near = Living(time).Where(o => o != role).OrderBy(o => Vector2.Distance(stood, SpotOf(o, time))).Cast<PartyRole?>().FirstOrDefault();
        return near is { } other && Vector2.Distance(stood, SpotOf(other, time)) is var away && away < 3f && away + 0.5f < Vector2.Distance(stood, SpotOf(role, time)) ? other : null;
    }

    private Slip SlipOf(PartyRole role, int set, float time)
    {
        if (set == 0 && CornerThey(role, time) is { } corner && corner != TrueDir(CornerOf(role))) return Slip.OtherCorner;
        if (HadLeft(role, set, time)) return Slip.Left;
        if (set == 1 && InThePlaceOf(role, time) is { } other)
            return TakesFireNext(other) == TakesFireNext(role) ? Slip.SomebodysPlace : TookFirst(role) is { } took && took == (TakesFireNext(other) ? CloneElement.Fire : CloneElement.Dark) ? Slip.SameAgain : Slip.OtherElement;
        if (WasComing(role, set, time)) return Slip.Late;
        return OffPlace(role, set, time) < 4f ? Slip.TooClose : Slip.Away;
    }

    private string What(IReadOnlyList<PartyRole> by, int set, float time, CloneElement element)
    {
        var place = set == 0 ? $"in {Their(by)} corner" : by.All(TakesFireNext) ? $"at {Their(by)} fire clone" : by.All(r => !TakesFireNext(r)) ? $"at {Their(by)} dark clone" : $"at {Their(by)} clones";
        var hits = element == CloneElement.Dark ? $"the {Which[set]} dark circles" : $"the {Which[set]} slam{(set == 0 ? "" : "s")}";
        var kinds = by.Select(r => SlipOf(r, set, time)).Distinct().ToList();
        if (kinds.Count > 1) return $"{You(by)} {Verb(by, "weren't", "wasn't")} {place} for {hits}.";
        switch (kinds[0])
        {
            case Slip.SameAgain: return TookFirst(by[0]) == CloneElement.Dark ? $"{You(by)} went to a dark clone, and dark had already hit {Them(by)} the first time." : $"{You(by)} went to a fire clone, and fire had already hit {Them(by)} the first time.";
            case Slip.OtherElement: return TookFirst(by[0]) is null ? $"{You(by)} went to a fire clone, and with nothing from the first time {They(by)} had to take dark." : $"{You(by)} went to a {(TakesFireNext(by[0]) ? "dark" : "fire")} clone, and {Their(by)} own was a {(TakesFireNext(by[0]) ? "fire" : "dark")} one.";
            case Slip.SomebodysPlace when by.Count == 1 && InThePlaceOf(by[0], time) is { } other: return $"{You(by)} stood where {You(other)} had to be{(WasComing(by[0], set, time) ? $", and only went to {Their(by)} own place when it was too late" : "")}.";
            case Slip.OtherCorner when by.Count == 1: return $"{You(by)} {Was(by)} in the {CornerThey(by[0], time)} corner for {hits}, and {Their(by)} own was {TrueDir(CornerOf(by[0]))}.";
            case Slip.Left: return $"{You(by)} left before {hits} had hit.";
            case Slip.Late: return $"{You(by)} {Was(by)} still on {Their(by)} way when {hits} hit.";
            case Slip.TooClose when by.Count == 1: return ALittleOff(by[0], set, time, element) ?? $"{You(by)} {Verb(by, "weren't", "wasn't")} quite {place} for {hits}.";
            default: return $"{You(by)} {Verb(by, "weren't", "wasn't")} {place} for {hits}.";
        }
    }

    // Close to their place, and still too close to a clone or too far from it.
    private string? ALittleOff(PartyRole role, int set, float time, CloneElement element)
    {
        foreach (var clone in ClonesOf(set).Where(c => c.Element == element))
        {
            var count = element == CloneElement.Dark ? 2 : 1;
            var (were, meant) = (Closest(clone, r => At(r, time), time, count), Closest(clone, r => PlaceOf(r, set, time), time, count));
            var name = CloneWord(element);
            if (were.Contains(role) && !meant.Contains(role) && meant.Except(were).ToList() is { Count: > 0 } instead) return $"{You(role)} {Was(role)} closer to the {name} than {You(instead)}.";
            if (!were.Contains(role) && meant.Contains(role) && were.Except(meant).ToList() is { Count: > 0 } extra) return $"{You(role)} {Was(role)} farther from the {name} than {You(extra)}.";
        }
        var near = Living(time).Where(r => r != role && Apart(role, r, time) <= Reach + Edge && Vector2.Distance(PlaceOf(role, set, time), PlaceOf(r, set, time)) > Reach + Edge).ToList();
        return near.Count > 0 ? $"{You(role)} {Was(role)} too close to {You(near)} for the {Which[set]} {(element == CloneElement.Dark ? "dark circles" : set == 0 ? "slam" : "slams")}." : null;
    }

    // -- What to do instead --

    private string PairsRule => Plan switch
    {
        Replication1Plan.Static or Replication1Plan.Zenith => "The tanks, the healers, the melees and the ranged each have one",
        Replication1Plan.Fixed => "Each tank shares one with a melee, and each healer one with a ranged",
        _ => "Each has a tank with a melee, or a healer with a ranged",
    };

    private string FirstRule => $"The four clones come out north, east, south and west. Two of them, across from each other, send cones through the middle. Another one is fire and slams whoever is closest to it, and that takes two people. The one across from it is dark and puts a circle on each of the two players closest to it. You can't tell in time which is which, so there are always two people in every corner. {PairsRule}. The cones at most touch the edge of a corner, the slam always finds two people, and the two circles go to two different corners.";

    private Fix CornerMove(PartyRole role, float time)
    {
        var slip = SlipOf(role, 0, time);
        NoteKind(role, slip);
        var (corner, with) = (TrueDir(CornerOf(role)), InTheirCorner(role));
        var first = slip switch
        {
            Slip.Left => $"The {corner} corner was right, {InTheCorner(role)}. Stay in it, whatever the clones do.",
            Slip.TooClose => $"The {corner} corner was right, but your place in it is {InTheCorner(role)}.{SidesOfIt(role)} Stay there, whatever the clones do.",
            _ => $"When he casts Replication, go to the {corner} corner{(with is { } other ? $" together with {You(other)}" : "")}, {InTheCorner(role)}.{SidesOfIt(role)} Stay there, whatever the clones do.",
        };
        return Do(role, DarkAt[0], $"{first} Don't lean toward any of them. First comes the slam, then the cones, and last the dark circles.", FirstRule)
            with { Where = PlaceOf(role, 0, DarkAt[0]), Pictures = [Places("The first clones", role, 0, DarkAt[0])] };
    }

    private string InTheCorner(PartyRole role)
    {
        var (ground, corner) = (Ground(PlaceOf(role, 0, DarkAt[0])), $"{TrueDir(CornerOf(role))} of him, ");
        return ground.StartsWith(corner) ? ground[corner.Length..] : ground;
    }

    // Where the two of a corner stand next to each other instead of on top of each other.
    private string SidesOfIt(PartyRole role)
    {
        string? Side(Vector2 at) => MathF.Abs(at.X) - MathF.Abs(at.Y) is var more && MathF.Abs(more) < 1.2f ? null : TrueDir(more > 0f ? new Vector2(at.X, 0f) : new Vector2(0f, at.Y));
        return Side(CornerOf(role)) is { } mine && InTheirCorner(role) is { } with && Side(CornerOf(with)) is { } theirs && theirs != mine ? $" You're on the {mine} side of it and {You(with)} on the {theirs} side." : "";
    }

    private const float Clipped = 2.5f;

    private Fix StepOutMove(PartyRole role)
        => Do(role, ConesAt[0], $"Your corner was right, but the cones can touch the edge of it. They light up on the floor just before they hit. When one does under you, take a step out of it, {Ground(PlaceOf(role, 0, ConesAt[0]))}. Don't go past {(InTheirCorner(role) is { } with ? You(with) : "your partner")}, or both dark circles can end up in your corner.", FirstRule)
            with { Where = PlaceOf(role, 0, ConesAt[0]), Pictures = [Places("The first clones", role, 0, ConesAt[0])] };

    private const string KickRule = "Snaking Kick hits the half of the stage in front of him. He turns to a random player for it, never to the tank who has him. Once the cast bar is up he doesn't turn any more, so behind him is safe.";

    private Fix KickMove(PartyRole role)
        => Do(role, KickAt, $"When the dark circles have hit, look which way he faces. The cast bar for Snaking Kick is already up by then. Go right behind him. That was {Ground(SpotOf(role, KickAt))}. Stay there until he has kicked.", KickRule);

    private string HadBefore(PartyRole role) => TookFirst(role) switch
    {
        CloneElement.Dark => "Dark had hit you the first time, so this time you take fire",
        CloneElement.Fire => "Fire had hit you the first time, so this time you take dark",
        _ => "Nothing had hit you the first time. That counts as fire, so this time you take dark",
    };

    private const string FindThem = "After Snaking Kick each clone splits in two, and the copies jump to the corners. Fire and dark jump first. They all land on one line through the middle, and they take turns on it: outer dark, inner fire, inner dark, outer fire. To follow them, look for the fire clone first. It's the only one that has left its cardinal, because it jumped on someone. The dark one is across from it. Watch where its two copies go: the one that lands near the edge is the outer dark one.";

    private const string NewNorth = "The outer dark clone counts as north, and that's all you need to find. Look at it from the middle.";

    private string WhereRule(PartyRole role)
    {
        var (inner, fire, side) = (IsInner(role), TakesFireNext(role), role.IsFirstOfItsPair() ? "left" : "right");
        var mine = inner ? "Tanks and melees take the two inner clones, healers and ranged the two outer ones." : "Healers and ranged take the two outer clones, tanks and melees the two inner ones.";
        return $"{mine} " + Plan switch
        {
            Replication1Plan.Zenith => $"The cones go the same way as the first time, and that decides where you stand at your clone. {(inner
                ? "You're on the line through him that the cones go along, where none of them come. For fire, both stand at the edge of his target ring, on the fire clone's side. For dark, one stands under him and the other at the edge of the ring on the dark clone's side."
                : "When they go east and west, stand north or south of your clone. When they go north and south, stand east or west of it. It's always the side away from the middle.")}",
            _ when inner && fire => "For fire, both stand under him, a small step from the middle toward the inner fire clone. Past the middle you'd be closer to the dark one.",
            Replication1Plan.TrueNorth => fire ? "Each corner has a cardinal on both sides. The fire pair takes the first one you find going clockwise from north."
                : "Each corner has a cardinal on both sides. Tanks and healers take the first one they find going clockwise from north, melees and ranged the first one going counterclockwise from west.",
            Replication1Plan.CloneRelative => fire ? "Look at your clone from the middle. The fire pair goes to the cardinal on its left." : "Look at your clone from the middle. Tanks and healers go to the cardinal on its left, melees and ranged to the one on its right.",
            Replication1Plan.Static => $"{NewNorth} {(fire ? "The fire pair at the edge takes the left cardinal behind you, all the way out."
                : $"The first of each role, so {You(PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps)}, is always on the left and the second on the right. {(inner ? $"For the inner dark one, that's the {side} one of the two cardinals behind you, close to him" : $"For the outer dark one, that's the cardinal {side} of it")}.")}",
            _ => $"{NewNorth} {(fire ? "The fire pair at the edge takes the right cardinal behind you, all the way out." : inner ? "The inner dark one belongs to the two cardinals behind you, close to him. The tank takes the right one and the melee the left one." : "The healer takes the cardinal left of it, and the ranged the one right of it.")}",
        };
    }

    private Fix PlaceMove(PartyRole role, float time)
    {
        var (clone, slip) = (Next(role), SlipOf(role, 1, time));
        NoteKind(role, slip);
        var place = $"{Ground(PlaceOf(role, 1, time))}. It's for the {Edgeward(clone)} {NextWord(role)}, in the {TrueDir(clone.At)}";
        var with = WithThem(role) is { } other ? TakesFireNext(role) ? $" {You(other)} stands there with you, and you share the slam." : $" {You(other)} takes its other circle, {Ground(PlaceOf(other, 1, time))}, so stay away from there." : "";
        var go = Plan == Replication1Plan.Zenith ? $"As soon as fire and dark have landed in their corners, go there. The cones go {ConesGo} again, so your place was {place}." : $"As soon as fire and dark have landed in their corners, go to your place: {place}.";
        var first = slip switch
        {
            Slip.SameAgain or Slip.OtherElement => $"{HadBefore(role)}. {go}",
            Slip.SomebodysPlace => $"You had the right kind of clone, {Word(clone.Element)}, and only the wrong place. {go}",
            Slip.Left => $"You had the right place, {Ground(PlaceOf(role, 1, time))}. Stay there until the dark circles have hit. They come last, after the slams and the cones.",
            Slip.Late => $"You were on your way to the right place and got there too late. Set off as soon as fire and dark have landed in their corners, before the cone clones jump too. Your place was {place}.",
            Slip.TooClose => $"You were at the right clone, only a few steps off. Your place was {place}.",
            _ => $"{HadBefore(role)}. {go}",
        };
        return Do(role, time, $"{first}{with}{(slip == Slip.Left ? "" : " Stay until the dark circles have hit. They come last.")}", $"{FindThem} {WhereRule(role)}") with { Where = PlaceOf(role, 1, time), Pictures = [Places("The second clones", role, 1, time)] };
    }

    private Picture Places(string title, PartyRole role, int set, float time)
        => WholeFloor(title, "You were at the X.", PlaceOf(role, set, time), Marked(set), [BigX(At(role, time))]);

    // -- The floor of the second phase --

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        marks = placed.Select(w => (new Vector2(w.X, w.Z), $"waymark {MarkName(w.Slot)}")).ToList();
        return base.Build(scenario, strat, placed);
    }

    // By the nearest waymark, or else by his ring and the edge.
    protected override string Ground(Vector2 at)
    {
        var out_ = at.Length();
        if (out_ < 1.5f) return "in the middle, under him";
        if (out_ < 3f) return $"under him, a step {TrueDir(at)} of the middle";
        var near = marks.OrderBy(m => Vector2.Distance(m.At, at)).FirstOrDefault();
        if (near.Name is not null && Vector2.Distance(near.At, at) is < 4.2f and var away)
        {
            if (away < 1.2f) return $"on {near.Name}";
            var inward = Vector2.Dot(Vector2.Normalize(at - near.At), Vector2.Normalize(-near.At));
            return $"{(away < 2.4f ? "just" : "a few steps")} {(inward > 0.9f ? "inside" : inward < -0.9f ? "outside" : $"{TrueDir(at - near.At)} of")} {near.Name}";
        }
        var way = Way(at);
        var exact = Octants.Contains(way);
        return out_ > 16.5f ? $"at the edge{(exact ? $" in the {way}" : $", {way}")}"
            : $"{(exact ? $"{way} of him" : way)}, {(out_ < 4.4f ? "inside his target ring" : out_ < 5.8f ? "on the edge of his target ring" : out_ < 8f ? "right outside his target ring" : out_ < 10.5f ? "a few steps outside his target ring" : "about halfway between his target ring and the edge")}";
    }

    // Farther than this from the eight directions reads as next to one, and past the other as between two.
    private const float NearlyOn = 13f * MathF.PI / 180f, HalfWay = 19f * MathF.PI / 180f;

    private static string Way(Vector2 to)
    {
        var bearing = MathF.Atan2(to.X, -to.Y);
        var nearest = (int)MathF.Round(bearing / (MathF.Tau / 8f) + 16f) % 8;
        var off = MathF.IEEERemainder(bearing - nearest * MathF.Tau / 8f, MathF.Tau);
        if (MathF.Abs(off) <= NearlyOn) return Octants[nearest];
        var next = Octants[(nearest + (off < 0f ? 7 : 1)) % 8];
        // Of an intercardinal, toward the cardinal; of a cardinal, toward the half the intercardinal is in.
        return MathF.Abs(off) > HalfWay ? $"between {Octants[nearest]} and {next}" : $"a bit {(nearest % 2 == 1 ? next : next.Replace(Octants[nearest], ""))} of {Octants[nearest]}";
    }
}

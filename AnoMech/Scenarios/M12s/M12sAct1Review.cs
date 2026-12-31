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

public sealed class M12sAct1Review(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float PuddleLasts = 3f, ReachHits = 77.35f, LumpsShow = M12sAct1.VesselsShow, LumpsBurst = 86.6f;
    private const float PuddleReach = 5f, CircleReach = 6f, LumpReach = 12f, OnePlace = 0.7f, NearAPlace = 4f;
    private const int FirstNeeds = 4, LastNeeds = 5;
    private static readonly uint[] Circles = [ActionId.DramaticLysisSpread, ActionId.FourthWallFusionStack];

    private readonly M12sAct1Places places = new(played.Rolls, played.Region);

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Lindwurm,
        Name("Phagocyte Spotlight", "A puddle under everyone, four times in a row. Each goes off a moment after the next one has dropped."),
        Name("Ravenous Reach", "A wide cone from his head over one whole side of the arena."),
        Name("head", "The snake head that comes down over the west or the east side and breathes at the other one."),
        Name("Bursting Grotesquerie", "The debuff of the four who spread. When it runs out, it bursts 6 yalms around you."),
        Name("Shared Grotesquerie", "The stack debuff. When it runs out, it needs four people within 6 yalms."),
        Name("Directed Grotesquerie", "Everyone's cone. When it runs out, it shoots out of you the way your growth points."),
        Name("growth", "The red growth on your body. It points the way your cone will go, and it turns with you.", "growths"),
        Name("lump", "A swelling in the floor. All five burst together, 12 yalms around each.", "lumps"),
    ];

    // Two places of this part are at the north edge on the same side.
    protected override string Ground(Vector2 at)
    {
        if (at.Length() < 1.5f) return "in the middle";
        var (ground, side) = (base.Ground(at), at.X < 0f ? "west" : "east");
        return ground != $"at the north edge, on the {side} side" ? ground : MathF.Abs(at.X) > 12f ? $"in the north{side} corner" : $"at the north edge, a few steps {side} of the middle";
    }

    private bool IsJp => Played.Region == M12sRegion.Jp;
    private bool WestIsSafe => places.Safe < 0f;
    private string SafeSide => WestIsSafe ? "west" : "east";
    private string OtherSide => WestIsSafe ? "east" : "west";
    private bool Spreads(PartyRole role) => places.Spreads(role);
    private PartyRole Holder => Rolls.Shared;
    private IReadOnlyList<PartyRole> Stackers => Everyone.Where(r => !Spreads(r)).ToList();
    private int PlaceOf(PartyRole role) => Spreads(role) ? Enumerable.Range(0, 4).MinBy(nth => Vector2.Distance(SpotOf(role, Explodes), Flat(places.Place(true, nth)))) : M12sAct1Places.AsAgreed(role);
    private const float Explodes = M12sAct1.Explodes;
    private float ConeGoes(PartyRole role) => places.ConeFrom(Spreads(role), PlaceOf(role));
    private static string GrowsOn(Facing facing) => facing switch { Facing.Right => "on your right side", Facing.Back => "on your back", Facing.Left => "on your left side", _ => "in front" };
    private static Vector2 Along(float angle) => new(MathF.Sin(angle), MathF.Cos(angle));
    // The bursts leave a north corner free on one side and the middle of the edge on the other.
    private bool NortheastIsFree => Rolls.BurstsLeave == Direction.NE;
    private string FreeCorner => NortheastIsFree ? "northeast" : "northwest";
    private string TakenCorner => NortheastIsFree ? "northwest" : "northeast";
    private string FreeEdge => NortheastIsFree ? "west" : "east";
    private string FreeOn(bool west) => west == NortheastIsFree ? $"the middle of the {FreeEdge} edge" : $"the {FreeCorner} corner";
    private IReadOnlyList<Vector2> Lumps => M12sAct1.BurstsAt(NortheastIsFree).Select(Flat).ToList();
    private IReadOnlyList<PartyRole> Six => Everyone.Where(r => !r.IsTank()).ToList();
    private Act1BusterPlan Plan => State.Plans.Act1Busters;
    private bool GoesInvulnerable(PartyRole tank) => State.Plans.IsInvulnerableForAct1(tank);
    private bool TanksStandApart => Plan == Act1BusterPlan.Apart && !places.CornerIsSafe;

    private PartyRole? LastHolder => Around(M12sAct1.LastHits, ActionId.FourthWallFusionBurst).FirstOrDefault()?.Aimed
        ?? (Alive(Rolls.MarkedHealer, M12sAct1.Marked) ? Rolls.MarkedHealer : Living(M12sAct1.Marked).Where(r => !r.IsTank()).OrderBy(r => r.IsHealer() ? 0 : 1).Cast<PartyRole?>().FirstOrDefault());

    protected override void Describe()
    {
        Fact("Your debuff", r => Spreads(r) ? "Bursting Grotesquerie, so you spread" : r == Holder ? "Shared Grotesquerie, so the stack was on you" : $"none, so you stacked on {You(Holder)}");
        Fact("Your cone", r => Rolls.ConeFacing(r) switch { Facing.Right => "to your right", Facing.Back => "behind you", Facing.Left => "to your left", _ => "in front of you" });
        Fact("The head", $"{SafeSide}, so that side was safe");
        Fact("Clear of the lumps", $"{FreeOn(true)} and {FreeOn(false)}");
        for (var i = 0; i < M12sAct1.Spotlights.Length; i++)
        {
            var at = M12sAct1.Spotlights[i];
            Step($"Puddle {i + 1}", at, i == 0 ? "The first Phagocyte Spotlight drops under everyone." : $"The {Nth(i)} one drops.", r => $"{Your(r)} own dropped {Ground(At(r, at))}.");
        }
        Step("Ravenous Reach", ReachHits, $"His head breathes from the {SafeSide} over the whole {OtherSide}.", r => Around(ReachHits, ActionId.RavenousReachCone).Any(h => h.Hits.Contains(r)) ? $"It hit {You(r)}." : $"{You(r)} {Was(r)} behind the head.");
        Step("The debuffs", Explodes, $"{You(Everyone.Where(Spreads))} explode, {You(Holder)} {Verb(Holder, "have", "has")} the stack, and everyone's cone goes off.", r =>
        {
            var circles = CirclesOn(r).Where(o => o != r).ToList();
            var cones = ConesOn(r);
            return circles.Count + cones.Count == 0 ? $"Nobody else's hit {You(r)}." : $"{You(r)} {Was(r)} hit by {string.Join(" and ", new[] { Spreads(r) || !circles.Contains(Holder) ? null : "the stack", circles.Where(o => Spreads(r) || o != Holder).ToList() is { Count: > 0 } theirs ? $"the {(theirs.Contains(Holder) ? "stack" : "explosion")} of {You(theirs)}" : null, cones.Count > 0 ? $"the cone of {You(cones)}" : null }.OfType<string>())}.";
        });
        Step("Lumps", LumpsBurst, $"All five burst. {FreeOn(true)[..1].ToUpperInvariant()}{FreeOn(true)[1..]} and {FreeOn(false)} are out of reach.", r => Around(LumpsBurst, ActionId.Burst).Any(h => h.Hits.Contains(r)) ? $"One caught {You(r)}." : $"{You(r)} {Was(r)} clear of them, {Ground(At(r, LumpsBurst))}.");
        Step("Stack and tank busters", M12sAct1.LastHits, "The second stack goes off, and a tank buster on each tank.", r =>
        {
            var (stacked, busters) = (Around(M12sAct1.LastHits, ActionId.FourthWallFusionBurst).Any(h => h.Hits.Contains(r)), Around(M12sAct1.LastHits, ActionId.VisceralBurst).Count(h => h.Hits.Contains(r)));
            return stacked && busters > 0 ? $"{You(r)} {Was(r)} hit by both." : stacked ? $"{You(r)} {Was(r)} in the stack." : busters switch { 0 => $"Neither hit {You(r)}.", 1 => $"One tank buster hit {You(r)}.", _ => $"Both tank busters hit {You(r)}." };
        });

        foreach (var hit in Pull.HitsOf(ActionId.PhagocyteSpotlight)) Circle(hit.Time - PuddleLasts, hit.Time, hit.Centre, PuddleReach, Orange);
        Draw(Head with { From = M12sAct1.HeadShows + 0.5f, Until = ReachHits + 0.8f });
        Draw(Reach with { From = ReachHits - 1f, Until = ReachHits, Filled = false });
        // Everyone stands on top of each other until the last puddle has dropped.
        foreach (var role in Everyone.Where(r => Spreads(r) || r == Holder)) Tag(M12sAct1.Spotlights[^1] + 0.6f, Explodes, role, Spreads(role) ? Yellow : Blue, Spreads(role) ? "spread" : "stack");
        foreach (var lump in Lumps) Circle(LumpsShow, LumpsBurst, lump, LumpReach, Orange);
        if (LastHolder is { } healer) Tag(M12sAct1.Marked, M12sAct1.LastHits, healer, Blue, "stack");
        foreach (var tank in Everyone.Where(r => r.IsTank())) Tag(M12sAct1.Marked, M12sAct1.LastHits, tank, Red, "tank buster");
    }

    private MapMark Head => new(MarkKind.Diamond, 0f, 0f, new Vector2(13f * places.Safe, 0f), White) { Label = "Head" };
    private MapMark Reach => new(MarkKind.Cone, 0f, 0f, new Vector2(10f * places.Safe, 0f), Orange) { Size = 35f, Angle = -places.Safe * MathF.PI / 2f, Width = M12sCurtainCallActions.ReachHalfAngle, Filled = true };
    private static MapMark Cone(Vector2 from, float angle, uint color) => new(MarkKind.Cone, 0f, 0f, from, color) { Size = 9f, Angle = angle, Width = MathF.PI / 12f, Filled = true };

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.DramaticLysisSpread => Yellow,
        ActionId.FourthWallFusionStack or ActionId.FourthWallFusionBurst => Blue,
        ActionId.VisceralBurst => Red,
        ActionId.HemorrhagicProjection => Purple,
        _ => Orange,
    };

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(ActionId.PhagocyteSpotlight)) return InAPuddle(f);
        if (f.Is(ActionId.RavenousReachCone)) return InFrontOfTheHead(f);
        if (f.Is(ActionId.HemorrhagicProjection)) return InACone(f);
        if (f.Is(Circles)) return AtTheExplosions(f);
        if (f.Is(ActionId.Burst)) return InABurst(f);
        if (f.Is(ActionId.FourthWallFusionBurst)) return LastStackShort(f);
        return f.Is(ActionId.VisceralBurst) ? Buster(f) : null;
    }

    // Those the hit itself killed. The others in a failure die for what they did to those.
    private static List<PartyRole> Struck(Failure f) => f.Victims.Where(v => f.Hits.Any(h => h.Killed.Contains(v))).ToList();

    // -- The puddles --

    private static int DropOf(PullHit hit) => Enumerable.Range(0, M12sAct1.Spotlights.Length).MinBy(i => MathF.Abs(M12sAct1.Spotlights[i] + PuddleLasts - hit.Time));
    private IReadOnlyList<Vector2> Baits => Enumerable.Range(0, M12sAct1.Spotlights.Length).Select(i => Flat(places.Bait(i))).ToList();
    private PullHit? PuddleOf(PartyRole role, int drop)
    {
        var at = At(role, M12sAct1.Spotlights[drop]);
        return Pull.HitsOf(ActionId.PhagocyteSpotlight).Where(h => DropOf(h) == drop && Vector2.Distance(h.Centre, at) < OnePlace).MinBy(h => Vector2.Distance(h.Centre, at));
    }

    private Finding? InAPuddle(Failure f)
    {
        var drop = f.Hits.Count > 0 ? DropOf(f.Hit) : Enumerable.Range(0, M12sAct1.Spotlights.Length).MinBy(i => MathF.Abs(M12sAct1.Spotlights[i] + PuddleLasts - f.Time));
        var at = M12sAct1.Spotlights[drop];
        var name = $"the {Nth(drop)} puddle";
        var struck = f.Hits.Count > 0 ? Struck(f) : Pull.HitsOf(ActionId.PhagocyteSpotlight).Where(h => DropOf(h) == drop).SelectMany(h => h.Killed).Distinct().ToList();
        var hits = f.Hits.Count > 0 ? f.Hits : Pull.HitsOf(ActionId.PhagocyteSpotlight).Where(h => DropOf(h) == drop && h.Killed.Count > 0).ToList();
        if (hits.Count == 0) return null;
        var time = hits[^1].Time;
        const string how = "They go off a moment after they've dropped, and whoever is still in one dies.";
        var by = struck.Where(v => Pull.HitsOf(ActionId.PhagocyteSpotlight).Where(h => DropOf(h) == drop && h.Hits.Contains(v)).ToList() is var on && on.TrueForAll(h => !h.Covers(SpotOf(v, time)))).ToList();
        var stray = Living(at).Where(r => struck.Any(v => v != r && PuddleOf(r, drop) is { } theirs && theirs.Hits.Contains(v) && FellWrong(r, v) && Living(at).All(o => PuddleOf(o, drop)?.Hits.Contains(v) != true || FellWrong(o, v)))).OrderByDescending(r => Off(r, at)).Cast<PartyRole?>().FirstOrDefault();
        if (stray is { } who)
            return Blame(at, [who], $"{You(who)} {Verb(who, "weren't", "wasn't")} with the others when {name} dropped, and it came down where they had to go next.", $"It caught {You(struck.Except([who]).ToList())} on the way.", PuddleMove(who, drop, PuddleSlip.Apart));
        if (by.Count > 0)
        {
            bool WasUnder(PartyRole v) => PuddleOf(v, drop) is { } own && own.Hits.Contains(v);
            return Blame(time, by, by.All(WasUnder) ? by.All(v => OnTheWay(v, time)) ? $"{You(by)} {Was(by)} too slow to get out of {name}." : $"{You(by)} didn't get out of {name}." : $"{You(by)} ran into {name}.", how,
                by.Select(v => PuddleMove(v, drop, WasUnder(v) ? Off(v, at) > NearAPlace ? PuddleSlip.Apart : PuddleSlip.StillInIt : PuddleSlip.RanInto)));
        }
        return null;

        // Where the strat has them, theirs wouldn't have reached that one.
        bool FellWrong(PartyRole owner, PartyRole v) => Vector2.Distance(SpotOf(owner, at), At(v, time)) > PuddleReach;
    }

    private enum PuddleSlip { StillInIt, RanInto, Apart }

    private string PuddlesRule => "Four puddles drop under everyone, one after another. When all eight stand together, they land on one spot and leave the rest of the floor free. "
        + (IsJp ? "The way starts in the northwest corner and follows the edge of his target ring around to the front of him." : "The way goes along the north edge from waymark 1 to waymark A, and then back toward the middle.")
        + $" The four places are {string.Join(", then ", Baits.Select(Ground))}.";

    private Fix PuddleMove(PartyRole role, int drop, PuddleSlip slip)
    {
        NoteKind(role, slip);
        var here = Ground(Baits[drop]);
        var goesOn = drop + 1 < Baits.Count ? $"go straight to where the {Nth(drop + 1)} one will drop, {Ground(Baits[drop + 1])}" : $"go straight to your place on the {SafeSide} side, {Ground(SpotOf(role, Explodes))}";
        return Do(role, M12sAct1.Spotlights[drop], slip switch
            {
                PuddleSlip.StillInIt => $"Walk on the moment you see the circle under you, and don't wait for it to go off. The {Nth(drop)} one dropped with everyone {here}. From there {goesOn}.",
                PuddleSlip.RanInto => $"Stay with the others the whole way, because any other way leads through the puddles that are still there. For the {Nth(drop)} one everyone was {here}. When you see the circle under you, {goesOn}.",
                _ => $"Stand with everyone else each time one drops, so that they all land on one spot. For the {Nth(drop)} one that was {here}. {(drop == 0 ? "Be there before the debuffs come out. " : "")}Only when you see the circle under you, {goesOn}.",
            }, PuddlesRule) with { Pictures = [TheWay(role, drop)] };
    }

    private Picture TheWay(PartyRole role, int drop)
    {
        var until = MathF.Min(M12sAct1.Spotlights[drop] + PuddleLasts, Pull.End);
        var next = drop + 1 < Baits.Count ? Baits[drop + 1] : SpotOf(role, Explodes);
        return WholeFloor("The four places", $"In the order of the numbers. The {Nth(drop)} one is orange.", next, [new MapMark(MarkKind.Circle, 0f, 0f, Baits[drop], Orange) { Size = PuddleReach, Filled = true }],
            Enumerable.Range(1, Baits.Count - 1).Select(i => new MapMark(MarkKind.Arrow, 0f, 0f, Baits[i - 1], Green) { To = Baits[i] }), drop + 1 == Baits.Count ? [new MapMark(MarkKind.Arrow, 0f, 0f, Baits[drop], Green) { To = next }] : [],
            Baits.Select((p, i) => new MapMark(MarkKind.Text, 0f, 0f, p + new Vector2(0f, 1.8f), White) { Label = $"{i + 1}" }), [BigX(At(role, until))]);
    }

    // -- Ravenous Reach --

    private Finding? InFrontOfTheHead(Failure f) => Stood(f, by => by.All(v => At(v, f.HitTime).X * places.Safe < -2f && !OnTheWay(v, f.HitTime)) ? $"{You(by)} {Was(by)} on the {OtherSide} side, in front of the head."
        : Paced(by, f.HitTime, $"{You(by)} came out from behind the head before it had breathed.", $"{You(by)} {Was(by)} still on {Their(by)} way behind the head when it breathed.", $"{You(by)} {Was(by)} still inside Ravenous Reach, near the middle.", $"{You(by)} {Verb(by, "weren't", "wasn't")} behind the head when it breathed."), role => PlaceMove(role, PlaceSlip.WrongSide),
        $"Ravenous Reach goes from the head over the whole {OtherSide} side and a bit past the middle.");

    // -- Spread, stack and cones --

    private IReadOnlyList<PullHit> CirclesAtOnce => Around(Explodes, Circles);
    private IReadOnlyList<PartyRole> CirclesOn(PartyRole role) => CirclesAtOnce.Where(h => h.Hits.Contains(role)).Select(h => h.Aimed).OfType<PartyRole>().Distinct().ToList();
    private IReadOnlyList<PartyRole> ConesOn(PartyRole role) => Around(Explodes, ActionId.HemorrhagicProjection).Where(h => h.Hits.Contains(role)).Select(h => h.Aimed).OfType<PartyRole>().Distinct().ToList();
    private const string TwoKill = "Everyone is hit once in that moment, by their own explosion or by the stack. A second hit kills.";

    private bool IsWithin(Func<PartyRole, Vector2> p, PartyRole owner, PartyRole who) => owner == who || Vector2.Distance(p(owner), p(who)) <= CircleReach + Edge;
    private int CirclesOver(PartyRole who, Func<PartyRole, Vector2> p) => CirclesAtOnce.Select(h => h.Aimed).OfType<PartyRole>().Distinct().Count(owner => IsWithin(p, owner, who));

    private Finding? InACone(Failure f)
    {
        var struck = Struck(f);
        // Whose own cone it was that caught someone.
        if (struck.Count == 0) struck = Around(Explodes, ActionId.HemorrhagicProjection).Where(h => h.Aimed is { } o && f.Victims.Contains(o)).SelectMany(h => h.Killed).Distinct().ToList();
        var cones = Around(Explodes, ActionId.HemorrhagicProjection).Where(h => h.Aimed is not null && h.Hits.Any(struck.Contains)).ToList();
        var wrong = cones.Where(h => !WentRight(h)).ToList();
        var astray = struck.Where(v => Off(v, Explodes) > OnePlace && cones.Where(h => h.Hits.Contains(v)).All(h => !h.Covers(SpotOf(v, h.Time)))).ToList();
        if (wrong.Count > 0)
        {
            var by = wrong.Select(h => h.Aimed!.Value).Distinct().ToList();
            var hurt = wrong.SelectMany(h => h.Hits).Distinct().Except(by).ToList();
            var turned = wrong.Where(h => places.IsInPlace(h.Aimed!.Value, Spot3(At(h.Aimed!.Value, h.Time)))).Select(h => h.Aimed!.Value).Distinct().ToList();
            if (turned.Count == 0 && FromTheirPlace(f, by, $"{Your(by)} {Verb(by, by.Count > 1 ? "cones" : "cone", "cone")} hit {You(hurt.Count > 0 ? hurt : struck)} too.") is { } same) return same;
            var how = TwoKill + (astray.Except(by).ToList() is { Count: > 0 } off ? $" {You(off)} {Was(off)} out of {Their(off)} own place too." : "");
            var ways = wrong.Select(h => TrueDir(Along(ConeOf(h)))).Distinct().ToList();
            return Blame(Explodes, by, turned.Count == by.Count
                    ? $"{Your(by)} {Verb(by, by.Count > 1 ? "cones" : "cone", "cone")} went {Join(ways)} and hit {You(hurt.Count > 0 ? hurt : struck)}."
                    : $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} place, and from there {Their(by)} cone hit {You(hurt.Count > 0 ? hurt : struck)}.", how,
                by.Select(r => turned.Contains(r) ? ConeMove(r) : PlaceMove(r, PlaceSlip.Off)).Concat(astray.Except(by).Select(v => PlaceMove(v, PlaceSlip.Off))));
        }
        if (astray.Count > 0)
            return FromTheirPlace(f, astray, $"The cone of {You(cones.Select(h => h.Aimed!.Value).Distinct())} hit {Them(astray)} there too.") ?? Blame(Explodes, astray, $"{You(astray)} {Was(astray)} out of {Their(astray)} place and stood in the cone of {You(cones.Select(h => h.Aimed!.Value).Distinct())}.", TwoKill, astray.Select(v => PlaceMove(v, PlaceSlip.Off)));
        // In someone else's place, and turned right for it.
        if (cones.Select(h => h.Aimed!.Value).Distinct().Where(o => Off(o, Explodes) > NearAPlace).ToList() is { Count: > 0 } moved)
            return FromTheirPlace(f, moved, $"{Your(moved)} {Verb(moved, moved.Count > 1 ? "cones" : "cone", "cone")} hit {You(struck.Except(moved).DefaultIfEmpty(struck[0]))} too.")
                ?? Blame(Explodes, moved, $"{You(moved)} {Verb(moved, "weren't", "wasn't")} in {Their(moved)} place, and from there {Their(moved)} cone hit {You(struck.Except(moved).DefaultIfEmpty(struck[0]))}.", TwoKill, moved.Select(r => PlaceMove(r, PlaceSlip.Off)));
        var nearest = cones.Select(h => h.Aimed!.Value).Distinct().OrderByDescending(r => MathF.Abs(MathF.IEEERemainder(Pull.At(r, Explodes).Facing - Pull.At(r, Explodes).SpotFacing, MathF.Tau))).First();
        return Blame(Explodes, [nearest], $"{Your(nearest)} cone hit {You(struck.Except([nearest]).ToList())}.", TwoKill, ConeMove(nearest));
    }

    // What the same step off their place did to the circles or the stack says more than the cone does.
    private Finding? FromTheirPlace(Failure f, IReadOnlyList<PartyRole> by, string cone)
    {
        var twice = Living(Explodes).Where(v => CirclesOn(v).Count > 1).ToList();
        foreach (var finding in new[] { twice.Count > 0 ? TwoAtOnce(twice) : null, Around(Explodes, ActionId.FourthWallFusionStack).FirstOrDefault() is { } stack && stack.Hits.Count < FirstNeeds ? FirstStackShort(f, stack) : null })
            if (finding is Finding.Blame { Mistake: var mistake } && mistake.By.Order().SequenceEqual(by.Order())) return new Finding.Blame(mistake with { How = $"{mistake.How} {cone}" });
        return null;
    }

    private static Vector3 Spot3(Vector2 at) => new(at.X, 0f, at.Y);
    private static float ConeOf(PullHit cone) => cone.Area?.Source.Rotation ?? 0f;
    // As the scenario judges it.
    private bool WentRight(PullHit cone) => cone.Aimed is { } role && Spot3(At(role, cone.Time)) is var at && places.IsInPlace(role, at) && places.GoesTheRightWay(role, at, ConeOf(cone));

    private Finding? AtTheExplosions(Failure f)
    {
        var stack = Around(Explodes, ActionId.FourthWallFusionStack).FirstOrDefault();
        var struck = Struck(f);
        var twice = struck.Where(v => CirclesOn(v).Count > 1).ToList();
        if (f.Is(ActionId.FourthWallFusionStack) && twice.Count < struck.Count && stack is not null && stack.Hits.Count < FirstNeeds) return FirstStackShort(f, stack);
        if (twice.Count == 0 && f.Is(ActionId.FourthWallFusionStack)) return NotInTheFirstStack(f.Victims);
        // Whose own explosion reached the stack.
        if (twice.Count == 0) twice = CirclesAtOnce.Where(h => h.Aimed is { } o && f.Victims.Contains(o)).SelectMany(h => h.Hits).Where(v => CirclesOn(v).Count > 1).Distinct().ToList();
        return twice.Count == 0 ? null : TwoAtOnce(twice);
    }

    private Finding? TwoAtOnce(IReadOnlyList<PartyRole> twice)
    {
        var owners = twice.SelectMany(CirclesOn).Distinct().ToList();
        var by = WhoseFault(Explodes, owners.Concat(twice), p => twice.Any(v => CirclesOver(v, p) > 1));
        if (by.Count == 0) return null;
        var near = twice.Concat(owners).Except(by).OrderBy(r => Apart(by[0], r, Explodes)).Cast<PartyRole?>().FirstOrDefault();
        var toTheStack = by.All(Spreads) && twice.Any(v => !Spreads(v));
        var intoIt = by.All(r => !Spreads(r)) && owners.Any(Spreads);
        var mixedUp = by.Count == 1 && !Spreads(by[0]) && intoIt && IsAmongTheSpread(by[0]);
        var apart = near is { } n ? $" {You(n)} {Was(n)} {(Apart(by[0], n, Explodes) >= 0.5f ? $"{Yalms(Apart(by[0], n, Explodes))} away" : "right there")}." : "";
        return Blame(Explodes, by, mixedUp ? $"{You(by)} stood where the four with Bursting Grotesquerie spread, and {You(by)} didn't have it."
                : toTheStack ? CirclesOn(by[0]).Contains(Holder) ? $"{You(by)} had Bursting Grotesquerie and {Was(by)} in the stack." : $"{You(by)} exploded too close to the stack."
                : intoIt ? $"{You(by)} strayed from the stack, too close to {You(owners.Where(Spreads))}."
                : near is { } other ? $"{You(by)} {Was(by)} too close to {You(other)} when the debuffs went off." : $"{You(by)} {Was(by)} too close to each other when the debuffs went off.",
            $"Bursting Grotesquerie hits everyone within {Yalms(CircleReach)}.{apart} {TwoKill}", by.Select(r => PlaceMove(r, mixedUp ? PlaceSlip.WrongKind : PlaceSlip.Off)));
    }

    private bool IsAmongTheSpread(PartyRole role) => !OnTheWay(role, Explodes) && Enumerable.Range(0, 4).Any(nth => Vector2.Distance(At(role, Explodes), Flat(places.Place(true, nth))) < NearAPlace);

    private Finding? FirstStackShort(Failure f, PullHit stack)
    {
        var holder = stack.Aimed ?? Holder;
        var by = WhoseFault(Explodes, Living(Explodes).Where(r => !Spreads(r)), p => Stackers.Where(r => Alive(r, Explodes)).Count(r => Vector2.Distance(p(r), p(holder)) <= CircleReach - Edge) < FirstNeeds);
        var gone = DeadBy(Explodes).Where(r => !Spreads(r)).ToList();
        if (by.Count == 0) by = f.Victims.Except(Struck(f)).ToList();
        if (by.Count == 0) return gone.Count > 0 ? Follows(gone, $"That left only {Count(stack.Hits.Count)} for the stack, and it needs four.") : null;
        return Missed(by, stack, holder, gone);
    }

    private Finding Missed(IReadOnlyList<PartyRole> by, PullHit stack, PartyRole holder, IReadOnlyList<PartyRole> gone)
    {
        var astray = by.Where(IsAmongTheSpread).ToList();
        return Blame(Explodes, by, by.Contains(holder) ? $"{You(holder)} had Shared Grotesquerie and {Verb(holder, "weren't", "wasn't")} with the other three."
                : astray.Count == by.Count ? $"{You(by)} stood where the four with Bursting Grotesquerie spread, and {You(by)} didn't have it."
                : Paced(by, Explodes, $"{You(by)} left the stack before it went off.", $"{You(by)} {Was(by)} still on {Their(by)} way to the stack when it went off.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack."),
            $"It needs four and got {Count(stack.Hits.Count)}.{(gone.Count > 0 ? $" {You(gone)} {Was(gone)} dead already." : "")}", by.Select(r => PlaceMove(r, astray.Contains(r) ? PlaceSlip.WrongKind : PlaceSlip.Off)));
    }

    // The stack had enough without them.
    private Finding NotInTheFirstStack(IReadOnlyList<PartyRole> by)
        => Around(Explodes, ActionId.FourthWallFusionStack).FirstOrDefault() is { } stack ? Missed(by, stack, stack.Aimed ?? Holder, []) : Blame(Explodes, by, $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack.", "", by.Select(r => PlaceMove(r, PlaceSlip.Off)));

    private enum PlaceSlip { WrongSide, WrongKind, Off }

    private string PlacesRule => "Look at your debuffs while you walk the puddles. With Bursting Grotesquerie you spread, and that's always all four tanks and healers or all four DPS. The other four share one stack, even though only one of them has Shared Grotesquerie on them. "
        + $"The head comes down over the west or the east side while the second puddle drops, and the side it's on is the safe one. The stack goes into the north corner of that side. The others spread along the edge of Ravenous Reach from north to south: Main Tank, Off Tank, Healer 1, Healer 2, or Melee 1, Melee 2, Ranged 1, Ranged 2.";

    private string PlaceText(PartyRole role) => Spreads(role)
        ? $"You had Bursting Grotesquerie, and yours was the {Nth(PlaceOf(role))} place from the north: {Ground(SpotOf(role, Explodes))}."
        : $"You didn't have Bursting Grotesquerie, so your place was in the stack{(role == Holder ? ", and it was on you" : $" with {You(Stackers.Where(r => r != role))}")}: {Ground(SpotOf(role, Explodes))}.";

    private Fix PlaceMove(PartyRole role, PlaceSlip slip)
    {
        NoteKind(role, slip);
        var turn = $"Turn so your growth points {ConeWords(role)}.";
        return Do(role, Explodes, slip switch
            {
                PlaceSlip.WrongSide => $"The head was in the {SafeSide}, so go behind it, to the {SafeSide} side. Look for it while you walk the puddles, and go as soon as the fourth one has dropped. {PlaceText(role)} {turn}",
                PlaceSlip.WrongKind => $"Check your debuffs before the last puddle. {PlaceText(role)} Go there as soon as the fourth puddle has dropped, and stay until the debuffs have gone off. {turn}",
                _ => $"{PlaceText(role)} Go there as soon as the fourth puddle has dropped, and stay until the debuffs have gone off. {turn}",
            }, PlacesRule) with { Pictures = [PlacesPicture(role)] };
    }

    // Which way, and what's there.
    private string ConeWords(PartyRole role) => (Spreads(role), PlaceOf(role)) switch
    {
        (true, 1) => $"{OtherSide}, across the empty half",
        (true, 3) => "south, over the edge",
        (true, 2) or (false, 2 or 3) => $"{SafeSide}, over the edge",
        _ => "north, over the edge",
    };

    private Fix ConeMove(PartyRole role)
    {
        NoteKind(role, "turned wrong");
        var facing = ConeGoes(role) - M12sAct1.TurnOf(Rolls.ConeFacing(role));
        return Do(role, Explodes, $"Your growth was {GrowsOn(Rolls.ConeFacing(role))}, and it has to point {ConeWords(role)}. So once you're in your place, {Ground(SpotOf(role, Explodes))}, turn to face {TrueDir(Along(facing))}. An attack turns you back toward him, so don't press any more until your cone has gone off.",
                "The growth on your body shows where your cone goes, and it turns with you. Each place has its own direction, so that no cone crosses another place. "
                + $"In the stack the tanks or melee send theirs north, and the healers or ranged send theirs {SafeSide}. Those who spread send them north, {OtherSide}, {SafeSide} and south, in the order of the places from the north.")
            with { Pictures = [PlacesPicture(role)] };
    }

    private Picture PlacesPicture(PartyRole role)
    {
        var spot = SpotOf(role, Explodes);
        var was = At(role, MathF.Min(Explodes, Pull.End));
        return WholeFloor("Ravenous Reach and the debuffs", Spreads(role) ? "Everyone in their place. The ring is your explosion, the small cone is yours." : "Everyone in their place. The ring is the stack, the small cone is yours.", spot, [Reach, Head],
            Everyone.Where(r => r != role).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(r, Explodes), Spreads(r) ? Yellow : Blue) { Size = 0.8f, Filled = true }),
            [new MapMark(MarkKind.Circle, 0f, 0f, Spreads(role) ? spot : SpotOf(Holder, Explodes), Spreads(role) ? Yellow : Blue) { Size = CircleReach }, Cone(spot, ConeGoes(role), Purple)],
            Vector2.Distance(was, spot) > OnSpot && Pull.End > ReachHits - 1f ? [BigX(was)] : []);
    }

    // -- The lumps, the second stack and the tank busters --

    private bool IsOnTheTanksSide(Vector2 at) => at.X * places.Safe < -2f;
    private string SideFor(PartyRole role) => role.IsTank() ? OtherSide : SafeSide;

    private Finding? InABurst(Failure f) => Stood(f, by =>
    {
        var taken = by.All(v => At(v, f.HitTime) is var at && at.Y < -7.5f && MathF.Abs(at.X) > 10f && (at.X > 0f) != NortheastIsFree);
        var middle = by.All(v => At(v, f.HitTime) is var at && MathF.Abs(at.Y) < 5f && MathF.Abs(at.X) > 14f && (at.X > 0f) == NortheastIsFree);
        return taken && !by.Any(v => OnTheWay(v, f.HitTime)) ? $"{You(by)} {Was(by)} in the {TakenCorner} corner, and one of the lumps was there."
            : middle && !by.Any(v => OnTheWay(v, f.HitTime)) ? $"{You(by)} {Was(by)} at the middle of the {(NortheastIsFree ? "east" : "west")} edge, and one of the lumps reached there."
            : Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place before the lumps had burst.", $"{You(by)} {Was(by)} still on {Their(by)} way when the lumps burst.", $"{You(by)} {Was(by)} too close to one of the lumps when they burst.", $"{You(by)} {Was(by)} too close to one of the lumps when they burst.");
    }, LumpMove, $"They all burst at once, {Yalms(LumpReach)} around each, and only two spots are out of reach.");

    private string LumpsRule => "One of the two north corners always has a lump in it, and on that side the middle of the edge is free. On the other side it's the corner. So when the lumps show, look at the north corner of the side you go to: with a lump in it, stand at the middle of the edge, and without one, in the corner. "
        + "The healers and DPS go to the free spot on the side where they already are, because they share the second stack. The tanks go to the one across the arena, so that their tank busters don't hit anyone else.";

    private Fix LumpMove(PartyRole role)
    {
        var spot = SpotOf(role, LumpsBurst);
        var was = At(role, MathF.Min(LumpsBurst, Pull.End));
        return Do(role, LumpsBurst, $"One of the lumps was in the {TakenCorner} corner. So the {FreeCorner} corner was free, and in the {(NortheastIsFree ? "west" : "east")} the middle of the edge. "
                + (role.IsTank() ? $"As a tank you go across, to the {OtherSide}: {Ground(spot)}. Leave as soon as the first stack and the spread have gone off." : $"You stay on the {SafeSide} side: {Ground(spot)}. Look for the lumps as soon as the first stack and the spread have gone off, and go.")
                + " Be there before the big circles show on the floor, and stay until the lumps have burst.", LumpsRule)
            with { Pictures = [LumpsPicture(role, spot, was)] };
    }

    private Picture LumpsPicture(PartyRole role, Vector2 spot, Vector2 was)
        => WholeFloor("The lumps burst", role.IsTank() ? $"The tanks are in the {OtherSide} and everyone else in the {SafeSide}." : $"The six are in the {SafeSide} and the tanks in the {OtherSide}.", spot, Lumps.Select(l => new MapMark(MarkKind.Circle, 0f, 0f, l, Orange) { Size = LumpReach }),
            Lumps.Select(l => new MapMark(MarkKind.Circle, 0f, 0f, l, Orange) { Size = 1.2f, Filled = true }), StepFrom(SpotOf(role, Explodes), spot),
            [new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(Everyone.First(r => r.IsTank() != role.IsTank() && r != role), M12sAct1.LastHits - 0.1f), role.IsTank() ? Blue : Red) { Size = 1f, Filled = true, Label = role.IsTank() ? "the six" : "tanks" }],
            Pull.End >= LumpsBurst - 0.5f && Vector2.Distance(was, spot) > OnSpot ? [BigX(was)] : []);

    private Finding? LastStackShort(Failure f)
    {
        var time = M12sAct1.LastHits;
        if (Around(time, ActionId.FourthWallFusionBurst).FirstOrDefault() is not { Aimed: { } holder } stack) return null;
        var struck = Struck(f);
        // A tank among them brings his own hit along.
        if (stack.Hits.Count >= LastNeeds && struck.Count > 0) return null;
        var gone = DeadBy(time).Where(r => !r.IsTank()).ToList();
        var by = struck.Count == 0 ? f.Victims.ToList() : WhoseFault(time, Living(time).Where(r => !r.IsTank()), p => Six.Where(r => Alive(r, time)).Count(r => Vector2.Distance(p(r), p(holder)) <= CircleReach - Edge) < LastNeeds).ToList();
        if (by.Count == 0) by = f.Victims.Except(struck).ToList();
        if (by.Count == 0) return gone.Count > 0 ? Follows(gone, $"That left only {Count(stack.Hits.Count)} for the second stack, and it needs five.") : null;
        return Blame(time, by, by.Contains(holder) ? $"{You(holder)} had the second stack and {Verb(holder, "weren't", "wasn't")} with the others."
                : Paced(by, time, $"{You(by)} left the second stack before it had gone off.", $"{You(by)} {Was(by)} still on {Their(by)} way to the second stack when it went off.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the second stack.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the second stack."),
            struck.Count == 0 && !by.Contains(holder) ? "All six healers and DPS share it." : $"All six healers and DPS share it, and it got {Count(stack.Hits.Count)}.{(gone.Count > 0 ? $" {You(gone)} {Was(gone)} dead already." : "")}", by.Select(LastStackMove));
    }

    private Fix LastStackMove(PartyRole role)
    {
        var (time, spot) = (M12sAct1.LastHits - 0.05f, SpotOf(role, M12sAct1.LastHits - 0.05f));
        var was = At(role, MathF.Min(time, Pull.End));
        return Do(role, time, $"Stand with all the other healers and DPS, {(role == LastHolder ? "even though the stack is on you" : $"on {You(LastHolder!.Value)}, who had the marker")}. That was {Ground(spot)}, the free spot on the {SafeSide} side. The lumps burst first, and the stack comes right after, so stay until both have gone off.", LumpsRule)
            with { Pictures = [LumpsPicture(role, spot, was)] };
    }

    private Finding? Buster(Failure f)
    {
        var time = M12sAct1.LastHits;
        var busters = Around(time, ActionId.VisceralBurst).Where(h => h.Aimed is not null).ToList();
        var struck = Struck(f);
        if (struck.Count == 0) struck = busters.Where(h => h.Aimed is { } o && f.Victims.Contains(o)).SelectMany(h => h.Killed).Distinct().ToList();
        var twice = busters.SelectMany(h => h.Hits).Where(v => v.IsTank()).GroupBy(v => v).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
        // Enough up for two, and still in the other one's place.
        if (struck.Count == 0 && TanksStandApart) struck = twice.Intersect(f.Victims).ToList();
        if (busters.Find(h => h.Aimed is { } o && !o.IsTank() && h.Hits.Any(struck.Contains)) is not null && DeadBy(time).Where(r => r.IsTank()).ToList() is { Count: > 0 } deadTanks)
            return Follows(deadTanks, $"That put a tank buster on {You(busters.Select(h => h.Aimed!.Value).Where(r => !r.IsTank()))}.");
        if (struck.Count == 0 && !TanksStandApart && f.Victims is [var alone] && alone.IsTank())
            return Blame(time, [alone], Paced([alone], time, $"{You(alone)} left {You(OtherTank(alone))} before the tank busters had hit.", $"{You(alone)} {Was(alone)} still on {Their(alone)} way to {You(OtherTank(alone))} when the tank busters hit.", $"{You(alone)} {Verb(alone, "weren't", "wasn't")} with {You(OtherTank(alone))} for the tank busters.", ""),
                "The tank settings have you take them together, and a tank who goes somewhere else dies.", BusterMove(alone, BusterSlip.WrongSide));
        var others = struck.Where(v => !v.IsTank()).ToList();
        if (others.Count > 0)
        {
            var on = busters.Where(h => h.Hits.Any(others.Contains)).Select(h => h.Aimed!.Value).Distinct().ToList();
            var astray = on.Where(t => !IsOnTheTanksSide(At(t, time))).ToList();
            var by = astray.Count > 0 ? astray : WhoseFault(time, on.Concat(others), p => others.Any(v => on.Any(t => IsWithin(p, t, v)))).ToList();
            if (by.Count == 0) return null;
            return Blame(time, by, by.All(r => r.IsTank()) ? $"{You(by)} {Was(by)} {(by.All(t => !IsOnTheTanksSide(At(t, time))) ? $"on the {SafeSide} side with {Their(by)} tank buster" : $"too close to the others with {Their(by)} tank buster")}, and it hit {You(others)}." : $"{You(by)} {Was(by)} with the tanks when their tank busters hit.",
                $"A tank buster hits everyone within {Yalms(CircleReach)} of the tank, and only a tank lives through it.", by.Select(r => r.IsTank() ? BusterMove(r, BusterSlip.WrongSide) : LastStackMove(r)));
        }
        var tanks = struck.Where(v => v.IsTank()).ToList();
        if (tanks.Count == 0) return null;
        var stacked = tanks.Where(t => Around(time, ActionId.FourthWallFusionBurst).Any(h => h.Hits.Contains(t))).ToList();
        if (stacked.Count > 0) return Blame(time, stacked, $"{You(stacked)} {Was(stacked)} in the stack with {Their(stacked)} tank buster.", "The stack comes first and leaves you weak to it, and then the tank buster kills.", stacked.Select(t => BusterMove(t, BusterSlip.WrongSide)));
        var both = tanks.Intersect(twice).ToList();
        if (both.Count > 0 && TanksStandApart && twice.Count > 1)
        {
            var close = twice.MaxBy(t => Vector2.Distance(At(t, time), ApartSpot(t)));
            return Blame(time, [close], $"{You(close)} stood too close to {You(OtherTank(close))} for {Their(close)} tank buster.", $"Each one hits everyone within {Yalms(CircleReach)}, so {You(twice)} took both.", [BusterMove(close, BusterSlip.TooClose)]);
        }
        if (tanks.Where(GoesInvulnerable).ToList() is { Count: > 0 } bare)
            return Blame(time, bare, $"{You(bare)} took both tank busters without {Their(bare)} invulnerability.", $"The tank settings have {Them(bare)} invulnerable for them, and nothing less is enough then.", bare.Select(t => BusterMove(t, BusterSlip.NotInvulnerable)));
        return Blame(time, tanks, both.Count > 0 ? $"{You(tanks)} took both tank busters with too little up." : $"{You(tanks)} took {Their(tanks)} tank buster with too little up.",
            both.Count > 0 ? "Standing together, each of you is hit by both of them." : "It's more than a tank can take without cooldowns.", tanks.Select(t => BusterMove(t, both.Count > 0 ? BusterSlip.TooLittleForBoth : BusterSlip.TooLittle)));
    }

    // The two may have traded places, which shows when the lumps burst.
    private Vector2 ApartSpot(PartyRole tank)
    {
        float Off(bool traded) => new[] { PartyRole.MainTank, PartyRole.OffTank }.Sum(t => Vector2.Distance(At(t, LumpsBurst), ApartSpot(t, traded)));
        return ApartSpot(tank, Off(true) < Off(false));
    }

    private Vector2 ApartSpot(PartyRole tank, bool traded) => Flat(M12sAct1Walks.Buster(State, north: (tank == PartyRole.MainTank) != traded));

    private enum BusterSlip { WrongSide, TooClose, TooLittle, TooLittleForBoth, NotInvulnerable }

    private string BusterRule => (Plan switch
    {
        Act1BusterPlan.BothInvulnerable => "Both tanks take the tank busters together, each with their invulnerability.",
        Act1BusterPlan.OneInvulnerable => "Both tanks take the tank busters together. The Main Tank presses their invulnerability, and the Off Tank takes both with cooldowns.",
        Act1BusterPlan.Apart => "Each tank takes one tank buster. When there's room, they stand more than 6 yalms apart. The middle of an edge has no room for that, so there they stand together and each is hit by both.",
        _ => "Both tanks take the tank busters together, and share out their cooldowns so both are covered twice.",
    }) + " They go across the arena, away from the stack, to the spot there that the lumps leave free.";

    private Fix BusterMove(PartyRole tank, BusterSlip slip)
    {
        NoteKind(tank, slip);
        var time = M12sAct1.LastHits - 0.05f;
        var spot = slip == BusterSlip.TooClose ? ApartSpot(tank) : SpotOf(tank, time);
        var was = At(tank, MathF.Min(time, Pull.End));
        var press = TanksStandApart ? "your big cooldown, so it's" : "your big cooldown together with your short one, and Reprisal if the other tank hasn't, so they're";
        return Do(tank, time, slip switch
            {
                BusterSlip.WrongSide => $"As soon as the first stack and the spread have gone off, run across to the {OtherSide} side: {Ground(spot)}. {(TanksStandApart ? $"Stay more than {Yalms(CircleReach)} from {You(OtherTank(tank))}." : $"{You(OtherTank(tank))} stands there with you.")} Stay until your tank buster has hit.",
                BusterSlip.TooClose => $"Keep more than {Yalms(CircleReach)} between you and {You(OtherTank(tank))}. Yours was {Ground(spot)}, and theirs {Ground(ApartSpot(OtherTank(tank)))}.",
                BusterSlip.NotInvulnerable => $"When the marker shows over your head, press your invulnerability. It lasts until both tank busters have hit. You stand together {Ground(spot)}, so you need it for both of them.",
                _ => $"When the marker shows over your head, press {press} up when the tank buster hits.{(slip == BusterSlip.TooLittleForBoth ? $" You stand together {Ground(spot)}, so it has to be enough for two." : "")}",
            }, slip is BusterSlip.WrongSide or BusterSlip.TooClose ? $"{BusterRule} {LumpsRule}" : BusterRule)
            with { Pictures = slip is BusterSlip.WrongSide or BusterSlip.TooClose ? [LumpsPicture(tank, spot, was)] : [] };
    }
}

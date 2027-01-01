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

public sealed class M12sCurtainCallReview(Pull pull, M12sPlayed played) : M12sHoledFloorReview(pull, played)
{
    private const float DebuffsShow = 243.78f, HeadIsDown = 249.3f, ReachHits = 257.4f, CirclesGoOff = 257.86f, ChainsForm = M12sCurtainCall.ChainsForm, VesselsBeat = 259.85f, Pulled = 266.9f, ChainsKill = 268f, BurstsHit = M12sCurtainCall.BurstsHit, SplattershedHits = 279.57f;
    private const float PuddleLasts = 3f, ChainBreaksAfter = 24.5f, WeakFor = 9f, PastTheMiddle = 5.5f, PuddlesApart = 3f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Lindwurm,
        Name("Phagocyte Spotlight", "A puddle under everyone, five times in a row. Each goes off a moment after the next one has dropped."),
        Name("Rotting Flesh", "The purple debuff. Ravenous Reach takes it off when it hits you. When it runs out instead, you die."),
        Name("Bursting Grotesquerie", "The yellow debuff. When it runs out, it bursts 6 yalms around you."),
        Name("Ravenous Reach", "A wide cone from his head over one whole side of the arena."),
        Name("head", "The snake head that comes down over the west or the east side and breathes at the other one."),
        Name("chain", "The line between a tank or healer and a DPS after Ravenous Reach. It breaks when the two get far enough apart.", "chains"),
        Name("Magic Vulnerability Up", "A debuff from your chain when it breaks. While you have it, the burst of another chain kills you, and so does Splattershed."),
        Name("lump", "One of the five swellings in the floor. They burst together, 12 yalms around each.", "lumps"),
        Name("Splattershed", "A hit on everyone, at the end of Act 2 and of Curtain Call."),
    ];

    private bool Jp => Played.Region == M12sRegion.Jp;
    private static bool IsSupport(PartyRole role) => role.IsTank() || role is PartyRole.RegenHealer or PartyRole.ShieldHealer;
    private bool Rots(PartyRole role) => Rolls.Rotting.Contains(role);
    private string DebuffOf(PartyRole role) => Rots(role) ? "Rotting Flesh" : "Bursting Grotesquerie";
    private bool ReachesEast => M12sCurtainCallPlaces.ReachesEast(Rolls);
    private string HitSide => ReachesEast ? "east" : "west";
    private string HeadSide => ReachesEast ? "west" : "east";
    private static string SideOf(PartyRole role) => IsSupport(role) ? "west" : "east";
    // From north to south, on his halves and at the chains.
    private static int PlaceOf(PartyRole role) => M12sCurtainCallPlaces.NumberOf(role) - 1;
    private static Vector2 PullsTo(PartyRole role) => Flat(M12sCurtainCallPlaces.PullsTo(role));
    private PartyRole ChainedTo(PartyRole role) => Rolls.ChainPartner(role);
    private IReadOnlyList<Vector2> Lumps => M12sCurtainCallPlaces.Vessels(Rolls).Select(v => Flat(v.At)).ToList();
    private bool NorthwestIsFree => Rolls.SecondBurstsLeave == Direction.NW;
    private string FreeCorners => NorthwestIsFree ? "northwest and southeast" : "northeast and southwest";
    private string TakenCorners => NorthwestIsFree ? "northeast and southwest" : "northwest and southeast";
    private float BrokeAt(PartyRole role) => Pull.Statuses.FirstOrDefault(s => s.Role == role && s.StatusId == StatusId.UnbreakableFleshAlpha && s.Stacks == 0 && s.Time > ChainsForm)?.Time ?? float.MaxValue;
    private IReadOnlyList<Vector2> PuddlePlaces => M12sCurtainCallPlaces.Puddles(CardinalsStay, Jp).Select(Flat).ToList();
    private static int DropOf(PullHit hit) => Enumerable.Range(0, M12sCurtainCall.Spotlights.Length).MinBy(i => MathF.Abs(M12sCurtainCall.Spotlights[i] + PuddleLasts - hit.Time));

    protected override void Describe()
    {
        Fact("Your debuff", r => $"{DebuffOf(r)}, the {(Rots(r) ? "purple" : "yellow")} one");
        Fact("The head", $"{HeadSide}, so Ravenous Reach goes over the {HitSide}");
        Fact("Your chain", r => $"with {You(ChainedTo(r))}");
        Fact("Corners without a burst", FreeCorners);
        for (var i = 0; i < M12sCurtainCall.Spotlights.Length; i++)
        {
            var at = M12sCurtainCall.Spotlights[i];
            Step($"Puddle {i + 1}", at, i == 0 ? "The first Phagocyte Spotlight drops under everyone." : $"The {Nth(i)} one drops.", r => $"{Your(r)} own dropped {Ground(At(r, at))}.");
        }
        Step("Ravenous Reach", ReachHits, $"His head breathes over the {HitSide}. The purple ones lose Rotting Flesh and burst, and right after that the yellow ones burst.",
            r => (HitByTheReach(r) ? $"It hit {You(r)}" : $"It missed {You(r)}") + (Bursts.Where(h => h.Aimed != r && h.Hits.Contains(r)).Select(h => h.Aimed).OfType<PartyRole>().Distinct().ToList() is { Count: > 0 } from ? $", and so did the burst of {You(from)}." : "."));
        Step("Chains", ChainsKill, "Every tank and healer is chained to a DPS. From here on a chain that still holds kills.", r => BrokeAt(r) <= ChainsKill ? $"{Your(r)} chain was gone." : Alive(ChainedTo(r), ChainsKill) ? $"{Your(r)} chain still held." : $"{Your(r)} partner was dead, and that chain can't break.");
        Step("Burst", BurstsHit, $"All five lumps burst. The {FreeCorners} corners are out of reach.", r => Around(BurstsHit, ActionId.Burst).Any(h => h.Hits.Contains(r)) ? $"One caught {You(r)}." : $"{You(r)} {Was(r)} clear of them, {Ground(At(r, BurstsHit))}.");
        Step("Splattershed", SplattershedHits, "A hit on everyone.", r => $"It hit {You(r)}.");

        DrawHoles(0f, M12sCurtainCall.FloorIsWhole);
        foreach (var hit in Pull.HitsOf(ActionId.PhagocyteSpotlight)) Circle(hit.Time - PuddleLasts, hit.Time, hit.Centre, hit.Radius, Orange);
        // Everyone stands on top of each other until the last puddle has dropped.
        foreach (var role in Everyone) Tag(M12sCurtainCall.Spotlights[^1] + 0.6f, Pull.Statuses.FirstOrDefault(s => s.Role == role && s.StatusId == (Rots(role) ? StatusId.RottingFlesh : StatusId.BurstingGrotesquerie) && s.Stacks == 0)?.Time ?? Pull.End + 1f, role, Rots(role) ? Purple : Yellow, Rots(role) ? "purple" : "yellow");
        Draw(Head with { From = HeadIsDown, Until = ReachHits + 0.8f });
        Draw(Cone with { From = ReachHits - 1f, Until = ReachHits, Filled = false });
        foreach (var role in Everyone.Where(r => IsSupport(r) && Pull.End > ChainsForm && Alive(r, ChainsForm) && Alive(ChainedTo(r), ChainsForm)))
            Line(ChainsForm, MathF.Min(BrokeAt(role), Pull.End), role, ChainedTo(role), Red);
        foreach (var lump in Lumps) Circle(VesselsBeat, BurstsHit, lump, ReachOf(ActionId.Burst), Orange);
    }

    private MapMark Head => new(MarkKind.Diamond, 0f, 0f, new Vector2(ReachesEast ? -13f : 13f, 0f), White) { Label = "Head" };
    private MapMark Cone => new(MarkKind.Cone, 0f, 0f, new Vector2(ReachesEast ? -10f : 10f, 0f), Orange) { Size = 35f, Angle = ReachesEast ? MathF.PI / 2f : -MathF.PI / 2f, Width = M12sCurtainCallActions.ReachHalfAngle, Filled = true };

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.DramaticLysisChainRing or ActionId.SplattershedHits => null,
        ActionId.CellShedding => Purple,
        ActionId.DramaticLysisSpread => Yellow,
        ActionId.DramaticLysisChain => Red,
        _ => Orange,
    };

    private IReadOnlyList<PullHit> Bursts => Around(CirclesGoOff, ActionId.CellShedding, ActionId.DramaticLysisSpread);
    private PullHit? Reach => Pull.HitsOf(ActionId.RavenousReachCone).FirstOrDefault();
    private bool HitByTheReach(PartyRole role) => Reach?.Hits.Contains(role) == true;

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(ActionId.PhagocyteSpotlight)) return InAPuddle(f);
        if (f.Is(ActionId.RavenousReachCone)) return InFrontOfTheHead(f);
        if (f.Is(ActionId.CellDeath)) return NotInTheCone(f);
        if (f.Is(ActionId.CellShedding, ActionId.DramaticLysisSpread)) return TooClose(f);
        if (f.Is(ActionId.DramaticLysisChainRing)) return StillChained(f);
        if (f.Is(ActionId.DramaticLysisChain)) return TwoChains(f);
        if (f.Is(ActionId.Burst)) return InABurst(f);
        return f.Is(ActionId.SplattershedHits) ? StillWeak(f, ChainsRule, ChainMove) : null;
    }

    protected override Finding? Fell(Failure f) => f.Time >= M12sCurtainCall.FloorIsWhole ? OverTheEdge(f)
        : IntoAHole(f, v => (SpotOf(v, f.Time - 1.5f), M12sCurtainCall.Spotlights.Where(drop => drop > f.Time).Append(ReachHits - 0.1f).First() is var next ? SpotOf(v, next) : default));

    // -- The puddles --

    private Finding? InAPuddle(Failure f)
    {
        var drop = DropOf(f.Hit);
        var at = M12sCurtainCall.Spotlights[drop];
        var name = $"the {Nth(drop)} puddle";
        var by = f.Victims.Where(v => !f.Hit.Covers(SpotOf(v, f.HitTime))).ToList();
        var from = Living(at).Where(r => Vector2.Distance(At(r, at), f.Hit.Centre) < 0.7f).ToList();
        const string how = "They go off a moment after they've dropped, and whoever is still in one dies.";
        if (by.Count > 0)
            return Blame(f.HitTime, by, by.All(v => Vector2.Distance(At(v, at), f.Hit.Centre) <= f.Hit.Radius)
                    ? by.All(v => OnTheWay(v, f.HitTime)) ? $"{You(by)} {Was(by)} too slow to get out of {name}." : $"{You(by)} didn't get out of {name}."
                    : $"{You(by)} ran into {name}{(from.Except(by).ToList() is { Count: > 0 and < 3 } theirs ? $", which had dropped under {You(theirs)}" : "")}.", how, by.Select(v => PuddleMove(v, drop, Vector2.Distance(At(v, at), f.Hit.Centre) <= f.Hit.Radius ? Off(v, at) > PuddlesApart ? PuddleSlip.Apart : PuddleSlip.StillInIt : PuddleSlip.RanInto)));
        if (Astray(from) is { } astray) return NotWithTheOthers(astray, $"It caught {You(Caught(f))} on the way.{DiesToo(f, [astray], "Whoever left it there")}");
        // Someone else's lay ahead of them, so they waited in their own.
        return Astray(Living(at).Where(r => PuddleOf(r, drop) is { } theirs && f.Victims.Any(v => IsAhead(theirs, v)))) is { } ahead ? NotWithTheOthers(ahead, $"It kept {You(Caught(f))} from getting out of their own.{DiesToo(f, [ahead], "Whoever left it there")}") : null;

        PartyRole? Astray(IEnumerable<PartyRole> droppers) => droppers.Where(r => Off(r, at) > OnSpot).OrderByDescending(r => Off(r, at)).Cast<PartyRole?>().FirstOrDefault();
        bool IsAhead(PullHit theirs, PartyRole v)
        {
            var (start, end) = (PuddlePlaces[drop], drop + 1 < PuddlePlaces.Count ? PuddlePlaces[drop + 1] : SpotOf(v, ReachHits - 0.1f));
            var along = Math.Clamp(Vector2.Dot(theirs.Centre - start, end - start) / MathF.Max((end - start).LengthSquared(), 0.01f), 0f, 1f);
            return Vector2.Distance(theirs.Centre, start + (end - start) * along) <= theirs.Radius && Vector2.Distance(theirs.Centre, start) > OnSpot;
        }
        // Whoever never got out of the one before it has been told so already.
        Finding NotWithTheOthers(PartyRole who, string then) => drop > 0 && PuddleOf(who, drop - 1) is { } last && last.Hits.Contains(who) && !Alive(who, f.HitTime)
            ? Follows([who], "The next one came down there too, and it caught others on their way.")
            : Blame(at, [who], $"{You([who])} {Verb([who], "weren't", "wasn't")} with the others when {name} dropped, and it came down where they had to go next.", then, PuddleMove(who, drop, PuddleSlip.Apart));
    }

    private PullHit? PuddleOf(PartyRole role, int drop)
    {
        var at = At(role, M12sCurtainCall.Spotlights[drop]);
        return Pull.HitsOf(ActionId.PhagocyteSpotlight).Where(h => DropOf(h) == drop && Vector2.Distance(h.Centre, at) < 0.7f).MinBy(h => Vector2.Distance(h.Centre, at));
    }

    private enum PuddleSlip { StillInIt, RanInto, Apart }

    private string PuddlesRule => "Five puddles drop under everyone, one after another. When all eight stand together, they land on one spot and leave the rest of the floor free. " + (CardinalsStay
        ? "In Act 3 the platforms were north, east, south and west, so now the corners are open. The way goes along the north edge from west to east, then south and back toward the middle."
        : Jp ? "In Act 3 the platforms were in the corners, so now the floor is open north, east, south and west. The way starts far out in the northwest corner, goes east along the north edge, and then south between the holes to the middle."
        : "In Act 3 the platforms were in the corners, so now the floor is open north, east, south and west. The way is a small circle in the northwest, counterclockwise: from its inner corner up to the north edge, west along it, down the west side and back in.")
        + $" The five places are {string.Join(", then ", PuddlePlaces.Select(Ground))}.";

    private Fix PuddleMove(PartyRole role, int drop, PuddleSlip slip)
    {
        NoteKind(role, slip);
        var (here, places) = (Ground(PuddlePlaces[drop]), PuddlePlaces);
        var half = SpotOf(role, ReachHits - 0.1f);
        var inIt = drop + 1 == places.Count && Vector2.Distance(half, places[drop]) <= ReachOf(ActionId.PhagocyteSpotlight) + 0.3f;
        var goesOn = inIt ? $"step out of it, and once it has gone off, go to your place for Ravenous Reach, {Ground(half)}" : drop + 1 < places.Count ? $"go straight to where the {Nth(drop + 1)} one will drop, {Ground(places[drop + 1])}" : $"go straight to your place for Ravenous Reach, {Ground(half)}";
        return Do(role, M12sCurtainCall.Spotlights[drop], slip switch
            {
                PuddleSlip.StillInIt => $"Walk on the moment you see the circle under you, and don't wait for it to go off. The {Nth(drop)} one dropped with everyone {here}. From there {goesOn}.",
                PuddleSlip.RanInto => $"Stay with the others the whole way, because any other way leads through the puddles that are still there. For the {Nth(drop)} one everyone was {here}. When you see the circle under you, {goesOn}.",
                _ => $"Stand with everyone else each time one drops, so that they all land on one spot. For the {Nth(drop)} one that was {here}. {(drop == 0 ? "Be there before the Curtain Call bar is full. " : "")}Only when you see the circle under you, {goesOn}.",
            }, PuddlesRule) with { Pictures = [TheWay(role, drop)] };
    }

    private Picture TheWay(PartyRole role, int drop)
    {
        var places = PuddlePlaces;
        var until = MathF.Min(M12sCurtainCall.Spotlights[drop] + PuddleLasts, Pull.End);
        var next = drop + 1 < places.Count ? places[drop + 1] : SpotOf(role, ReachHits - 0.1f);
        var wide = ReachOf(ActionId.PhagocyteSpotlight);
        return WholeFloor("The five places", $"In the order of the numbers. The {Nth(drop)} one is orange.", next, Holes.Select(h => Square(h, Grey)),
            [new MapMark(MarkKind.Circle, 0f, 0f, places[drop], Orange) { Size = wide, Filled = Vector2.Distance(next, places[drop]) > wide }],
            Enumerable.Range(1, places.Count - 1).Select(i => new MapMark(MarkKind.Arrow, 0f, 0f, places[i - 1], Green) { To = places[i] }),
            places.Select((p, i) => new MapMark(MarkKind.Text, 0f, 0f, p + new Vector2(0f, places.Take(i).Any(before => Vector2.Distance(before, p) < 2f) ? 1.6f : -1.6f), White) { Label = $"{i + 1}" }), [BigX(At(role, until))]);
    }

    // -- Ravenous Reach --

    private Finding? InFrontOfTheHead(Failure f) => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} came out from behind the head before it had breathed.", $"{You(by)} {Was(by)} still on {Their(by)} way behind the head when it breathed.",
        $"{You(by)} had Bursting Grotesquerie and stood in front of the head.", $"{You(by)} had Bursting Grotesquerie and {Was(by)} in front of the head."), HalfMove, "Ravenous Reach kills everyone who doesn't have Rotting Flesh.");

    private Finding? NotInTheCone(Failure f)
    {
        if (Reach is not { } reach) return null;
        var by = f.Victims;
        return BlameIn("Ravenous Reach", reach.Time, by, Paced(by, reach.Time, $"{You(by)} left the {HitSide} side before Ravenous Reach had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to the {HitSide} side when Ravenous Reach hit.",
                $"{You(by)} had Rotting Flesh and {Was(by)} behind the head, where Ravenous Reach doesn't go.", $"{You(by)} had Rotting Flesh and {Verb(by, "weren't", "wasn't")} in Ravenous Reach."),
            "Being hit by it is the only thing that takes Rotting Flesh off, and it kills when it runs out.", by.Select(HalfMove));
    }

    // One of each kind can be lived through, two of a kind can't, and the two kinds mustn't come near each other.
    private Finding? TooClose(Failure f)
    {
        var owners = Bursts.Select(h => (By: h.Aimed, Rotting: h.ActionId == ActionId.CellShedding)).Where(o => o.By is not null).Select(o => (By: o.By!.Value, o.Rotting)).ToList();
        var reaches = ReachOf(ActionId.CellShedding) + Edge;
        bool Dies(PartyRole v, Func<PartyRole, Vector2> p)
        {
            var near = owners.Where(o => o.By == v || Vector2.Distance(p(o.By), p(v)) <= reaches).ToList();
            return near.Count(o => o.Rotting) > 1 || near.Count(o => !o.Rotting) > 1 || near.Any(o => o.By == v) && near.Count > 1;
        }
        var time = f.Hits.Count > 0 ? f.HitTime : Bursts.Count > 0 ? Bursts[^1].Time : f.Time;
        // Two can stay in the middle, and there each makes room for the other.
        Vector2 Place(PartyRole role)
        {
            var spot = SpotOf(role, time);
            if (spot.Length() >= PastTheMiddle) return spot;
            foreach (var other in Living(time).Where(r => r != role && SpotOf(r, time).Length() < PastTheMiddle))
                if (Vector2.Distance(At(other, time), spot) is > 0f and var apart && apart <= reaches) spot += (spot - At(other, time)) / apart * (reaches - apart + 0.1f);
            return spot;
        }
        var by = WhoseFault(r => At(r, time), Place, owners.Select(o => o.By).Concat(f.Victims).Where(r => Alive(r, time)), p => f.Victims.Any(v => Dies(v, p)));
        if (by.Count == 0) return null;
        var other = f.Victims.Concat(owners.Select(o => o.By)).Except(by).Where(r => Apart(by[0], r, time) <= reaches).OrderBy(r => Apart(by[0], r, time)).Cast<PartyRole?>().FirstOrDefault();
        var mixed = other is { } o && Rots(o) != Rots(by[0]);
        return BlameIn("Ravenous Reach", time, by, other is { } near ? $"{You(by)} {Was(by)} too close to {You(near)} when the debuffs burst." : $"{You(by)} {Was(by)} too close to each other when the debuffs burst.",
            $"Everyone bursts 6 yalms around them right after Ravenous Reach{(other is { } n ? $", and {You(n)} {Was(n)} {(Apart(by[0], n, time) >= 0.5f ? $"{Yalms(Apart(by[0], n, time))} away" : "right there")}" : "")}. "
            + (mixed ? "One who had Rotting Flesh and one who had Bursting Grotesquerie can't be that close together, and whoever is out of place dies of it." : "Two of the same kind on one person kill."), by.Select(HalfMove));
    }

    private string HalvesRule => "Purple is Rotting Flesh, and Ravenous Reach has to hit it. Yellow is Bursting Grotesquerie, and it mustn't. The head comes down over one side of the arena while the puddles are still dropping, and breathes over the other. So purple goes in front of it and yellow behind it. "
        + "Everyone bursts 6 yalms around them at the end, so each four stand in a line from north to south: Main Tank, Off Tank, Healer 1, Healer 2, or Melee 1, Melee 2, Ranged 1, Ranged 2." + (Jp ? "" : " The Off Tank or Melee 2, and Healer 1 or Ranged 1, can also stay near the middle when they're purple, as long as the cone reaches them.");

    private Fix HalfMove(PartyRole role)
    {
        var (spot, last) = (SpotOf(role, ReachHits - 0.1f), PuddlePlaces[^1]);
        var side = Rots(role) ? HitSide : HeadSide;
        var was = At(role, MathF.Min(ReachHits, Pull.End));
        var right = Alive(role, ReachHits - 0.1f) && (was.X < 0f ? "west" : "east") == side && MathF.Abs(was.X) > 2f;
        var why = $"You had {DebuffOf(role)}, and the head came down in the {HeadSide}, so {(Rots(role) ? $"you go in front of it, to the {HitSide} side, and let Ravenous Reach hit you" : $"you go behind it, to the {HeadSide} side")}.";
        var inTheMiddle = spot.Length() < PastTheMiddle;
        var place = inTheMiddle ? $"Yours was {Ground(spot)}, just far enough over for the cone, and away from the others farther out." : $"Yours was the {Nth(PlaceOf(role))} place from the north: {Ground(spot)}.";
        return Do(role, ReachHits - 0.1f, right
                ? $"The {side} side was right. {place} That keeps you more than 6 yalms from everyone else. Leave as soon as the fifth puddle has dropped, so you have time to get there, and stay until the bursts are over. Then go to the middle for the chains."
                : $"{why} {place} Look for the head while you walk the puddles, and go as soon as the fifth one has dropped{(RoundTheHoles(last, spot).Count > 2 ? ", around the hole that's in the way" : "")}. Stay until the bursts are over, then go to the middle for the chains.", HalvesRule)
            with { Pictures = [HalvesPicture(role, spot, was)] };
    }

    private Picture HalvesPicture(PartyRole role, Vector2 spot, Vector2 was)
        => WholeFloor("Ravenous Reach", $"Purple in the cone, yellow behind the head. The ring is how far yours bursts.", spot, [Cone, Head], Holes.Select(h => Square(h, Grey)),
            Everyone.Where(r => r != role).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(r, ReachHits - 0.1f), Rots(r) ? Purple : Yellow) { Size = 0.9f, Filled = true }),
            [new MapMark(MarkKind.Circle, 0f, 0f, spot, Rots(role) ? Purple : Yellow) { Size = ReachOf(ActionId.CellShedding) }], Vector2.Distance(was, spot) > OnSpot && Pull.End > ReachHits - 1f ? [BigX(was)] : []);

    // -- The chains --

    private float LengthOf(PartyRole role) => Apart(role, ChainedTo(role), ChainsForm) + ChainBreaksAfter;

    private Finding? StillChained(Failure f)
    {
        var victim = f.Victim;
        var partner = ChainedTo(victim);
        var by = WhoseFault(r => At(r, Pulled), PullsTo, new[] { victim, partner }.Where(r => Alive(r, Pulled)), p => Vector2.Distance(p(victim), p(partner)) < LengthOf(victim));
        if (by.Count == 0) by = [victim];
        var other = by.Contains(victim) ? partner : victim;
        var ran = MathF.Abs(At(by[0], Pulled).X) > 6f;
        var wrongWay = by.Count == 1 && ran && (At(by[0], Pulled).X < 0f ? "west" : "east") != SideOf(by[0]);
        return BlameIn("Chains", Pulled, by, wrongWay ? $"{You(by)} ran {(SideOf(by[0]) == "west" ? "east" : "west")}, the same way as {You(other)}, so the chain between you never broke." : by.Count > 1 ? $"{You(by)} didn't run far enough apart to break {Their(by)} chain." : ran ? $"{You(by)} didn't run far enough to break the chain to {You(other)}." : $"{You(by)} didn't run {SideOf(by[0])} to break the chain to {You(other)}.",
            "While it holds, it hits both of you about once a second. The first few times are harmless, and after that it kills.", by.Select(ChainMove));
    }

    private Finding? TwoChains(Failure f)
    {
        var victim = f.Victim;
        // Their own may have come second: then someone else's before it is the one that shouldn't have reached them.
        var hit = f.Hit.Aimed != victim ? f.Hit : Pull.HitsOf(ActionId.DramaticLysisChain).LastOrDefault(h => h.Time <= f.HitTime && f.HitTime - h.Time < WeakFor && h.Aimed is not null && h.Aimed != victim && h.Hits.Contains(victim));
        if (hit?.Aimed is not { } owner) return null;
        var by = WhoseFault(hit.Time, [owner, victim], p => Vector2.Distance(p(owner), p(victim)) <= hit.Radius + Edge);
        if (by.Count == 0) by = WhoseFault(r => At(r, hit.Time), PullsTo, [owner, victim], p => Vector2.Distance(p(owner), p(victim)) <= hit.Radius + Edge);
        if (by.Count == 0) return null;
        return BlameIn("Chains", hit.Time, by, by.Count > 1 ? $"{You(by)} {Was(by)} too close to each other when a chain broke." : by[0] == victim ? $"{You(victim)} {Was(victim)} right next to {You(owner)} when {Their(owner)} chain broke." : $"{You(owner)} broke {Their(owner)} chain right next to {You(victim)}.",
            $"A chain bursts {Yalms(hit.Radius)} around both ends when it breaks, and leaves you weak to the next one for a while. The second one kills.{DiesToo(f, by, "Whoever breaks theirs over someone else")}", by.Select(ChainMove));
    }

    private string ChainsRule => "Every tank and healer is chained to one of the DPS. It breaks once the two of you are about 25 yalms farther apart than when it caught you, so everyone starts in the middle, and then the tanks and healers run west and the DPS east. "
        + "It bursts 4 yalms around both ends, so on each side you fan out from north to south: Main Tank, Off Tank, Healer 1, Healer 2 west, Melee 1, Melee 2, Ranged 1, Ranged 2 east.";

    private Fix ChainMove(PartyRole role)
    {
        var corner = SpotOf(role, BurstsHit);
        return Do(role, Pulled, $"Wait in the middle until the chains appear. Then press Sprint and run {SideOf(role)} right away. Yours is the {Nth(PlaceOf(role))} place from the north: {Ground(PullsTo(role))}. Keep going until your chain is gone, and keep 4 yalms from whoever runs beside you. "
                + $"When it has broken, wait a moment until the chains next to you are gone too, and only then go to a corner without a lump: {Ground(corner)}.", ChainsRule)
            with { Pictures = [ChainPicture(role)] };
    }

    private Picture ChainPicture(PartyRole role)
    {
        var was = At(role, MathF.Min(Pulled, Pull.End));
        return WholeFloor("The chains appear", "Straight out from the middle, everyone in their own place.", PullsTo(role), Everyone.Where(r => r != role).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, PullsTo(r), Red) { Size = ReachOf(ActionId.DramaticLysisChain) }),
            StepFrom(SpotOf(role, ChainsForm), PullsTo(role)), Vector2.Distance(was, PullsTo(role)) > 3f && BrokeAt(role) > Pulled ? [BigX(was)] : []);
    }

    // -- The lumps --

    private Finding? InABurst(Failure f) => Stood(f, by =>
    {
        var corners = by.Select(v => At(v, f.HitTime)).ToList();
        var corner = corners.All(c => MathF.Abs(c.Y) > 7.5f && MathF.Abs(c.X) > 2f) ? corners.Select(c => $"{(c.Y < 0f ? "north" : "south")}{(c.X < 0f ? "west" : "east")}").Distinct().ToList() : [];
        return corner.Count == 1 && !FreeCorners.Contains(corner[0]) ? $"{You(by)} went to the {corner[0]} corner, and one of the lumps was there."
            : Paced(by, f.HitTime, $"{You(by)} left {Their(by)} corner before the lumps had burst.", $"{You(by)} {Was(by)} still on {Their(by)} way to a corner when the lumps burst.", $"{You(by)} {Was(by)} too close to one of the lumps when they burst.", $"{You(by)} {Was(by)} too close to one of the lumps when they burst.");
    }, BurstMove, $"They all go off at once, {Yalms(ReachOf(ActionId.Burst))} around each, and only two corners are out of reach.");

    private Fix BurstMove(PartyRole role)
    {
        var spot = SpotOf(role, BurstsHit);
        return Do(role, BurstsHit, $"The lumps in the corners were {TakenCorners}, so {FreeCorners} were free. When your chain has broken and the ones next to you are gone too, go to the {(spot.Y < 0f ? "north" : "south")}{(spot.X < 0f ? "west" : "east")} one, as far into the corner as {Ground(spot)}. {(Vector2.Distance(PullsTo(role), spot) > 15f ? "That's a long way across, and Sprint from when the chains appeared gets you there in time. " : "")}Stay there until they've burst, then come back in for Splattershed.",
                "Three lumps always lie in a row across the middle, west, middle and east. The other two are in opposite corners, one north and one south, so the two corners left over are free, one on each side. The lumps start to pulse right after Ravenous Reach, so look which corners they're in while you go to the middle for the chains. They burst soon after the chains. "
                + "The tanks and melee take the free corner in the north, even when it's on the other side. Healers and ranged take the one on their own side, and Healer 2 and Ranged 2 can also cross to the other one when it's in the south.")
            with { Pictures = [WholeFloor("The lumps burst", $"Only {FreeCorners} are out of reach.", spot, Lumps.Select(l => new MapMark(MarkKind.Circle, 0f, 0f, l, Orange) { Size = ReachOf(ActionId.Burst) }),
                Lumps.Select(l => new MapMark(MarkKind.Circle, 0f, 0f, l, Orange) { Size = 1.2f, Filled = true }), StepFrom(PullsTo(role), spot), Pull.End >= BurstsHit - 0.5f && Vector2.Distance(At(role, BurstsHit), spot) > OnSpot ? [BigX(At(role, BurstsHit))] : [])] };
    }
}

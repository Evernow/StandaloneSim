using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

public sealed class FruP1FallOfFaithReview(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruP1TankRecord tanks) : FruP1Review(pull, state, strat, tanks)
{
    private const int Charges = 4, FireNeeds = 4, LightningHits = 3;
    private static readonly float[] Tethers = [85.49f, 88.65f, 91.16f, 93.67f];
    private static readonly float[] Hits = [98.66f, 101.69f, 104.21f, 106.71f];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        Name("Fall of Faith", "Four tethers one after another, each of fire or lightning. In that order, the four who have them get charged later."),
        Name("fire charge", "A cone from the tethered player toward whoever is closest to them. Four people have to share it.", "fire"),
        Name("lightning charge", "Three cones from the tethered player, toward the three people closest to them. Nobody may stand in two.", "lightning"),
        Name("image", "A copy of the Fatebreaker. It can't be hit, but it attacks.", "images"),
        Fatebreaker,
    ];

    protected override string ConesSignal => "";
    private PartyRole On(int charge) => Rolls.FallOfFaithTarget(charge);
    private int? Order(PartyRole role) => Rolls.FallOfFaithOrder(role);
    private bool IsFire(int charge) => Rolls.FallOfFaithElement(charge) == FatebreakerElement.Fire;
    private string Element(int charge) => Word(Rolls.FallOfFaithElement(charge));
    private string FirstSide => Strat.FaithRunsNorthToSouth ? "north" : "west";
    private string SecondSide => Strat.FaithRunsNorthToSouth ? "south" : "east";
    private static bool OnTheFirst(int charge) => charge % 2 == 0;
    private string SideOf(int charge) => OnTheFirst(charge) ? FirstSide : SecondSide;
    private IReadOnlyList<PartyRole> Free => Strat.FaithLine.Where(r => Order(r) is null).ToList();
    private bool OnTheFirst(PartyRole role) => Order(role) is { } order ? OnTheFirst(order) : Free.ToList().IndexOf(role) < 2;
    private string SideOf(PartyRole role) => OnTheFirst(role) ? FirstSide : SecondSide;
    private IReadOnlyList<PartyRole> GroupOf(PartyRole role) => Everyone.Where(r => r != role && OnTheFirst(r) == OnTheFirst(role)).ToList();
    private Vector2 Outward(int charge) => Strat.FaithRunsNorthToSouth ? new(0f, OnTheFirst(charge) ? -1f : 1f) : new(OnTheFirst(charge) ? -1f : 1f, 0f);

    protected override void Describe()
    {
        Fact("Fall of Faith", string.Join(", ", Enumerable.Range(0, Charges).Select(Element)));
        Fact("Your tether", r => Order(r) is { } order ? $"{Nth(order)}, {Element(order)}" : "none");
        Fact("Your side", r => $"{SideOf(r)}, with {You(GroupOf(r))}");
        for (var i = 0; i < Charges; i++)
        {
            var n = i;
            Step($"Charge {n + 1}", Hits[n], $"{You(On(n))} had the {Nth(n)} tether, {SideOf(n)}. {(IsFire(n) ? "Fire: a cone at whoever is closest, for four people." : "Lightning: three cones, at the three closest.")}", r => ChargeResult(r, n));
        }
        DrawHim();
        for (var i = 0; i < Charges; i++)
        {
            var color = IsFire(i) ? Fire : Purple;
            Tag(Tethers[i], Hits[i] + Soon, On(i), color, $"{i + 1}");
            Line(Tethers[i], Hits[i] - 1.3f, i == 0 ? Vector2.Zero : new[] { Bearing(315f), Bearing(0f), Bearing(45f) }[i - 1] * 19.4f, On(i), color);
        }
    }

    private string ChargeResult(PartyRole role, int charge)
    {
        var hits = Around(Hits[charge], ActionId.Sinblaze, ActionId.FallOfFaithSinsmite, ActionId.BowShock).Where(h => h.Hits.Contains(role)).ToList();
        return hits.Count switch
        {
            0 => $"It didn't hit {You(role)}, {Ground(At(role, Hits[charge]))}.",
            1 when IsFire(charge) => $"{You(role)} shared the fire with {hits[0].Hits.Count} in it.",
            1 => $"One lightning hit {You(role)}.",
            var n => $"{Count(n)} lightnings hit {You(role)}.",
        };
    }

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
        => f.Is(0) ? Wall(f) : f.Is(ActionId.Sinblaze, ActionId.FallOfFaithSinsmite, ActionId.BowShock) ? WrongAtTheCharge(f) : TankMistake(f, FruP1CyclonicBreakReview.TrailLands, FruP1UtopianSkyReview.MarkExplodes);

    private Finding? WrongAtTheCharge(Failure f)
    {
        var charge = Enumerable.Range(0, Charges).MinBy(n => MathF.Abs(Hits[n] - f.HitTime));
        var (time, holder) = (f.HitTime, On(charge));
        var living = Living(time);
        var by = Alive(holder, time) ? WhoseFault(time, living, p => Kills(charge, p, living)) : [];
        // Weak from the charge before, on the other side.
        if (by.Count == 0 && charge > 0 && f.Victims.Where(v => WeakToMagic(v, Hits[charge] - 0.3f)).ToList() is { Count: > 0 } weak)
        {
            var before = Living(Hits[charge - 1]);
            by = WhoseFault(Hits[charge - 1], before, p => Struck(charge - 1, p, before).Any(weak.Contains));
            if (by.Count == 0) by = FarthestOff(Hits[charge - 1], before);
            if (by.Count > 0) return In($"Charge {charge}", Said(f, by, charge - 1, Hits[charge - 1], $" It made {You(weak)} weak to the {Nth(charge)} charge, which came right after."));
        }
        if (by.Count == 0) by = FarthestOff(time, living);
        if (by.Count == 0) return DeadBy(time) is { Count: > 0 } dead ? Follows(dead, IsFire(charge) ? $"That left too few people for the {Nth(charge)} charge, which was fire and needs {FireNeeds}." : $"That put two people in the same direction for the {Nth(charge)} charge.") : null;
        return Said(f, by, charge, time, "");
    }

    private Finding Said(Failure f, IReadOnlyList<PartyRole> by, int charge, float time, string then)
    {
        var (holder, who) = (On(charge), by[0]);
        var name = $"the {Nth(charge)} charge, which was {Element(charge)}";
        bool Wrong(PartyRole r) => Vector2.Dot(At(r, time), Outward(charge)) > 1f != (OnTheFirst(r) == OnTheFirst(charge));
        var what = by.All(Wrong) ? $"{You(by)} {Was(by)} on the {(OnTheFirst(who) ? SecondSide : FirstSide)} side for {name}, and {Their(by)} group was {SideOf(who)}."
            : by.Contains(holder) ? $"{You(by)} took {name}, {Ground(At(holder, time))}, away from {Their(by)} group."
            : IsFire(charge) ? Paced(by, time, $"{You(by)} left before {name}, had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way for {name}.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the cone for {name}.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the cone for {name}.")
            : $"{You(by)} {Was(by)} in the same direction from {You(holder)} as somebody else for {name}.";
        var how = IsFire(charge) ? $"The fire goes from the tethered player toward whoever is closest. It needs {FireNeeds} people and got {Around(time, ActionId.Sinblaze).Select(h => h.Hits.Count).FirstOrDefault()}."
            : "The lightning goes from the tethered player toward the three people closest to them, and whoever is in two of those cones dies.";
        if (IsFire(charge) && Around(time, ActionId.Sinblaze).Any(h => h.Hits.Count >= FireNeeds)) how = $"Everyone it hits is weak to the next one for a moment, so nobody can be on both sides.";
        return Blame(time, by, what, $"{how}{(then.Length > 0 ? then : $" It killed {You(f.Victims)}.")}", by.Select(r => ChargeMove(r, charge)));
    }

    // For two people on top of each other, whose cone could go anywhere.
    private IReadOnlyList<PartyRole> FarthestOff(float time, IReadOnlyList<PartyRole> living) => living.Where(r => Off(r, time) > OnSpot).OrderByDescending(r => Off(r, time)).Take(1).ToList();

    // Whom the charge would hit, once for every time, with everyone where the function puts them.
    private List<PartyRole> Struck(int charge, Func<PartyRole, Vector2> p, IReadOnlyList<PartyRole> living)
    {
        var holder = On(charge);
        var closest = living.Where(r => r != holder).OrderBy(r => Vector2.Distance(p(r), p(holder))).ToList();
        if (closest.Count == 0) return [];
        if (IsFire(charge)) return Around(Hits[charge], ActionId.Sinblaze).FirstOrDefault() is { } fire ? living.Where(r => InTheCone(fire, p(holder), p(closest[0]), p(r))).ToList() : [];
        var struck = Around(Hits[charge], ActionId.FallOfFaithSinsmite).FirstOrDefault() is { } sinsmite ? living.Where(r => Vector2.Distance(p(r), p(holder)) <= sinsmite.Radius).ToList() : [];
        if (Around(Hits[charge], ActionId.BowShock).FirstOrDefault() is { } bow)
            foreach (var toward in closest.Take(LightningHits)) struck.AddRange(living.Where(r => r != holder && InTheCone(bow, p(holder), p(toward), p(r))));
        return struck;
    }

    private bool Kills(int charge, Func<PartyRole, Vector2> p, IReadOnlyList<PartyRole> living)
    {
        var struck = Struck(charge, p, living);
        return IsFire(charge) && struck.Count < FireNeeds || struck.GroupBy(r => r).Any(g => g.Count() > 1 || WeakToMagic(g.Key, Hits[charge] - 0.3f));
    }

    private static bool InTheCone(PullHit like, Vector2 from, Vector2 toward, Vector2 target)
        => like.Area is { } area && area.From(new Placement(new Vector3(from.X, 0f, from.Y), 0f).Face(new Vector3(toward.X, 0f, toward.Y))).SignedDistance(new Vector3(target.X, 0f, target.Y)) <= 0f;

    // -- What to do instead --

    private string FaithRule => $"The four tethers get charged in the order they came out. The first and third go {FirstSide}, the second and fourth {SecondSide}. The four without one stay in the order of the line: the two at the {FirstSide} end go {FirstSide}, the other two {SecondSide}. "
        + "Each side gets hit twice. Fire is a cone that four people have to share, so all four stack. Lightning goes to the three closest, so they stand around the tethered one, each in a different direction.";

    private string Beside(Vector2 off) => Strat.FaithRunsNorthToSouth ? off.X > 0f ? "east" : "west" : off.Y > 0f ? "south" : "north";

    private Fix ChargeMove(PartyRole role, int charge)
    {
        var spot = SpotOf(role, Hits[charge]);
        var partner = Everyone.First(r => r != role && Order(r) is { } o && Order(role) is { } mine && o != mine && o % 2 == mine % 2 || Order(role) is null && r == role);
        if (Order(role) is { } own)
        {
            var waits = $"You had the {Nth(own)} tether, so your side was {SideOf(own)}. As soon as you have it, go ";
            var takesIt = Ground(Outward(own) * 5.5f);
            var isNext = $"{SideOf(own)} and wait right behind {You(partner)}";
            var element = IsFire(charge) ? "all four of you stack for it" : "it goes at the three closest, so be straight behind and let the other two take the sides";
            return Do(role, Hits[charge], own < 2
                ? own == charge ? $"{waits}{takesIt}. The others get in place around you, so don't move until you've been charged." : $"{waits}{takesIt}. Once you've been charged, step back behind {You(partner)}, away from the middle. The {Nth(charge)} charge comes out of {Them(partner)}. It was {Element(charge)}, and {element}."
                : own == charge ? $"{waits}{isNext}. Once {You(partner)} {Verb(partner, "have", "has")} been charged, step past {Them(partner)} toward the middle. The others get in place around you there, so don't move until you've been charged." : $"{waits}{isNext}. The {Nth(charge)} charge was {Element(charge)}, and {element}.", FaithRule);
        }
        var others = GroupOf(role).Where(r => Order(r) is null).ToList();
        return Do(role, Hits[charge], $"You had no tether. When the fourth one is out, look at who else has none. This time that was {You(Free.Where(r => r != role))}, and that put you {SideOf(role)}, with {You(others)}. "
            + (IsFire(charge) ? $"The {Nth(charge)} charge was fire, so stack with the others behind {You(On(charge))}: {Ground(spot)}." : $"The {Nth(charge)} charge was lightning, so stand beside {You(On(charge))}, a step to {Their(On(charge))} {Beside(spot - SpotOf(On(charge), Hits[charge]))}, with {You(others)} on the other side of {Them(On(charge))}."), FaithRule);
    }
}

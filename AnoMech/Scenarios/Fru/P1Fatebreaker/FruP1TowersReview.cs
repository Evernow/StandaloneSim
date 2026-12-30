using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// The second Powder Mark Trail, the last line and its towers.
public sealed class FruP1TowersReview(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruP1TankRecord tanks) : FruP1Review(pull, state, strat, tanks)
{
    private const float TrailLands = 122.97f, TowersShow = 128.08f, LineHits = 134.55f, SpreadsAt = 136.25f, Throws = 136.56f, TowersHit = 138.54f, MarkExplodes = 139.08f;
    private const float ThrownFor = 15f, TowerRadius = 4f;
    private static readonly uint[] Lines = [ActionId.BurntStrikeFireTowers, ActionId.BurntStrikeLightningTowers];

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        PowderMarkTrailName, BurnMarkName,
        Name("towers", "Three circles on one side of the arena. The glowing shapes in each show how many people it needs, one to four.", "tower"),
        Name("fire line", "A line of fire from north to south through the middle. A moment later it throws everyone away from it."),
        Name("lightning line", "A line of lightning from north to south through the middle. A moment later it hits again and is much wider."),
        Fatebreaker,
    ];

    protected override string ConesSignal => "";
    private bool IsFire => Rolls.LastLine == FatebreakerElement.Fire;
    private string LineName => IsFire ? "fire line" : "lightning line";
    private string TowerSide => Rolls.TowerSide == Direction.E ? "east" : "west";
    private string TankSide => Rolls.TowerSide == Direction.E ? "west" : "east";
    private Vector2 Tower(int tower) => Flat(FruP1Towers.Tower(Rolls.TowerSide, tower));
    private static string TowerName(int tower) => tower switch { 0 => "north", 1 => "middle", _ => "south" };
    private int? TowerOf(PartyRole role) => role.IsTank() ? null : Strat.TowerFor(role, Rolls.TowerSizes);
    private IReadOnlyList<PartyRole> SoakersOf(int tower) => Everyone.Where(r => TowerOf(r) == tower).ToList();
    private IReadOnlyList<PartyRole> InTower(int tower, Func<PartyRole, Vector2> p) => Living(TowersHit).Where(r => Vector2.Distance(p(r), Tower(tower)) <= TowerRadius).ToList();

    protected override void Describe()
    {
        Fact("Last line", Word(Rolls.LastLine));
        Fact("Towers", $"{TowerSide}, from north to south for {Count(Rolls.TowerSizes[0])}, {Count(Rolls.TowerSizes[1])} and {Count(Rolls.TowerSizes[2])}");
        Fact("Your tower", r => TowerOf(r) is { } t ? $"the {TowerName(t)} one{(SoakersOf(t).Where(o => o != r).ToList() is { Count: > 0 } with ? $", with {You(with)}" : ", alone")}" : "none, you take the mark on the other side");
        TrailStep(TrailLands);
        Step(IsFire ? "Fire line" : "Lightning line", LineHits, $"A line from north to south through the middle. {(IsFire ? "Then it throws everyone away from it." : "Then it hits again, much wider.")}", LineResult);
        Step("Towers", TowersHit, $"Three towers {TowerSide}, and each has to have at least as many people as it shows.", r =>
            Enumerable.Range(0, 3).Where(t => InTower(t, o => At(o, TowersHit)).Contains(r)).Cast<int?>().FirstOrDefault() is { } t ? $"{You(r)} {Was(r)} in the {TowerName(t)} tower, {InTower(t, o => At(o, TowersHit)).Count} in it for {Rolls.TowerSizes[t]}." : $"{You(r)} {Was(r)} in no tower, {Ground(At(r, TowersHit))}.");
        BurnMarkStep(TrailLands, MarkExplodes);
        DrawHim();
        DrawTheMark(TrailLands, MarkExplodes);
        for (var t = 0; t < 3; t++) Circle(TowersShow, TowersHit, Tower(t), TowerRadius, Yellow, $"{Rolls.TowerSizes[t]}");
        foreach (var line in Pull.HitsOf(Lines))
            if (Shape(line, TowersShow, line.Time, IsFire ? Fire : Purple) is { } warning) Draw(warning with { Filled = false });
    }

    private string LineResult(PartyRole role)
        => Around(LineHits, Lines).Any(h => h.Hits.Contains(role)) ? $"The line hit {You(role)}." : !IsFire && Around(SpreadsAt, ActionId.BurnoutTowers).Any(h => h.Hits.Contains(role)) ? $"The wider one hit {You(role)}."
            : IsFire && Alive(role, Throws) ? $"{You(role)} {Was(role)} thrown {(At(role, Throws).X > 0f ? "east" : "west")}." : $"{You(role)} {Was(role)} out of it, {Ground(At(role, LineHits))}.";

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return ThrownIntoTheWall(f) ?? Wall(f);
        if (f.Is(Lines)) return OnTheLine(f, again: false);
        if (f.Is(ActionId.BurnoutTowers)) return OnTheLine(f, again: true);
        return f.Is(ActionId.FireTowerFailure, ActionId.LightningTowerFailure) ? TowerShort(f) : TankMistake(f, TrailLands, MarkExplodes);
    }

    private Finding? OnTheLine(Failure f, bool again) => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} moved in before the {LineName} had hit{(again ? " a second time" : "")}.", $"{You(by)} {Was(by)} still on {Their(by)} way when the {LineName} hit{(again ? " a second time" : "")}.",
            $"{You(by)} {Was(by)} too close to the middle for the {LineName}.", $"{You(by)} {Was(by)} in the {LineName}."),
        LineMove, again ? "It's a lot wider the second time." : "It goes from north to south, straight through the middle.");

    private Finding? ThrownIntoTheWall(Failure f)
    {
        if (Pull.HitsOf(ActionId.BlastburnTowers).FirstOrDefault() is not { } push || f.Time < push.Time || f.Time - push.Time > 2f || !f.Victims.Any(push.Hits.Contains)) return null;
        static Vector2 Landed(Vector2 from) => from + new Vector2(from.X > 0f ? ThrownFor : -ThrownFor, 0f);
        var by = f.Victims.Where(v => Landed(SpotOf(v, push.Time)).Length() < ArenaRadius - 0.5f).ToList();
        return by.Count == 0 ? null : Blame(push.Time, by, $"{You(by)} {Was(by)} too far from the fire line when it threw everyone.",
            $"It throws you {Yalms(ThrownFor)} straight {(At(by[0], push.Time).X > 0f ? "east" : "west")}, and from {Yalms(MathF.Abs(At(by[0], push.Time).X))} away that ends in the wall.", by.Select(LineMove));
    }

    private Finding? TowerShort(Failure f)
    {
        bool Missing(int tower, Func<PartyRole, Vector2> p) => InTower(tower, p).Count < Rolls.TowerSizes[tower];
        var by = WhoseFault(TowersHit, Living(TowersHit), p => Enumerable.Range(0, 3).Any(t => Missing(t, p)));
        var shortOnes = Enumerable.Range(0, 3).Where(t => Missing(t, r => At(r, TowersHit))).ToList();
        if (shortOnes.Count == 0) return null;
        var name = $"the {TowerName(shortOnes[0])} tower";
        if (by.Count == 0) return DeadBy(TowersHit) is { Count: > 0 } dead ? Follows(dead, $"That left {name} short.") : null;
        // Thrown to the wrong side, they had no time to come back.
        var thrown = IsFire ? by.Where(r => !r.IsTank() && At(r, Throws).X * Tower(1).X < 0f).ToList() : [];
        var how = $"It needed {Rolls.TowerSizes[shortOnes[0]]} and got {InTower(shortOnes[0], r => At(r, TowersHit)).Count}. One tower that's short kills everyone.";
        if (thrown.Count == by.Count) return Blame(Throws, by, $"{You(by)} {Was(by)} {TankSide} of the fire line when it threw everyone, and the towers were {TowerSide}.", how, by.Select(TowerMove));
        var other = by.Count == 1 ? Enumerable.Range(0, 3).Where(t => InTower(t, r => At(r, TowersHit)).Contains(by[0])).Cast<int?>().FirstOrDefault() : null;
        return Blame(TowersHit, by, other is { } wrong ? $"{You(by)} {Was(by)} in the {TowerName(wrong)} tower, and {Their(by)} own was the {TowerName(TowerOf(by[0]) ?? shortOnes[0])} one."
            : Paced(by, TowersHit, $"{You(by)} left {name} before it went off.", $"{You(by)} {Was(by)} still on {Their(by)} way to {name} when it went off.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {name}.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {name}."), how, by.Select(TowerMove));
    }

    // -- What to do instead --

    private string TowersRule => $"The towers show how many people each needs, and they're all on one side. The two tanks take the mark on the other side, so the other six fill the towers. {Strat.TowersRule} "
        + (IsFire ? "Fire throws everyone away from the middle line, so you wait right beside it, on the side you want to end up on." : "Lightning hits the middle line twice, and the second time it's much wider, so healers and ranged go straight to their tower, and melee can stay beside the line until it has hit once.");

    private Fix LineMove(PartyRole role)
    {
        var side = role.IsTank() ? TankSide : TowerSide;
        return Do(role, LineHits, $"The towers were {TowerSide}, so {(role.IsTank() ? $"you and {You(OtherTank(role))} go to the other side, {side}" : $"go {side}")} as soon as they appear. " + (IsFire
            ? $"The line was fire, so wait next to it, {Ground(SpotOf(role, LineHits))}. Only when it has hit, step in right beside it. It throws you straight {side}, and from there you land just short of the wall."
            : $"The line was lightning, so {(role.IsTank() ? "wait beside it, and once it has hit, go out toward the wall on your side" : role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB ? "wait beside it, and once it has hit, go straight out to your tower" : "go straight to your tower and stay there")}. The second hit is much wider than the first."), TowersRule);
    }

    private Fix TowerMove(PartyRole role)
    {
        if (TowerOf(role) is not { } mine) return LineMove(role);
        var with = SoakersOf(mine).Where(r => r != role).ToList();
        return Do(role, TowersHit, $"Look at how many people each tower needs. From north to south it was {Rolls.TowerSizes[0]}, {Rolls.TowerSizes[1]} and {Rolls.TowerSizes[2]}, so yours was the {TowerName(mine)} one, {(with.Count > 0 ? $"with {You(with)}" : "alone")}: {Ground(Tower(mine))}. "
            + (IsFire ? $"The line was fire, so wait {TowerSide} of it. When it has hit, step in right beside it, and it throws you to the towers. Then walk into yours." : $"The line was lightning, so go into your tower {(role is PartyRole.MeleeDpsA or PartyRole.MeleeDpsB ? "as soon as it has hit once" : "right away")}.") + " Stay in it until it has gone off.", TowersRule);
    }
}

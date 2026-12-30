using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.Fru.FruConstants;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// The second Cyclonic Break, both lines, the orbs and Bound of Faith.
public sealed class FruP1TurnOfTheHeavensReview(Pull pull, FruP1FatebreakerState state, FruP1FatebreakerMovementAi strat, FruP1TankRecord tanks) : FruP1Review(pull, state, strat, tanks)
{
    public const float Cones = 49.02f;
    private const float LightningLine = 57.43f, LightningSpreads = 59.13f, FireLine = 63.44f, Throws = 65.45f, Orbs = 67.51f, HeldFrom = 68.08f, StacksHit = 71.47f;
    private const float ThrownFor = 15f, OrbsOut = 15f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        CyclonicBreakName,
        Name("Turn of the Heavens", "An image's cast bar, for either fire or lightning. The four orbs of that element blow up big, and the other four small."),
        Name("lightning line", "A line of lightning from west to east through the middle. A moment later it hits again and is much wider."),
        Name("fire line", "A line of fire from north to south through the middle. A moment later it throws everyone away from it."),
        Name("Bound of Faith", "Two images tether two players. Both are held in place a little later, and then each of them is a stack for four."),
        Name("orbs", "Eight balls around the arena, four of fire and four of lightning. One half blows up small and the other half big.", "orb"),
        Name("image", "A copy of the Fatebreaker. It can't be hit, but it attacks.", "images"),
        Fatebreaker,
    ];

    protected override string ConesSignal => "When the image in the middle starts Cyclonic Break";

    private float East => Rolls.SmallOrbs == Direction.E ? 1f : -1f;
    private string SmallSide => East > 0f ? "east" : "west";
    private FatebreakerElement Large => Rolls.TurnOfTheHeavens;
    private FatebreakerElement Small => Large == FatebreakerElement.Fire ? FatebreakerElement.Lightning : FatebreakerElement.Fire;
    private bool Held(PartyRole role) => Rolls.BoundOfFaith.Contains(role);
    private IReadOnlyList<PartyRole> NorthGroup => Strat.NorthInBoundOfFaith(Rolls.BoundOfFaith);
    private bool GoesNorth(PartyRole role) => NorthGroup.Contains(role);
    private IReadOnlyList<PartyRole> GroupOf(PartyRole role) => Everyone.Where(r => r != role && GoesNorth(r) == GoesNorth(role)).ToList();
    private static string Half(bool north) => north ? "north" : "south";
    private string SideOf(PartyRole role, float time) => At(role, time).X > 0f ? "east" : "west";

    protected override void Describe()
    {
        DescribeTheCones(Rolls.SecondCyclonicBreak, Cones, "Cyclonic Break 2");
        Fact("Turn of the Heavens", $"{Word(Large)}, so the {Word(Small)} orbs are small, {SmallSide}");
        Fact("Bound of Faith", r => Held(r) ? $"on you, with {You(Rolls.BoundOfFaith.Where(o => o != r))}" : $"on {You(Rolls.BoundOfFaith)}");
        Fact("Your stack", r => $"{Half(GoesNorth(r))}, with {You(GroupOf(r))}");
        Step("Lightning line", LightningLine, "Lightning from west to east through the middle, and then much wider.", r => LineResult(r, LightningLine, ActionId.BurntStrikeLightning, LightningSpreads, ActionId.Burnout));
        Step("Fire line", FireLine, "Fire from north to south through the middle.", r => LineResult(r, FireLine, ActionId.BurntStrikeFire));
        Step("Knockback", Throws, $"Everyone is thrown away from the fire line. The small orbs are {SmallSide}.", r => $"{You(r)} {Was(r)} thrown {SideOf(r, Throws)}.");
        Step("Orbs", Orbs, $"The {Word(Small)} orbs {SmallSide} blow up small, and the others big.", r => Around(Orbs, ActionId.BrightfireSmall, ActionId.BrightfireLarge).Any(h => h.Hits.Contains(r)) ? $"An orb hit {You(r)}." : $"No orb hit {You(r)}, {Ground(At(r, Orbs))}.");
        Step("Bound of Faith", StacksHit, "Two stacks for four, one on each of the two who were held.", r => Around(StacksHit, ActionId.BoundOfFaithSinsmoke).Where(h => h.Hits.Contains(r)).ToList() switch
        {
            [] => $"{You(r)} {Verb(r, "weren't", "wasn't")} in a stack.",
            [var one] => $"{You(r)} {Was(r)} in {(one.Aimed == r ? "your own" : $"{Your(one.Aimed ?? r)}")} stack, with {one.Hits.Count} in it.",
            _ => $"{You(r)} {Was(r)} in both stacks.",
        });
        DrawTheTurn();
    }

    private string LineResult(PartyRole role, float time, uint line, float again = 0f, uint wider = 0)
        => Around(time, line).Any(h => h.Hits.Contains(role)) ? $"The line hit {You(role)}." : again > 0f && Around(again, wider).Any(h => h.Hits.Contains(role)) ? $"The wider one hit {You(role)}." : $"{You(role)} {Was(role)} out of it, {Ground(At(role, time))}.";

    private void DrawTheTurn()
    {
        foreach (var line in Pull.HitsOf(ActionId.BurntStrikeLightning, ActionId.BurntStrikeFire))
            if (Shape(line, line.Time - 4f, line.Time, line.ActionId == ActionId.BurntStrikeFire ? Fire : Purple) is { } warning) Draw(warning with { Filled = false });
        for (var i = 0; i < 8; i++)
        {
            var at = Bearing(i * 45f) * OrbsOut;
            var small = (i is >= 1 and <= 4) == East > 0f;
            Circle(57.5f, Orbs, at, Natives.Data.Action(small ? ActionId.BrightfireSmall : ActionId.BrightfireLarge)?.EffectRange ?? 0f, (small ? Small : Large) == FatebreakerElement.Fire ? Fire : Purple, small ? "small" : "big");
        }
        var corners = new[] { Bearing(225f) * 19.4f, Bearing(135f) * 19.4f };
        for (var i = 0; i < 2; i++)
        {
            var on = Rolls.BoundOfFaithTarget(i);
            Line(57.42f, HeldFrom, corners[i], on, Fire);
            Tag(57.42f, HeldFrom, on, Fire, "stack");
            Tag(HeldFrom, StacksHit, on, Fire, "held");
        }
    }

    // -- What went wrong --

    protected override Finding? Explain(Failure f)
    {
        if (f.Is(0)) return ThrownIntoTheWall(f) ?? Wall(f);
        if (CyclonicBreakMistake(f, Cones) is { } cones) return cones;
        if (f.Is(ActionId.BurntStrikeLightning, ActionId.Burnout)) return InTheLightning(f);
        if (f.Is(ActionId.BurntStrikeFire)) return InTheFire(f);
        if (f.Is(ActionId.BrightfireSmall, ActionId.BrightfireLarge)) return InAnOrb(f);
        if (f.Is(ActionId.BoundOfFaithSinsmoke)) return HeldInTheWrongPlace(f) ?? SharedHit(f, 4, "Bound of Faith", FaithMove);
        return f.Is(ActionId.FatedBurnMark) && Rolls.BoundOfFaith.Where(r => !Alive(r, f.HitTime)).ToList() is { Count: > 0 } dead
            ? Follows(dead, "Whoever is tethered for Bound of Faith takes everyone with them if they die before their stack.") : null;
    }

    private Finding? InTheLightning(Failure f)
    {
        var wider = f.Is(ActionId.Burnout);
        return Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place {(wider ? "before the lightning line had hit a second time" : "before the lightning line had hit")}.",
                $"{You(by)} {Was(by)} still on {Their(by)} way when the lightning line hit{(wider ? " a second time" : "")}.", $"{You(by)} {Was(by)} too close to the middle for the lightning line.", $"{You(by)} {Was(by)} in the lightning line."),
            PoleMove, wider ? "It's a lot wider the second time, and reaches almost to the waymarks." : "It goes from west to east, straight through the middle.");
    }

    private Finding? InTheFire(Failure f) => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} moved to the middle before the fire line had hit.", $"{You(by)} {Was(by)} still on the fire line when it hit.", $"{You(by)} stood on the fire line.", $"{You(by)} {Was(by)} on the fire line."),
        FireMove, "It goes from north to south, straight through the middle.");

    private PullHit? Push => Pull.HitsOf(ActionId.Blastburn).FirstOrDefault();

    private Finding? ThrownIntoTheWall(Failure f)
    {
        if (Push is not { } push || f.Time < push.Time || f.Time - push.Time > 2f || !f.Victims.Any(push.Hits.Contains)) return null;
        var by = f.Victims.Where(v => Landed(SpotOf(v, push.Time)).Length() < ArenaRadius - 0.5f).ToList();
        return by.Count == 0 ? null : Blame(push.Time, by, $"{You(by)} {Was(by)} too far from the fire line when it threw everyone.",
            $"It throws you {Yalms(ThrownFor)} straight {(At(by[0], push.Time).X > 0f ? "east" : "west")}, and from {Yalms(MathF.Abs(At(by[0], push.Time).X))} away that ends in the wall.", by.Select(ThrowMove));
    }

    private static Vector2 Landed(Vector2 from) => from + new Vector2(from.X > 0f ? ThrownFor : -ThrownFor, 0f);

    private Finding? InAnOrb(Failure f)
    {
        var wrongSide = Push is { } push ? f.Victims.Where(v => Off(v, push.Time) > OnSpot && At(v, push.Time).X * East < 0f && Alive(v, push.Time)).ToList() : [];
        if (wrongSide.Count > 0)
            return Blame(Push!.Time, wrongSide, $"{You(wrongSide)} {Was(wrongSide)} {SideOf(wrongSide[0], Push.Time)} of the fire line when it threw everyone.",
                $"The {Word(Large)} orbs are on that side, and they blow up big. There's nowhere left to stand.", wrongSide.Select(ThrowMove));
        return Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place before the orbs had blown up.", $"{You(by)} {Was(by)} still on {Their(by)} way out of an orb when it blew up.", $"{You(by)} {Was(by)} in an orb when it blew up.", $"{You(by)} {Was(by)} in an orb when it blew up."),
            OrbMove, f.Is(ActionId.BrightfireSmall) ? "The small ones leave room between them, but only just." : "The big ones fill their whole half.");
    }

    // Held in place a while before the stack, so that's when it was decided.
    private Finding? HeldInTheWrongPlace(Failure f)
    {
        if (f.Hit.Aimed is not { } holder || f.Hit.Hits.Count >= 4 || !Alive(holder, f.HitTime) || Off(holder, HeldFrom) <= 2f || Off(holder, f.HitTime) <= 2f) return null;
        return Blame(HeldFrom, [holder], $"{You(holder)} {Was(holder)} held in place {Ground(At(holder, HeldFrom))}, away from {Their(holder)} group.",
            $"Whoever is tethered can't move once Bound of Faith holds them. The stack needs 4 people and got {f.Hit.Hits.Count}.", FaithMove(holder));
    }

    // -- What to do instead --

    private bool StartsNorth(PartyRole role) => SpotOf(role, LightningLine).Y < 0f;

    private string OrbsRule => $"Turn of the Heavens says which element is big. This time it was {Word(Large)}, so all four {Word(Large)} orbs blew up big, and the side with the {Word(Small)} orbs was the safe one: {SmallSide}. The lightning line comes first, so everyone waits far north or far south of it. Then comes the fire line, which throws everyone away from it. So you go around it on the safe side, and step in next to it once it has hit.";

    private Fix PoleMove(PartyRole role)
        => Do(role, LightningLine, $"When the last cones have hit, go {Half(StartsNorth(role))}, {Ground(SpotOf(role, LightningLine))}, and stay that far out until the lightning line has hit twice. The second hit is much wider. While you wait, you can already move over toward the small orbs, {SmallSide}. Then come in.", OrbsRule);

    private Fix FireMove(PartyRole role)
        => Do(role, FireLine, $"When the lightning line has hit a second time, go toward the small orbs, the {Word(Small)} ones {SmallSide}, and stop {Ground(SpotOf(role, FireLine))}. That's next to the fire line and not on it. Only when it has hit, step in right beside it.", OrbsRule);

    private Fix ThrowMove(PartyRole role)
        => Do(role, Throws, $"The small orbs were the {Word(Small)} ones, {SmallSide}. As soon as the fire line has hit, step in right beside it, still {SmallSide} of it, about a step from the middle. It throws you straight {SmallSide}, and from there you land just short of the wall.", OrbsRule);

    private Fix OrbMove(PartyRole role)
        => Do(role, Orbs, $"When you land after the knockback, take a few steps back in, {Ground(SpotOf(role, Orbs))}, and stop between the two small orbs there. As soon as they have blown up, go in to your stack.", OrbsRule);

    private Fix FaithMove(PartyRole role)
    {
        var place = Ground(SpotOf(role, StacksHit));
        return Do(role, StacksHit, Held(role) ? $"You were tethered, so your stack is wherever you're held. As soon as the orbs have blown up, go in {place}. You'll be held there a moment later, and your group comes to you."
                : $"Your stack was the {Half(GoesNorth(role))} one. As soon as the orbs have blown up, go in {place}, to {You(GroupOf(role).Where(Held))}. {(GroupOf(role).Any(Held) ? "They can't move anymore, so stand right on them." : "")}".Trim(),
            $"One of the two tethered players stacks north and the other south, and each stack needs four. {StacksRule}");
    }

    private string StacksRule => $"This time that was {You(NorthGroup)} north, and {You(Everyone.Except(NorthGroup))} south.";
}

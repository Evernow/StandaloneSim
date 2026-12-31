using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using static AnoMech.Core.Game.Review.Voice;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Split = AnoMech.Scenarios.M12s.M12sSplitStage;
using Times = AnoMech.Scenarios.M12s.M12sIdyllicDream;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sIdyllicDreamReview(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float TiedAt = 270.67f, CopiesGo = 281.77f, ThreeAim = 295.07f, CopiesAreBack = 300.37f, EightShow = 314.6f, ConesAt = 329.37f, VisionEnds = 349.63f, EightAreBack = 354.89f;
    private const float KickReach = 10f, SlamReach = 5f, BurstReach = 20f, LightReach = 6f, KilledOutsideAfter = 1.21f, NearTheirs = 6f;
    private const float AtTheEdge = 16.5f, JustBeforeTheSplit = Times.SplitsAt - 0.05f;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        LindwurmII,
        Name("boss clone", "A copy of Lindwurm II. It can't be hit, but it attacks.", "boss clones"),
        Name("player clone", "A copy of a player, on one of eight places around him. Where yours stands decides which tether you take.", "player clones"),
        Name("defamation", "A huge circle on whoever has it. It kills everyone else within 20 yalms.", "defamations"),
        Name("group", "The four who stack together in this part. Your tether decides it, not your light party.", "groups"),
        Name("platform", "What's left of the stage while it's split: a round one in the west and one in the east.", "platforms"),
        Name("Twisted Vision", "His cast before the scenery changes. Whatever he showed before the change happens after it."),
        Name("Snaking Kick", "A circle of 10 yalms around the boss clone that uses it."),
        Name("Power Gusher", "Two cones, each a quarter of the stage: to the boss clone's left and right, or ahead of it and behind it."),
        Name("Lindwurm's Meteor", "A big hit on everyone. Right after it, the stage splits."),
        Name("Arcadian Arcanum", "A circle of 6 yalms on two people on each platform: either all tanks and healers, or all DPS."),
        Name("sign", "The marker over your head. In One Ace everyone marks themselves, by where they stand after the swap, and the sign says what they do from then on.", "signs", "Attack 1", "Attack 2", "Attack 3", "Attack 4", "Bind 1", "Bind 2", "Ignore 1", "Ignore 2"),
    ];

    private M12sDream Dream => State.Objects.Dream;
    private IdyllicDreamPlan Plan => State.Plans.IdyllicDream;

    // -- Whose is what --

    private static readonly string[] Place = [.. Octants];
    private static string Kind(bool slams) => slams ? "stack" : "defamation";
    private static string Side(bool east) => east ? "east" : "west";
    private bool Slams(int place) => M12sDream.Slams(Rolls, place);
    private int? CopyOf(PartyRole role) => M12sDream.CopyOf(Rolls, role);
    private int? OwnOf(PartyRole role) => CopyOf(role) is { } copy ? M12sDreamPlans.LindschratOf(Plan, copy, Rolls.CardinalsHoldStacks) : null;
    private int? GotOf(PartyRole role) => Array.IndexOf(Dream.After, role) is >= 0 and var place ? place : null;
    private int TetherOf(PartyRole role) => GotOf(role) ?? OwnOf(role) ?? 0;
    private bool IsEast(PartyRole role) => TetherOf(role) < 4;
    private PartyRole? HolderOf(int place) => Everyone.Where(r => Pull.Seats[(int)r] is not null && TetherOf(r) == place).Cast<PartyRole?>().FirstOrDefault();
    private IReadOnlyList<PartyRole> GroupOf(PartyRole role) => Everyone.Where(r => r != role && Pull.Seats[(int)r] is not null && IsEast(r) == IsEast(role)).ToList();
    private static bool IsWestPlatform(PartyRole role) => role.IsFirstOfItsPair();
    private static IReadOnlyList<PartyRole> OnPlatformWith(PartyRole role) => Everyone.Where(r => r != role && IsWestPlatform(r) == IsWestPlatform(role)).ToList();

    // Two across from each other go off together. Stacks and defamations take turns.
    private static int RoundOf(int place) => place % 4;
    private float HitsAt(int round) => Slams(round) ? Times.SlamsAt[round] : Times.BurstsAt[round];
    // To the frame, so that what went wrong and the way out of it look at the same moment.
    private float StruckAt(int round) => Around(HitsAt(round), Slams(round) ? ActionId.HeavySlamVision : ActionId.ManaBurstVision).Select(h => (float?)h.Time).FirstOrDefault() ?? HitsAt(round);
    private int RoundAt(float time, bool slams) => Enumerable.Range(0, 4).Where(r => Slams(r) == slams).OrderBy(r => MathF.Abs(HitsAt(r) - time)).First();
    private string RoundName(int round) => $"the {Nth(round / 2)} {Kind(Slams(round))}s";
    private bool Bursts(PartyRole role, int round) => !Slams(round) && RoundOf(TetherOf(role)) == round;

    // In the plan, except that Caro uptime's stacks are nearer to south in some pulls than in others.
    private (Vector2 Stack, Vector2 Burst, Vector2 Waits) PlacesOf(bool east, int round)
    {
        var (stack, burst, waits) = M12sDreamPlans.PlacesOf(Plan, east, StackedAt(round));
        return (Flat(stack), Flat(burst), Flat(waits));
    }

    private float StackedAt(int round)
    {
        foreach (var last in new[] { round, round - 1 }.Where(r => r >= 0 && Slams(r)))
            if (HolderOf(last) is { } holder && HitsAt(last) <= Pull.End && Alive(holder, HitsAt(last))) return SpotOf(holder, HitsAt(last)).Y;
        return 2.6f;
    }

    private Vector2 PlaceIn(int round, PartyRole role, int? seenFrom = null) => PlacesOf(IsEast(role), seenFrom ?? round) is var at && Slams(round) ? at.Stack : Bursts(role, round) ? at.Burst : at.Waits;

    // The Lindschrat with cones ahead and behind; only beside it is free.
    private bool SafeIsNorth => M12sDream.StraightStands(Rolls).Z < 0f;
    private string SafeHalf => SafeIsNorth ? "north" : "south";
    private string OtherHalf => SafeIsNorth ? "south" : "north";
    private Vector2 Corner(bool east) => new(east ? 10.7f : -10.7f, SafeIsNorth ? -9.6f : 9.6f);
    private string CornerName(bool east) => $"{SafeHalf}{Side(east)}";

    private static Vector2 OnPlatform(bool west) => new(west ? -Split.PlatformsAt : Split.PlatformsAt, 0f);
    private static bool IsOnA(Vector2 at) => MathF.Min(Vector2.Distance(at, OnPlatform(true)), Vector2.Distance(at, OnPlatform(false))) <= Split.PlatformRadius;
    private static Vector2 RingOf(PartyRole role) => Flat(Split.Towers[M12sIdyllicTowersWalks.Own(role)]);
    // With him in front of you.
    private static string RingName(PartyRole role) => role.IsTank() ? "front left" : role.IsMelee() ? "front right" : role.IsHealer() ? "back left" : "back right";

    // -- What it was --

    protected override void Describe()
    {
        Fact("Your player clone", r => CopyOf(r) is { } copy ? $"{Marked(copy)}, so you take the {TetherByCopy(copy)}" : null);
        if (Plan == IdyllicDreamPlan.OneAce) Fact("Your sign", SignOf);
        Fact("Safe from the cones", $"{CornerName(false)} and {CornerName(true)}");
        Fact("Your tether", r => GotOf(r) is not { } got ? null : $"the {Kind(Slams(got))} from the {Place[got]} boss clone{(OwnOf(r) is { } own && own != got ? $". The one for your place was the {Kind(Slams(own))} from the {Place[own]} one" : "")}");
        Fact("Your group", r => GotOf(r) is null ? null : $"{Side(IsEast(r))}, with {You(GroupOf(r))}");
        Fact("The order", $"{Kind(Slams(0))}s first, then {Kind(Slams(1))}s, and both once more");

        Step("Player clones", TiedAt, "Eight player clones, one tied to each player.", r => CopyOf(r) is { } copy ? $"{Your(r)} player clone was {Place[copy]}." : "");
        Step("Tethers", Times.LocksAt + 0.1f, "Eight boss clones with a tether each, four stacks and four defamations. From here on nobody can take them over anymore.", r => GotOf(r) is { } got ? $"{You(r)} had the {Kind(Slams(got))} from the {Place[got]} boss clone{(got == OwnOf(r) ? "" : $", and it should have been the {Kind(Slams(OwnOf(r) ?? got))} from the {Place[OwnOf(r) ?? got]} one")}." : $"{You(r)} had no tether.");
        Step("Cones", ConesAt, $"The three boss clones do what they showed before. Only the {CornerName(false)} and the {CornerName(true)} are free.", r => Around(ConesAt, ActionId.PowerGusher, ActionId.SnakingKickCircle).Any(h => h.Hits.Contains(r)) ? $"They hit {You(r)}, {Ground(At(r, ConesAt))}." : $"{You(r)} {Was(r)} out of them, {Ground(At(r, ConesAt))}.");
        Step("The split", Times.SplitsAt, "The middle of the stage falls away. Two platforms are left, west and east.", r => IsOnA(At(r, Times.SplitsAt)) ? $"{You(r)} {Was(r)} on the {Side(At(r, Times.SplitsAt).X > 0f)} platform." : $"{You(r)} {Was(r)} on neither platform.");
        Step("Arcadian Arcanum", Times.ArcanumAt, "A circle on two people on each platform.", LightResult);
        Step("The way back", Times.IsWholeAt, "The middle of the stage is back, and so are the eight boss clones with their tethers.", r => $"{You(r)} {Was(r)} {Ground(At(r, Times.IsWholeAt))}.");
        for (var i = 0; i < 4; i++)
        {
            var round = i;
            Step($"{(Slams(round) ? "Stacks" : "Defamations")} {round / 2 + 1}", HitsAt(round), What(round), r => Slams(round) ? StackResult(r, round) : BurstResult(r, round));
        }
        DrawTheDream();
    }

    private string What(int round) => (HolderOf(round), HolderOf(round + 4)) is ({ } east, { } west) ? Slams(round) ? $"Two stacks, one for the east group on {You(east)}, and one for the west group on {You(west)}." : $"Two defamations, one on {You(east)} and one on {You(west)}. Everyone else keeps away from both."
        : Slams(round) ? "Two stacks, one for each group." : "Two defamations. Everyone else keeps away from both.";

    private string LightResult(PartyRole role) => Around(Times.ArcanumAt, ActionId.ArcadianArcanum).Where(h => h.Hits.Contains(role)).ToList() switch
    {
        [] => $"None hit {You(role)}.",
        [var one] when one.Aimed == role => $"{You(role)} had one.",
        var on => $"The one on {You(on.First(h => h.Aimed != role).Aimed!.Value)} hit {You(role)} too.",
    };

    private string StackResult(PartyRole role, int round) => Around(HitsAt(round), ActionId.HeavySlamVision).Where(h => h.Hits.Contains(role)).ToList() switch
    {
        [] => $"{You(role)} {Verb(role, "weren't", "wasn't")} in a stack, {Ground(At(role, HitsAt(round)))}.",
        [var one] => $"{You(role)} {Was(role)} in the {Side(PlaceOf(one) < 4)} group's stack, with {one.Hits.Count} in it.",
        _ => $"Both stacks hit {You(role)}.",
    };

    // It comes down on a spot, not on a person.
    private static int PlaceOf(PullHit slam) => Direction.Snap(new Vector3(slam.Caster.X, 0f, slam.Caster.Y)).Index();

    private string BurstResult(PartyRole role, int round)
        => Around(HitsAt(round), ActionId.ManaBurstVision).FirstOrDefault(h => h.Hits.Contains(role) && h.Aimed != role) is { Aimed: { } from } ? $"The one on {You(from)} hit {You(role)}."
            : Bursts(role, round) ? $"{Your(role)} own went off {Ground(At(role, HitsAt(round)))}." : $"Neither hit {You(role)}, {Ground(At(role, HitsAt(round)))}.";

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.PowerGusher or ActionId.SnakingKickCircle => Orange,
        ActionId.HeavySlamVision => Yellow,
        ActionId.ManaBurstVision => Purple,
        ActionId.ArcadianArcanum => Light,
        _ => null,
    };

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.Is(ActionId.PowerGusher, ActionId.SnakingKickCircle)) return InTheCones(f);
        if (f.Is(ActionId.ArcadianArcanum)) return TwoInOneCircle(f);
        if (f.Is(ActionId.HeavySlamVision)) return AtTheStacks(f);
        return f.Is(ActionId.ManaBurstVision) ? AtTheDefamations(f) : null;
    }

    private Finding? InTheCones(Failure f)
    {
        var kick = f.Is(ActionId.SnakingKickCircle);
        var how = kick ? $"The boss clone in the middle kicks everyone within {Yalms(KickReach)}, just as it showed." : $"The boss clones hit exactly where they showed it. The {OtherHalf} one covers its whole half to the left and right, and the {SafeHalf} one hits straight through the middle.";
        var wrong = f.Victims.Where(v => At(v, f.HitTime) is var at && MathF.Abs(at.X) > 4f && MathF.Abs(at.Y) > 4f && at.Y < 0f != SafeIsNorth).ToList();
        if (wrong.Count == f.Victims.Count) return Blame(f.HitTime, wrong, $"{You(wrong)} {Was(wrong)} in the {OtherHalf} for the cones, and the free corners were {SafeHalf}.", how, wrong.Select(r => CornerMove(r, f.HitTime)));
        return Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} corner before the cones had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} corner when the {(kick ? "kick" : "cones")} hit.",
            kick ? $"{You(by)} {Was(by)} too close to the middle for the kick." : $"{You(by)} stood in one of the cones.", kick ? $"{You(by)} {Was(by)} in the kick." : $"{You(by)} {Was(by)} in the cones."), r => CornerMove(r, f.HitTime), how);
    }

    protected override Finding? Fell(Failure f)
    {
        if (f.Time < Times.SplitsAt - 0.05f || f.Time > Times.IsWholeAt + 0.05f) return OverTheEdge(f);
        var by = f.Victims;
        if (by.All(IsAcross)) return OnTheOtherPlatform(f.Time, by, "There's no way across while the middle is missing.");
        if (f.Time < Times.SplitsAt + 0.25f)
            return Blame(Times.SplitsAt, by, Paced(by, JustBeforeTheSplit, $"{You(by)} left {Their(by)} platform just before the stage split.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} platform when the stage split.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} on a platform when the stage split.", $"{You(by)} {Verb(by, "weren't", "wasn't")} on a platform when the stage split."), "Only the two platforms are left of the floor, and whoever stands anywhere else falls.", by.Select(PlatformMove));
        return f.Time > VisionEnds && by.All(v => MathF.Abs(At(v, f.Time).X) < Split.PlatformsAt)
            ? In("The way back", Blame(f.Time, by, $"{You(by)} left {Their(by)} platform before the middle of the stage was back.", "There's nothing between the two platforms until then.", by.Select(BackMove)))
            : Blame(f.Time, by, $"{You(by)} walked off {Their(by)} platform.", "There's nothing around the two platforms while the stage is split, not even between them.", by.Select(StayMove));
    }

    private bool IsAcross(PartyRole role) => new[] { JustBeforeTheSplit, Times.SplitsAt }.Any(t => IsOnA(At(role, t)) && At(role, t).X < 0f != IsWestPlatform(role));

    private Finding? OnTheOtherPlatform(float time, IReadOnlyList<PartyRole> by, string how)
        => In("The split", Blame(time, by, $"{You(by)} {Was(by)} on the {Side(IsWestPlatform(by[0]))} platform when the stage split, and {Their(by)} own is the {Side(!IsWestPlatform(by[0]))} one.", how, by.Select(PlatformMove)));

    private Finding? TwoInOneCircle(Failure f)
    {
        // Two who swapped are fine there.
        var over = Living(Times.ArcanumAt).Where(r => At(r, Times.ArcanumAt).X < 0f != IsWestPlatform(r)).ToList();
        var astray = over.Select(IsWestPlatform).Distinct().Count() == 1 ? f.Victims.Where(over.Contains).ToList() : [];
        if (astray.Count > 0)
        {
            var others = f.Victims.Except(astray).ToList();
            return OnTheOtherPlatform(Times.ArcanumAt, astray, $"By Arcadian Arcanum, everyone has to be on the one of their own light party, and whoever isn't dies.{(others.Count > 0 ? $" The circle on {You(astray)} also killed {You(others)}." : "")}");
        }
        var onTwo = Around(f.HitTime, ActionId.ArcadianArcanum).SelectMany(h => h.Hits.Where(r => h.Aimed is { } on && r != on && (f.Victims.Contains(r) || f.Victims.Contains(on))).Select(r => (On: h.Aimed!.Value, Hit: r))).ToList();
        foreach (var (on, hit) in onTwo)
        {
            var by = WhoseFault(f.HitTime, [on, hit], p => Vector2.Distance(p(on), p(hit)) <= LightReach + Edge);
            if (by.Count == 0) continue;
            var other = by.Count > 1 ? (PartyRole?)null : by[0] == on ? hit : on;
            var how = by.All(r => r == on) ? $"Its circle hits everyone within {Yalms(LightReach)} of whoever it's on, and whoever brings it to someone else dies with them." : $"Its circle hits everyone within {Yalms(LightReach)} of whoever it's on, and only they live through it.";
            return Blame(f.HitTime, by, other is not { } near ? $"{You(by)} {Was(by)} too close to each other for Arcadian Arcanum."
                : Paced(by, f.HitTime, $"{You(by)} left {Their(by)} ring before Arcadian Arcanum had hit, and got too close to {You(near)}.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} ring when Arcadian Arcanum hit, too close to {You(near)}.",
                    $"{You(by)} stood too close to {You(near)} for Arcadian Arcanum.", $"{You(by)} {Was(by)} too close to {You(near)} for Arcadian Arcanum."), how, by.Select(r => RingMove(r, f.HitTime)));
        }
        return null;
    }

    // Outside both of them, nothing hit them: they die a moment after the two have.
    private Finding? AtTheStacks(Failure f)
    {
        var round = RoundAt(f.Hits.Count > 0 ? f.HitTime : f.Time - KilledOutsideAfter, slams: true);
        var stacks = Around(HitsAt(round), ActionId.HeavySlamVision);
        var time = StruckAt(round);
        var holders = new[] { HolderOf(round), HolderOf(round + 4) }.OfType<PartyRole>().ToList();
        var gone = holders.Where(h => !Alive(h, time)).ToList();
        var name = RoundName(round);
        if (gone.Count > 0) return Follows(gone, $"With {You(gone)} dead, one of {name} came down in the middle, away from its group.");

        bool Out(PartyRole role, Func<PartyRole, Vector2> p) => holders.All(h => Vector2.Distance(p(role), p(h)) > SlamReach - Edge);
        if (f.Hits.Count == 0)
        {
            if (f.Victims.All(holders.Contains)) return Astray(time, round, f.Victims, holders, $"The others of {Their(f.Victims)} group had nothing to stand in then, and whoever takes the stack away from them dies.");
            return f.Victims.All(v => !Out(v, r => At(r, time))) ? Astray(time, round, f.Victims, holders, $"That group already had everyone it needed, and {Their(f.Victims)} own was one short. Whoever ends up in the wrong stack like that dies.")
                : Astray(time, round, f.Victims, holders, "Everyone has to be in one of the two, and whoever is in neither dies.");
        }

        var twice = stacks.Where(h => h.Hits.Contains(f.Victim)).ToList();
        if (twice.Count > 1)
        {
            var by = WhoseFault(time, holders.Concat(f.Victims), p => f.Victims.Any(v => holders.All(h => Vector2.Distance(p(v), p(h)) <= SlamReach + Edge)));
            if (by.Count == 0) return null;
            var how = $"Both hit {You(f.Victims)}, and the second one kills.";
            var brought = by.Where(holders.Contains).ToList();
            return brought.Count > 0 ? Blame(time, by, $"{You(brought)} brought {Their(brought)} stack onto the other one.", how, by.Select(r => StackMove(r, round)))
                : Blame(time, by, $"{You(by)} stood between the two groups for {name}, in both stacks.", how, by.Select(r => StackMove(r, round)));
        }

        if (HolderOf(PlaceOf(f.Hit)) is not { } holder) return null;
        IReadOnlyList<PartyRole> In(Func<PartyRole, Vector2> p) => Living(time).Where(r => Vector2.Distance(p(r), p(holder)) <= SlamReach - Edge).ToList();
        var missing = WhoseFault(time, Living(time), p => In(p) is var here && here.Count < 3 && !here.All(r => r.IsTank()));
        if (missing.Count == 0) return DeadBy(time) is { Count: > 0 } dead ? Follows(dead, $"That left too few people for {name}. Each needs three.") : null;
        return Astray(time, round, missing, holders, f.Hit.Hits.Count == 1 ? "It hits too hard for one alone. Each stack needs three people." : $"Each stack needs 3 people, and this one got {f.Hit.Hits.Count}.");
    }

    private Finding Astray(float time, int round, IReadOnlyList<PartyRole> by, IReadOnlyList<PartyRole> holders, string how)
    {
        var name = RoundName(round);
        var carried = by.Where(holders.Contains).ToList();
        if (carried.Count > 0 && carried.Count == by.Count)
            return Blame(time, by, Paced(by, time, $"{You(by)} had the stack and left {Their(by)} group before it hit.", $"{You(by)} had the stack and {Was(by)} still on {Their(by)} way to {Their(by)} group when it hit.",
                $"{You(by)} had the stack and {Was(by)} away from {Their(by)} group, {Ground(At(by[0], time))}.", $"{You(by)} had the stacks and {Verb(by, "weren't", "wasn't")} with {Their(by)} groups."), how, by.Select(r => StackMove(r, round)));
        var other = by.Count == 1 && holders.Where(h => IsEast(h) != IsEast(by[0])).Any(h => Apart(h, by[0], time) <= SlamReach);
        var theirs = $"the {Side(!IsEast(by[0]))} group's";
        return Blame(time, by, other ? Paced(by, time, $"{You(by)} left {Their(by)} stack before it had hit, and went into {theirs}.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} stack when it hit, and in {theirs} instead.",
                $"{You(by)} {Was(by)} in {theirs} stack, and {Their(by)} tether was {(IsEast(by[0]) ? "an east" : "a west")} one.", $"{You(by)} {Was(by)} in {theirs} stack, and {Their(by)} tether was {(IsEast(by[0]) ? "an east" : "a west")} one.")
            : Paced(by, time, $"{You(by)} left {Their(by)} stack before it had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} stack when it hit.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} stack for {name}.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} stack for {name}."), how, by.Select(r => StackMove(r, round)));
    }

    private Finding? AtTheDefamations(Failure f)
    {
        var round = RoundAt(f.HitTime, slams: false);
        var time = StruckAt(round);
        var on = Around(time, ActionId.ManaBurstVision).Where(h => h.Aimed is not null && h.Hits.Any(r => r != h.Aimed && f.Victims.Contains(r))).ToList();
        if (on.Count == 0) return null;
        var holders = on.Select(h => h.Aimed!.Value).ToList();
        var by = WhoseFault(time, holders.Concat(f.Victims), p => holders.Any(h => f.Victims.Any(v => v != h && Vector2.Distance(p(v), p(h)) <= BurstReach + Edge)));
        if (by.Count == 0) return null;
        var carried = by.Where(r => Bursts(r, round)).ToList();
        var how = carried.Count == by.Count ? $"A defamation hits everyone within {Yalms(BurstReach)} of whoever has it, and whoever brings it to the others dies with them." : $"A defamation hits everyone within {Yalms(BurstReach)} of whoever has it, and only they live through it.";
        var wrong = $"{You(by)} had a defamation and {Verb(by, "weren't", "wasn't")} far enough out, {Ground(At(by[0], time))}.";
        if (by.Count == 1 && Vector2.Distance(At(by[0], time), PlacesOf(!IsEast(by[0]), round).Burst) < NearTheirs) wrong = $"{You(by)} took {Their(by)} defamation out {Ground(At(by[0], time))}, where the {Side(!IsEast(by[0]))} group's goes.";
        if (carried.Count == by.Count)
            return Blame(time, by, Paced(by, time, $"{You(by)} went back in before {Their(by)} defamation had gone off.", $"{You(by)} {Was(by)} still on {Their(by)} way out when {Their(by)} defamation went off.",
                wrong, $"{You(by)} had the defamations and {Verb(by, "weren't", "wasn't")} far enough out."), how, by.Select(r => BurstMove(r, round)));
        var near = holders.Except(by).ToList() is { Count: > 0 } others ? You(others) : "whoever had one";
        return Blame(time, by, Paced(by, time, $"{You(by)} left {Their(by)} place before {RoundName(round)} had gone off.", $"{You(by)} {Was(by)} still on {Their(by)} way when {RoundName(round)} went off, too close to {near}.",
            $"{You(by)} {Was(by)} too close to {near} for {RoundName(round)}.", $"{You(by)} {Was(by)} too close to {near} for {RoundName(round)}."), how, by.Select(r => Bursts(r, round) ? BurstMove(r, round) : WaitMove(r, round)));
    }

    // Being there and leaving, being on the way, and being somewhere else each need their own advice.
    private T Which<T>(PartyRole role, float time, T early, T late, T away) => LeftEarly(role, time) ? early : OnTheWay(role, time) ? late : away;

    // -- What to do instead: the cones and the platforms --

    private string ConesRule => "Long before the tethers come, three boss clones stand in the north, in the middle and in the south, and show on the floor what they'll do. Look at the north one. If it aims to its left and right, it covers the whole north, and the free corners are south. If it aims ahead and behind, that only goes through the middle, and the corners beside it are free. The south one always does the other of the two. The one in the middle kicks in a circle, and it stands a little south of him, so in the south you have to be farther out than in the north.";

    private Fix CornerMove(PartyRole role, float time)
    {
        var (at, east) = (At(role, time), At(role, time).X > 0f);
        var corner = Ground(Corner(east));
        var free = $"The {SafeHalf} boss clone was the one with the cones ahead and behind, so the free corners were beside it: {Ground(Corner(false))}, and {Ground(Corner(true))}.";
        const string Leaves = "When the bar for Twisted Vision is full, nobody can take your tether anymore";
        var goes = $"{free} {Leaves}. Go to the closer one right then, and stay there until the cones have hit.";
        var said = at.Y < 0f != SafeIsNorth ? goes
            : Which(role, time, $"Your corner was right: {corner}. Stay in it until you've seen the cones and the kick hit, and only then go back to him.",
                $"You were going to the right corner: {corner}. Leave a little sooner. {Leaves}, so there's nothing left to wait for at your boss clone.",
                MathF.Abs(at.X) < 3f ? goes : $"You were in the right half, but go farther into the corner: {corner}. There you're past the kick in the middle and beside the cones that go straight through. {Leaves}, so go right then, and stay until the cones have hit.");
        return Do(role, time, said, ConesRule) with { Pictures = [WholeFloor("What they showed", "You were at the X.", Corner(east), WhatTheThreeDo(Orange, filled: true), [BigX(at)])] };
    }

    private string PlatformsRule => $"The stage splits right after Lindwurm's Meteor, and the platforms go by light party, not by the tethers: {You(Everyone.Where(IsWestPlatform))} west, and {You(Everyone.Where(r => !IsWestPlatform(r)))} east. He stays in the gap and is big enough to be hit from both.";

    private string MyPlatform(PartyRole role) => $"Your platform is the {Side(!IsWestPlatform(role))} one, with {You(OnPlatformWith(role))}.";

    private Fix PlatformMove(PartyRole role)
    {
        var (side, time) = (Side(!IsWestPlatform(role)), JustBeforeTheSplit);
        var other = IsAcross(role);
        var move = $"{MyPlatform(role)} When the cones have hit, leave your corner and go to his {side} side, right next to him. {(IsWestPlatform(role) == At(role, ConesAt).X < 0f || other ? "" : "You dodged the cones on the other side, so cross over right away. ")}Be there before Lindwurm's Meteor hits everyone, because the middle falls away right after it.";
        var said = other ? move : Which(role, time, $"{MyPlatform(role)} You were already on it, so stay there. Lindwurm's Meteor hits everyone first, and the middle falls away right after it.",
            $"{MyPlatform(role)} You were going the right way, but leave sooner: as soon as the cones have hit. Lindwurm's Meteor hits everyone first, and the middle falls away right after it, so be there before the meteor.",
            move);
        return Do(role, time, said, PlatformsRule) with { Pictures = [WholeFloor("What is left of the floor", "You were at the X.", new Vector2(IsWestPlatform(role) ? -7.5f : 7.5f, 0f), ThePlatforms, [BigX(At(role, time))])] };
    }

    private Fix StayMove(PartyRole role)
        => Do(role, MathF.Min(Pull.End, Times.ArcanumAt), $"{MyPlatform(role)} Once you're on it, everything you do until the middle is back happens there. Your ring on it is the {RingName(role)} one, looking at him. Don't back off any farther than that, and don't step toward the gap in front of him.", PlatformsRule)
            with { Pictures = [WholeFloor("What is left of the floor", "Your ring is the bright one.", RingOf(role), ThePlatforms, Rings(role))] };

    private Fix BackMove(PartyRole role)
        => Do(role, Times.IsWholeAt, $"You were right to move closer after Arcadian Arcanum, but wait at the edge of your platform. The bar for Twisted Vision being full isn't enough yet: go when you see the floor in the middle again. Then {GoesFirst(role)}.",
            "He stays in the gap the whole time, so you can keep hitting him from the edge of your platform while you wait. When the middle comes back, the eight boss clones and their tethers come back with it.");

    private string GoesFirst(PartyRole role) => Slams(0) ? $"go to your stack, {Ground(PlaceIn(0, role))}" : Bursts(role, 0) ? $"take your defamation out, {Ground(PlaceIn(0, role))}" : $"wait for the defamations with the others, {Ground(PlaceIn(0, role))}";

    private Fix RingMove(PartyRole role, float time)
    {
        var ring = $"the {RingName(role)} one, looking at him";
        var lit = Around(time, ActionId.ArcadianArcanum).Select(h => h.Aimed).OfType<PartyRole>().ToList();
        var said = Which(role, time, $"{MyPlatform(role)} Your ring was right: {ring}. Stay in it until you've seen Arcadian Arcanum hit, and only then move closer to him again.",
            $"{MyPlatform(role)} You were going to the right ring: {ring}. Leave as soon as the meteors hang over the rings, and don't wait for his bar.",
            $"{MyPlatform(role)} Your ring on it is {ring}. When the meteors hang over the rings, go and stand in yours, and don't leave it until Arcadian Arcanum has hit. The rings are far enough apart for that.");
        return Do(role, time, said,
            $"Looking at him from your platform, the tank is front left, the melee front right, the ranged back right and the healer back left. Arcadian Arcanum hits either all tanks and healers or all DPS{(lit.Count > 0 ? $", and this time it was {(lit[0].IsDps() ? "the DPS" : "the tanks and healers")}" : "")}. You can't tell before it hits, so everyone is in their own ring. Nothing comes down in the rings yet. That happens later, so remember yours.")
            with { Pictures = [WholeFloor("One ring for each", "You were at the X. Your ring is the bright one.", RingOf(role), ThePlatforms, Rings(role), [BigX(At(role, time))])] };
    }

    // -- What to do instead: the stacks and the defamations --

    private string TetherByCopy(int copy)
        => M12sDreamPlans.QuarterOf(Plan, copy) is var quarter ? $"{Kind(M12sDreamPlans.TakesASlam(Plan, copy))} of the {Place[2 * quarter]} and {Place[2 * quarter + 1]} boss clones" : "";

    private string? SignOf(PartyRole role)
    {
        if (CopyOf(role) is not { } copy) return null;
        var place = M12sDreamPlans.AfterTheSwap(copy);
        return $"{SignName(M12sOneAceSigns.For(State.Part, "").Families[place].Marks[0].Sign)}, {Place[place]} after the swap";
    }

    private string MyTether(PartyRole role)
    {
        var (got, own) = (TetherOf(role), OwnOf(role));
        var said = $"Your tether was the {Kind(Slams(got))} from the {Place[got]} boss clone, so you play in the {Side(IsEast(role))} group, with {You(GroupOf(role))}.";
        return own is { } right && right != got ? $"{said} It wasn't the one for your place, that was the {Kind(Slams(right))} from the {Place[right]} one. But once the tethers can't change anymore, only the one you have counts." : said;
    }

    private string Signal(int round) => round == 0 ? "As soon as you see the floor in the middle again" : $"As soon as {RoundName(round - 1)} have {(Slams(round - 1) ? "hit" : "gone off")}";

    private string OrderRule(int round) => $"The tethers go off two at a time, always the two across from each other: north and south first, then northeast and southwest, east and west, and southeast and northwest. Stacks and defamations take turns, so it starts with whatever the north one has. This time that was a {Kind(Slams(0))}. A tether from the north, northeast, east or southeast puts you in the east group, and any other in the west group. {PlacesRule(round)}";

    private string PlacesRule(int round)
    {
        var (east, west) = (PlacesOf(true, round), PlacesOf(false, round));
        var waits = east.Waits == west.Waits ? $"Everyone without one waits together, {Ground(east.Waits)}." : $"Everyone else waits with their own group: the east group {Ground(east.Waits)}, and the west group {Ground(west.Waits)}.";
        return $"The east group stacks {Ground(east.Stack)}, and the west group {Ground(west.Stack)}. A defamation from the east group goes {Ground(east.Burst)}, and one from the west group {Ground(west.Burst)}. {waits}{(Plan == IdyllicDreamPlan.OneAce ? " By the signs, attack is the east group, and bind and ignore are the west group. Attack 1 and Ignore 1 take the first defamations, Attack 2 and Ignore 2 the second." : "")}";
    }

    private Fix StackMove(PartyRole role, int round)
    {
        var (place, time) = (PlaceIn(round, role), StruckAt(round));
        var on = HolderOf(IsEast(role) ? round : round + 4);
        var whose = on is not { } holder ? "" : holder == role ? " This one was on you, so your group stands on you. Don't move until it has hit." : $" This one was on {You(holder)}, so if {They(holder)} stand a little off, go to {Them(holder)}. Stay until it has hit.";
        var said = Which(role, time, $"{MyTether(role)} You were already in the right place: {Ground(place)}. {(on == role ? "This one was on you, so it goes wherever you go. " : "")}Stay there until you've been hit{(round < 3 ? $", and only then go {(Bursts(role, round + 1) ? "out with your defamation" : "to where everyone waits")}" : "")}.",
            $"{MyTether(role)} You were going to the right place: {Ground(place)}. Leave for it a little sooner, {Lower(Signal(round))}.{whose}",
            $"{MyTether(role)} {Signal(round)}, go {(round > 0 && Bursts(role, round - 1) ? "back in to your stack" : "to your stack")}: {Ground(place)}.{whose}");
        return Do(role, time, said, OrderRule(round)) with { Pictures = [WholeFloor(Capital(RoundName(round)), "You were at the X.", place, StacksIn(round), [BigX(At(role, time))])] };
    }

    private Fix BurstMove(PartyRole role, int round)
    {
        var (place, time) = (PlaceIn(round, role), StruckAt(round));
        var next = round < 3 ? PlaceIn(round + 1, role, round) : place;
        var back = round < 3 ? $" Then come straight back to your group's stack, {Ground(next)}." : "";
        var said = Which(role, time, $"{MyTether(role)} You were already in the right place with it: {Ground(place)}. Stay there until you've seen it go off.{back}",
            $"{MyTether(role)} You were going to the right place with it: {Ground(place)}. Leave for it a little sooner, {Lower(Signal(round))}, because nobody has a longer way than you.{back}",
            $"{MyTether(role)} That's one of {RoundName(round)}. {Signal(round)}, go out with it alone: {Ground(place)}. Stay there until it has gone off.{back}");
        var outside = WholeFloor(Capital(RoundName(round)), "You were at the X.", place, BurstsIn(round), [BigX(At(role, time))]);
        return Do(role, time, said, OrderRule(round)) with { Pictures = round < 3 ? [outside, WholeFloor("Right after", "Back in to your group.", next, StacksIn(round + 1, round), StepFrom(place, next))] : [outside] };
    }

    private Fix WaitMove(PartyRole role, int round)
    {
        var (place, time) = (PlaceIn(round, role), StruckAt(round));
        var (east, west) = (PlacesOf(true, round), PlacesOf(false, round));
        var own = TetherOf(role) is var tether && !Slams(tether) ? $" Your own defamation {(RoundOf(tether) > round ? "comes later" : "was the one before")}." : "";
        var after = round < 3 ? $", and only then go to your group's stack, {Ground(PlaceIn(round + 1, role, round))}" : "";
        var said = Which(role, time, $"{RoundsBefore(round)}{own} You were already in the right place: {Ground(place)}. Stay there until both have gone off{after}.",
            $"{RoundsBefore(round)}{own} You were going to the right place: {Ground(place)}. Leave for it a little sooner, {Lower(Signal(round))}.",
            $"{RoundsBefore(round)}{own} One goes off {Ground(east.Burst)}, and the other {Ground(west.Burst)}. {Signal(round)}, go away from both: {Ground(place)}. {(east.Waits == west.Waits ? "All six without one wait there." : "Your group waits there, too.")} Stay until they have gone off.");
        return Do(role, time, said, OrderRule(round)) with { Pictures = [WholeFloor(Capital(RoundName(round)), "You were at the X.", place, BurstsIn(round), [BigX(At(role, time))])] };
    }

    private string RoundsBefore(int round) => (HolderOf(round), HolderOf(round + 4)) is ({ } east, { } west) ? $"{Capital(RoundName(round))} were on {You(east, west)}." : $"{Capital(RoundName(round))} weren't yours.";

    private static string Lower(string text) => char.ToLowerInvariant(text[0]) + text[1..];
    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    // -- Places on the floor --

    // One without a wall, and with two waymarks in the same direction in some layouts.
    private IReadOnlyList<ReviewWaymark> Marks { get; set; } = [];

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        Marks = placed;
        return base.Build(scenario, strat, placed);
    }

    private string Marked(int place) => $"{Place[place]}{(Marks.Where(m => Direction.Snap(new Vector3(m.X, 0f, m.Z)).Index() == place).OrderByDescending(m => new Vector2(m.X, m.Z).Length()).FirstOrDefault() is { } mark ? $" (waymark {MarkName(mark.Slot)})" : "")}";

    protected override string Ground(Vector2 at)
    {
        var away = at.Length();
        if (away < 1.5f) return "in the middle";
        var bearing = MathF.Atan2(at.X, -at.Y) / MathF.Tau * 8f;
        var nearest = (int)MathF.Round(bearing);
        var way = MathF.Abs(bearing - nearest) < 0.3f ? Place[(nearest + 8) % 8] : $"between {Place[((int)MathF.Floor(bearing) + 8) % 8]} and {Place[((int)MathF.Floor(bearing) + 9) % 8]}";
        if (away < 4f) return $"a few steps {way} of the middle";
        var line = Marks.Select(m => (Name: $"waymark {MarkName(m.Slot)}", At: new Vector2(m.X, m.Z))).Where(m => m.At.Length() > 3f && MathF.Abs(Turned(m.At, at)) < 0.22f).Select(m => (m.Name, Off: m.At.Length() - away)).OrderBy(m => m.Off).ToList();
        if (line.Where(m => MathF.Abs(m.Off) < 1.3f).OrderBy(m => MathF.Abs(m.Off)).FirstOrDefault().Name is { } right) return $"{way}, right on {right}";
        if (line.Count == 0 && away > 7f && Marks.Select(m => (m.Slot, At: new Vector2(m.X, m.Z))).Where(m => MathF.Abs(m.At.Length() - away) < 2f && MathF.Abs(Turned(m.At, at)) is > 0.55f and < 1f).OrderBy(m => m.Slot).ToList() is [var one, var two])
            return $"{way}, as far out as waymark {MarkName(one.Slot)} and waymark {MarkName(two.Slot)}";
        var (inner, outer) = (line.LastOrDefault(m => m.Off < 0f), line.FirstOrDefault(m => m.Off > 0f));
        var edge = away > AtTheEdge ? "near the edge" : away > 11.5f ? "well past halfway to the edge" : away > 8.5f ? "about halfway to the edge" : "a few steps from the middle";
        return $"{way}, " + (inner.Name is { } passed && outer.Name is { } ahead ? $"between {passed} and {ahead}" : inner.Name is { } behind ? away > AtTheEdge ? $"past {behind}, near the edge" : $"{(inner.Off > -3.5f ? "just " : "")}outside {behind}"
            : outer is { Name: { } before, Off: < 3.5f } ? $"just inside {before}" : edge);
    }

    // -- The map --

    private void DrawTheDream()
    {
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End + 1f, Vector2.Zero, White) { Label = "Lindwurm II" });
        foreach (var role in Everyone.Where(r => Pull.Seats[(int)r] is not null))
        {
            if (CopyOf(role) is not { } copy) continue;
            var at = Flat(M12sUnderstudy.At(Direction.All[copy]).Position);
            foreach (var (from, until) in new[] { (TiedAt, CopiesGo), (CopiesAreBack, Times.FadesAt) }) Circle(from, until, at, 1.1f, Grey, ShortName(role));
            Line(TiedAt, 273.7f, at, role, Grey);
        }
        foreach (var mark in WhatTheThreeDo(Orange, filled: false)) Draw(mark with { From = ThreeAim, Until = CopiesAreBack });
        foreach (var mark in WhatTheThreeDo(Orange, filled: false)) Draw(mark with { From = Times.FadesAt, Until = ConesAt });
        for (var place = 0; place < 8; place++) DrawTheEighth(place);
        foreach (var mark in ThePlatforms) Draw(mark with { From = Times.SplitsAt, Until = Times.IsWholeAt });
        foreach (var ring in Split.Towers) Circle(340.65f, Times.IsWholeAt, Flat(ring), Split.TowerRadius, Blue);
        TagWhileHeld(StatusId.LightResistanceDown, Light, _ => "light");
        if (Plan == IdyllicDreamPlan.OneAce)
            foreach (var role in Everyone)
                if (SignOf(role) is { } sign) Tag(283.5f, 300f, role, White, sign.Split(',')[0]);
    }

    private void DrawTheEighth(int place)
    {
        var (at, color) = (Flat(M12sDream.InTheRing(place).Position), Slams(place) ? Yellow : Purple);
        var round = RoundOf(place);
        Circle(EightShow, Times.FadesAt, at, 1.1f, color, Slams(place) ? "stack" : "def");
        Circle(EightAreBack, HitsAt(round), at, 1.1f, color, Slams(place) ? "stack" : "def");
        if (After(place) is not { } holder) return;
        Line(Times.LocksAt, 325.9f, at, holder, color);
        var next = round == 0 ? EightAreBack : HitsAt(round - 1);
        if (round > 0) Line(EightAreBack, next, at, holder, Grey);
        Line(next, HitsAt(round), at, holder, color);
        Tag(next, HitsAt(round), holder, color, Kind(Slams(place)));
        Circle(MathF.Max(next + 1f, HitsAt(0) - 2f), HitsAt(round) - 0.05f, holder, Slams(place) ? SlamReach : BurstReach, color);
    }

    private PartyRole? After(int place) => Dream.After[place];

    private IEnumerable<MapMark> WhatTheThreeDo(uint color, bool filled)
    {
        MapMark Cone(Vector3 from, float facing) => new(MarkKind.Cone, 0f, 0f, Flat(from), color) { Angle = facing, Width = MathF.PI / 4f, Size = 40f, Filled = filled };
        var (sideways, straight) = (M12sDream.SidewaysStands(Rolls), M12sDream.StraightStands(Rolls));
        return [Cone(sideways, MathF.PI / 2f), Cone(sideways, -MathF.PI / 2f), Cone(straight, 0f), Cone(straight, MathF.PI), new(MarkKind.Circle, 0f, 0f, new Vector2(0f, M12sDream.KickerStands), color) { Size = KickReach, Filled = filled }];
    }

    private static IEnumerable<MapMark> ThePlatforms => new[] { true, false }.Select(west => new MapMark(MarkKind.Circle, 0f, 0f, OnPlatform(west), White) { Size = Split.PlatformRadius });
    private static IEnumerable<MapMark> Rings(PartyRole own) => Split.Towers.Select(at => new MapMark(MarkKind.Circle, 0f, 0f, Flat(at), Flat(at) == RingOf(own) ? Green : Grey) { Size = Split.TowerRadius });
    private IEnumerable<MapMark> StacksIn(int round, int? seenFrom = null) => [new(MarkKind.Circle, 0f, 0f, PlacesOf(true, seenFrom ?? round).Stack, Yellow) { Size = SlamReach }, new(MarkKind.Circle, 0f, 0f, PlacesOf(false, seenFrom ?? round).Stack, Yellow) { Size = SlamReach }];
    private IEnumerable<MapMark> BurstsIn(int round) => [new(MarkKind.Circle, 0f, 0f, PlacesOf(true, round).Burst, Purple) { Size = BurstReach, Filled = true }, new(MarkKind.Circle, 0f, 0f, PlacesOf(false, round).Burst, Purple) { Size = BurstReach, Filled = true }];
}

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

public sealed class M12sReplication2Review(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float Places = 88.67f, ClonesCome = 101.4f, TethersCome = 103.42f, Lock = 111.45f, SplashAt = 117.48f, LinesAt = 118.11f, PickedAt = 119.2f, BurstsAt = 119.58f,
        SlamsAt = 125.07f, ConesAt = 126.89f, KickCast = 125.55f, KickAt = 130.54f, SpiteAt = 150.19f, HeWalksAt = 151.9f;
    private const float NearHim = 14f, SplashReach = 5f, BurstReach = 20f, SpiteReach = 6f, LineHalf = MathF.PI / 36f, ConeHalf = MathF.PI / 8f, CopiesOut = 14f, ClonesOut = 10f;
    private static readonly float[] RepeatsAt = [148.86f, 152.84f, 156.85f, 160.86f];

    private readonly M12sTetherPlan plan = M12sTetherPlan.Of(played.State.Plans.Replication2);

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        LindwurmII,
        Name("player clone", "One of the eight figures at the edge. Each looks like one player, and later does again whatever that player's tether did to them.", "player clones"),
        Name("boss clone", "One of the six of him that appear around the middle. Each has a tether, and what's on the tether is what it does to whoever holds it.", "boss clones"),
        Name("defamation", "Mana Burst, a circle that reaches 20 yalms around whoever has it.", "defamations", "Mana Burst"),
        Name("lines", "Scalding Waves. Four narrow lines from where he lands, one at each of the four people closest to him. Each kills anyone else in it.", "line", "Scalding Waves"),
        Name("Firefall Splash", "He jumps onto whoever has his tether and kills anyone else within 5 yalms of them."),
        Name("Heavy Slam", "A boss clone jumps onto whoever has its stack tether. It needs three people. With nobody in it, it hits everyone and leaves a bleed."),
        Name("Snaking Kick", "He kicks the half of the arena in front of him."),
        Name("Timeless Spite", "A stack for two. Only a tank lives through one alone."),
        Name("Netherwrath", "The cast bar says Near or Far. Timeless Spite goes to the two people closest to him, or to the two farthest away.", "Netherwrath Near", "Netherwrath Far"),
    ];

    // -- The plan --

    private Direction Front => plan.Front;
    private bool IsDn => Front == Direction.N;
    private string PlanName => State.Plans.Replication2 switch { Replication2Plan.BananaCodex => "Banana Codex", Replication2Plan.Ushiko => "Ushiko", _ => "DN" };
    private Direction PlaceOf(PartyRole role) => Rolls.UnderstudyPlaces.TryGet(role, out var place) ? place : Direction.N;
    private PartyRole? At(Direction place) => Rolls.UnderstudyPlaces.Holders(place) is [var role, ..] ? role : null;
    private CloneAttack? TetherOf(PartyRole role) => plan.Of(PlaceOf(role));
    private CloneAttack DueFrom(Direction place) => plan.Of(place) ?? CloneAttack.Burst;
    private bool IsLinedUp(PartyRole role) => TetherOf(role) is CloneAttack.Projection or CloneAttack.Slam;
    private IReadOnlyList<PartyRole> With(Func<PartyRole, bool> which) => Everyone.Where(which).ToList();
    private IReadOnlyList<PartyRole> Holding(CloneAttack? kind) => With(r => TetherOf(r) == kind);
    private bool Far => Rolls.Netherwrath == Reach.Far;
    private string NearOrFar => Far ? "Netherwrath Far" : "Netherwrath Near";

    private static string Named(Direction place) => Octants[place.Index()];
    private static Vector2 Out(Direction place, float away) => new Vector2(MathF.Sin(place.RadiansFromNorth), -MathF.Cos(place.RadiansFromNorth)) * away;
    private static Vector2 CloneAt(int index) => new Vector2(MathF.Sin(index * MathF.Tau / 6f), -MathF.Cos(index * MathF.Tau / 6f)) * ClonesOut;
    private static string Word(CloneAttack kind) => kind switch { CloneAttack.Projection => "cone", CloneAttack.Burst => "defamation", CloneAttack.Slam => "stack", _ => "landing" };
    private static string TetherWord(CloneAttack kind) => kind == CloneAttack.Splash ? "tether to him" : $"{Word(kind)} tether";
    private static uint Colour(CloneAttack kind) => kind switch { CloneAttack.Projection => Red, CloneAttack.Burst => Purple, CloneAttack.Slam => Yellow, _ => Blue };

    // Everyone in two groups of four for the stacks, by the half of the arena their copy is in.
    private bool IsOnTheFirstHalf(PartyRole role) => plan.IsOnTheFirstHalf(PlaceOf(role));
    private string Half(PartyRole role) => Named(IsOnTheFirstHalf(role) ? Front.Rotate(2) : Front.Rotate(-2));
    private IReadOnlyList<PartyRole> StackGroup(PartyRole role) => With(r => r != role && IsOnTheFirstHalf(r) == IsOnTheFirstHalf(role));

    // DN's last three go by the role instead.
    private static bool GoesEast(PartyRole role) => role.IsTank() || role.IsMelee();
    // Who the stacks of a repeat are for.
    private bool Soaks(PartyRole role, Direction copy) => IsDn ? GoesEast(role) == (copy == Direction.E) : !IsLinedUp(role);
    // Whom Timeless Spite is meant for, first whoever is to be the closest or the farthest.
    private bool TakesSpite(PartyRole role) => IsDn != IsLinedUp(role);
    private bool BaitsSpite(PartyRole role) => TetherOf(role) == (IsDn ? CloneAttack.Burst : Far ? CloneAttack.Projection : CloneAttack.Slam);
    private PartyRole? SpitePartner(PartyRole role) => Everyone.Where(r => r != role && TakesSpite(r) && IsOnTheFirstHalf(r) == IsOnTheFirstHalf(role)).Cast<PartyRole?>().FirstOrDefault();

    // -- What the hits say --

    private PullHit? Splash => Pull.HitsOf(ActionId.FirefallSplash).FirstOrDefault();
    private Vector2 Landing => Splash is { } splash ? splash.Centre : Vector2.Zero;
    private IReadOnlyList<PullHit> Bursts => Around(BurstsAt, ActionId.ManaBurst);
    private PartyRole? Third => Bursts.Count > 0 ? Bursts[^1].Aimed : null;
    private IReadOnlyList<PartyRole> Lined => Around(LinesAt, ActionId.ScaldingWaves).Select(h => h.Aimed).OfType<PartyRole>().ToList();

    // Whose each tether was in the end, as far as its hit has shown it.
    private IReadOnlyList<(PartyRole Role, CloneAttack Kind)> Taken(float until)
    {
        IEnumerable<(PartyRole, CloneAttack)> Of(CloneAttack kind, IEnumerable<PullHit> hits) => hits.Where(h => h.Time <= until + 0.01f && h.Aimed is not null).Select(h => (h.Aimed!.Value, kind));
        return [.. Of(CloneAttack.Splash, Pull.HitsOf(ActionId.FirefallSplash)), .. Of(CloneAttack.Burst, Bursts.SkipLast(1)), .. Of(CloneAttack.Slam, Pull.HitsOf(ActionId.HeavySlam)), .. Of(CloneAttack.Projection, Pull.HitsOf(ActionId.HemorrhagicProjectionClone))];
    }

    private static bool Shown(CloneAttack kind, float time) => time >= kind switch { CloneAttack.Splash => SplashAt, CloneAttack.Burst => BurstsAt, CloneAttack.Slam => SlamsAt, _ => ConesAt } - 0.05f;

    private static Direction CopyOf(PullHit hit) => Direction.Snap(new Vector3(hit.Centre.X, 0f, hit.Centre.Y));
    private static int TurnAt(float time) => Enumerable.Range(0, RepeatsAt.Length).Last(t => t == 0 || RepeatsAt[t] <= time + 0.1f);
    private static (Direction First, Direction Second) CopiesOf(int turn) => (Direction.All[turn], Direction.All[turn + 4]);

    // -- What it was --

    protected override void Describe()
    {
        Fact("Your player clone", r => $"{Named(PlaceOf(r))}, which gets {(TetherOf(r) is { } kind ? $"the {TetherWord(kind)}" : "no tether")} with {PlanName}");
        Fact("Your tether", r => TetherOf(r) switch
        {
            null => "none, so the third defamation is yours",
            CloneAttack.Splash => "to him",
            var kind => $"the {Word(kind.Value)} of the boss clone {Toward(CloneOf(r))}",
        });
        Step("Tethers", Lock, "The tethers lock. Whoever has one keeps it.", r => Taken(Pull.End).Where(t => t.Role == r).Select(t => t.Kind).ToList() is { Count: > 0 } kinds
            ? $"{You(r)} had {Join(kinds.Select(k => $"the {TetherWord(k)}").ToList())}." : $"{You(r)} had none.");
        Step("Firefall Splash", SplashAt, $"He lands on whoever has his tether. The four people closest to him each get one of the lines.", r => Splash?.Aimed == r ? $"He landed on {You(r)}." : Lined.Contains(r) ? $"{You(r)} got one of the lines." : $"{You(r)} got none of the lines.");
        Step("Defamations", BurstsAt, "Two are on whoever has their tethers, and the third is on whoever is farthest from him.", r => Bursts.Any(h => h.Aimed == r) ? $"{You(r)} had one." : Bursts.Any(h => h.Hits.Contains(r)) ? $"One hit {You(r)}." : $"None hit {You(r)}.");
        Step("Heavy Slam", SlamsAt, "Two stacks, and each needs three people.", r => Around(SlamsAt, ActionId.HeavySlam).Count(h => h.Hits.Contains(r)) switch { 0 => $"{You(r)} {Was(r)} in neither.", 1 => $"{You(r)} {Was(r)} in one.", _ => $"{You(r)} {Was(r)} in both." });
        Step("Cones", ConesAt, "A cone comes out of each person with a cone tether, the way they face.", r => HitBy(ConesAt, ActionId.HemorrhagicProjectionClone, r) ? $"One hit {You(r)}." : $"Neither hit {You(r)}.");
        Step("Snaking Kick", KickAt, "He kicks the half of the arena in front of him.", r => HitBy(KickAt, ActionId.SnakingKick, r) ? $"It hit {You(r)}." : $"It didn't hit {You(r)}.");
        Step("Netherwrath", SpiteAt, $"It was {NearOrFar}, so Timeless Spite went to the two people {(Far ? "farthest from" : "closest to")} him.", r => HitBy(SpiteAt, ActionId.TimelessSpite, r) ? $"{You(r)} {Was(r)} in one." : $"{You(r)} {Was(r)} in none.");
        for (var i = 0; i < RepeatsAt.Length; i++)
        {
            var turn = i;
            Step($"Copies {turn + 1}", RepeatsAt[turn] + 1.5f, WhatThePairDoes(turn), r => Repeats(turn).Count(h => h.Hits.Contains(r)) switch { 0 => $"Nothing hit {You(r)}.", _ => $"{Join(Repeats(turn).Where(h => h.Hits.Contains(r)).Select(h => $"the {RepeatWord(h)}").Distinct().ToList())} hit {You(r)}." });
        }
        DrawThePlaces();
        DrawTheHits();
        TagWhileHeld(StatusId.MagicVulnerabilityUp, Red, _ => "weak");
    }

    private Vector2 CloneOf(PartyRole role) => plan.CloneFor(PlaceOf(role), Rolls.CloneRing) is { } index ? CloneAt(index) : Vector2.Zero;
    private bool HitBy(float time, uint action, PartyRole role) => Around(time, action).Any(h => h.Hits.Contains(role));
    private IReadOnlyList<PullHit> Repeats(int turn) => Pull.HitsOf(ActionId.HemorrhagicProjectionReenacted, ActionId.ManaBurstReenacted, ActionId.HeavySlamReenacted, ActionId.FirefallSplashReenacted, ActionId.ScaldingWavesReenacted).Where(h => TurnAt(h.Time) == turn).ToList();
    private static string RepeatWord(PullHit hit) => hit.ActionId switch { ActionId.HemorrhagicProjectionReenacted => "cone", ActionId.ManaBurstReenacted => "defamation", ActionId.HeavySlamReenacted => "stack", ActionId.FirefallSplashReenacted => "landing", _ => "line" };

    private void DrawThePlaces()
    {
        foreach (var place in Direction.All)
            if (At(place) is { } role)
                Draw(new MapMark(MarkKind.Diamond, Places, RepeatsAt[place.Index() % 4] + 2f, Out(place, CopiesOut), Grey) { Label = $"{ShortName(role)}: {(plan.Of(place) is { } kind ? Word(kind) : "none")}" });
        for (var i = 0; i < 6; i++)
            Draw(new MapMark(MarkKind.Diamond, ClonesCome, Lock + 6f, CloneAt(i), Colour(Rolls.CloneRing[i])) { Label = Word(Rolls.CloneRing[i]) });
        DrawHimByHisSwings(62f, Places);
        Draw(new MapMark(MarkKind.Diamond, Places, SplashAt + 0.4f, Vector2.Zero, White) { Label = "Lindwurm II" });
        Draw(new MapMark(MarkKind.Diamond, SplashAt + 0.4f, HeWalksAt, Landing, White) { Label = "Lindwurm II" });
        Text(143.9f, SpiteAt, Landing + new Vector2(0f, 2f), Yellow, Far ? "Far" : "Near");
        foreach (var (role, kind) in Taken(Pull.End))
            Tag(Lock, kind switch { CloneAttack.Splash => SplashAt, CloneAttack.Burst => BurstsAt, CloneAttack.Slam => SlamsAt, _ => ConesAt }, role, Colour(kind), Word(kind));
    }

    private void DrawTheHits()
    {
        if (Splash?.Aimed is { } holder) Circle(Lock, SplashAt, holder, SplashReach, Blue);
        foreach (var burst in Bursts)
            if (burst.Aimed is { } on) Circle(118.3f, BurstsAt, on, BurstReach, Purple);
        foreach (var slam in Around(SlamsAt, ActionId.HeavySlam))
            if (slam.Aimed is { } on) Circle(BurstsAt + 1.5f, SlamsAt, on, SplashReach, Yellow);
        foreach (var kick in Around(KickAt, ActionId.SnakingKick))
            if (Shape(kick, KickCast, KickAt, Orange) is { } half) Draw(half with { Filled = false });
        for (var turn = 0; turn < RepeatsAt.Length; turn++)
            foreach (var hit in Repeats(turn))
                if (Shape(hit, RepeatsAt[turn] - 0.8f, hit.Time, HitColor(hit) ?? Orange) is { } mark) Draw(mark with { Filled = false });
    }

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.ManaBurst or ActionId.ManaBurstReenacted => Purple,
        ActionId.HeavySlam or ActionId.HeavySlamReenacted or ActionId.TimelessSpite => Yellow,
        _ => Orange,
    };

    // This stage has no wall.
    protected override string Ground(Vector2 at) => base.Ground(at).Replace("the wall", "the edge");

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f) => OfTheHit(AsTheHit(f));

    private Finding? OfTheHit(Failure f) => ThirdWentWrong(f) ?? WrongTether(f) ?? (f.ActionId switch
    {
        ActionId.FirefallSplash => InTheLanding(f),
        ActionId.ScaldingWaves => InALine(f) ?? LineToSomeoneElse(f),
        ActionId.ManaBurst => LineToSomeoneElse(f) ?? InADefamation(f),
        ActionId.HeavySlam => InNeitherStack(f) ?? SharedHit(f, 3, "Heavy Slam", SlamMove),
        ActionId.HemorrhagicProjectionClone => InACone(f),
        ActionId.SnakingKick => Kicked(f),
        ActionId.TimelessSpite => AtNetherwrath(f, []),
        ActionId.HeavySlamReenacted => AtARepeatedStack(f),
        ActionId.ScaldingWavesReenacted => InARepeatedLine(f),
        ActionId.HemorrhagicProjectionReenacted or ActionId.ManaBurstReenacted or ActionId.FirefallSplashReenacted => AtACopy(f),
        _ => NobodyInAStack(f),
    }) ?? LandedTooFarOff(f) ?? ComesFromADeath(f);

    // Whoever made the mistake dies along with the ones it hit, and what happened is read off those.
    private Failure AsTheHit(Failure f)
    {
        if (f.ActionId is not { } action) return f;
        var hits = f.Hits.Count > 0 ? f.Hits : Pull.HitsOf(action).Where(h => f.Time - h.Time is >= -0.05f and < 2f).ToList();
        if (hits.Count == 0) return f;
        hits = f.Hits.Count > 0 ? hits : hits.Where(h => h.Time > hits[^1].Time - 0.3f).ToList();
        // Several of these come at once, and one mistake can put people in more than one.
        if (f.Is(ActionId.ManaBurst, ActionId.ScaldingWaves, ActionId.ScaldingWavesReenacted)) hits = [.. Pull.HitsOf(action).Where(h => MathF.Abs(h.Time - hits[^1].Time) < 0.3f && !hits.Contains(h)), .. hits];
        if (hits.Any(h => h.Killed.Count > 0)) hits = hits.Where(h => h.Killed.Count > 0).ToList();
        var reached = Pull.Deaths.Where(d => d.ActionId == action && MathF.Abs(d.Time - f.Time) < 0.5f && hits.Any(h => h.Killed.Contains(d.Role))).ToList();
        return f with { Hits = hits, Deaths = reached.Count > 0 ? reached : f.Deaths };
    }

    // Whom the game held to account for it, where more than one could have been meant.
    private PartyRole? Paid(Failure f, params string[] why) => Pull.Deaths.Where(d => d.Time < f.Time + 0.5f && why.Any(d.Cause.Contains)).Select(d => (PartyRole?)d.Role).FirstOrDefault();

    // The hits were for as many as there were at first.
    private Finding? ComesFromADeath(Failure f)
    {
        var dead = DeadBy(f.HitTime - 0.05f).Except(f.Victims).ToList();
        if (dead.Count == 0) return null;
        var lined = f.Victims.Where(v => Lined.Contains(v) && !IsLinedUp(v)).ToList();
        var spited = f.Victims.Where(v => !TakesSpite(v) && IsSpited(v, f.HitTime)).ToList();
        return Follows(dead, f.ActionId switch
        {
            ActionId.ManaBurst when lined.Count > 0 => $"With {You(dead)} gone, one of the lines went to {You(lined)} instead, right before {Their(lined)} own defamation.",
            ActionId.ManaBurst => $"With {You(dead)} gone, the third defamation went to someone who already had a hit of their own, and it killed {You(f.Victims)}.",
            ActionId.HeavySlam => $"That left too few people for a Heavy Slam, and it killed {You(f.Victims)}.",
            ActionId.TimelessSpite when f.Hit.Hits.Count < 2 => $"That left {You(f.Victims)} alone with Timeless Spite.",
            ActionId.TimelessSpite => $"With {You(dead)} gone, Timeless Spite went to the wrong people, and it killed {You(f.Victims)}.",
            ActionId.HeavySlamReenacted when spited.Count > 0 => $"With {You(dead)} gone, Timeless Spite went to {You(spited)}, who {Was(spited)} still weak from it for the stack at the {Named(CopyOf(f.Hit))} player clone.",
            ActionId.HeavySlamReenacted => $"That left too few people for the stack at the {Named(CopyOf(f.Hit))} player clone, and it killed {You(f.Victims)}.",
            _ => $"With {You(dead)} gone, it didn't work out for {You(f.Victims)} either.",
        });
    }

    private bool IsSpited(PartyRole role, float time) => time - SpiteAt is > 0.05f and < 6f && HitBy(SpiteAt, ActionId.TimelessSpite, role);

    // Everyone stands by him once he has landed, so when he's off, so are they.
    private Finding? LandedTooFarOff(Failure f)
    {
        if (f.HitTime < SlamsAt || f.Hits.Count == 0 || Splash?.Aimed is not { } holder || SpotOf(holder, SplashAt) is var meant && Vector2.Distance(Landing, meant) < 1.5f) return null;
        var hit = f.HitTime < RepeatsAt[0] - 0.5f ? "the next hit" : $"the {Named(CopyOf(f.Hit))} player clone's {RepeatWord(f.Hit)}";
        return Blame(SplashAt, [holder], $"{You(holder)} stood {Yalms(Vector2.Distance(Landing, meant))} too far {TrueDir(Landing - meant)} when he landed on {Them(holder)}.", $"Everyone stands by him after that, so their places moved with him. That's how {hit} reached {You(f.Victims)}.", SplashMove(holder, SplashAt));
    }

    // How far off they were at the worst moment before the tethers locked.
    private float StrayedWhilePassing(PartyRole role) => Enumerable.Range(0, 60).Max(i => Off(role, Lock - 0.1f * i));

    // What a tether does is done to whoever has it, and again by their copy. So one that locked on someone else
    // than it was for kills sooner or later, whatever everyone does after.
    private Finding? WrongTether(Failure f)
    {
        var taken = Taken(f.HitTime);
        var strays = taken.Where(t => TetherOf(t.Role) != t.Kind).Concat(taken.GroupBy(t => t).SelectMany(same => same.Skip(1)).Where(t => TetherOf(t.Role) == t.Kind)).ToList();
        var without = Everyone.Where(r => TetherOf(r) is { } due && Shown(due, f.HitTime) && !taken.Contains((r, due))).ToList();
        // The strat's own walk goes where the tether they have belongs.
        if (Splash?.Aimed is { } holder)
            without = without.Union(Everyone.Where(r => f.HitTime >= SplashAt - 0.05f && Alive(r, SplashAt) && IsLinedUp(r) && Vector2.Distance(SpotOf(r, SplashAt), SpotOf(holder, SplashAt)) > NearHim)).ToList();
        if (strays.Count == 0 && !without.Any(IsLinedUp)) return null;
        if (DeadBy(Lock) is { Count: > 0 } dead) return Follows(dead, $"That left a tether for someone else, and it killed {You(f.Victims)}.");
        var wrong = strays.Select(s => s.Role).Concat(without).Distinct().ToList();
        var by = Paid(f, "have the tether of their place") ?? wrong.MaxBy(StrayedWhilePassing);
        var strayed = Everyone.MaxBy(StrayedWhilePassing);
        if (StrayedWhilePassing(by) < OnSpot && StrayedWhilePassing(strayed) > OnSpot) by = strayed;
        Note($"  tethers on someone else: {string.Join(", ", strays.Select(s => $"{ShortName(s.Role)} {s.Kind}"))}; without their own: {ReviewLog.Roles(without)}");

        var (own, extra) = (TetherOf(by), strays.Where(s => s.Role == by).Select(s => (CloneAttack?)s.Kind).FirstOrDefault());
        var other = own is { } mine ? strays.Where(s => s.Kind == mine && s.Role != by).Select(s => (PartyRole?)s.Role).FirstOrDefault() : null;
        var whose = extra is { } kind ? without.Where(r => r != by && TetherOf(r) == kind).Cast<PartyRole?>().FirstOrDefault() : null;
        var what = own is null && extra is { } got ? $"{You(by)} had a {TetherWord(got)} when they locked, and {Their(by)} place gets none.{(whose is { } theirs ? $" It was for {You(theirs)}." : "")}"
            : own is { } due && without.Contains(by) ? extra is { } instead ? $"{You(by)} had the {TetherWord(instead)} when they locked, and {Their(by)} own was the {TetherWord(due)}." : $"{You(by)} didn't have {Their(by)} {TetherWord(due)} when the tethers locked.{(other is { } b ? $" {You(b)} had it instead." : "")}"
            : extra is { } second ? $"{You(by)} had two tethers when they locked, {Their(by)} own and the {TetherWord(second)}{(whose is { } of ? $" that was for {You(of)}" : "")}."
            : $"{You(by)} got in the way of the tethers right before they locked.";
        return BlameIn("Tethers", Lock, [by], what, WhatTheTetherDid(f), PassMove(by));
    }

    private string WhatTheTetherDid(Failure f)
    {
        if (f.Hits.Count == 0 || f.HitTime < RepeatsAt[0] - 0.5f)
            return f.ActionId switch
            {
                ActionId.FirefallSplash => $"So he landed on the wrong person, and {You(f.Victims)} stood too close.",
                ActionId.ManaBurst when f.Victims.Where(v => Lined.Contains(v) && !IsLinedUp(v)).ToList() is { Count: > 0 } lined => $"So there were only three people at the edge, and one of the lines went to {You(lined)}, right before {Their(lined)} own defamation.",
                ActionId.ManaBurst when f.Victims.Where(v => Bursts.Count(b => b.Aimed == v) > 1).ToList() is { Count: > 0 } twice => $"So {You(twice)} had two defamations, and two at once kill.",
                ActionId.ManaBurst => $"So a defamation went off in the wrong place, and {You(f.Victims)} {Was(f.Victims)} still weak from another hit.",
                _ => $"What a tether does is done to whoever has it, and there it killed {You(f.Victims)}.",
            };
        var copy = CopyOf(f.Hit);
        var did = RepeatWord(f.Hit) switch { "line" => "landing", var word => word };
        var expected = DueFrom(copy) == CloneAttack.Splash ? "him to land there" : $"a {Word(DueFrom(copy))}";
        return did == Word(DueFrom(copy)) ? $"Every player clone does again what its player's tether did, so the player clones came out wrong, and that killed {You(f.Victims)}."
            : $"Every player clone does again what its player's tether did. So {(did == "landing" ? $"he landed at the {Named(copy)} player clone" : $"the {Named(copy)} player clone did a {did}")}, and everyone expected {expected}.";
    }

    private static readonly string ThirdAt = "third defamation";

    // The third has to be on whoever has no tether: not far enough themself, someone else farther out, or he was brought down in the wrong place.
    private Finding? ThirdWentWrong(Failure f)
    {
        if (!f.Is(ActionId.ManaBurst) || !Pull.Deaths.Any(d => d.ActionId == ActionId.ManaBurst && d.Cause.Contains(ThirdAt)) || Third is not { } third) return null;
        var had = Taken(BurstsAt).Select(t => t.Role).ToHashSet();
        var meant = Holding(null).Concat(Everyone).First(r => Alive(r, PickedAt) && !had.Contains(r) && r != third);
        var holder = Splash?.Aimed;
        Vector2 Lands(Func<PartyRole, Vector2> p) => holder is { } on ? p(on) : Landing;
        var picked = Bursts[0].Time - (BurstsAt - PickedAt);
        var by = WhoseFault(r => At(r, r == holder ? SplashAt : picked), r => SpotOf(r, r == holder ? SplashAt : picked), Living(picked),
            p => Living(picked).Any(r => r != meant && Vector2.Distance(p(r), Lands(p)) > Vector2.Distance(p(meant), Lands(p)) - 0.2f));
        if (Paid(f, "the third defamation to someone else", "the third defamation went to someone else") is { } paid) by = [paid];
        if (by.Count == 0) return null;
        var two = Bursts.Count(h => h.Aimed == third) > 1 ? $" {You(third)} already had one, and two at once kill." : "";
        var how = $"The third one always goes to whoever is farthest from where he landed, and it has to be the person without a tether.{two}";
        return by.Contains(meant) ? Blame(PickedAt, [meant], Paced([meant], PickedAt, $"{You(meant)} left {Their(meant)} place too early, so the {ThirdAt} went to {You(third)}.", $"{You(meant)} {Was(meant)} still on {Their(meant)} way, so the {ThirdAt} went to {You(third)}.",
                $"{You(meant)} {Verb(meant, "weren't", "wasn't")} the farthest from him, so the {ThirdAt} went to {You(third)}.", ""), how, SplashMove(meant, PickedAt))
            : by.Contains(holder ?? meant) ? Blame(SplashAt, [holder!.Value], $"{You(holder.Value)} stood {Ground(Landing)} when he landed on {Them(holder.Value)}, and from there {You(third)} {Was(third)} farther away than {You(meant)}.", how, SplashMove(holder.Value, SplashAt))
            : Blame(PickedAt, by, $"{You(by)} {Was(by)} farther from him than {You(meant)}, so the {ThirdAt} went to {You(third)}.", how, by.Select(r => SplashMove(r, PickedAt)));
    }

    private Finding? InTheLanding(Failure f)
    {
        if (f.Hit.Aimed is not { } holder) return null;
        var by = WhoseFault(f.HitTime, f.Victims.Append(holder), p => f.Victims.Any(v => Vector2.Distance(p(v), p(holder)) <= SplashReach + Edge));
        if (by.Count == 0) return null;
        return by.Contains(holder)
            ? Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} moved off before he had landed on {Them(by)}.", $"{You(by)} {Was(by)} still on {Their(by)} way when he landed on {Them(by)}.", $"{You(by)} stood {Ground(At(holder, f.HitTime))} when he landed on {Them(by)}, too close to {You(f.Victims)}.", $"{You(by)} {Was(by)} too close to {You(f.Victims)} when he landed."),
                $"He kills everyone within {Yalms(SplashReach)} of whoever has his tether, and {You(f.Victims)} {Was(f.Victims)} in there.", by.Select(r => SplashMove(r, f.HitTime)))
            : Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place and came too close to {You(holder)} before he had landed.", $"{You(by)} {Was(by)} still on {Their(by)} way, right next to {You(holder)}, when he landed.", $"{You(by)} stood right where he landed on {You(holder)}.", $"{You(by)} {Was(by)} too close to {You(holder)} when he landed."),
                $"He kills everyone within {Yalms(SplashReach)} of whoever has his tether.", by.Select(r => SplashMove(r, f.HitTime)));
    }

    private static bool IsInLine(Vector2 from, Vector2 to, Vector2 at)
        => Vector2.Distance(from, at) > 0.5f && MathF.Abs(MathF.IEEERemainder(MathF.Atan2(to.X - from.X, to.Y - from.Y) - MathF.Atan2(at.X - from.X, at.Y - from.Y), MathF.Tau)) <= LineHalf + 0.01f;

    private IReadOnlyList<PartyRole> FourClosest(Func<PartyRole, Vector2> p, Vector2 landing) => Living(LinesAt + 0.1f).Where(r => r != Splash?.Aimed).OrderBy(r => Vector2.Distance(p(r), landing)).Take(4).ToList();

    private Func<PartyRole, Vector2> ForTheLines(Func<PartyRole, float, Vector2> at) => r => at(r, r == Splash?.Aimed ? SplashAt : LinesAt);
    private IReadOnlyList<PartyRole> WhoseLines(Func<Func<PartyRole, Vector2>, Vector2, bool> fails)
        => WhoseFault(ForTheLines(At), ForTheLines(SpotOf), Splash?.Aimed is { } holder ? [.. Living(LinesAt + 0.1f).Union([holder])] : Living(LinesAt + 0.1f), p => fails(p, Splash?.Aimed is { } on ? p(on) : Landing));

    // Of the lines that went through someone they weren't for.
    private PartyRole WhoseLine(Failure f, IReadOnlyList<PartyRole> by)
        => Around(f.HitTime, f.Hit.ActionId).Where(h => h.Hits.Any(v => v != h.Aimed && f.Victims.Contains(v))).Select(h => h.Aimed).OfType<PartyRole>().OrderBy(by.Contains).Cast<PartyRole?>().FirstOrDefault() ?? f.Hit.Aimed ?? f.Victim;

    private Finding? InALine(Failure f)
    {
        var by = WhoseLines((p, landing) => f.Victims.Any(v => FourClosest(p, landing).Any(t => t != v && IsInLine(landing, p(t), p(v)))));
        if (by.Count == 0) return null;
        var target = WhoseLine(f, by);
        const string how = "Each line goes from where he landed straight through the person it's for, and kills everyone else in it.";
        if (by.Contains(target) && !f.Victims.Contains(target))
            return Blame(LinesAt, by, IsLinedUp(target) ? $"{You(by)} stood so that {Their(by)} line went through {You(f.Victims)}." : $"{You(by)} {Was(by)} one of the four closest to him, so a line went to {Them(by)}, straight through {You(f.Victims)}.", how, by.Select(r => SplashMove(r, LinesAt)));
        if (Splash?.Aimed is { } holder && by.Contains(holder))
            return Blame(SplashAt, by, $"{You(by)} stood {Ground(Landing)} when he landed on {Them(by)}, so the lines came from the wrong place.", $"{how} That was {You(f.Victims)}.", by.Select(r => SplashMove(r, SplashAt)));
        return Blame(LinesAt, by, Paced(by, LinesAt, $"{You(by)} left {Their(by)} place and stepped into the line for {You(target)}.", $"{You(by)} {Was(by)} still on {Their(by)} way, in the line for {You(target)}.", $"{You(by)} stood in the line for {You(target)}.", $"{You(by)} {Was(by)} in the line for {You(target)}."), how, by.Select(r => SplashMove(r, LinesAt)));
    }

    // One of the lines went to someone with a defamation to come.
    private Finding? LineToSomeoneElse(Failure f)
    {
        var both = (f.Is(ActionId.ScaldingWaves) ? Lined : f.Victims.Where(Lined.Contains)).Where(r => !IsLinedUp(r)).ToList();
        if (both.Count == 0) return null;
        IReadOnlyList<PartyRole> by = Paid(f, "a line to someone else", "for a line, so it went to someone else") is { } paid ? [paid] : WhoseLines((p, landing) => both.Any(FourClosest(p, landing).Contains));
        if (by.Count == 0) return null;
        if (Splash?.Aimed is { } holder && by.Contains(holder))
            return Blame(SplashAt, [holder], $"{You(holder)} stood {Ground(Landing)} when he landed on {Them(holder)}, and from there {You(both)} {Was(both)} among the four closest.", $"So one of the lines went to {You(both)}. It leaves {Them(both)} weak to the next hit, and {Their(both)} own defamation came right after it.", SplashMove(holder, SplashAt));
        var closer = by.Where(both.Contains).ToList();
        return closer.Count > 0
            ? Blame(LinesAt, closer, $"{You(closer)} {Was(closer)} one of the four closest to him when he landed, so one of the lines went to {Them(closer)}.", $"A line leaves {Them(closer)} weak to the next hit, and {Their(closer)} own defamation came right after it.", closer.Select(r => SplashMove(r, LinesAt)))
            : Blame(LinesAt, by, $"{You(by)} {Verb(by, "weren't", "wasn't")} close enough to him for {Their(by)} line, so it went to {You(both)} instead.", $"A line leaves {You(both)} weak to the next hit, and {Their(both)} own defamation came right after it.", by.Select(r => SplashMove(r, LinesAt)));
    }

    private Finding? InNeitherStack(Failure f)
    {
        var slams = Around(f.HitTime, ActionId.HeavySlam);
        if (slams.Any(h => h.Killed.Count > 0) || f.Victims.Where(v => !slams.Any(h => h.Hits.Contains(v))).ToList() is not { Count: > 0 } by) return null;
        return Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left {Their(by)} stack before Heavy Slam had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way when Heavy Slam hit, and in neither of the two stacks.",
            $"{You(by)} {Was(by)} in neither of the two stacks for Heavy Slam.", $"{You(by)} {Was(by)} in neither of the two stacks for Heavy Slam."), "Everyone has to be in one of the two, and whoever is in neither dies.", by.Select(SlamMove));
    }

    // Still weak from the line, the landing or their own.
    private Finding? InADefamation(Failure f)
    {
        var on = Bursts.Select(h => h.Aimed).OfType<PartyRole>().ToList();
        bool Kills(PartyRole v, Func<PartyRole, Vector2> p) => on.Count(o => Vector2.Distance(p(o), p(v)) <= BurstReach + Edge) > (Lined.Contains(v) || Splash?.Aimed == v ? 0 : 1);
        var by = WhoseFault(BurstsAt, on.Concat(f.Victims), p => f.Victims.Any(v => Kills(v, p)));
        if (by.Count == 0) return null;
        var hit = f.Victims.Except(by).DefaultIfEmpty(f.Victim).ToList();
        if (by.Any(on.Contains) && !by.Any(f.Victims.Contains) || by.All(on.Contains) && hit.Any(v => !by.Contains(v)))
            return Blame(BurstsAt, by, Paced(by, BurstsAt, $"{You(by)} left {Their(by)} place before {Their(by)} defamation had hit, and came too close to {You(hit)}.", $"{You(by)} {Was(by)} still on {Their(by)} way with {Their(by)} defamation, and too close to {You(hit)}.", $"{You(by)} took {Their(by)} defamation too close to {You(hit)}.", $"{You(by)} {Was(by)} too close to {You(hit)} with {Their(by)} defamation."),
                $"It reaches {Yalms(BurstReach)}, and {You(hit[0])} {Was(hit[0])} {Away(by[0], hit[0])}. {WhyWeak(hit[0])}", by.Select(r => SplashMove(r, BurstsAt)));
        var owner = on.Where(o => !by.Contains(o)).OrderBy(o => Apart(o, by[0], BurstsAt)).Cast<PartyRole?>().FirstOrDefault() ?? on[0];
        return Blame(BurstsAt, by, Paced(by, BurstsAt, $"{You(by)} left {Their(by)} place before the defamations had hit, and came too close to {You(owner)}.", $"{You(by)} {Was(by)} still on {Their(by)} way when the defamations hit, too close to {You(owner)}.", $"{You(by)} stood too close to {Your(owner)} defamation.", $"{You(by)} {Was(by)} too close to {Your(owner)} defamation."),
            $"It reaches {Yalms(BurstReach)}, and {You(by[0])} {Was(by[0])} {Away(owner, by[0])}. {WhyWeak(by[0])}", by.Select(r => SplashMove(r, BurstsAt)));
    }

    private string Away(PartyRole from, PartyRole role) => Apart(from, role, BurstsAt) is >= 1f and var away ? $"{Yalms(away)} away" : "right there";
    private string WhyWeak(PartyRole role) => Splash?.Aimed == role ? $"He had just landed on {You(role)}, and that leaves {Them(role)} weak to the next hit." : Lined.Contains(role) ? $"{You(role)} had just taken a line, and that leaves {Them(role)} weak to the next hit." : $"{You(role)} {Was(role)} in two at once, and two kill.";

    // Turned the wrong way, or someone in front of them.
    private Finding? InACone(Failure f)
    {
        if (f.Hit.Aimed is not { } holder) return null;
        var was = Pull.At(holder, f.HitTime);
        bool Reaches(Vector2 from, float facing, PartyRole v, Vector2 at) => MathF.Abs(MathF.IEEERemainder(MathF.Atan2(at.X - from.X, at.Y - from.Y) - facing, MathF.Tau)) <= ConeHalf + 0.02f;
        var strayed = f.Victims.Where(v => Off(v, f.HitTime) > BarelyOff && !Reaches(was.At, was.Facing, v, SpotOf(v, f.HitTime))).ToList();
        var turned = MathF.Abs(MathF.IEEERemainder(was.Facing - was.SpotFacing, MathF.Tau)) > 0.15f || was.Off > OnSpot;
        Note($"  the cone: {ShortName(holder)} faced {float.RadiansToDegrees(was.Facing):0}, the strat {float.RadiansToDegrees(was.SpotFacing):0}, {ReviewLog.Number(was.Off)} off; off their own spot: {ReviewLog.Roles(strayed)}");
        const string how = "It comes out of whoever has a cone tether, the way they're facing, and kills everyone in it.";
        if (turned && strayed.Count < f.Victims.Count || strayed.Count == 0)
            return !turned ? null : Blame(f.HitTime, [holder], was.Off > OnSpot ? $"{You(holder)} {Verb(holder, "weren't", "wasn't")} at {Their(holder)} place when {Their(holder)} cone went off, and it hit {You(f.Victims)}." : $"{You(holder)} {Was(holder)} facing {You(f.Victims)} when {Their(holder)} cone went off.", how, ConeMove(holder));
        return Blame(f.HitTime, strayed, Paced(strayed, f.HitTime, $"{You(strayed)} left the group before the cones had hit, and ran in front of {You(holder)}.", $"{You(strayed)} {Was(strayed)} still on {Their(strayed)} way when the cones hit, in front of {You(holder)}.", $"{You(strayed)} stood in front of {You(holder)}, who had a cone.", $"{You(strayed)} {Was(strayed)} in front of {You(holder)} when the cones hit."), how, strayed.Select(StayBehindMove));
    }

    private Finding? Kicked(Failure f) => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left the place behind him before Snaking Kick had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way behind him when Snaking Kick hit.",
        $"{You(by)} {Was(by)} in front of him for Snaking Kick.", $"{You(by)} {Verb(by, "weren't", "wasn't")} behind him for Snaking Kick."), KickMove, "It kills everyone in the half of the arena he's facing.");

    // -- Netherwrath --

    private Vector2 Him => Around(SpiteAt, ActionId.TimelessSpite).FirstOrDefault()?.Caster ?? Landing;

    // One in it alone, two on one person, or one on someone a later hit was for.
    private bool SpiteFails(Func<PartyRole, Vector2> p, IReadOnlyList<PartyRole> hurt)
    {
        var there = Living(SpiteAt);
        var two = there.OrderBy(r => Vector2.Distance(p(r), Him) * (Far ? -1f : 1f)).Take(2).ToList();
        var groups = two.Select(t => there.Where(r => Vector2.Distance(p(r), p(t)) <= SpiteReach).ToList()).ToList();
        return groups.Any(g => g.Count < 2) || groups.Count > 1 && groups[0].Intersect(groups[1]).Any() || groups.Any(g => g.Any(r => !TakesSpite(r) && (hurt.Count == 0 || hurt.Contains(r))))
            || there.Any(r => TakesSpite(r) && !groups.Any(g => g.Contains(r)));
    }

    private Finding? AtNetherwrath(Failure f, IReadOnlyList<PartyRole> hurt)
    {
        var by = WhoseFault(SpiteAt, Living(SpiteAt), p => SpiteFails(p, hurt));
        if (by.Count == 0) return null;
        var spites = Around(SpiteAt, ActionId.TimelessSpite);
        var on = spites.Select(h => h.Aimed).OfType<PartyRole>().ToList();
        var closest = Far ? "farthest from" : "closest to";
        var what = by.Count == 1 && by[0] is var one && on.Contains(one) && !BaitsSpite(one) ? $"{You(one)} {Was(one)} one of the two {closest} him for {NearOrFar}, and it wasn't for {Them(one)}."
            : by.All(BaitsSpite) ? $"{You(by)} {Verb(by, "weren't", "wasn't")} one of the two {closest} him for {NearOrFar}{(on.Except(Everyone.Where(BaitsSpite)).ToList() is { Count: > 0 } others ? $", so Timeless Spite went to {You(others)}" : "")}."
            : by.Count == 1 && TakesSpite(by[0]) && SpitePartner(by[0]) is { } partner ? $"{You(by)} {Verb(by, "weren't", "wasn't")} with {You(partner)} for Timeless Spite."
            : $"{You(by)} {Was(by)} too close to the Timeless Spite on {You(on.Except(by).DefaultIfEmpty(by[0]))}.";
        var twice = f.Victims.Where(v => spites.Count(h => h.Hits.Contains(v)) > 1).ToList();
        var alone = spites.Where(h => h.Hits.Count == 1).SelectMany(h => h.Hits).ToList();
        var guests = spites.SelectMany(h => h.Hits).Distinct().Where(r => !TakesSpite(r)).ToList();
        var how = f.Is(ActionId.TimelessSpite)
            ? twice.Count > 0 ? $"{You(twice)} {Was(twice)} in both, and the second one kills."
                : alone.Count > 0 ? $"{You(alone)} had it alone, and it takes two people."
                : guests.Count > 0 ? $"It leaves everyone in it weak to the next hit, and for {You(guests)} that's {(IsDn ? "one of the lines" : $"the stack at the {Named(SoakedAt(1))} player clone")}, right after."
                : "It's always for the same four people, two and two, and whoever of them isn't in it dies."
            : f.Is(ActionId.HeavySlamReenacted) ? $"Timeless Spite leaves you weak to the next hit, and for {You(f.Victims)} that was the stack at the {Named(CopyOf(f.Hit))} player clone."
            : $"Timeless Spite leaves you weak to the next hit, and for {You(f.Victims)} that was one of the lines.";
        return BlameIn("Netherwrath", SpiteAt, by, what, how, by.Select(SpiteMove));
    }

    // -- The copies --

    private Finding? AtACopy(Failure f)
    {
        var (turn, copy) = (TurnAt(f.HitTime), Named(CopyOf(f.Hit)));
        var word = RepeatWord(f.Hit);
        var does = word == "landing" ? $"he landed at the {copy} player clone" : $"the {copy} player clone did its {word}";
        // Where he lands is settled a moment before he does.
        var lands = f.Is(ActionId.FirefallSplashReenacted) ? 1.5f : 0f;
        return At(turn, lands, Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place before {does}.", $"{You(by)} {Was(by)} still on {Their(by)} way when {does}.", word switch
            {
                "cone" => $"{You(by)} stood in front of the {copy} player clone when it did its cone.",
                "landing" => $"{You(by)} {Was(by)} right at the {copy} player clone when he landed there.",
                _ => $"{You(by)} {Was(by)} too close to the {copy} player clone when it did its defamation.",
            }, $"{You(by)} {Was(by)} in reach when {does}."), r => RepeatMove(r, turn, f.HitTime), word switch
            {
                "cone" => "A cone goes from the player clone across the middle, and it kills everyone in it.",
                "landing" => $"A boss clone jumps onto the player clone, the way he did the first time, and kills everyone within {Yalms(SplashReach)} of it.",
                _ => $"A defamation reaches {Yalms(BurstReach)} from the player clone, which is most of the arena.",
            }));
    }

    private Finding? At(int turn, float later, Finding? finding)
        => In($"Copies {turn + 1}", finding) is Finding.Blame blame ? blame with { Mistake = blame.Mistake with { Time = blame.Mistake.Time + later } } : finding;

    private Finding? AtARepeatedStack(Failure f)
    {
        var (turn, copy) = (TurnAt(f.HitTime), CopyOf(f.Hit));
        var spited = f.Victims.Where(v => !TakesSpite(v) && IsSpited(v, f.HitTime)).ToList();
        if (spited.Count > 0 && AtNetherwrath(f, spited) is { } earlier) return earlier;
        var guests = f.Victims.Where(v => !Soaks(v, copy)).ToList();
        if (guests.Count > 0)
            return Blame(f.HitTime, guests, $"{You(guests)} {Was(guests)} in the stack at the {Named(copy)} player clone, and it wasn't for {Them(guests)}.", $"{You(guests)} {Was(guests)} still weak from {(guests.All(g => IsSpited(g, f.HitTime)) ? "Timeless Spite" : "one of the lines")}, so the stack killed {Them(guests)}.", guests.Select(r => RepeatMove(r, turn, f.HitTime)));
        var there = Living(f.HitTime);
        var by = WhoseFault(f.HitTime, there, p => there.Count(r => Vector2.Distance(p(r), f.Hit.Centre) <= SplashReach - Edge) < 3);
        if (by.Count > 0) return NotInIt(f, by, copy, turn);
        // The others were enough.
        var slams = Around(f.HitTime, ActionId.HeavySlamReenacted);
        by = f.Victims.Where(v => !slams.Any(h => h.Hits.Contains(v))).ToList();
        return by.Count == 0 ? null : NotInIt(f, by, Direction.All.First(place => DueFrom(place) == CloneAttack.Slam && Soaks(by[0], place) && slams.Any(h => CopyOf(h) == place)), turn);
    }

    private Finding NotInIt(Failure f, IReadOnlyList<PartyRole> by, Direction copy, int turn)
        => Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left the stack at the {Named(copy)} player clone before it had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to the {Named(copy)} player clone when its stack hit.",
            $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack at the {Named(copy)} player clone.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in the stack at the {Named(copy)} player clone."),
            f.Hits.Count == 0 || f.Hit.Hits.Count == 0 ? "With nobody in it, a Heavy Slam hits everyone in the arena and leaves a bleed."
            : f.Hit.Hits.Count < 3 ? $"It needs 3 people and got {f.Hit.Hits.Count}." : "Everyone it's for has to be in it, and whoever isn't dies.", by.Select(r => RepeatMove(r, turn, f.HitTime)));

    private Finding? InARepeatedLine(Failure f)
    {
        var turn = TurnAt(f.HitTime);
        var weak = f.Victims.Where(v => f.Hits.Any(h => h.Aimed == v)).ToList();
        if (weak.Count > 0)
        {
            var spited = weak.Where(v => IsSpited(v, f.HitTime)).ToList();
            if (spited.Count > 0 && AtNetherwrath(f, spited) is { } earlier) return earlier;
            var stacked = weak.Where(v => Pull.HitsOf(ActionId.HeavySlamReenacted).Any(h => h.Hits.Contains(v) && f.HitTime - h.Time is > 0.05f and < 6f)).ToList();
            if (stacked.Count > 0)
                return Blame(RepeatsAt[turn - 1] + 1.5f, stacked, $"{You(stacked)} {Was(stacked)} in the stack at the {Named(SoakedAt(turn - 1))} player clone, and it wasn't for {Them(stacked)}.", "A stack leaves you weak to the next hit, and that was your own line.", stacked.Select(r => RepeatMove(r, turn - 1, RepeatsAt[turn - 1] + 1.5f)));
        }
        var from = f.Hit.Centre;
        var lined = Around(f.HitTime, ActionId.ScaldingWavesReenacted).Select(h => h.Aimed).OfType<PartyRole>().ToList();
        var by = WhoseFault(f.HitTime, lined.Concat(f.Victims), p => f.Victims.Any(v => lined.Any(t => t != v && IsInLine(from, p(t), p(v)))));
        if (by.Count == 0) return null;
        const string how = "The lines come again from where he lands, at the same four people as the first time. Each one kills everyone else in it.";
        var owner = WhoseLine(f, by);
        return by.Contains(owner) && !f.Victims.Contains(owner)
            ? Blame(f.HitTime, by, $"{You(by)} brought {Their(by)} line onto {You(f.Victims)}.", how, by.Select(r => RepeatMove(r, turn, f.HitTime)))
            : Blame(f.HitTime, by, Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place and stepped into the line for {You(owner)}.", $"{You(by)} {Was(by)} still on {Their(by)} way, in the line for {You(owner)}.", $"{You(by)} stood in the line for {You(owner)}.", $"{You(by)} {Was(by)} in the line for {You(owner)}."), how, by.Select(r => RepeatMove(r, turn, f.HitTime)));
    }

    private Direction SoakedAt(int turn) => CopiesOf(turn) is var (a, b) && DueFrom(a) == CloneAttack.Slam ? a : b;

    // One of the stacks hit everyone.
    private Finding? NobodyInAStack(Failure f)
    {
        if (!f.Is(ActionId.UnmitigatedImpact) && f.StatusId != StatusId.SustainedDamage) return null;
        if (Pull.HitsOf(ActionId.HeavySlamReenacted).LastOrDefault(h => h.Hits.Count == 0 && h.Time < f.Time) is not { } empty) return null;
        var copy = CopyOf(empty);
        var due = Living(empty.Time).Where(r => Soaks(r, copy)).ToList();
        return due.Count == 0 ? null : NotInIt(f with { Hits = [empty] }, due, copy, TurnAt(empty.Time));
    }

    // -- What to do instead --

    // For someone who had the right place and left it, or only got there too late.
    private string Opening(PartyRole role, float time, string until)
        => LeftEarly(role, time) ? $"You had the right place, so just stay there until {until}. " : OnTheWay(role, time) ? "You were going to the right place, so all you have to change is to go sooner. " : "";

    private string PlacesRule => State.Plans.Replication2 switch
    {
        Replication2Plan.BananaCodex => "West gets him, northwest and southwest the stacks, north and south the cones, northeast and southeast the defamations, and east gets no tether.",
        Replication2Plan.Ushiko => "East gets him, northeast and southeast the stacks, north and south the cones, northwest and southwest the defamations, and west gets no tether.",
        _ => "North gets him, northeast and northwest the cones, east and west the stacks, southeast and southwest the defamations, and south gets no tether.",
    };

    private string TetherRule => $"The place of your player clone decides which tether is yours. {PlacesRule} There are two boss clones of each kind, so start looking from {Named(Front)}. Copies on the {Named(Front.Rotate(2))} side go around clockwise, player clones on the {Named(Front.Rotate(-2))} side counterclockwise, and you take the first one of your kind.{(IsDn ? " A boss clone right at north counts for the east side." : "")}";

    private Vector2 TakesItAt(PartyRole role) => TetherOf(role) switch
    {
        null => Out(PlaceOf(role), 7.2f),
        CloneAttack.Splash => Out(Front, 2.9f),
        _ => CloneOf(role) * (6.4f / ClonesOut),
    };

    private Fix PassMove(PartyRole role)
    {
        const string locks = "until he starts casting Firefall Splash. That's when they lock";
        var instead = TetherOf(role) switch
        {
            null => $"Your player clone was {Named(PlaceOf(role))}, and that place gets no tether. So wait right in front of your player clone and keep out of the way of the others. If you have a tether at first, whoever it's for comes and takes it. Don't walk through any of the tethers {locks}.",
            CloneAttack.Splash => $"Your player clone was {Named(PlaceOf(role))}, so yours was the tether to him. As soon as the tethers appear, step in between him and whoever has it, right in front of him, and it jumps to you. Then stay there {locks}.",
            var kind => $"Your player clone was {Named(PlaceOf(role))}, so yours was the {Word(kind.Value)} of the boss clone {Toward(CloneOf(role))}. As soon as the tethers appear, step in between that boss clone and whoever has it, close to the boss clone, and it jumps to you. Then stay there {locks}.",
        };
        return Do(role, Lock, instead, TetherRule) with { Where = TakesItAt(role), Pictures = [PassPicture(role)] };
    }

    private string SplashRule => $"He lands on whoever has his tether, {Named(Front)}. Right after that, one of the lines goes from there to each of the four people closest to him. With {PlanName} those are the two stacks and the two cones, so they stand at the {Named(Front)} edge. Everyone else has to be far away: the two defamations {FarOut}, and the person without a tether {Named(Front.Flip())} for the third one, which goes to whoever is farthest from him.";
    private string FarOut => IsDn ? "just south of east and west" : "north and south";

    // From the lock to the third defamation: everyone has one place for all of it.
    private Fix SplashMove(PartyRole role, float time)
    {
        var spot = Ground(SpotOf(role, time));
        var instead = Opening(role, time, "all three defamations have hit") + TetherOf(role) switch
        {
            CloneAttack.Splash => $"You had the tether to him, so you decide where he lands. When he starts casting Firefall Splash, go {spot}, where nobody else is, and stay there until all three defamations have hit. The landing leaves you weak to them.",
            CloneAttack.Burst => $"You had a defamation, and it reaches {Yalms(BurstReach)}. When he starts casting Firefall Splash, take it all the way {spot}, and stay there until it has hit.",
            null => $"You had no tether, so the third defamation was yours, and you have to be the farthest from him. He lands {Named(Front)}, so when he starts casting Firefall Splash, run straight across to the other side, {spot}. Stay there until it has hit.",
            var kind => $"You had a {Word(kind.Value)}, so you're one of the four who take the lines. When he starts casting Firefall Splash, go {spot}. {AlongTheEdge(role)} Stay there until all three defamations have hit, because the line leaves you weak to them.",
        };
        return Do(role, time, instead, SplashRule) with { Pictures = [SplashPicture(role, time)] };
    }

    private string AlongTheEdge(PartyRole role)
        => $"The two {(IsDn ? "cones" : "stacks")} stand next to each other there, with the {(IsDn ? "stacks" : "cones")} outside of them, and you're on the {Half(role)} side because your player clone was.";

    private Fix SlamMove(PartyRole role)
        => Do(role, SlamsAt, $"{Opening(role, SlamsAt, "both stacks have hit")}When the third defamation has hit, run straight to him and stack with {You(StackGroup(role))}. Your group was the {Half(role)} one, {Ground(SpotOf(role, SlamsAt))}. Stay until both stacks have hit.",
            $"Each boss clone with a stack jumps onto whoever has its tether. A stack needs three people and leaves them weak to the other one, so you split four and four by where your player clones are. The {Named(Front.Rotate(2))} ones go together, with {Named(Front)}, and the {Named(Front.Rotate(-2))} ones with {Named(Front.Flip())}.");

    private Fix ConeMove(PartyRole role)
        => Do(role, ConesAt, $"Your cone goes off right after the stacks, and it goes the way you're facing. {(Pull.At(role, ConesAt).Off > OnSpot ? $"So stay in your stack, {Ground(SpotOf(role, ConesAt))}, a step closer to him than the others," : "You were in the right place, a step closer to him than the rest of your group, so all you have to do is")} {(Pull.At(role, ConesAt).Off > OnSpot ? "and face him" : "face him")}. Then it goes out past him, where nobody is.",
            "Both groups stand on the same side of him. So a cone is only clear of everyone when its player stands closest to him and looks at him. Keep attacking him and you stay turned the right way.");

    private Fix StayBehindMove(PartyRole role)
        => Do(role, ConesAt, $"{Opening(role, ConesAt, "both cones have hit")}After the stacks, stay with your group, {Ground(SpotOf(role, ConesAt))}. The person with the cone stands a step closer to him than you and faces him, so their back is to you. Go behind him only when both cones have hit.",
            "The cones come right after the stacks, and Snaking Kick's cast bar is already up by then. It's long enough to wait for them.");

    private Fix KickMove(PartyRole role)
    {
        var facing = Around(KickAt, ActionId.SnakingKick).FirstOrDefault()?.Area is { } area ? new Vector2(MathF.Sin(area.Source.Rotation), MathF.Cos(area.Source.Rotation)) : -Landing;
        return Do(role, KickAt, $"{Opening(role, KickAt, "Snaking Kick has hit")}When the two cones have hit, run past him to his other side. He was facing {TrueDir(facing)}, so that was {Ground(SpotOf(role, KickAt))}. Stay close behind him until it hits.",
            $"He turns to someone at the start of the cast and then doesn't turn any more. You've all just stacked on the same side of him, so that's where he looks, and the {Named(Front)} side behind him is safe.") with { Pictures = [KickPicture(role, facing)] };
    }

    private string SpiteRule => IsDn
        ? "Near puts Timeless Spite on the two people closest to him, Far on the two farthest away. It leaves you weak to the next hit. The four at the edge get the lines right after it, so the two defamations take it, each with someone. The person who had his tether goes with the east one, the person without a tether with the west one."
        : $"Near puts Timeless Spite on the two people closest to him, Far on the two farthest away. It leaves you weak to the next hit, and that's a stack for the other four. So with {PlanName} the stacks and cones take it, whichever it is. Their lines come late enough.";

    private Fix SpiteMove(PartyRole role)
    {
        var spot = Ground(SpotOf(role, SpiteAt));
        var opening = Opening(role, SpiteAt, "Timeless Spite has hit");
        var partner = SpitePartner(role);
        var instead = !IsDn && TakesSpite(role) ? TetherOf(role) == CloneAttack.Slam
                ? $"When Snaking Kick has hit, go to your place for it and stay there, whichever it says: just inside his target ring, {spot}, with {You(partner ?? role)} right behind you. Near goes to you, Far goes to {Them(partner ?? role)}, and either way you share it."
                : $"When Snaking Kick has hit, go to your place for it and stay there, whichever it says: outside his target ring, {spot}, right behind {You(partner ?? role)}. Far goes to you, Near goes to {Them(partner ?? role)}, and either way you share it."
            : !IsDn ? $"When Snaking Kick has hit, wait on the edge of his target ring {(Front == Direction.W ? "on the side away from the middle" : "on the side of the middle")}, {spot}, with {You(With(r => r != role && !TakesSpite(r)))}. There you're neither the closest nor the farthest. You must not get it, because the stack at the {Named(SoakedAt(1))} player clone is yours and comes right after."
            : !TakesSpite(role) ? $"When Snaking Kick has hit, go to the north edge for the lines, {spot}. There you're neither the closest nor the farthest, and more than {Yalms(SpiteReach)} from the ones who get it."
            : TetherOf(role) == CloneAttack.Burst ? $"You had a defamation, so Netherwrath is yours. Stand next to {You(partner ?? role)}, {spot}, and look at his cast bar. {(Far ? "It said Far, so step out until you're farther from him than anyone else." : "It said Near, so step in to the edge of his target ring and be the closest.")} Stay until Timeless Spite has hit."
            : $"{You(partner ?? role)} had a defamation, so Netherwrath was for {Them(partner ?? role)}, and you share it. {(Far ? $"It said Far, so stay a few steps closer to him than {They(partner ?? role)} do" : $"It said Near, so stay a few steps farther from him than {They(partner ?? role)} do")}, {spot}. Stay until Timeless Spite has hit.";
        return Do(role, SpiteAt, opening + instead, SpiteRule) with { Pictures = [SpitePicture(role)] };
    }

    // "a defamation northeast and a stack southwest"
    private string TurnText(int turn)
    {
        var (first, second) = CopiesOf(turn);
        if (DueFrom(second) == CloneAttack.Splash) (first, second) = (second, first);
        return DueFrom(first) == DueFrom(second) ? $"{Word(DueFrom(first))}s {Named(first)} and {Named(second)}"
            : DueFrom(first) == CloneAttack.Splash ? $"he lands {Named(first)} with the lines while a {Word(DueFrom(second))} goes off {Named(second)}" : $"a {Word(DueFrom(first))} {Named(first)} and a {Word(DueFrom(second))} {Named(second)}";
    }

    private string OrderRule => $"The player clones go in the order they came up at the start: north and south, northeast and southwest, east and west, southeast and northwest. Each does again what its player's tether did, so with {PlanName} it always goes the same. First {TurnText(0)}, then {TurnText(1)}, then {TurnText(2)}, and at the end {TurnText(3)}.";

    // What everyone waits for before they go to their place for it.
    private string SignalFor(int turn) => turn switch
    {
        0 => "Snaking Kick has hit",
        1 => IsDn ? "the lines from the north player clone have hit" : "the cones from north and south have hit",
        2 => IsDn ? "the cone from the northeast player clone has hit" : $"the stack at the {Named(SoakedAt(1))} player clone has hit",
        _ => IsDn ? "the stacks have hit" : "the lines have hit",
    };

    private Fix RepeatMove(PartyRole role, int turn, float time)
    {
        var spot = Ground(SpotOf(role, time));
        return Do(role, time, Opening(role, time, WhatEnds(turn)) + (IsDn ? InDn(role, turn, spot) : IsLinedUp(role) ? AtTheWall(role, turn, spot) : Soaking(turn, spot)), OrderRule) with { Pictures = [.. RepeatPictures(role, turn, time)] };
    }

    private string WhatEnds(int turn) => turn switch
    {
        0 => IsDn ? "the lines from the north player clone have hit" : "both cones have hit",
        1 => IsDn ? "the northeast player clone's cone has hit" : $"the stack at the {Named(SoakedAt(1))} player clone has hit",
        2 => IsDn ? "both stacks have hit" : "the lines have hit",
        _ => IsDn ? "the northwest player clone's cone has hit" : $"the stack at the {Named(SoakedAt(3))} player clone has hit",
    };

    // The four who aren't lined up, on the one side the defamations don't reach.
    private string Soaking(int turn, string spot) => turn switch
    {
        0 => $"Wait at your place for Netherwrath, {spot}, until the cones from the north and south player clones have hit. They cross in the middle and don't reach that far {Named(Front)}.",
        1 => $"When {SignalFor(1)}, go to the {Named(SoakedAt(1))} player clone, {spot}. The four of you who don't get the lines stack there. Stay until it has hit.",
        2 => $"When {SignalFor(2)}, go to the {Named(SoakedAt(3))} player clone right away. Pass him on the side of the middle, because he lands on the {Named(Front)} player clone while you run. You end {spot}, clear of the defamation from {Named(Front.Flip())}.",
        _ => $"The last stack is at the {Named(SoakedAt(3))} player clone. You're there already, {spot}, so stay with the others until it has hit.",
    };

    private string AtTheWall(PartyRole role, int turn, string spot) => turn switch
    {
        0 => $"Wait at your place for Netherwrath, {spot}, until the cones from the north and south player clones have hit. They cross in the middle and don't reach that far {Named(Front)}.",
        1 => $"When {SignalFor(1)}, go back to the {Named(Front)} edge, {spot}. {AlongTheEdge(role)} The stacks aren't yours, so you stay there until the end.",
        2 => $"You got one of the lines the first time, so you get one again, from the {Named(Front)} player clone. Stay at the edge for it, {spot}. {AlongTheEdge(role)} That way each line hits only one of you.",
        _ => $"Stay at the {Named(Front)} edge, {spot}, until the last stack has hit. It's for the other four, and you're still weak from the lines.",
    };

    private string InDn(PartyRole role, int turn, string spot)
    {
        var (mine, group) = GoesEast(role) ? ("east", "tanks and melee") : ("west", "healers and ranged");
        return turn switch
        {
            0 => IsLinedUp(role)
                ? $"You got one of the lines the first time, so you get one again, from the north player clone. Stay at the edge for it, {spot}, just outside the circle he lands in. {AlongTheEdge(role)}"
                : $"Stay at your place for Netherwrath, {spot}, until the lines have hit. The north player clone's landing and lines don't reach you there, and neither does the defamation from south.",
            1 => $"When {SignalFor(1)}, go to your half of the north edge. That's {(GoesEast(role) ? "northeast" : "northwest")} for {group}: {spot}. There you're beside the northeast player clone's cone and out of reach of the defamation from southwest.",
            2 => $"When {SignalFor(2)}, go down to the {mine} player clone. The {group} stack there: {spot}. Stay until it has hit.",
            _ => $"When {SignalFor(3)}, {(GoesEast(role) ? $"go back up north, {spot}" : $"stay on the northwest side, {spot}")}. The southeast player clone's defamation doesn't reach you there, and the northwest player clone's cone goes past you toward the middle.",
        };
    }

    // -- The pictures --

    private static MapMark Mark(MarkKind kind, Vector2 at, uint color, float size, bool filled = false) => new(kind, 0f, 0f, at, color) { Size = size, Filled = filled };
    private static MapMark Here(Vector2 at, uint color, string label) => new(MarkKind.Diamond, 0f, 0f, at, color) { Label = label };
    private static MapMark Across(Vector2 from, Vector2 to) => new(MarkKind.Line, 0f, 0f, from, Orange) { To = from + Vector2.Normalize(to - from) * 12f };
    private static IReadOnlyList<MapMark> XAt(Vector2 at, Vector2 spot) => Vector2.Distance(at, spot) > 1.5f ? [BigX(at)] : [];
    private static string WithX(IReadOnlyList<MapMark> x, string caption) => x.Count > 0 ? $"You were at the X. {caption}" : caption;

    private Picture PassPicture(PartyRole role)
    {
        var clones = Enumerable.Range(0, 6).Select(i => Here(CloneAt(i), Colour(Rolls.CloneRing[i]), Word(Rolls.CloneRing[i])));
        return WholeFloor("The tethers", TetherOf(role) is null ? "Stay in front of your own player clone." : TetherOf(role) == CloneAttack.Splash ? "Take the one to him." : "Take it close to the boss clone.", TakesItAt(role),
            clones, [Here(Vector2.Zero, White, "him"), Here(Out(PlaceOf(role), CopiesOut), Green, "your player clone")]);
    }

    private Picture SplashPicture(PartyRole role, float time)
    {
        Vector2 Spot(PartyRole r) => SpotOf(r, MathF.Min(time, r == role ? time : LinesAt));
        var him = Holding(CloneAttack.Splash) is [var on, ..] ? Spot(on) : Landing;
        var x = XAt(At(role, time), SpotOf(role, time));
        return WholeFloor("Until the third defamation", WithX(x, "Only the four at the edge get the lines."), SpotOf(role, time),
            [Mark(MarkKind.Circle, him, Blue, SplashReach), Here(him, White, "him")],
            Everyone.Where(r => IsLinedUp(r)).Select(r => Across(him, Spot(r))),
            Everyone.Where(r => TetherOf(r) is null or CloneAttack.Burst).Select(r => Mark(MarkKind.Circle, r == role ? SpotOf(r, time) : Spot(r), Purple, BurstReach)),
            Everyone.Where(r => r != role).Select(r => Here(Spot(r), Grey, ShortName(r))), x);
    }

    private Picture KickPicture(PartyRole role, Vector2 facing)
    {
        var x = XAt(At(role, KickAt), SpotOf(role, KickAt));
        return WholeFloor("Snaking Kick", WithX(x, "Behind him is safe."), SpotOf(role, KickAt),
            [new MapMark(MarkKind.Cone, 0f, 0f, Landing, Orange) { Size = 40f, Angle = MathF.Atan2(facing.X, facing.Y), Width = MathF.PI / 2f, Filled = true }, Here(Landing, White, "him")], x);
    }

    private Picture SpitePicture(PartyRole role)
    {
        var x = XAt(At(role, SpiteAt), SpotOf(role, SpiteAt));
        return WholeFloor(NearOrFar, WithX(x, "The two circles are the stacks."), SpotOf(role, SpiteAt), [Here(Him, White, "him"), Mark(MarkKind.Circle, Him, Grey, SplashReach)],
            Everyone.Where(BaitsSpite).Select(r => Mark(MarkKind.Circle, SpotOf(r, SpiteAt), Yellow, SpiteReach)), Everyone.Where(r => r != role).Select(r => Here(SpotOf(r, SpiteAt), Grey, ShortName(r))), x);
    }

    private string WhatThePairDoes(int turn) => $"{char.ToUpperInvariant(TurnText(turn)[0])}{TurnText(turn)[1..]}.";

    private static readonly string[] Pairs = ["first", "second", "third", "last"];

    private IEnumerable<Picture> RepeatPictures(PartyRole role, int turn, float time)
    {
        var x = XAt(At(role, time), SpotOf(role, time));
        var from = SpotOf(role, turn == 0 ? KickAt : RepeatsAt[turn - 1] + 1.6f);
        var to = SpotOf(role, time);
        if (turn > 0 && Vector2.Distance(from, to) > 3f)
            yield return WholeFloor("Before", $"Wait for this first: {TurnText(turn - 1)}.", from, CopiesDo(turn - 1));
        yield return WholeFloor($"The {Pairs[turn]} pair of player clones", WithX(x, WhatThePairDoes(turn)), to, CopiesDo(turn), Vector2.Distance(from, to) > 3f ? StepFrom(from, to) : [], x);
    }

    private IEnumerable<MapMark> CopiesDo(int turn)
    {
        var (first, second) = CopiesOf(turn);
        foreach (var copy in new[] { first, second })
        {
            var at = Out(copy, CopiesOut);
            switch (DueFrom(copy))
            {
                case CloneAttack.Projection: yield return new MapMark(MarkKind.Cone, 0f, 0f, at, Orange) { Size = 40f, Angle = MathF.Atan2(-at.X, -at.Y), Width = ConeHalf, Filled = true }; break;
                case CloneAttack.Burst: yield return Mark(MarkKind.Circle, at, Orange, BurstReach, filled: true); break;
                case CloneAttack.Slam: yield return Mark(MarkKind.Circle, at, Yellow, SplashReach, filled: true); break;
                default:
                    yield return Mark(MarkKind.Circle, at, Orange, SplashReach, filled: true);
                    foreach (var role in Everyone.Where(IsLinedUp)) yield return Across(at, SpotOf(role, RepeatsAt[turn] + 1.5f));
                    break;
            }
            yield return Here(at, White, Word(DueFrom(copy)));
        }
    }
}

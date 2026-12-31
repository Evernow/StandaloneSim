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
using Times = AnoMech.Scenarios.M12s.M12sIdyllicTowers;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sIdyllicTowersReview(Pull pull, M12sPlayed played) : M12sReview(pull, played)
{
    private const float LineAt = 389.16f, ThrownUntil = 392.6f, HotUntil = 394.11f, TearOpens = 409.8f, IntoIt = 411.7f, TheyLand = 414.8f, VisionGoes = 416.18f, VisionGoesAgain = 439.01f, PlatformsShow = 436.81f, TearOpensAgain = 448.6f, ComesOut = 450.3f;
    private const float KickReach = 10f, SlamReach = 5f, BurstReach = 20f, StoneReach = 4f, NearAStack = 6f, CopiesOut = 14f, HitboxOnBoth = 9f, AtTheEdge = 16.5f, ComesOutAt = -7.5f;
    private const uint Brown = 0xC08A4A, WindGreen = 0x7FE0A0;

    protected override IReadOnlyList<ReviewName> Names { get; } =
    [
        LindwurmII,
        Name("Idyllic Dream", "The long part of the fight that began with his cast of that name. First came the tethers, then these meteors."),
        Name("boss clone", "A copy of Lindwurm II. It can't be hit, but it attacks.", "boss clones"),
        Name("player clone", "A copy of a player, on one of eight places around him. It does what its player's tether did: a stack or a burst.", "player clones"),
        Name("platform", "What's left of the stage while it's split: a round one in the west and one in the east.", "platforms"),
        Name("Arcadian Arcanum", "The light that hit two people on each platform the first time the stage was split. A second hit of light kills them."),
        Name("wind meteor", "The white and green one. It throws whoever takes it, and gives them Faraway Portent.", "wind meteors"),
        Name("dark meteor", "The white and purple one. It shoots a line at whoever takes it, and gives them Doom and Nearby Portent.", "dark meteors"),
        Name("earth meteor", "The brown one. A spike of stone comes out of the floor where it landed.", "earth meteors"),
        Name("fire meteor", "The red one. It makes whoever takes it Hot-blooded.", "fire meteors"),
        Name("Hot-blooded", "Whoever moves while they have it explodes. Attacking and casting are fine."),
        Name("Doom", "Kills when its timer runs out. Esuna takes it off, and so does a bard's Warden's Paean."),
        Name("Faraway Portent", "When it runs out, a cone goes from you to whoever is farthest away."),
        Name("Nearby Portent", "When it runs out, a cone goes from you to whoever is closest."),
        Name("portent", "Faraway Portent or Nearby Portent. Light hits whoever has one when it runs out, and a cone comes out of them.", "portents", "Lindwurm's Portent"),
        Name("Twisted Vision", "His cast before the scenery changes. Whatever he showed before the change happens after it."),
        Name("Temporal Curtain", "Opens a tear in the east. One boss clone jumps into it, and at the very end it comes back out in the north."),
        Name("Reenactment", "The player clones do again what their players' tethers did. Four go first, and the other four after the platforms."),
        Name("Snaking Kick", "A circle of 10 yalms around the boss clone that uses it. That's a whole platform."),
        Name("Power Gusher", "Two cones, each a quarter of the stage: to the boss clone's left and right, or ahead of it and behind it."),
    ];

    private M12sDream Dream => State.Objects.Dream;
    private IdyllicDreamPlan Plan => State.Plans.IdyllicDream.Tethers();

    // -- The rings --

    private static string Side(bool east) => east ? "east" : "west";
    private static bool IsEast(PartyRole role) => !role.IsFirstOfItsPair();
    private static Vector2 RingAt(int ring) => Flat(Split.Towers[ring]);
    private static int Own(PartyRole role) => M12sIdyllicTowersWalks.Own(role);
    private static PartyRole Partner(PartyRole role) => Everyone.First(r => Own(r) == (Own(role) ^ 1));
    private static PartyRole OwnerOf(int ring) => Everyone.First(r => Own(r) == ring);
    private bool IsLit(PartyRole role) => Dream.Lit.Contains(role);
    private int Mine(PartyRole role) => M12sIdyllicTowersWalks.TowerFor(role, IsLit, Rolls.DarkIsOutsideWest);
    private bool Trades(PartyRole role) => Mine(role) != Own(role);
    private Meteor MeteorOf(int ring) => Split.MeteorAt(ring, Rolls.DarkIsOutsideWest);
    private PartyRole TakerOf(int ring) => Everyone.First(r => Mine(r) == ring);

    // With him in front of you.
    private static string RingName(int ring)
        => RingAt(ring) is var at ? $"{(M12sIdyllicTowersWalks.IsInner(ring) ? "front" : "back")} {(at.X < 0f == at.Y < 0f ? "left" : "right")}" : "";
    private static string RingOn(int ring) => $"the {RingName(ring)} one on the {Side(RingAt(ring).X > 0f)} platform, looking at him";
    private static string Called(Meteor meteor) => meteor switch { Meteor.Wind => "wind meteor", Meteor.Dark => "dark meteor", Meteor.Earth => "earth meteor", _ => "fire meteor" };
    private static string Look(Meteor meteor) => meteor switch { Meteor.Wind => "the white and green one", Meteor.Dark => "the white and purple one", Meteor.Earth => "the brown one", _ => "the red one" };
    private static bool BringsLight(Meteor meteor) => meteor is Meteor.Wind or Meteor.Dark;
    private static uint Colour(Meteor meteor) => meteor switch { Meteor.Wind => WindGreen, Meteor.Dark => Dark, Meteor.Earth => Brown, _ => Fire };

    private static int? RingUnder(Vector2 at) => Enumerable.Range(0, Split.Towers.Count).Where(ring => Vector2.Distance(at, RingAt(ring)) <= Split.TowerRadius).OrderBy(ring => Vector2.Distance(at, RingAt(ring))).Cast<int?>().FirstOrDefault();
    private float SoakedAt => Around(Times.SoakedAt, ActionId.CosmicKiss).Select(h => (float?)h.Time).FirstOrDefault() ?? Times.SoakedAt;
    private int? RingOf(PartyRole role) => Alive(role, SoakedAt) ? RingUnder(At(role, SoakedAt)) : null;
    private Meteor? Took(PartyRole role) => RingOf(role) is { } ring ? MeteorOf(ring) : null;
    private Vector2 LandsAt(PartyRole role) => RingOf(role) is { } ring && At(role, Times.ElementsAt) - RingAt(ring) is var off && off.Length() > 0.01f ? RingAt(ring) + Vector2.Normalize(off) * Times.ThrowDistance : Vector2.Zero;

    private static Vector2 PlatformAt(bool east) => new(east ? Split.PlatformsAt : -Split.PlatformsAt, 0f);
    private static bool IsOnA(Vector2 at) => MathF.Min(Vector2.Distance(at, PlatformAt(false)), Vector2.Distance(at, PlatformAt(true))) <= Split.PlatformRadius;

    // -- The portents --

    private static readonly float[] Checks = [390.17f, 391.17f, 392.18f, 393.17f];

    private IReadOnlyList<PartyRole> Holders => Everyone.Where(r => Took(r) is { } meteor && BringsLight(meteor)).ToList();
    private float GoOffAt => Around(Times.PortentsGoOffAt, ActionId.LindwurmsThunder).Select(h => (float?)h.Time).FirstOrDefault() ?? Times.PortentsGoOffAt;

    // Light on whoever has a portent, and every cone, is one.
    private Dictionary<PartyRole, int> HitsAsTheyStand(Func<PartyRole, Vector2> p, float time)
    {
        var alive = Living(time);
        var hits = alive.ToDictionary(r => r, r => Holders.Contains(r) ? 1 : 0);
        foreach (var holder in Holders)
        {
            if (Goes(holder, p, alive) is not { } to) continue;
            var middle = Vector2.Normalize(p(to) - p(holder));
            foreach (var other in alive.Where(r => r != holder && Vector2.Dot(middle, Vector2.Normalize(p(r) - p(holder))) >= MathF.Cos(M12sIdyllicDreamActions.ConeOfAPortent))) hits[other]++;
        }
        return hits;
    }

    private PartyRole? Goes(PartyRole holder, Func<PartyRole, Vector2> p, IReadOnlyList<PartyRole> alive)
    {
        var others = alive.Where(r => r != holder).OrderBy(r => Vector2.Distance(p(r), p(holder))).Cast<PartyRole?>().ToList();
        return Took(holder) == Meteor.Dark ? others.FirstOrDefault() : others.LastOrDefault();
    }

    // -- The understudies --

    private static string SetName(bool second) => $"the {(second ? "second" : "first")} set of player clones";
    private static float SlamsAt(bool second) => second ? Times.SecondSlamsAt : Times.FirstSlamsAt;
    private static float BurstsAt(bool second) => second ? Times.SecondBurstsAt : Times.FirstBurstsAt;
    private static Vector2 CopyAt(int place) => Flat(M12sUnderstudy.At(Direction.All[place]).Position);
    private IReadOnlyList<int> Set(bool second) => M12sDream.Reenacting(Rolls, second).ToList();
    private IReadOnlyList<int> Those(bool second, bool slam) => Set(second).Where(place => Dream.CopySlams(Rolls, place, Dream.After) == slam).ToList();
    private bool CardinalsAre(bool second) => Rolls.CardinalUnderstudiesFirst != second;
    private int? StackOf(PartyRole role, bool second) => Those(second, slam: true).OrderBy(place => Vector2.Distance(CopyAt(place), SpotOf(role, SlamsAt(second)))).Cast<int?>().FirstOrDefault();
    private int? StackUnder(PartyRole role, bool second, float time) => Those(second, slam: true).Where(place => Vector2.Distance(CopyAt(place), At(role, time)) <= SlamReach).Cast<int?>().FirstOrDefault();
    private IReadOnlyList<PartyRole> BelongIn(int place, bool second) => Everyone.Where(r => Pull.Seats[(int)r] is not null && StackOf(r, second) == place).ToList();

    // -- The two on the platforms, and the one in the tear --

    private bool KickIsEast => Rolls.KickPlatform != Direction.W;
    private bool PlatformConesGoSideways => !Rolls.TearTakesSideways;
    private static string Aims(bool sideways) => sideways ? "to its left and right" : "ahead and behind";

    // -- What it was --

    protected override void Describe()
    {
        Fact("Arcadian Arcanum", $"it hit {(Dream.Lit.Count == 0 ? "nobody" : Dream.Lit.All(r => r.IsDps()) ? "the DPS" : Dream.Lit.All(r => !r.IsDps()) ? "the tanks and healers" : You(Dream.Lit.Order()))}");
        Fact("Your meteor", r => $"the {Called(MeteorOf(Mine(r)))}, {RingOn(Mine(r))}{(Trades(r) ? $". You had to trade for it with {You(Partner(r))}" : "")}");
        Fact("Your stacks", r => (StackOf(r, false), StackOf(r, true)) is ({ } first, { } second) ? $"{Octants[first]}, then {Octants[second]}" : null);
        Fact("The free platform", $"{Side(!KickIsEast)}, {(PlatformConesGoSideways ? "north or south of the boss clone there" : "to its left and right")}");
        Fact("The last cones", $"{Aims(Rolls.TearTakesSideways)}, so {(Rolls.TearTakesSideways ? "north or south" : "east or west")} of the boss clone was free");

        Step("The split", Times.SplitsAt, "The middle of the stage falls away again, and the rings are back on the two platforms.", OnWhich(Times.SplitsAt));
        Step("The meteors", SoakedAt, "One comes down in each of the eight rings, and each needs one person.", r => RingOf(r) switch
        {
            null => $"{You(r)} {Was(r)} in no ring.",
            { } ring when Everyone.Where(o => o != r && RingOf(o) == ring).ToList() is { Count: > 0 } others => $"{You(r)} took the {Called(MeteorOf(ring))} together with {You(others)}.",
            { } ring => $"{You(r)} took the {Called(MeteorOf(ring))}.",
        });
        Step("What they leave", LineAt + 0.4f, "Wind throws, dark shoots a line and leaves Doom, earth breaks out of the floor, and fire makes Hot-blooded.", r => Took(r) switch
        {
            Meteor.Wind => $"{You(r)} {(IsOnA(LandsAt(r)) ? $"flew to the {Side(LandsAt(r).X > 0f)} platform" : "flew past both platforms")}.",
            Meteor.Dark => $"{You(r)} had the line and Doom.",
            Meteor.Earth => $"{You(r)} had to get away from the stone.",
            Meteor.Fire => $"{You(r)} {Was(r)} Hot-blooded.",
            _ => $"{You(r)} had none of it.",
        });
        Step("The portents", GoOffAt, "Four cones come out of the people with wind and dark, two at whoever is closest to them and two at whoever is farthest away.", PortentResult);
        Step("The way back", Times.IsWholeAt, "The middle of the stage is back, and so are the eight player clones.", r => $"{You(r)} {Was(r)} {Ground(At(r, Times.IsWholeAt))}.");
        foreach (var second in new[] { false, true })
        {
            Step(second ? "Second set" : "First set", BurstsAt(second), SetText(second), r => SetResult(r, second));
            if (second) continue;
            Step("The split again", Times.SplitsAgainAt, "The middle falls away for the last time.", OnWhich(Times.SplitsAgainAt));
            Step("On the platforms", Times.PlatformConesAt, $"The boss clone in the {Side(KickIsEast)} kicks its whole platform, and the one in the {Side(!KickIsEast)} aims {Aims(PlatformConesGoSideways)}.", r => HitResult(r, Times.PlatformConesAt, ActionId.SnakingKickCircle, ActionId.PowerGusher));
        }
        Step("The last cones", Times.TearConesAt, $"The boss clone from the tear is back, in the north, and aims {Aims(Rolls.TearTakesSideways)}.", r => HitResult(r, Times.TearConesAt, ActionId.PowerGusher));
        DrawTheMeteors();
        DrawTheRest();
    }

    private Func<PartyRole, string> OnWhich(float time) => r => IsOnA(At(r, time)) ? $"{You(r)} {Was(r)} on the {Side(At(r, time).X > 0f)} platform." : $"{You(r)} {Was(r)} on neither platform.";

    private string PortentResult(PartyRole role)
    {
        var (light, cones) = (Around(Times.PortentsGoOffAt, ActionId.LindwurmsGlare).Count(h => h.Hits.Contains(role)), Around(Times.PortentsGoOffAt, ActionId.LindwurmsThunder).Count(h => h.Hits.Contains(role)));
        return (light, cones) switch
        {
            (0, 0) => $"Nothing hit {You(role)}.",
            (0, 1) => $"{You(role)} took one of the cones.",
            (0, _) => $"{Capital(Count(cones))} cones hit {You(role)}.",
            (_, 0) => $"{You(role)} had a portent, and no cone hit {Them(role)}.",
            _ => $"{You(role)} had a portent, and a cone hit {Them(role)} on top of it.",
        };
    }

    private string SetText(bool second) => $"The player clones on the {(CardinalsAre(second) ? "cardinals" : "intercardinals")}. {(Those(second, slam: true) is { Count: > 0 } stacks ? $"The ones in the {Join(stacks.Select(p => Octants[p]).ToList())} are stacks" : "None of them is a stack")}, and {(Those(second, slam: false) is { Count: > 0 } bursts ? $"the ones in the {Join(bursts.Select(p => Octants[p]).ToList())} burst" : "none bursts")}.";

    private string SetResult(PartyRole role, bool second)
    {
        if (Around(BurstsAt(second), ActionId.ManaBurstReenacted).FirstOrDefault(h => h.Hits.Contains(role)) is { } burst) return $"The burst in the {Octants[PlaceOf(burst)]} hit {You(role)}.";
        return Around(SlamsAt(second), ActionId.HeavySlamReenacted).FirstOrDefault(h => h.Hits.Contains(role)) is { } slam ? $"{You(role)} {Was(role)} in the {Octants[PlaceOf(slam)]} stack, with {slam.Hits.Count} in it." : $"{You(role)} {Was(role)} in neither stack.";
    }

    private string HitResult(PartyRole role, float time, params uint[] actions) => Around(time, actions).Any(h => h.Hits.Contains(role)) ? $"It hit {You(role)}." : $"{You(role)} {Was(role)} out of it.";

    private static int PlaceOf(PullHit hit) => Direction.Snap(new Vector3(hit.Centre.X, 0f, hit.Centre.Y)).Index();

    protected override uint? HitColor(PullHit hit) => hit.ActionId switch
    {
        ActionId.PowerGusher or ActionId.SnakingKickCircle or ActionId.PyreticWurm => Orange,
        ActionId.LindwurmsDark => Dark,
        ActionId.LindwurmsStone => Brown,
        ActionId.LindwurmsThunder => Light,
        ActionId.HeavySlamReenacted => Yellow,
        ActionId.ManaBurstReenacted => Purple,
        _ => null,
    };

    // -- What went wrong --

    protected override Finding? ExplainPart(Failure f)
    {
        if (f.StatusId == StatusId.Doom) return NobodyTookItOff(f, f.Victim);
        // The healer who left it goes with whoever had it.
        if (f.Is(ActionId.LindwurmsDark) && f.Time > LineAt + 2f && Pull.Deaths.LastOrDefault(d => d.StatusId == StatusId.Doom && d.Time <= f.Time + 0.05f) is { } left) return NobodyTookItOff(f, left.Role);
        return f.ActionId switch
        {
            ActionId.UnmitigatedExplosionTowerEmpty => AtTheRings(),
            ActionId.LindwurmsDark => InTheLine(f),
            ActionId.LindwurmsStone => OnTheStone(f),
            ActionId.PyreticWurm => Moved(f),
            ActionId.LindwurmsGlare => InTheLight(f),
            ActionId.LindwurmsThunder => InTheCones(f),
            ActionId.ManaBurstReenacted => InABurst(f),
            ActionId.HeavySlamReenacted => AtTheStacks(f),
            ActionId.SnakingKickCircle => Stood(f, "$ # on the platform that got kicked.", r => FreePlatformMove(r, f.HitTime), $"The boss clone on it kicks everyone within {Yalms(KickReach)}, and nobody on that platform is farther away than that."),
            ActionId.PowerGusher => f.HitTime < Times.IsWholeForGoodAt ? InThePlatformCones(f) : InTheLastCones(f),
            _ => null,
        };
    }

    protected override Finding? Fell(Failure f)
    {
        var by = f.Victims;
        if (f.Time > Times.ElementsAt && f.Time < ThrownUntil && by.All(v => Took(v) == Meteor.Wind && !IsOnA(LandsAt(v))))
            return Blame(Times.ElementsAt, by, $"The wind meteor threw {You(by)} past the other platform.", "It throws you from the middle of its ring through where you stand, always equally far. In any direction but toward the other platform, there's nothing to land on.", by.Select(WindMove));
        var again = f.Time > Times.IsWholeAt;
        var (splits, whole) = again ? (Times.SplitsAgainAt, Times.IsWholeForGoodAt) : (Times.SplitsAt, Times.IsWholeAt);
        if (f.Time < splits - 0.05f || f.Time > whole + 0.05f) return OverTheEdge(f);
        if (f.Time < splits + 0.25f)
            return Blame(splits, by, Paced(by, splits - 0.05f, $"{You(by)} left the platform just before the stage split.", $"{You(by)} {Was(by)} still on {Their(by)} way to the platform when the stage split.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} on a platform when the stage split.", $"{You(by)} {Verb(by, "weren't", "wasn't")} on a platform when the stage split."), "Only the two platforms are left of the floor, and whoever stands anywhere else falls.",
                by.Select(r => again ? FreePlatformMove(r, splits - 0.05f) : MyPlatformMove(r)));
        var goingBack = f.Time > (again ? VisionGoesAgain : VisionGoes) && by.All(v => MathF.Abs(At(v, f.Time).X) < Split.PlatformsAt);
        if (goingBack)
        {
            var early = Blame(f.Time, by, $"{You(by)} left {Their(by)} platform before the middle of the stage was back.", "There's nothing between the two platforms until then.", by.Select(r => BackMove(r, again)));
            return again ? early : In("The way back", early);
        }
        return Blame(f.Time, by, $"{You(by)} walked off {Their(by)} platform.", "There's nothing around the two platforms while the stage is split, not even between them.", by.Select(r => StayMove(r, f.Time)));
    }

    // Whoever left one empty: they die, unless there are too many of them for anybody to live.
    private Finding? AtTheRings()
    {
        var time = SoakedAt;
        var alive = Living(time);
        var empty = Enumerable.Range(0, Split.Towers.Count).Where(ring => alive.All(r => RingOf(r) != ring)).ToList();
        var by = alive.Where(r => RingOf(r) is not { } ring || ring != Mine(r) && (empty.Contains(Mine(r)) || alive.Any(o => o != r && RingOf(o) == ring && Mine(o) == ring))).ToList();
        Note($"  empty rings: {string.Join(", ", empty)}. Not in their own: {ReviewLog.Roles(by)}");
        if (by.Count == 0) return DeadBy(time) is { Count: > 0 } dead ? Follows(dead, $"With {You(dead)} dead, too many rings stayed empty.") : null;
        var how = empty.Count > 2 ? $"{Capital(Count(empty.Count))} rings stayed empty. Each of those explodes and hits everyone, and nobody lives through that many." : $"{Capital(Count(empty.Count))} ring{(empty.Count == 1 ? "" : "s")} stayed empty. That hits everyone hard, and whoever left it empty dies.";
        return Blame(time, by, by is [var one] ? AtTheRings(one, time) : $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} rings when the meteors came down.", how, by.Select(r => RingMove(r, time)));
    }

    private string AtTheRings(PartyRole role, float time) => RingOf(role) switch
    {
        { } ring when ring == Own(role) => $"{You(role)} took the {Called(MeteorOf(ring))} and had to trade with {You(Partner(role))}.",
        { } ring when ring == Own(Partner(role)) => $"{You(role)} traded rings with {You(Partner(role))}, and this time {They(role)} had to keep {Their(role)} own.",
        { } ring => $"{You(role)} {Was(role)} in {Your(TakerOf(ring))} ring when the meteors came down.",
        _ => Paced([role], time, $"{You(role)} left {Their(role)} ring before the meteor had come down.", $"{You(role)} {Was(role)} still on {Their(role)} way to {Their(role)} ring when the meteors came down.", $"{You(role)} {Was(role)} in no ring when the meteors came down.", ""),
    };

    private Finding? InTheLine(Failure f)
    {
        var lines = Around(LineAt, ActionId.LindwurmsDark);
        var aimed = f.Victims.Where(v => lines.Any(h => h.Aimed == v && h.Hits.Count > 1)).ToList();
        if (aimed is [var one] && lines.First(h => h.Aimed == one).Hits.Where(r => r != one).ToList() is var others)
            return Blame(LineAt, aimed, $"{You(one)} aimed the line of the dark meteor at {You(others)}.", $"It goes from the middle of the ring through whoever took the meteor and on to the edge. Everyone in it gets Doom, and whoever brings it to someone else dies.", [DarkMove(one)]);
        return Blame(LineAt, f.Victims, $"{You(f.Victims)} walked into the line of the dark meteor.", "It goes from the middle of the ring through whoever took the meteor and on to the edge, and only they live through it.", f.Victims.Select(r => WaitInTheRing(r)));
    }

    private Finding? NobodyTookItOff(Failure f, PartyRole doomed)
    {
        if (Took(doomed) != Meteor.Dark && Around(LineAt, ActionId.LindwurmsDark).FirstOrDefault(h => h.Hits.Contains(doomed))?.Aimed is { } from && !Alive(from, f.Time - 0.05f)) return Follows([from], $"{You(doomed)} had Doom from it, and with one more than usual there wasn't time for all of them.");
        var healers = Everyone.Where(r => r.IsHealer() && Alive(r, f.Time - 0.05f)).ToList();
        if (healers.Count == 0) return Follows(Everyone.Where(r => r.IsHealer()).ToList(), $"With no healer left, nobody could take the Doom off {You(doomed)}.");
        var by = healers.OrderBy(h => IsForThem(h, doomed) ? 0 : 1).First();
        if (!IsForThem(by, doomed) && !HadTimeForBoth(by, f.Time)) return Follows([by.Partner()], $"That left both Dooms to {You(by)}, and there wasn't enough time left to take off {Your(doomed)} too.");
        var side = Side(At(doomed, LineAt).X > 0f);
        return Blame(f.Time, [by], by == doomed ? $"{You(by)} had Doom and didn't take it off in time." : $"{You(by)} didn't take the Doom off {You(doomed)} in time.", "It kills when its timer runs out. " + (IsForThem(by, doomed)
            ? $"It was up to {You(by)} to take off the one on the {side} platform.{(by == doomed ? "" : " A healer who leaves theirs dies along with whoever has it.")}"
            : $"The one on the {side} platform would have been for {You(by.Partner())}, who {Was([by.Partner()])} dead by then. That left it to {You(by)}."), EsunaMove(by, doomed));
    }

    // Alone from when the other healer died: a second Esuna has to wait for the recast of the first.
    private bool HadTimeForBoth(PartyRole healer, float until)
    {
        const float notices = 1f, casts = 1f, recast = 2.5f, spare = 0.5f;
        var alone = Pull.Deaths.Where(d => d.Role == healer.Partner()).Select(d => d.Time).DefaultIfEmpty(float.MinValue).First() + notices;
        var own = Pull.Statuses.Where(s => s.StatusId == StatusId.Doom && s.Stacks == 0 && s.Time < until - 0.1f && IsForThem(healer, s.Role)).Select(s => s.Time).DefaultIfEmpty(float.MaxValue).First();
        return (own < alone ? MathF.Max(alone + casts, own + recast) : alone + casts + recast) + spare <= until;
    }

    private Finding? OnTheStone(Failure f)
        => Stood(f, by => by.All(r => Took(r) == Meteor.Earth) ? Paced(by, f.HitTime, $"{You(by)} went back to {Their(by)} ring before the stone had come out.", $"{You(by)} {Was(by)} still leaving {Their(by)} ring when the stone came out.", $"{You(by)} stayed in {Their(by)} ring after the earth meteor, and the stone came out under {Them(by)}.", $"{You(by)} {Was(by)} still in {Their(by)} rings when the stone came out.")
            : $"{You(by)} {Was(by)} standing where the stone came out.", r => StoneMove(r, f.HitTime), $"It breaks out of the floor where the earth meteor came down, and hits everyone within {Yalms(StoneReach)} of that.");

    private Finding Moved(Failure f)
        => Blame(f.HitTime, f.Victims, $"{You(f.Victims)} moved while {They(f.Victims)} were Hot-blooded.", "The fire meteor leaves that on whoever takes it, and any step sets it off.", f.Victims.Select(HotMove));

    // Only when both of a pair stayed: with one of them right, the other had left a ring empty.
    private Finding? InTheLight(Failure f)
    {
        var by = f.Victims.SelectMany(v => new[] { v, Partner(v) }).Distinct().Where(r => RingOf(r) is { } ring && ring != Mine(r)).Order().ToList();
        if (by.Count == 0) return null;
        return Blame(SoakedAt, by, $"{You(by)} didn't trade rings, and {You(f.Victims)} took a meteor that comes with light.", $"Arcadian Arcanum had already hit {You(f.Victims)}, and light hits whoever has a portent when it runs out. The second time kills.", by.Select(r => RingMove(r, SoakedAt)));
    }

    private Finding? InTheCones(Failure f)
    {
        var time = GoOffAt;
        var bodies = Holders.Where(r => !Alive(r, time)).ToList();
        if (bodies.Count > 0) return Follows(bodies, $"{Your(bodies)} portent{(bodies.Count == 1 ? "" : "s")} still went off from where {They(bodies)} lay, and nobody can stand right for that.");
        var by = WhoseFault(time, Living(time), p => HitsAsTheyStand(p, time).Values.Any(n => n > 1));
        if (by.Count == 0) return DeadBy(time) is { Count: > 0 } dead ? Follows(dead, "That left the cones with too few people to go to.") : null;
        var hits = HitsAsTheyStand(r => At(r, time), time);
        var twice = hits.Where(h => h.Value > 1).Select(h => h.Key).Order().ToList();
        var struck = twice.Count == 0 ? f.Victims : twice;
        var (holding, taking) = (struck.Where(Holders.Contains).ToList(), struck.Where(r => !Holders.Contains(r)).ToList());
        var how = $"{(holding.Count == 0 ? "" : $"A cone hit {You(holding)} on top of the light from {Their(holding)} own portent. ")}{(taking.Count == 0 ? "" : $"{You(taking)} got two cones{(taking.Count == 1 ? "" : " each")}. ")}The second hit kills{(by.All(struck.Contains) || by.Any(r => !Pull.Deaths.Any(d => d.Role == r)) ? "." : ", and whoever caused it dies, too.")}";
        return Blame(time, by, Paced(by, time, $"{You(by)} left {Their(by)} place before the portents had gone off.", $"{You(by)} {Was(by)} still on {Their(by)} way when the portents went off.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} place for the portents.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} places for the portents."), how, by.Select(r => PortentMove(r, time)));
    }

    private Finding? InABurst(Failure f)
    {
        var second = f.HitTime > Times.IsWholeForGoodAt;
        var place = PlaceOf(f.Hit);
        bool AtTheirs(PartyRole r) => StackOf(r, second) is { } mine && Vector2.Distance(At(r, f.HitTime), CopyAt(mine)) <= NearAStack;
        return Stood(f, by => by.All(AtTheirs) ? $"{You(by)} {Was(by)} at {Their(by)} stack, but on the side of it that the burst in the {Octants[place]} still reaches."
            : Paced(by, f.HitTime, $"{You(by)} left {Their(by)} stack before {SetName(second)} was done, and got too close to the burst in the {Octants[place]}.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} stack when the player clone in the {Octants[place]} burst.",
                $"{You(by)} {Was(by)} too close to the player clone in the {Octants[place]} when it burst.", $"{You(by)} {Was(by)} too close to the player clone in the {Octants[place]} when it burst."),
            r => SetMove(r, second, f.HitTime), $"It reaches {Yalms(BurstReach)}, so on most of the stage there's no getting away from it.");
    }

    private Finding? AtTheStacks(Failure f)
    {
        var second = f.Time > Times.IsWholeForGoodAt;
        var time = Around(SlamsAt(second), ActionId.HeavySlamReenacted).Select(h => (float?)h.Time).FirstOrDefault() ?? SlamsAt(second);
        if (f.Hits.Count == 0)
            return Astray(time, second, f.Victims, f.Victims.All(v => StackUnder(v, second, time) is null) ? "Everyone has to be in one of the two, and whoever is in neither dies." : $"That one had enough people already, and {Their(f.Victims)} own was one short. Whoever ends up in the wrong stack like that dies.");
        var place = PlaceOf(f.Hit);
        IReadOnlyList<PartyRole> In(Func<PartyRole, Vector2> p) => Living(time).Where(r => Vector2.Distance(p(r), CopyAt(place)) <= SlamReach).ToList();
        var missing = WhoseFault(time, Living(time), p => In(p) is var here && here.Count < 3 && !(here.Count == 2 && here.All(r => r.IsTank())));
        if (missing.Count == 0) return DeadBy(time) is { Count: > 0 } dead ? Follows(dead, $"That left too few people for the stack in the {Octants[place]}.") : null;
        return Astray(time, second, missing, IsForTanks(place, second) ? "The tanks take that one with just the two of them, and it hits too hard for one alone." : f.Hit.Hits.Count == 1 ? "It hits too hard for one alone. Each stack needs three people." : $"Each stack needs 3 people, and this one got {f.Hit.Hits.Count}.");
    }

    private bool IsForTanks(int place, bool second) => BelongIn(place, second) is { Count: > 0 } those && those.All(r => r.IsTank());

    private Finding Astray(float time, bool second, IReadOnlyList<PartyRole> by, string how)
        => Blame(time, by, by is [var one] && StackUnder(one, second, time) is { } other && StackOf(one, second) is { } mine && other != mine ? $"{You(one)} {Was(one)} in the {Octants[other]} stack, and {Their(one)} own was the {Octants[mine]} one."
            : Paced(by, time, $"{You(by)} left {Their(by)} stack before it had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way to {Their(by)} stack when it hit.", $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} stack for {SetName(second)}.",
                $"{You(by)} {Verb(by, "weren't", "wasn't")} in {Their(by)} stacks for {SetName(second)}."), how, by.Select(r => SetMove(r, second, time)));

    private Finding? InThePlatformCones(Failure f)
        => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place on the platform before the cones had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way out of the cones on the platform.", $"{You(by)} stood in one of the cones on the {Side(!KickIsEast)} platform.", $"{You(by)} {Was(by)} in the cones on the {Side(!KickIsEast)} platform."),
            r => FreePlatformMove(r, f.HitTime), $"The boss clone there aimed {Aims(PlatformConesGoSideways)}, just as it had shown before.");

    private Finding? InTheLastCones(Failure f)
        => Stood(f, by => Paced(by, f.HitTime, $"{You(by)} left {Their(by)} place before the last cones had hit.", $"{You(by)} {Was(by)} still on {Their(by)} way when the last cones hit.", $"{You(by)} stood in one of the last cones.", $"{You(by)} {Was(by)} in the last cones."),
            r => LastConesMove(r, f.HitTime), $"The boss clone that came out of the tear aimed {Aims(Rolls.TearTakesSideways)}.");

    // Being there and leaving, being on the way, and being somewhere else each need their own advice.
    private T Which<T>(PartyRole role, float time, T early, T late, T away) => LeftEarly(role, time) ? early : OnTheWay(role, time) ? late : away;

    // -- What to do instead: the platforms and the meteors --

    private static IReadOnlyList<PartyRole> OnPlatformWith(PartyRole role) => Everyone.Where(r => r != role && IsEast(r) == IsEast(role)).ToList();
    private static string MyPlatform(PartyRole role) => $"Your platform is the {Side(IsEast(role))} one, with {You(OnPlatformWith(role))}.";
    private static string PlatformsRule => $"The platforms go by light party, the same as the first time: {You(Everyone.Where(r => !IsEast(r)))} west, and {You(Everyone.Where(IsEast))} east. He stays in the gap and is big enough to be hit from both. While his bar for Twisted Vision fills, the middle is still there, and it falls away a moment after the bar is full.";

    private Fix MyPlatformMove(PartyRole role)
    {
        const float time = Times.SplitsAt - 0.05f;
        var said = Which(role, time, $"{MyPlatform(role)} You were already on it, so stay there. The bar for Twisted Vision being full isn't the end of it: the middle only falls away a moment later.",
            $"{MyPlatform(role)} You were going the right way, but leave sooner: as soon as the last of the stacks and defamations is over, not when you see the bar for Twisted Vision.",
            $"{MyPlatform(role)} When the last of the stacks and defamations is over, go to his {Side(IsEast(role))} side and wait about where your ring will be: {(M12sIdyllicTowersWalks.IsInner(Mine(role)) ? "right next to him" : "a few steps behind the two who are right next to him")}. Be there before the bar for Twisted Vision is full, because the middle falls away right after it.");
        return Do(role, time, said, PlatformsRule) with { Pictures = [WholeFloor("What is left of the floor", "You were at the X.", SpotOf(role, time), ThePlatforms, [BigX(At(role, time))])] };
    }

    private Fix StayMove(PartyRole role, float time)
        => Do(role, MathF.Min(Pull.End, time), $"Watch the edge under your feet for as long as the middle is missing. Your place at that moment was {OnThePlatform(SpotOf(role, MathF.Min(Pull.End, time)))}. Walk along his target ring to get there: wherever it has floor under it, you're safe, and you can keep hitting him.",
            "Each platform is round and reaches from just inside his target ring to a bit behind the two back rings. You only have to go near its edge for a ring at the back or for the portents.") with { Pictures = [WholeFloor("What is left of the floor", "You were at the X.", SpotOf(role, MathF.Min(Pull.End, time)), ThePlatforms, [BigX(At(role, time - 0.1f))])] };

    private Fix BackMove(PartyRole role, bool again)
        => Do(role, again ? Times.IsWholeForGoodAt : Times.IsWholeAt, $"Wait at the edge of your platform until you see the floor in the middle again. The bar for Twisted Vision being full isn't enough yet. Then go to your stack{(StackOf(role, again) is { } stack ? $", the player clone in the {Marked(stack)}" : "")}.",
            $"There's time: {SetName(again)} only goes off a while after the floor is back. He stays in the gap, so you can keep hitting him from the edge of your platform while you wait.");

    private string WhyThisRing(PartyRole role)
    {
        var (partner, over) = (Partner(role), MeteorOf(Own(role)));
        return Trades(role) ? IsLit(role) ? $"Arcadian Arcanum hit you, and the meteor over your own ring was half white, so it wasn't for you." : $"Arcadian Arcanum hit {You(partner)}, and the meteor over {Their(partner)} own ring was half white, so it wasn't for {Them(partner)}."
            : IsLit(role) ? $"Arcadian Arcanum hit you, but the meteor over your own ring was {Look(over)}, and you can take that." : $"Arcadian Arcanum didn't hit you, and the meteor over your own ring was half white, so it was yours to take.";
    }

    private string AlsoTrade(PartyRole role) => Trades(role) ? " That's why you two had to trade." : "";

    private Fix RingMove(PartyRole role, float time)
    {
        var (ring, partner, stood) = (Mine(role), Partner(role), RingOf(role));
        var mine = $"{RingOn(ring)}, with {Look(MeteorOf(ring))}";
        const string Goes = "When the stage splits, the rings are back on the floor. Walk into yours right away, and don't leave it before the meteor has come down.";
        var said = Trades(role) && stood == Own(role) ? $"Trade rings with {You(partner)} this time. {WhyThisRing(role)} Your ring was {mine}. {Goes}"
            : !Trades(role) && stood == Own(partner) ? $"Keep your own ring this time: {mine}. {WhyThisRing(role)} {Goes}"
            : stood is not null ? $"Your ring was {mine}. {WhyThisRing(role)}{AlsoTrade(role)} {Goes}"
            : Which(role, time, $"Your ring was right: {mine}. Stay in it until you've seen the meteor come down, and only then move.",
                $"You were going to the right ring: {mine}. Leave as soon as the stage has split, and before that, wait close to where it will be. You know which one it is since Arcadian Arcanum.",
                $"Your ring was {mine}. {WhyThisRing(role)}{AlsoTrade(role)} {Goes}");
        return Do(role, time, said, RingsRule) with { Pictures = [WholeFloor("The meteors", "You were at the X. Your ring is the green one.", RingAt(ring), ThePlatforms, MeteorsFor(ring), [BigX(At(role, time))])] };
    }

    private string RingsRule => $"You start from the ring you stood in for Arcadian Arcanum, with the tanks and melee in front and the healers and ranged behind. The meteors hang over the rings from then on, so that's when you find out where you belong. Of the two in front, one is always half white and the other brown or red, and so are the two behind. The half white ones hit with light later on, so they're for whoever Arcadian Arcanum didn't hit, and the brown and the red one for whoever it did. If yours doesn't fit, you trade with the one beside you, tank with melee and healer with ranged. It's always the front two who trade on both platforms, or the back two on both. This time it was the {(Everyone.Any(r => Trades(r) && M12sIdyllicTowersWalks.IsInner(Own(r))) ? "front" : "back")} ones.";

    // Where in the ring, seen from its middle.
    private string PartOfTheRing(PartyRole role) => TrueDir(SpotOf(role, SoakedAt) - RingAt(Mine(role)));

    private Fix WindMove(PartyRole role)
    {
        var (ring, other) = (RingOf(role) ?? Mine(role), Side(RingAt(RingOf(role) ?? Mine(role)).X < 0f));
        var stood = At(role, Times.ElementsAt) - RingAt(ring);
        return Do(role, SoakedAt, $"You took the wind meteor, so stand in the {other} part of its ring, on the side toward the other platform, before it comes down. You stood in the {TrueDir(stood)} part, and that's the way it threw you. The farther you are from the middle of the ring, the easier it is to get the direction right.",
            $"The wind meteor picks you up in the middle of its ring and throws you the way you stood. It's about as far as the gap is wide, so from the {other} part you land on the {other} platform. That's where you belong for the portents, too.")
            with { Pictures = [WholeFloor("How it throws you", "You were at the X. The arrow is where you should fly.", SpotOf(role, SoakedAt), ThePlatforms, MeteorsFor(ring), [new MapMark(MarkKind.Arrow, 0f, 0f, RingAt(ring), WindGreen) { To = RingAt(ring) + Vector2.Normalize(SpotOf(role, SoakedAt) - RingAt(ring)) * Times.ThrowDistance }, BigX(At(role, Times.ElementsAt))])] };
    }

    private Fix DarkMove(PartyRole role)
    {
        var ring = RingOf(role) ?? Mine(role);
        var spot = SpotOf(role, SoakedAt);
        return Do(role, SoakedAt, $"You took the dark meteor, so stand in the {TrueDir(spot - RingAt(ring))} part of its ring before it comes down. Then the line goes over the edge of the platform, away from everyone. Stay there until you've seen it.",
            "The line starts in the middle of the ring and goes through you, no matter which way you look. The dark meteor always comes down in the south of a platform, so the way out is always south. The Doom that comes with it isn't yours to deal with, unless you're a healer.")
            with { Pictures = [WholeFloor("Where the line goes", "You were at the X.", spot, ThePlatforms, MeteorsFor(ring), [LineFrom(ring, spot), BigX(At(role, LineAt))])] };
    }

    private Fix WaitInTheRing(PartyRole role)
        => Do(role, SoakedAt, $"Stay in your ring for a moment after the meteor has come down: {RingOn(Mine(role))}. Go when you've seen the line of the dark meteor.", "The dark meteor always comes down in the south of a platform, and its line goes out from there right after it. As long as everyone is still in their own ring, it can't reach anybody.");

    private bool IsForThem(PartyRole healer, PartyRole doomed) => IsEast(healer) == At(doomed, LineAt).X > 0f;

    private Fix EsunaMove(PartyRole healer, PartyRole doomed)
    {
        var side = Side(At(doomed, LineAt).X > 0f);
        var said = healer == doomed ? "Esuna yourself first. You had Doom, so yours comes before the other one."
            : IsForThem(healer, doomed) ? $"Esuna {You(doomed)} as soon as you see the Doom on {Them(doomed)}. It comes right after the meteors, on whoever took the dark one on your platform."
            : $"With {You(healer.Partner())} dead, you have to do both. Esuna whoever has Doom on your own platform, and then {You(doomed)} in the {side} right after. If the {side} platform is out of reach, go a few steps toward him.";
        return Do(healer, LineAt + 0.5f, said, "There are always two of them, one on each platform, and always from the dark meteor. So you can have Esuna ready before they come. Healer 1 does the one in the west and Healer 2 the one in the east.");
    }

    private Fix StoneMove(PartyRole role, float time)
    {
        var stone = Enumerable.Range(0, Split.Towers.Count).Where(r => MeteorOf(r) == Meteor.Earth).OrderBy(r => Vector2.Distance(RingAt(r), At(role, time))).First();
        var there = OnThePlatform(SpotOf(role, time));
        var said = Took(role) == Meteor.Earth
            ? Which(role, time, $"You were right to leave your ring after the earth meteor, but don't go back near it before the stone has come out. Wait {there}.", $"You took the earth meteor, so leave its ring sooner: as soon as it has come down. Wait {there} until the stone has come out.",
                $"You took the earth meteor, so get out of its ring as soon as it has come down. Wait {there} until the stone has come out.")
            : $"Keep away from the {RingName(stone)} ring until the stone has come out of it, because that's where the earth meteor came down. When you've seen it, that ring is safe again. Your place then was {there}.";
        return Do(role, time, said, "On each platform one of the two rings in the north has the brown meteor. The stone comes out of the floor in that ring, about when Hot-blooded runs out. It's one big spike and it's over at once, so nobody has to stay away for long. The middle of a platform, between north and south, is always far enough away.")
            with { Pictures = [WholeFloor("Where the stone comes out", "You were at the X.", SpotOf(role, time), ThePlatforms, Stones, [BigX(At(role, time))])] };
    }

    private Fix HotMove(PartyRole role)
        => Do(role, LineAt, "You took the fire meteor, so stand still until Hot-blooded is gone from your debuffs. Take your hands off the movement keys as soon as you're in the ring. You can keep casting and hitting him the whole time, only no steps, no jumps and no dashes.",
            "Whoever takes the red meteor gets Hot-blooded, every time. So pick a place in the ring where you reach him, before it comes down. Nothing else comes to that ring while you stand there, and there's plenty of time to walk to your place for the portents afterward.");

    // -- What to do instead: the portents --

    private string GoesWhen(PartyRole role) => Took(role) switch
    {
        Meteor.Wind => "Once you've landed and the stone has come out",
        Meteor.Dark => "Once the line is gone",
        Meteor.Earth => "Once the stone has come out",
        _ => "Once Hot-blooded is gone",
    };

    private bool TakesTheClose(PartyRole role, float time) => Holders.Where(h => Took(h) == Meteor.Dark).Any(h => Goes(h, r => SpotOf(r, time), Living(time)) == role);

    private Fix PortentMove(PartyRole role, float time)
    {
        var spot = SpotOf(role, time);
        var there = OnThePlatform(spot);
        var stands = $"go and stand {there}";
        var had = Took(role) switch
        {
            Meteor.Wind => "You had Faraway Portent from the wind meteor.",
            Meteor.Dark => "You had Nearby Portent from the dark meteor.",
            { } meteor => $"You took the {Called(meteor)}, so one of the cones was yours: {(TakesTheClose(role, time) ? "the one from Nearby Portent, for whoever is closest" : "the one from Faraway Portent, for whoever is farthest away")}.",
            null => "You had no meteor.",
        };
        var said = Which(role, time, $"{had} You were already in the right place: {there}. Stay there until the portents are gone and the cones have hit.",
            $"{had} You were going to the right place: {there}. Leave a little sooner. {GoesWhen(role)}, there's nothing left to wait for.",
            $"{had} {GoesWhen(role)}, {stands}. Stay until the cones have hit.");
        return Do(role, time, said, PortentsRule(role, time)) with { Pictures = [WholeFloor("Who stands where", "You were at the X.", spot, ThePlatforms, WhoStandsWhere(role, time), [BigX(At(role, time))])] };
    }

    private string PortentsRule(PartyRole role, float time)
    {
        string Place(Meteor meteor, bool close) => Everyone.Where(r => r != role && Took(r) == meteor || Took(r) == meteor && r == role).Where(r => SpotOf(r, time).X > 0f == SpotOf(role, time).X > 0f && (BringsLight(meteor) || TakesTheClose(r, time) == close)).Select(r => OnThePlatform(SpotOf(r, time), named: false)).FirstOrDefault() ?? "";
        string Taker(bool close) => Place(Meteor.Earth, close) is { Length: > 0 } earth ? earth : Place(Meteor.Fire, close);
        var (wind, dark, closest, farthest) = (Place(Meteor.Wind, false), Place(Meteor.Dark, false), Taker(close: true), Taker(close: false));
        var who = Plan == IdyllicDreamPlan.Caro ? "earth takes the close one and fire the far one" : "whoever was in a front ring takes the close one, and whoever was in a back ring the far one";
        var where = new[] { wind, dark, closest, farthest }.All(p => p.Length > 0) ? $" On each platform, wind stands {wind}, and dark {dark}. Whoever takes the close cone stands {closest}, and whoever takes the far one {farthest}." : "";
        return $"Wind leaves Faraway Portent, a cone at whoever is farthest away, and dark leaves Nearby Portent, a cone at whoever is closest. The four who have one get hit by light as well, so a cone on top of that kills them. That leaves the four cones for the four who took earth and fire, one for each: {who}.{where} The far one always comes from the other platform.";
    }

    // -- What to do instead: the understudies --

    private string BesideIt(int stack, Vector2 spot)
    {
        var off = spot - CopyAt(stack);
        return off.Length() < 0.8f ? $"right on the player clone in the {Marked(stack)}" : $"right next to the player clone in the {Marked(stack)}, on its {TrueDir(off)} side";
    }

    private Fix SetMove(PartyRole role, bool second, float time)
    {
        var spot = SpotOf(role, SlamsAt(second));
        if (StackOf(role, second) is not { } stack) return Do(role, time, "Stay as far away from the player clones that burst as you can.", SetRule(second));
        var with = BelongIn(stack, second).Where(r => r != role).ToList() is { Count: < 5 } few ? You(few) : "everyone but the tanks";
        var there = BesideIt(stack, spot);
        var (which, late) = (second ? "the second set" : "the first set", second ? "Those four are the last ones left, so you can go there right away." : "You can see all eight player clones by then, and you know which four come first.");
        var said = Vector2.Distance(At(role, time), CopyAt(stack)) <= NearAStack && !LeftEarly(role, time)
            ? $"Your stack for {which} was right, but stand on the other side of it: {there}. That's a step farther away from the two that burst."
            : Which(role, time, $"Your stack for {which} was right: {there}. Stay there until it has hit you.{(second ? " Only then go to where you're out of the last cones." : " Only then go to the free platform.")}",
                $"You were going to the right stack for {which}: {there}. Leave sooner, as soon as you see the floor in the middle again. {late}",
                $"Your stack for {which} was the player clone in the {Marked(stack)}, with {with}. When you see the floor in the middle again, go there and stand on its {(TrueDir(spot - CopyAt(stack)))} side, right next to it. Stay until it has hit you.");
        return Do(role, SlamsAt(second), said, SetRule(second)) with { Pictures = [WholeFloor(second ? "The second set" : "The first set", "You were at the X.", spot, TheSet(second), [BigX(At(role, time))])] };
    }

    private string SetRule(bool second)
    {
        var (first, last) = (CardinalsAre(false) ? "cardinals" : "intercardinals", CardinalsAre(false) ? "intercardinals" : "cardinals");
        var who = Plan == IdyllicDreamPlan.TrueNorth ? "The two tanks take one of the stacks, and the other six take the other. " : "One light party takes each stack. ";
        return $"The four player clones that appeared first at the start of Idyllic Dream also go first here, and the other four after the platforms. This time the {first} came first and the {last} second. Each does what its player's tether did, a stack or a burst. {who}{WhereTheyGo} A burst reaches so far that only the outer side of the stacks is out of it.";
    }

    private string WhereTheyGo => Plan switch
    {
        IdyllicDreamPlan.TrueNorth => "With everyone's tethers right, the stacks are north and east on the cardinals, and northeast and southeast on the intercardinals. The tanks go to the one that's farther clockwise.",
        IdyllicDreamPlan.Caro => "With everyone's tethers right, the stacks are west and east on the cardinals, and southwest and northeast on the intercardinals. The west platform's light party goes to the western one.",
        _ => "With everyone's tethers right, the stacks are north and west on the cardinals, and northwest and southwest on the intercardinals. The west platform's light party goes to the northern one.",
    };

    // -- What to do instead: the cones and the kick --

    private Fix FreePlatformMove(PartyRole role, float time)
    {
        var (free, kicked) = (Side(!KickIsEast), Side(KickIsEast));
        var spot = SpotOf(role, Times.PlatformConesAt);
        var onIt = Vector2.Distance(At(role, time), PlatformAt(!KickIsEast)) <= Split.PlatformRadius;
        var where = PlatformConesGoSideways ? $"north or south of the boss clone, a few steps behind his target ring" : $"between the boss clone and him, right at his target ring";
        var shown = $"The {kicked} boss clone had shown the kick, so the {free} platform was the free one.";
        var said = time < Times.PlatformKickAt - 0.5f ? Which(role, time, $"{shown} You were already on it, so stay there. The middle falls away a moment after the bar for Twisted Vision is full.", $"{shown} You were going the right way, but leave sooner: as soon as the first set of player clones has hit you.",
                $"{shown} Everyone goes there, no matter which light party. Leave your stack as soon as it has hit you, and be on the platform before the bar for Twisted Vision is full.")
            : !onIt ? $"{shown} Everyone goes there, no matter which light party. Leave your stack as soon as it has hit you, and stand {where}."
            : Which(role, time, $"You were on the right platform and in the right place on it: {where}. Stay there until the cones have hit.", $"You were on the right platform and going to the right place: {where}. Get there before the boss clone attacks. It's already standing there when the stage splits.",
                $"You were on the right platform, but go {where}. The boss clone on it aims {Aims(PlatformConesGoSideways)}, and it looks south.");
        return Do(role, Times.PlatformConesAt, said, $"You see this before the player clones come back. After Temporal Curtain, two boss clones jump onto the platforms and show what they'll do. The one with the circle takes a whole platform, so remember that side, and go to the other. The one there shows two cones, {Aims(PlatformConesGoSideways)}, so you stand {(PlatformConesGoSideways ? "ahead of it or behind it" : "beside it")}. Both do it for real when the stage has split again.")
            with { Pictures = [WholeFloor("What the two do", "You were at the X.", spot, ThePlatforms, OnThePlatforms(filled: true), [BigX(At(role, time))])] };
    }

    private Fix LastConesMove(PartyRole role, float time)
    {
        var spot = SpotOf(role, time);
        var where = Rolls.TearTakesSideways ? spot.Y < ComesOutAt ? "behind it, at the north edge" : "in the middle of the stage, right in front of it" : $"right next to it, on its {Side(spot.X > 0f)} side";
        var said = Which(role, time, $"You were already in the right place for the last cones: {where}. Stay there until they have hit.", $"You were going to the right place for the last cones: {where}. Leave sooner, as soon as the second set of player clones has hit you.",
            $"When the second set of player clones has hit you, go to the boss clone that came out of the tear in the north, and stand {where}. It aims {Aims(Rolls.TearTakesSideways)}, and it looks south.");
        return Do(role, time, said, $"It's the one that jumped into the tear at Temporal Curtain, and it still has to do what it showed before the tethers at the start of Idyllic Dream. If you don't remember, think of the one on the platform: these two always do the opposite. That one aimed {Aims(PlatformConesGoSideways)}, so this one aims {Aims(Rolls.TearTakesSideways)}.")
            with { Pictures = [WholeFloor("The last cones", "You were at the X.", spot, TheLast(filled: true), [BigX(At(role, time))])] };
    }

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    // -- Places on the floor --

    // By his target ring and the edge, which is all there is to line up with on a platform.
    private static string OnThePlatform(Vector2 at, bool named = true)
    {
        var (side, height) = (Side(at.X > 0f), at.Y < -2f ? "north" : at.Y > 2f ? "south" : null);
        var platform = named ? $"the {side} platform" : "it";
        if (Vector2.Distance(at, PlatformAt(at.X > 0f)) > 7.9f && height is { } edge) return $"at the {edge} edge of {platform}{(at.Length() < 10.2f ? ", right at his target ring" : at.Length() < 12.5f ? ", close to him" : "")}";
        var away = at.Length() - HitboxOnBoth;
        var ring = away < -1.2f ? "just inside his target ring" : away < 0.9f ? "right at his target ring" : away < 3f ? "a step behind his target ring" : "well behind his target ring";
        return $"{(height is { } part ? $"in the {part} of {platform}" : $"halfway between north and south on {platform}")}, {ring}";
    }

    // One without a wall, and with two waymarks in the same direction in some layouts.
    private IReadOnlyList<ReviewWaymark> Marks { get; set; } = [];

    public override PullReview Build(string scenario, string strat, IReadOnlyList<ReviewWaymark> placed)
    {
        Marks = placed;
        return base.Build(scenario, strat, placed);
    }

    private string Marked(int place) => $"{Octants[place]}{(Marks.Where(m => Direction.Snap(new Vector3(m.X, 0f, m.Z)).Index() == place).OrderByDescending(m => new Vector2(m.X, m.Z).Length()).FirstOrDefault() is { } mark ? $" (waymark {MarkName(mark.Slot)})" : "")}";

    protected override string Ground(Vector2 at)
    {
        var away = at.Length();
        if (away < 1.5f) return "in the middle";
        var bearing = MathF.Atan2(at.X, -at.Y) / MathF.Tau * 8f;
        var nearest = (int)MathF.Round(bearing);
        var way = MathF.Abs(bearing - nearest) < 0.3f ? Octants[(nearest + 8) % 8] : $"between {Octants[((int)MathF.Floor(bearing) + 8) % 8]} and {Octants[((int)MathF.Floor(bearing) + 9) % 8]}";
        return away < 4f ? $"a few steps {way} of the middle" : $"{way}, {(away > AtTheEdge ? "near the edge" : away > 11.5f ? "well past halfway to the edge" : away > 8.5f ? "about halfway to the edge" : "a few steps from the middle")}";
    }

    // -- The map --

    private static IEnumerable<MapMark> ThePlatforms => new[] { false, true }.Select(east => new MapMark(MarkKind.Circle, 0f, 0f, PlatformAt(east), White) { Size = Split.PlatformRadius });
    private IEnumerable<MapMark> MeteorsFor(int own) => Enumerable.Range(0, Split.Towers.Count).Select(ring => new MapMark(MarkKind.Circle, 0f, 0f, RingAt(ring), ring == own ? Green : Colour(MeteorOf(ring))) { Size = Split.TowerRadius, Label = MeteorOf(ring).ToString().ToLowerInvariant() });
    private IEnumerable<MapMark> Stones => Enumerable.Range(0, Split.Towers.Count).Where(ring => MeteorOf(ring) == Meteor.Earth).Select(ring => new MapMark(MarkKind.Circle, 0f, 0f, RingAt(ring), Orange) { Size = StoneReach, Filled = true });

    private static MapMark LineFrom(int ring, Vector2 through) => Vector2.Normalize(through - RingAt(ring)) is var way ? new(MarkKind.Rect, 0f, 0f, RingAt(ring), Dark) { Angle = MathF.Atan2(way.X, way.Y), Width = 10f, Size = 20f, Filled = true } : null!;

    private IEnumerable<MapMark> WhoStandsWhere(PartyRole role, float time) => Living(time).Where(r => r != role && Took(r) is not null).Select(r => new MapMark(MarkKind.Circle, 0f, 0f, SpotOf(r, time), Colour(Took(r)!.Value)) { Size = 0.9f, Label = Took(r)!.Value.ToString().ToLowerInvariant() });

    private IEnumerable<MapMark> TheSet(bool second) => Set(second).Select(place => Dream.CopySlams(Rolls, place, Dream.After) == true
        ? new MapMark(MarkKind.Circle, 0f, 0f, CopyAt(place), Yellow) { Size = SlamReach, Label = "stack" } : new MapMark(MarkKind.Circle, 0f, 0f, CopyAt(place), Purple) { Size = BurstReach, Filled = true });

    private static MapMark Cone(Vector2 from, float facing, uint color, bool filled) => new(MarkKind.Cone, 0f, 0f, from, color) { Angle = facing, Width = MathF.PI / 4f, Size = 40f, Filled = filled };
    private static IEnumerable<MapMark> Cones(Vector2 from, bool sideways, uint color, bool filled) => sideways ? [Cone(from, MathF.PI / 2f, color, filled), Cone(from, -MathF.PI / 2f, color, filled)] : [Cone(from, 0f, color, filled), Cone(from, MathF.PI, color, filled)];
    private IEnumerable<MapMark> OnThePlatforms(bool filled) => [new(MarkKind.Circle, 0f, 0f, PlatformAt(KickIsEast), Orange) { Size = KickReach, Filled = filled }, .. Cones(PlatformAt(!KickIsEast), PlatformConesGoSideways, Orange, filled).Select(c => c with { Size = 10f })];
    private IEnumerable<MapMark> TheLast(bool filled) => Cones(new Vector2(0f, ComesOutAt), Rolls.TearTakesSideways, Orange, filled);

    private void DrawTheMeteors()
    {
        Draw(new MapMark(MarkKind.Diamond, 0f, Pull.End + 1f, Vector2.Zero, White) { Label = "Lindwurm II" });
        foreach (var (from, until) in new[] { (Times.SplitsAt, Times.IsWholeAt), (Times.SplitsAgainAt, Times.IsWholeForGoodAt) })
            foreach (var platform in ThePlatforms) Draw(platform with { From = from, Until = until });
        for (var ring = 0; ring < Split.Towers.Count; ring++) Circle(378.5f, SoakedAt, RingAt(ring), Split.TowerRadius, Colour(MeteorOf(ring)), MeteorOf(ring).ToString().ToLowerInvariant());
        foreach (var role in Everyone.Where(IsLit)) Tag(Times.SplitsAt, SoakedAt, role, Light, "light");
        foreach (var stone in Stones) Draw(stone with { From = LineAt, Until = Times.StoneAt, Color = Brown, Filled = false });
        foreach (var role in Everyone)
        {
            if (Took(role) is not { } meteor) continue;
            if (meteor == Meteor.Fire) Tag(Times.ElementsAt, HotUntil, role, Fire, "Hot-blooded");
            if (BringsLight(meteor)) Tag(meteor == Meteor.Dark ? DoomGone(role) : Times.ElementsAt, Times.PortentsGoOffAt, role, Colour(meteor), meteor == Meteor.Wind ? "far" : "near");
            if (meteor == Meteor.Wind && RingOf(role) is { } ring) Arrow(Times.ElementsAt, Times.ElementsAt + 2.4f, RingAt(ring), LandsAt(role), WindGreen);
        }
        TagWhileHeld(StatusId.Doom, Red, _ => "Doom");
        foreach (var hit in Around(Times.PortentsGoOffAt, ActionId.LindwurmsThunder)) Draw(new MapMark(MarkKind.Text, hit.Time, hit.Time + 0.6f, hit.Caster, Light) { Label = "cone" });
    }

    private float DoomGone(PartyRole role) => Pull.Statuses.LastOrDefault(s => s.Role == role && s.StatusId == StatusId.Doom && s.Stacks == 0)?.Time ?? Times.ElementsAt;

    private void DrawTheRest()
    {
        Circle(TearOpens, IntoIt + 1f, PlatformAt(true), 1.4f, Purple, "tear");
        foreach (var mark in OnThePlatforms(filled: false)) foreach (var (from, until) in new[] { (VisionGoes, Times.IsWholeAt), (PlatformsShow, Times.PlatformConesAt) }) Draw(mark with { From = from, Until = until });
        foreach (var east in new[] { false, true }) foreach (var (from, until) in new[] { (TheyLand, Times.IsWholeAt), (PlatformsShow, 442f) }) Circle(from, until, PlatformAt(east), 1.1f, Orange, east == KickIsEast ? "kick" : "cones");
        foreach (var second in new[] { false, true })
            foreach (var place in Set(second))
            {
                var stack = Dream.CopySlams(Rolls, place, Dream.After) == true;
                foreach (var (from, until) in second ? new[] { (Times.IsWholeAt, Times.SplitsAgainAt), (Times.IsWholeForGoodAt, Times.SecondSlamsAt) } : [(Times.IsWholeAt, Times.FirstSlamsAt)])
                    Circle(from, until, CopyAt(place), 1.1f, stack ? Yellow : Purple, stack ? "stack" : "burst");
                Circle(SlamsAt(second) - 2.5f, stack ? SlamsAt(second) : BurstsAt(second), CopyAt(place), stack ? SlamReach : BurstReach, stack ? Yellow : Purple);
            }
        Circle(TearOpensAgain, 451.5f, new Vector2(0f, -15f), 1.4f, Purple, "tear");
        foreach (var mark in TheLast(filled: false)) Draw(mark with { From = 451.6f, Until = Times.TearConesAt });
        Circle(ComesOut, 457.5f, new Vector2(0f, ComesOutAt), 1.1f, Orange, "cones");
    }
}

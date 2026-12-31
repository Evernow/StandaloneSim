using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using static AnoMech.Scenarios.M12s.M12sDream;
using Actions = AnoMech.Scenarios.M12s.M12sIdyllicDreamActions;

namespace AnoMech.Scenarios.M12s;

// The meteors on the split stage and what they leave on whoever soaks them, then the reenactments of the players'
// copies, with two of the three from before coming true around them.
internal sealed class M12sIdyllicTowers
{
    public const float SplitsAt = 385.37f, SoakedAt = 388.49f, ElementsAt = 389.11f, StoneAt = 394.12f, PortentsGoOffAt = 399.17f;
    public const float IsWholeAt = 421.42f, FirstBurstsAt = 429.7f, FirstSlamsAt = 429.92f, SplitsAgainAt = 436.74f, PlatformKickAt = 439.9f, PlatformConesAt = 440.13f;
    public const float IsWholeForGoodAt = 444.22f, SecondBurstsAt = 450.64f, SecondSlamsAt = 450.86f, TearConesAt = 455.62f;
    // How far a wind meteor throws, from the middle of its tower.
    public const float ThrowDistance = 25f;
    private const float LandsAfter = 2.4f, LeapSeconds = 0.96f;
    private const float PortentSeconds = 10f, HotBloodedSeconds = 5f, LightComesBackFor = 16f;
    // More than this in the time before a check is moving.
    private const float Stirs = 0.25f, LooksBack = 0.3f, LooksEvery = 0.1f;
    private const int TooManyEmpty = 3, SharesASlam = 3;
    private const float SlamRadius = 5f, LineHalfWidth = 5f;

    private static readonly Vector3 FirstTear = new(M12sSplitStage.PlatformsAt, 0f, 0f), SecondTear = new(0f, 0f, -15f), OutOfIt = new(0f, 0f, -7.5f);
    private static readonly float[] HotBloodedChecks = [390.17f, 391.17f, 392.18f, 393.17f];

    private readonly M12sScript script;
    private readonly List<SimCharacter> faraway = [], nearby = [];
    private bool isTheSecondSet;

    private M12sIdyllicTowers(M12sScript script) => this.script = script;

    public static void Schedule(M12sScript script) => new M12sIdyllicTowers(script).Schedule();

    private M12sDream Dream => script.Objects.Dream;
    private SimWorld World => script.World;

    private SimEnemy? Swallowed => script.Rolls.TearTakesSideways ? Dream.Sideways : Dream.Straight;
    private SimEnemy? WithCones => script.Rolls.TearTakesSideways ? Dream.Straight : Dream.Sideways;

    public static Vector3 KickStands(M12sScript script) => new(script.Rolls.KickPlatform == Direction.W ? -M12sSplitStage.PlatformsAt : M12sSplitStage.PlatformsAt, 0f, 0f);

    private void Schedule()
    {
        if (script.State.Part == M12sPart.IdyllicTowers) World.Events.Add(0f, PickUpHalfway);
        Vision(380.02f, MapEffect.VisionStarts);
        script.BossCastsAt(380.11f, Actions.TwistedVision);
        SplitAndSoak();
        TemporalCurtain();
        FirstReenactment();
        PlatformsComeTrue();
        SecondReenactment();
    }

    private void Vision(float at, uint look) => M12sDream.Vision(script, at, look);

    // What the first half leaves, for a run that begins here.
    private void PickUpHalfway()
    {
        script.Aggro.TurnOnTheSpot();
        Dream.SpawnLindschrats(World, script.Rolls);
        Dream.PutTheThree(script.Rolls);
        foreach (var place in Enumerable.Range(0, 8))
        {
            Dream.Copies[place] = new M12sUnderstudy(World, Direction.All[place]);
            Dream.Copies[place]!.LooksLike(World.Party.Get(script.Rolls.DreamPlaces.Holder(Direction.All[place])));
        }
        M12sSplitStage.SpawnMeteors(script);
        M12sDreamPlans.AsPlanned(script.State.Plans.IdyllicDream, script.Rolls).CopyTo(Dream.After, 0);
        Dream.Lit.UnionWith(script.Rolls.ArcadianArcanumOn.Roles);
    }

    // -- The meteors --

    private void SplitAndSoak()
    {
        script.At(SplitsAt, () =>
        {
            M12sSplitStage.Splits(script, again: true);
            M12sSplitStage.Rings(World, MapEffect.TowerShow);
            M12sSplitStage.MeteorsPlay(script, 0x40, 0x20);
            foreach (var seat in script.Alive.OfType<ISimPartyMember>().Where(seat => Dream.Lit.Contains(seat.Role))) ((SimCharacter)seat).AddStatus(StatusId.LightResistanceDown, LightComesBackFor);
        });
        script.At(385.46f, () =>
        {
            Each(Dream.TheThree, clone => script.Comes(clone, TimelineId.CloneReturns));
            Dream.EachCopy(copy => copy.Fades());
        });
        M12sSplitStage.RingsLightUp(script, SplitsAt + 0.02f, SoakedAt - 0.02f);
        script.At(386.4f, () => M12sSplitStage.MeteorsPlay(script, 4, 0x80));
        script.At(SoakedAt, Soak);
        script.At(389.69f, () =>
        {
            Dream.Meteors.ForEach(meteor => meteor.Despawn());
            Dream.Meteors.Clear();
        });
        script.At(PortentsGoOffAt, GoOff);
        M12sDream.WhenTheyHaveLanded(script, Actions.HeavySlamReenacted, JudgeSlams);
        script.WhenResolved(TheLineHits);
    }

    private void Soak()
    {
        var stoodIn = M12sSplitStage.Towers.Select(at => script.Alive.Where(m => M12sScript.Apart(m.Position, at) <= M12sSplitStage.TowerRadius).OrderBy(m => M12sScript.Apart(m.Position, at)).ToList()).ToList();
        foreach (var at in M12sSplitStage.Towers) script.Helper(Actions.CosmicKiss, new Placement(at, 0f));
        M12sSplitStage.Rings(World, MapEffect.TowerHide);
        World.Events.Add(ElementsAt - SoakedAt, () =>
        {
            for (var tower = 0; tower < stoodIn.Count; tower++) Sink(tower, stoodIn[tower].Where(m => m.IsAlive()).ToList());
        });

        // One for every tower somebody should have been in.
        var missing = Enum.GetValues<PartyRole>().Count(role => World.Party.Get(role) is null);
        var empty = Enumerable.Range(0, stoodIn.Count).Where(tower => stoodIn[tower].Count == 0).Skip(missing).ToList();
        if (empty.Count == 0) return;
        var outside = script.Alive.Where(m => !stoodIn.Any(those => those.Contains(m))).ToList();
        var elsewhere = script.Alive.Where(m => !outside.Contains(m) && empty.Exists(tower => IsTheirs(m, tower))).ToList();
        var tooMany = stoodIn.SelectMany((those, tower) => those.OrderBy(m => IsTheirs(m, tower) ? 0 : 1).Skip(1)).Except(elsewhere).ToList();
        World.Events.Add(389.61f - SoakedAt, () =>
        {
            foreach (var tower in empty) script.Helper(empty.Count < TooManyEmpty ? Actions.UnmitigatedExplosion : Actions.TooManyUnmitigatedExplosions, new Placement(M12sSplitStage.Towers[tower], 0f));
            World.Events.Add(Actions.UnmitigatedExplosion.Timing.ImpactDelay, () =>
            {
                foreach (var who in outside) who.Die(ActionId.UnmitigatedExplosionTowerEmpty, "stood in no tower");
                foreach (var who in elsewhere) who.Die(ActionId.UnmitigatedExplosionTowerEmpty, "left their own tower empty");
                foreach (var who in tooMany) who.Die(ActionId.UnmitigatedExplosionTowerEmpty, "shared a tower while another was empty");
            });
        });
    }

    // A bot makes room for whoever came to its tower first.
    private bool IsTheirs(SimCharacter member, int tower)
        => World.Party.IsDrivenHere(member) ? M12sScript.Apart(member.Position, M12sSplitStage.Towers[tower]) <= M12sSplitStage.TowerRadius
            : member is ISimPartyMember seat && M12sIdyllicTowersWalks.TowerFor(seat.Role, Dream.Lit.Contains, script.Rolls.DarkIsOutsideWest) == tower;

    private void Sink(int tower, IReadOnlyList<SimCharacter> soakers)
    {
        if (soakers.Count == 0) return;
        var middle = M12sSplitStage.Towers[tower];
        switch (M12sSplitStage.MeteorAt(tower, script.Rolls.DarkIsOutsideWest))
        {
            case Meteor.Wind:
                foreach (var soaker in soakers)
                {
                    HoldsPortent(soaker, StatusId.FarawayPortent, faraway);
                    Throw(soaker, middle);
                }
                break;
            case Meteor.Dark:
                foreach (var soaker in soakers) HoldsPortent(soaker, StatusId.NearbyPortent, nearby);
                World.Events.Add(0.05f, () =>
                {
                    script.Helper(Actions.LindwurmsDark, new Placement(middle, 0f).Face(soakers[0].Position), soakers[0]);
                });
                break;
            case Meteor.Earth:
                World.Events.Add(0.05f, () => script.Helper(Actions.LindwurmsStone, new Placement(middle, 0f)));
                break;
            default:
                IsHotBlooded(soakers);
                break;
        }
    }

    private static void HoldsPortent(SimCharacter holder, ushort reach, List<SimCharacter> holders)
    {
        holder.AddStatus(StatusId.LindwurmsPortent, PortentSeconds);
        holder.AddStatus(reach, PortentSeconds);
        holders.Add(holder);
    }

    private void Throw(SimCharacter soaker, Vector3 middle)
    {
        var away = soaker.Position - middle;
        var heading = away.X == 0f && away.Z == 0f ? soaker.Rotation : MathF.Atan2(away.X, away.Z);
        var lands = new Placement(middle, heading).MoveForward(ThrowDistance).Position;
        Dream.InTheAir.Add(soaker);
        soaker.LaunchTo(middle, lands, GimmickJumpId.WindMeteor, pastTheEdge: M12sSplitStage.Platforms.IsOutside(lands));
        World.Events.Add(LandsAfter, () => Dream.InTheAir.Remove(soaker));
    }

    // Through a tower somebody is still in, or where the strat has them, it's the mistake of whoever it comes out of.
    private void TheLineHits(ActionResolved line)
    {
        if (line.Action != Actions.LindwurmsDark || line.Hits.Count == 0) return;
        var (soaker, others) = (line.Hits[0], line.Hits.Skip(1).ToList());
        var brought = others.Where(m => StandsInATower(m) || IsInTheLine(line.Origin, World.Party.StratPosition(m))).ToList();
        var healer = World.Party.Get(M12sIdyllicTowersWalks.TakesTheDoomOff(isWest: line.Origin.Position.X < 0f));
        World.Events.Add(Actions.DoomShows + 0.01f, () =>
        {
            foreach (var hit in line.Hits)
                if (hit.FindStatus(StatusId.Doom) is { } doom) doom.RanOut = () => IsLeftWithIt(hit, healer);
            if (brought.Count > 0) soaker.Die(ActionId.LindwurmsDark, "aimed it at someone else");
            foreach (var stray in others.Except(brought)) stray.Die(ActionId.LindwurmsDark, "stood in someone else's line");
        });
    }

    private static void IsLeftWithIt(SimCharacter doomed, SimCharacter? healer)
    {
        doomed.DieOfStatus(StatusId.Doom, "nobody took it off in time");
        if (healer is not null && healer != doomed && healer.IsAlive()) healer.Die(ActionId.LindwurmsDark, "didn't take the Doom off on their platform");
    }

    private static bool StandsInATower(SimCharacter member) => M12sSplitStage.Towers.Any(tower => M12sScript.Apart(member.Position, tower) <= M12sSplitStage.TowerRadius);

    private static bool IsInTheLine(Placement line, Vector3 at)
    {
        var (sin, cos) = MathF.SinCos(line.Rotation);
        var (x, z) = (at.X - line.Position.X, at.Z - line.Position.Z);
        return x * sin + z * cos >= 0f && MathF.Abs(x * cos - z * sin) <= LineHalfWidth;
    }

    // Moving is what counts, not acting, and whoever moved gets it at the next check.
    private void IsHotBlooded(IReadOnlyList<SimCharacter> soakers)
    {
        var moved = new HashSet<SimCharacter>();
        foreach (var soaker in soakers) soaker.AddStatus(StatusId.HotBlooded, HotBloodedSeconds);
        for (var at = HotBloodedChecks[0] - LooksBack; at < HotBloodedChecks[^1] - LooksBack + LooksEvery / 2f; at += LooksEvery)
            World.Events.Add(at - ElementsAt, () =>
            {
                foreach (var (soaker, before) in soakers.Select(s => (s, s.Position)).ToList())
                    World.Events.Add(LooksBack, () =>
                    {
                        if (M12sScript.Apart(soaker.Position, before) > Stirs) moved.Add(soaker);
                    });
            });
        foreach (var check in HotBloodedChecks)
            World.Events.Add(check - ElementsAt + 0.02f, () =>
            {
                foreach (var soaker in moved.Where(s => s.IsAlive() && s.HasStatus(StatusId.HotBlooded)))
                {
                    soaker.RemoveStatus(StatusId.HotBlooded);
                    script.Helper(Actions.PyreticWurm, soaker.Placement(), soaker);
                }
            });
    }

    // Light on each holder of a portent, and out of each a cone at whoever else is nearest or farthest: out of a dead
    // one's body too.
    private void GoOff()
    {
        var holders = faraway.Concat(nearby).ToList();
        var cones = holders.Select(holder =>
        {
            var others = script.Alive.Where(m => m != holder).OrderBy(m => M12sScript.Apart(m, holder)).ToList();
            return (Holder: holder, At: nearby.Contains(holder) ? others.FirstOrDefault() : others.LastOrDefault());
        }).ToList();
        var astray = SomebodyGetsTwo(holders, m => m.Position) ? script.Alive.Where(m => !SomebodyGetsTwo(holders, other => other == m ? World.Party.StratPosition(m) : other.Position)).ToList() : [];
        foreach (var holder in holders.Where(h => h.IsAlive())) script.Helper(Actions.LindwurmsGlare, holder.Placement(), holder);
        foreach (var (holder, at) in cones)
            if (at is not null) script.Boss?.CastFromHelper(Actions.LindwurmsThunder, at, holder.Placement().Face(at.Position), originator: holder);
        // Of two who could each have kept it from happening, nobody can say whose mistake it was.
        if (astray is [var one]) World.Events.Add(Actions.LindwurmsThunder.Timing.ImpactDelay, () => one.Die(ActionId.LindwurmsThunder, "stood where the cones went to the wrong people"));
    }

    // The light on whoever holds a portent, and each cone, is one.
    private bool SomebodyGetsTwo(IReadOnlyList<SimCharacter> holders, Func<SimCharacter, Vector3> at)
    {
        var alive = script.Alive;
        var hits = alive.ToDictionary(m => m, m => holders.Contains(m) ? 1 : 0);
        foreach (var holder in holders)
        {
            var others = alive.Where(m => m != holder).OrderBy(m => M12sScript.Apart(at(m), at(holder))).ToList();
            if (others.Count == 0) continue;
            var middle = Vector3.Normalize(at(nearby.Contains(holder) ? others[0] : others[^1]) - at(holder));
            foreach (var other in others.Where(m => Vector3.Dot(middle, Vector3.Normalize(at(m) - at(holder))) >= MathF.Cos(Actions.ConeOfAPortent))) hits[other]++;
        }
        return hits.Values.Any(count => count > 1);
    }

    // -- The tears --

    private void TemporalCurtain()
    {
        script.BossCastsAt(404.56f, Actions.TemporalCurtain);
        TearAt(409.2f, FirstTear, 412.8f);
        script.TalkAt(410.61f, 0x23);
        script.At(410.7f, () =>
        {
            LeapTo(Swallowed, Actions.IntoTheTear, FirstTear);
            script.Lists(Swallowed, isThere: false);
        });
        script.At(413.82f, () =>
        {
            LeapTo(Dream.Kicker, Actions.Leap, KickStands(script));
            LeapTo(WithCones, Actions.Leap, -KickStands(script));
        });
        script.At(415.96f, () =>
        {
            Dream.Kicker?.TurnTo(0f);
            WithCones?.TurnTo(0f);
        });
        Vision(416.09f, MapEffect.VisionEnds);
        script.BossCastsAt(416.18f, Actions.TwistedVision);
        script.At(416.18f, () =>
        {
            Dream.Kicker?.Cast(Actions.KickPreviewOnAPlatform);
            WithCones?.Cast(script.Rolls.TearTakesSideways ? Actions.StraightPreview : Actions.SidewaysPreview);
        });
    }

    private void TearAt(float time, Vector3 at, float closes)
    {
        SimEnemy? tear = null;
        script.At(time, () => tear = World.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.TemporalTear,
            NameId: BNpcNameId.TemporalTear,
            Level: Level,
            EnemyList: EnemyListMode.InTurn,
            Placement: new Placement(at, 0f),
            Engaged: false,
            LayoutId: LayoutId.TemporalTear)));
        script.At(time + 1f, () => tear?.SetVisibleInEnemyList(true));
        script.At(closes, () => tear?.FadeOut());
        script.At(closes + 1.3f, () => tear?.SetVisibleInEnemyList(false));
    }

    private void LeapTo(SimEnemy? clone, AnoMech.Core.EnemyActions.EnemyAction leap, Vector3 at)
    {
        clone?.Face(at);
        clone?.Cast(leap, at);
        World.Events.Add(LeapSeconds, () => clone?.SetPosition(at));
    }

    // -- The reenactments --

    private void FirstReenactment()
    {
        script.At(IsWholeAt, () => M12sSplitStage.IsWholeAgain(script));
        script.At(IsWholeAt + 0.06f, () =>
        {
            script.Goes(Dream.Kicker, TimelineId.CloneFades);
            script.Goes(WithCones, TimelineId.CloneFades);
            Dream.EachCopy(copy => copy.Returns());
        });
        script.BossCastsAt(423.34f, Actions.Reenactment);
        script.At(427.56f, () => Dream.EachCopy(copy => copy.Glows()));
        Reenact(second: false, placedAt: 428.3f, motionsAt: 428.41f, onThemAt: 429.45f, burstsAt: FirstBurstsAt, slamsAt: FirstSlamsAt, burstsGo: 431.4f, slamsGo: 433.4f);
        Vision(431.39f, MapEffect.VisionStarts);
        script.TalkAt(431.39f, 0x25);
        script.BossCastsAt(431.48f, Actions.TwistedVision);
    }

    // Four of the eight are back in front of the copies, facing them.
    private void Reenact(bool second, float placedAt, float motionsAt, float onThemAt, float burstsAt, float slamsAt, float burstsGo, float slamsGo)
    {
        var places = M12sDream.Reenacting(script.Rolls, second).ToList();
        IEnumerable<int> Those(bool slam) => places.Where(place => Dream.CopySlams(script.Rolls, place, Dream.After) == slam);
        Placement CopyAt(int place) => M12sUnderstudy.At(Direction.All[place]);

        script.At(placedAt, () => Each(places, place => Dream.Ring[place]?.SetPosition(M12sDream.InTheRing(place, looksOut: true))));
        script.At(motionsAt, () =>
        {
            Each(Those(slam: true), place => Dream.Ring[place]?.Cast(Actions.HeavySlamMotionReenacted, Dream.Copies[place]?.Body));
            Each(Those(slam: false), place => Dream.Ring[place]?.Cast(Actions.ManaBurstMotionReenacted));
        });
        script.At(onThemAt, () => Each(Those(slam: true), place => Dream.Ring[place]?.SetPosition(CopyAt(place).Position)));
        script.At(burstsAt, () => Each(Those(slam: false), place => script.Helper(Actions.ManaBurstReenacted, CopyAt(place))));
        script.At(slamsAt, () =>
        {
            isTheSecondSet = second;
            Each(Those(slam: true), place => script.Helper(Actions.HeavySlamReenacted, CopyAt(place)));
        });
        script.At(burstsGo, () => Each(places.Where(place => Dream.CopySlams(script.Rolls, place, Dream.After) != true), place => Dream.Copies[place]?.IsDone()));
        script.At(slamsGo, () => Each(Those(slam: true), place => Dream.Copies[place]?.IsDone()));
    }

    // As in the first half: whoever is one too many in the other one dies, and two who swapped are fine.
    private void JudgeSlams(IReadOnlyList<ActionResolved> slams, IReadOnlyDictionary<SimCharacter, Vector3> stood)
    {
        foreach (var stray in stood.Keys.Where(member => !slams.Any(s => s.Hits.Contains(member)))) stray.Die(Actions.HeavySlamReenacted.ActionId, M12sDream.InNeitherStack);
        foreach (var own in slams)
            foreach (var stray in BelongIn(own).Where(member => member.IsAlive() && !own.Hits.Contains(member)))
                if (own.Hits.Count < SharesASlam || slams.Any(other => other != own && BelongIn(other).All(other.Hits.Contains))) stray.Die(Actions.HeavySlamReenacted.ActionId, "was in the other group's stack");

        List<SimCharacter> BelongIn(ActionResolved slam) => stood.Keys.Where(m => m is ISimPartyMember seat
            && M12sScript.Apart(M12sIdyllicTowersWalks.StackOf(script.Rolls, Dream, script.State.Plans.IdyllicDream.Tethers(), seat.Role, isTheSecondSet, Dream.After), slam.Origin.Position) <= SlamRadius).ToList();
    }

    private void PlatformsComeTrue()
    {
        script.At(SplitsAgainAt, () =>
        {
            M12sSplitStage.Splits(script, again: true);
            Each(M12sDream.Reenacting(script.Rolls, second: true), place => Dream.Copies[place]?.IsDone());
        });
        script.At(436.81f, () =>
        {
            script.Comes(WithCones, TimelineId.CloneReturns);
            script.Comes(Dream.Kicker, TimelineId.CloneReturns);
        });
        Vision(438.92f, MapEffect.VisionEnds);
        script.At(438.97f, () =>
        {
            Dream.Kicker?.Cast(Actions.KickMotion);
            WithCones?.Cast(script.Rolls.TearTakesSideways ? Actions.StraightMotion : Actions.SidewaysMotion);
        });
        script.BossCastsAt(439.01f, Actions.TwistedVision);
        script.At(PlatformKickAt, () => script.Helper(Actions.SnakingKick, new Placement(KickStands(script), 0f)));
        script.At(PlatformConesAt, () =>
        {
            foreach (var cone in M12sIdyllicDream.Cones(-KickStands(script), sideways: !script.Rolls.TearTakesSideways)) script.Helper(Actions.PowerGusher, cone);
        });
        script.At(442.02f, () =>
        {
            script.Goes(Dream.Kicker, TimelineId.CloneGoes);
            script.Goes(WithCones, TimelineId.CloneGoes);
        });
    }

    private void SecondReenactment()
    {
        script.At(IsWholeForGoodAt, () => M12sSplitStage.IsWholeAgain(script));
        script.At(IsWholeForGoodAt + 0.07f, () => Each(M12sDream.Reenacting(script.Rolls, second: true), place =>
        {
            Dream.Copies[place]?.Glows();
            Dream.Copies[place]?.Returns();
        }));
        TearAt(447.52f, SecondTear, 451.46f);
        script.At(449.24f, () => Swallowed?.SetPosition(new Placement(SecondTear, 0f)));
        Reenact(second: true, placedAt: 449.24f, motionsAt: 449.34f, onThemAt: 450.5f, burstsAt: SecondBurstsAt, slamsAt: SecondSlamsAt, burstsGo: 452.32f, slamsGo: 454.32f);
        script.At(449.34f, () =>
        {
            LeapTo(Swallowed, Actions.OutOfTheTear, OutOfIt);
            script.Lists(Swallowed, isThere: true);
        });
        script.At(451.55f, () => Swallowed?.Cast(script.Rolls.TearTakesSideways ? Actions.SidewaysFromTheTear : Actions.StraightFromTheTear));
        script.At(TearConesAt, () =>
        {
            foreach (var cone in M12sIdyllicDream.Cones(OutOfIt, script.Rolls.TearTakesSideways)) script.Helper(Actions.PowerGusher, cone);
        });
        script.At(457.57f, () => script.Goes(Swallowed, TimelineId.CloneGoes));
    }
}

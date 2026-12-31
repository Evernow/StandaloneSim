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

// The visions, up to the split stage. Everybody's copy is staged on one of eight places, three Lindschrats show what
// they will do, and eight more tie themselves to the players; then all of it comes true in turn.
internal sealed class M12sIdyllicDream
{
    // When each of the four pairs of the eight does what it does: across from each other, clockwise from north and south.
    public static readonly IReadOnlyList<float> SlamsAt = [360.13f, 365.06f, 370.15f, 375.04f], BurstsAt = [361.32f, 366.46f, 371.35f, 376.45f];
    private static readonly IReadOnlyList<float> BurstMotions = [360.03f, 365.17f, 370.06f, 375.16f], GoAfterwards = [364.12f, 369.16f, 374.15f, 379.13f];

    public const float TethersAt = 316.62f, LocksAt = 324.68f, FadesAt = 326.05f, SplitsAt = 337.26f, ArcanumAt = 346.84f, IsWholeAt = 354.84f;
    private const float LandsOnThem = 0.38f, SlamLetsGo = 0.56f;

    private readonly M12sScript script;
    private readonly M12sPassedTethers passed;
    private readonly Dictionary<int, SimTether> ties = [];
    private readonly List<SimEnemy?> smoke = [];

    private M12sIdyllicDream(M12sScript script) => (this.script, passed) = (script, new M12sPassedTethers(script.World));

    public static void Schedule(M12sScript script) => new M12sIdyllicDream(script).Schedule();

    private M12sDream Dream => script.Objects.Dream;
    private SimWorld World => script.World;

    private void Schedule()
    {
        // He never looks away from the north before his cast holds him.
        script.BossTakesTheMiddleAt(251.02f, letsGoAt: 254.5f);
        script.At(254.51f, script.Aggro.TurnOnTheSpot);
        script.BossCastsAt(254.14f, Actions.IdyllicDream);
        script.At(254.41f, () => Dream.SpawnLindschrats(World, script.Rolls));

        StageTheCopies();
        ShowTheThree();
        TieTheEight();
        TheThreeComeTrue();
        SplitTheStage();
        TheEightComeTrue();
    }

    private void Vision(float at, uint look) => M12sDream.Vision(script, at, look);

    private void StageTheCopies()
    {
        script.At(254.5f, () =>
        {
            for (var place = 0; place < 8; place++)
            {
                Dream.Copies[place] = new M12sUnderstudy(World, Direction.All[place]);
                Dream.Copies[place]!.Arrives();
            }
        });
        Vision(260.38f, MapEffect.VisionBegins);
        script.BossCastsAt(262.33f, Actions.Staging);
        script.TalkAt(264.25f, 0x1E);
        foreach (var second in new[] { false, true })
            script.At(second ? 268.62f : 266.62f, () => Each(M12sDream.Reenacting(script.Rolls, second), place => Dream.Copies[place]?.Appears()));
        script.At(270.67f, () => Each(All, place => Dream.Copies[place]?.TiesTo(OwnerOf(place))));
        script.At(273.8f, () => Each(All, place => script.Helper(Actions.StagingPlaces, M12sUnderstudy.At(Direction.All[place]))));
        script.At(273.7f, () => Dream.EachCopy(copy => copy.LetsGo()));
        script.At(274.29f, () => Dream.EachCopy(copy => copy.Changes()));
        script.At(274.57f, () => Each(All, place => Dream.Copies[place]?.LooksLike(OwnerOf(place))));
        Vision(276.38f, MapEffect.VisionStarts);
        script.BossCastsAt(276.46f, Actions.TwistedVision);
        Vision(281.69f, MapEffect.VisionShows);
        script.At(281.77f, () => Dream.EachCopy(copy => copy.Fades()));
    }

    private void ShowTheThree()
    {
        script.At(276.66f, () => Each(All, _ => smoke.Add(M12sDream.Luzzelwurm(World))));
        ReplicationAt(283.61f);
        script.TalkAt(286.55f, 0x1F);
        SmokeInTheMiddleAt(286.59f);
        script.At(289.75f, () =>
        {
            var places = Dream.PutTheThree(script.Rolls);
            foreach (var (luzzelwurm, at) in smoke.Zip(places)) luzzelwurm?.SetPosition(at);
        });
        SmokePlaysAt(289.8f, 0, 3, TimelineId.WurmArrives);
        SmokePlaysAt(291.9f, 0, 3, TimelineId.WurmTurnsIntoClone);
        script.At(292.92f, () => Each(Dream.TheThree, clone => script.Comes(clone, TimelineId.CloneAppears)));

        Vision(294.98f, MapEffect.VisionEnds);
        script.BossCastsAt(295.07f, Actions.TwistedVision);
        script.At(295.07f, () =>
        {
            Dream.Sideways?.Cast(Actions.SidewaysPreview);
            Dream.Straight?.Cast(Actions.StraightPreview);
            Dream.Kicker?.Cast(Actions.KickPreview);
            foreach (var cone in Cones(M12sDream.SidewaysStands(script.Rolls), sideways: true).Concat(Cones(M12sDream.StraightStands(script.Rolls), sideways: false)))
                script.Helper(Actions.ConeOmen, cone);
        });
        Vision(300.29f, MapEffect.VisionCleared);
        script.At(300.37f, () =>
        {
            Each(Dream.TheThree, clone => script.Goes(clone, TimelineId.CloneFades));
            Dream.EachCopy(copy => copy.Returns());
        });
    }

    private void TieTheEight()
    {
        ReplicationAt(302.21f);
        SmokeInTheMiddleAt(305.19f);
        var pairs = new[] { (308.35f, 0.05f, 310.49f, 311.52f), (309.33f, 0.09f, 311.52f, 312.54f), (310.31f, 0.09f, 312.5f, 313.52f), (311.34f, 0.09f, 313.52f, 314.55f) };
        for (var i = 0; i < pairs.Length; i++)
        {
            var (first, (at, settles, changes, appears)) = (i, pairs[i]);
            script.At(at, () =>
            {
                foreach (var (place, luzzelwurm) in new[] { first, first + 4 }.Zip(smoke.Skip(2 * first)))
                {
                    Dream.Ring[place]?.SetPosition(M12sDream.InTheRing(place));
                    luzzelwurm?.SetPosition(M12sDream.InTheRing(place));
                }
            });
            SmokePlaysAt(at + settles, 2 * first, 2, TimelineId.WurmArrives);
            SmokePlaysAt(changes, 2 * first, 2, TimelineId.WurmTurnsIntoClone);
            script.At(appears, () => Each([first, first + 4], place => script.Comes(Dream.Ring[place], TimelineId.CloneAppears)));
        }

        script.At(TethersAt, () => Each(All, place =>
        {
            var first = World.Party.Get(script.Rolls.FirstDreamTethers.Holder(Direction.All[place]));
            // Not on the dead.
            if (first is not null && !first.IsAlive() && script.Alive is { Count: > 0 } alive) first = alive[script.Rng.Next(alive.Count)];
            passed.From(Dream.Ring[place], M12sDream.Slams(script.Rolls, place) ? TetherId.HeavySlam : TetherId.ManaBurst, first);
        }));
        Vision(320.67f, MapEffect.VisionStarts);
        script.BossCastsAt(320.76f, Actions.TwistedVision);
        script.At(LocksAt, Settle);
        script.At(325.9f, () => Each(All, Untie));
        Vision(325.98f, MapEffect.VisionShows);
        script.At(FadesAt, () =>
        {
            Each(Dream.TheEight, clone => script.Goes(clone, TimelineId.CloneFades));
            Each(Dream.TheThree, clone => script.Comes(clone, TimelineId.CloneReturns));
            Dream.EachCopy(copy => copy.Fades());
        });
    }

    // Each stays after whoever has its tether then, but nobody has two while somebody has none.
    private void Settle()
    {
        var held = M12sPassedTethers.On(World);
        List<int> spare = [];
        foreach (var place in All)
        {
            passed.LetGo(Dream.Ring[place]);
            if (held.FirstOrDefault(t => t.From == Dream.Ring[place]).To is not ISimPartyMember holder) continue;
            if (Dream.After.Contains(holder.Role)) spare.Add(place);
            else Dream.After[place] = holder.Role;
        }
        var without = script.Rng.Shuffle(script.Alive.OfType<ISimPartyMember>().Select(m => m.Role).Where(role => !Dream.After.Contains(role)));
        foreach (var (place, role) in spare.Zip(without)) Dream.After[place] = role;
        Each(All, Tie);
    }

    private void Tie(int place)
    {
        if (Dream.Ring[place] is { } clone && TiedTo(place) is { } holder && holder.IsAlive()) ties[place] = World.Tether(clone, holder, TetherId.Locked);
    }

    private void Untie(int place)
    {
        if (ties.Remove(place, out var tie)) tie.Despawn();
    }

    private SimCharacter? TiedTo(int place) => Dream.After[place] is { } role ? World.Party.Get(role) : null;

    private void TheThreeComeTrue()
    {
        script.At(328.16f, () => World.Map.AddEffect(MapEffect.StageSplitWarning, MapEffect.StageSplit));
        script.At(328.21f, () =>
        {
            Dream.Sideways?.Cast(Actions.SidewaysMotion);
            Dream.Straight?.Cast(Actions.StraightMotion);
            Dream.Kicker?.Cast(Actions.KickMotion);
        });
        script.BossCastsAt(328.25f, Actions.LindwurmsMeteor);
        script.At(329.15f, () => script.Helper(Actions.SnakingKick, new Placement(new Vector3(0f, 0f, M12sDream.KickerStands), 0f)));
        script.At(329.37f, () =>
        {
            foreach (var cone in Cones(M12sDream.SidewaysStands(script.Rolls), sideways: true).Concat(Cones(M12sDream.StraightStands(script.Rolls), sideways: false)))
                script.Helper(Actions.PowerGusher, cone);
        });
    }

    private void SplitTheStage()
    {
        script.BossCastsAt(336.41f, Actions.Downfall);
        script.At(336.61f, () => M12sSplitStage.SpawnMeteors(script));
        script.At(SplitsAt, () => M12sSplitStage.Splits(script, again: false));
        script.TalkAt(339.35f, 0x1B);
        script.At(340.63f, () =>
        {
            M12sSplitStage.MeteorsPlay(script, 1, 0x2);
            M12sSplitStage.Rings(World, MapEffect.TowerShow);
        });
        M12sSplitStage.RingsLightUp(script, 340.65f, IsWholeAt - 0.05f);
        script.BossCastsAt(342.56f, Actions.ArcadianArcanumCast);
        script.At(346.6f, () => M12sSplitStage.MeteorsPlay(script, 4, 0x10));
        script.At(ArcanumAt, Light);
        Vision(349.54f, MapEffect.VisionEnds);
        script.BossCastsAt(349.63f, Actions.TwistedVision);
        script.At(IsWholeAt, () =>
        {
            M12sSplitStage.IsWholeAgain(script);
            M12sSplitStage.Rings(World, MapEffect.TowerHide);
            M12sSplitStage.MeteorsPlay(script, 4, 0x100);
            foreach (var member in script.Alive) member.RemoveStatus(StatusId.LightResistanceDown);
        });
        script.At(354.89f, () =>
        {
            Each(Dream.TheEight, clone => script.Comes(clone, TimelineId.CloneReturns));
            Each(Dream.TheThree, clone => script.Goes(clone, TimelineId.CloneFades));
            Dream.EachCopy(copy => copy.Returns());
            Each(All, Tie);
        });
    }

    // Two on each platform, all of the same role; short of it there, whoever else is on the platform.
    private void Light()
    {
        var isFull = Enum.GetValues<PartyRole>().All(role => World.Party.Get(role) is not null);
        foreach (var here in script.Alive.ToLookup(m => m.Position.X < 0f))
        {
            var (rolled, others) = Split(script.Rng.Shuffle(here), m => m is ISimPartyMember seat && script.Rolls.ArcadianArcanumOn.Contains(seat.Role));
            foreach (var victim in rolled.Concat(isFull ? others : []).Take(2))
            {
                if (victim is ISimPartyMember seat) Dream.Lit.Add(seat.Role);
                script.Helper(Actions.ArcadianArcanum, victim.Placement(), victim);
            }
        }
    }

    private void TheEightComeTrue()
    {
        script.TalkAt(360.01f, 0x24);
        for (var i = 0; i < 4; i++)
        {
            int[] pair = [i, i + 4];
            if (M12sDream.Slams(script.Rolls, i)) script.At(SlamsAt[i], () => Each(pair, Slam));
            else
            {
                script.At(BurstMotions[i], () => Each(pair, place => Dream.Ring[place]?.Cast(Actions.ManaBurstMotion)));
                script.At(BurstsAt[i], () => Each(pair, Burst));
            }
            script.At(GoAfterwards[i], () => Each(pair, place => script.Goes(Dream.Ring[place], TimelineId.CloneGoes)));
        }
        M12sDreamFaults.Watch(script);
    }

    private void Slam(int place)
    {
        World.Events.Add(SlamLetsGo, () => Untie(place));
        if (Dream.Ring[place] is not { } clone || Dream.After[place] is null) return;
        // In the middle when there is nobody left to come down on.
        var at = TiedTo(place) is { } holder && holder.IsAlive() ? holder.Position with { Y = 0f } : Vector3.Zero;
        clone.Cast(Actions.HeavySlam, at);
        World.Events.Add(LandsOnThem, () => clone.SetPosition(at));
    }

    private void Burst(int place)
    {
        Untie(place);
        if (TiedTo(place) is not { } holder || !holder.IsAlive()) return;
        Dream.Ring[place]?.Cast(Actions.ManaBurst, holder);
    }

    // -- Odds and ends --

    private static IReadOnlyList<int> All => Enumerable.Range(0, 8).ToList();

    private static (List<T> Those, List<T> Others) Split<T>(IEnumerable<T> all, Func<T, bool> which) => (all.Where(which).ToList(), all.Where(each => !which(each)).ToList());

    private SimCharacter? OwnerOf(int place) => World.Party.Get(script.Rolls.DreamPlaces.Holder(Direction.All[place]));

    // The two quarters a pair of cones covers.
    public static IEnumerable<Placement> Cones(Vector3 at, bool sideways) => (sideways ? new[] { MathF.PI / 2f, -MathF.PI / 2f } : [0f, MathF.PI]).Select(facing => new Placement(at, facing));

    private void ReplicationAt(float at) => script.BossCastsAt(at, Actions.Replication);

    private void SmokeInTheMiddleAt(float at)
    {
        script.At(at, () => smoke.FirstOrDefault()?.SetPosition(new Placement(new Vector3(0f, 0.2f, 0f), script.Boss?.Rotation ?? 0f)));
        script.At(at + 0.09f, () => smoke.FirstOrDefault()?.PlayActionTimeline(TimelineId.WurmComesOut));
    }

    private void SmokePlaysAt(float at, int from, int count, ushort timeline)
        => script.At(at, () => Each(smoke.Skip(from).Take(count), luzzelwurm => luzzelwurm?.PlayActionTimeline(timeline)));
}

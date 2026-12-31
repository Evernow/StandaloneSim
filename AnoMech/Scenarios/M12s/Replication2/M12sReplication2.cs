using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using static AnoMech.Scenarios.M12s.M12sConstants;
using Actions = AnoMech.Scenarios.M12s.M12sReplication2Actions;

namespace AnoMech.Scenarios.M12s;

// Everyone's understudy does over again what was done to them: what they held when the tethers locked, a Mana Burst
// for whoever the third one was on. The order goes by where the understudies stand.
internal sealed class M12sReplication2
{
    private const float Places = 88.67f, Passing = 103.42f, Lock = 111.45f;
    // The clones between the centre and the understudies.
    private const float CloneRadius = 10f;
    // When a slam nobody took hits everyone.
    private const float Slams = 125.07f, ImpactAfter = 4.03f, RepeatedImpactAfter = 2.03f;

    private static readonly (Direction First, Direction Second)[] InTurn = [(Direction.N, Direction.S), (Direction.NE, Direction.SW), (Direction.E, Direction.W), (Direction.SE, Direction.NW)];
    private static readonly float[] Appear = [82.2f, 83.7f, 85.2f, 86.7f], Repeat = [148.86f, 152.84f, 156.85f, 160.86f];

    private readonly M12sScript script;
    private readonly IReadOnlyList<M12sUnderstudy> understudies;
    private readonly M12sPassedTethers tethers;
    private readonly M12sReplication2Faults faults;
    private readonly List<SimEnemy?> clones = [], worms = [];

    // By role, from the lock on.
    private readonly Dictionary<PartyRole, IReadOnlyList<CloneAttack>> had = [];
    private readonly List<SimCharacter> scalded = [];
    private readonly HashSet<SimEnemy> slammedNobody = [];
    private Placement landing;
    private int nextClone;

    private M12sReplication2(M12sScript script)
    {
        this.script = script;
        understudies = Direction.All.Select(place => new M12sUnderstudy(script.World, place)).ToList();
        tethers = new M12sPassedTethers(script.World);
        faults = new M12sReplication2Faults(script, scalded);
    }

    public static void Schedule(M12sScript script) => new M12sReplication2(script).Schedule();

    // Clockwise from north.
    private static Placement CloneStands(int index) => M12sUnderstudy.At(new Direction(index * MathF.PI / 3f), CloneRadius);

    private static ushort TetherOf(CloneAttack attack) => attack switch
    {
        CloneAttack.Projection => TetherId.HemorrhagicProjection,
        CloneAttack.Burst => TetherId.ManaBurst,
        CloneAttack.Slam => TetherId.HeavySlam,
        _ => TetherId.FirefallSplash,
    };

    private void Schedule()
    {
        TakePlaces();
        PassTethers();
        TakeHits();
        Reenact();
        script.TalkAt(85.8f, 0x18);
        script.TalkAt(97f, 0x19);
        script.TalkAt(155f, 0x1A);
        script.At(170.29f, () => clones.Concat(worms).ToList().ForEach(clone => clone?.Despawn()));
        script.At(M12sPart.IdyllicDream, 254.15f, () => Each(understudy => understudy.Leaves()));
    }

    // -- Everyone's understudy --

    private void TakePlaces()
    {
        script.At(74.17f, () => Each(understudy => understudy.Arrives()));
        script.BossCastsAt(77.83f, Actions.Staging);
        for (var turn = 0; turn < InTurn.Length; turn++)
        {
            var (first, second) = InTurn[turn];
            script.At(Appear[turn], () =>
            {
                At(first).Appears();
                At(second).Appears();
            });
        }
        script.At(Places, () => Each(understudy => understudy.TiesTo(Player(understudy))));
        script.At(91.7f, () => Each(understudy => understudy.LetsGo()));
        script.At(91.75f, () => Each(understudy => script.Helper(Actions.StagingPlaces, M12sUnderstudy.At(understudy.Place))));
        script.BossCastsAt(92.01f, Actions.Replication);
        script.At(92.39f, () => Each(understudy => understudy.Changes()));
        script.At(92.6f, () => Each(understudy => understudy.LooksLike(Player(understudy))));
    }

    private M12sUnderstudy At(Direction place) => understudies[place.Index()];

    private void Each(Action<M12sUnderstudy> act)
    {
        foreach (var understudy in understudies) act(understudy);
    }

    private PartyRole? RoleOf(M12sUnderstudy understudy) => script.Rolls.UnderstudyPlaces.Holders(understudy.Place) is [var role, ..] ? role : null;

    private SimCharacter? Player(M12sUnderstudy understudy) => RoleOf(understudy) is { } role ? script.World.Party.Get(role) : null;

    // -- The six clones, and who gets which --

    private void PassTethers()
    {
        script.At(90f, () =>
        {
            for (var i = 0; i < 6; i++)
            {
                // The north one spawns last.
                clones.Insert(0, Spawn(BNpcBaseId.Lindschrat, BNpcNameId.Lindschrat, LayoutId.Lindschrat, EnemyListMode.InTurn));
                worms.Add(Spawn(BNpcBaseId.Luzzelwurm, BNpcNameId.Luzzelwurm, LayoutId.Luzzelwurm, EnemyListMode.Never));
            }
        });
        script.At(95f, () => worms[0]?.SetPosition(new Placement(new Vector3(0f, 0.2f, 0f), script.Boss?.Rotation ?? 0f)));
        script.At(95.1f, () => worms[0]?.PlayActionTimeline(TimelineId.WurmComesOut));
        script.At(98.2f, () =>
        {
            for (var i = 0; i < clones.Count; i++)
            {
                worms[i]?.SetPosition(CloneStands(i));
                clones[i]?.SetPosition(CloneStands(i));
            }
        });
        script.At(98.27f, () => worms.ForEach(worm => worm?.PlayActionTimeline(TimelineId.WurmArrives)));
        script.At(100.35f, () => worms.ForEach(worm => worm?.PlayActionTimeline(TimelineId.WurmTurnsIntoClone)));
        // Counterclockwise from north in the enemy list.
        script.At(101.4f, () => clones.Take(1).Concat(clones.Skip(1).Reverse()).ToList().ForEach(clone => script.Comes(clone, TimelineId.CloneAppears)));

        script.At(Passing, () =>
        {
            var first = script.Rolls.FirstCloneTethers.Select(role => script.World.Party.Get(role)).OfType<SimCharacter>().OrderBy(member => !member.IsAlive()).ToList();
            for (var i = 0; i < clones.Count; i++) tethers.From(clones[i], TetherOf(script.Rolls.CloneRing[i]), first.ElementAtOrDefault(i));
            tethers.From(script.Boss, TetherId.FirefallSplash, first.ElementAtOrDefault(clones.Count));
        });
        script.At(Lock, () =>
        {
            tethers.Lock();
            foreach (var role in Enum.GetValues<PartyRole>())
                had[role] = script.World.Party.Get(role) is { } member ? Sources.Where(s => tethers.HolderOf(s.Source) == member).Select(s => s.Attack).ToList() : [];
            faults.TethersLock(had);
        });
    }

    private IEnumerable<(SimEnemy? Source, CloneAttack Attack)> Sources => clones.Select((clone, i) => (clone, script.Rolls.CloneRing[i])).Append((script.Boss, CloneAttack.Splash));

    // Out of sight on the middle.
    private SimEnemy? Spawn(uint baseId, uint nameId, uint layoutId, EnemyListMode list) => script.World.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: nameId,
        Level: Level,
        EnemyList: list,
        Visibility: SpawnVisibility.HiddenUntilShown,
        InitialModeAttributeFlags: baseId == BNpcBaseId.Lindschrat ? (byte)0x10 : null,
        Engaged: false,
        LayoutId: layoutId));

    private IEnumerable<(SimEnemy Clone, SimCharacter? Holder)> Clones(CloneAttack attack)
        => Sources.Where(s => s.Source is not null && s.Attack == attack).Select(s => (s.Source!, tethers.HolderOf(s.Source)));

    // -- What each does to whoever has its tether --

    private void TakeHits()
    {
        script.BossCastsAt(111.59f, Actions.FirefallSplashCast);
        script.At(117.48f, Splash);
        script.At(118.11f, () =>
        {
            tethers.LetGo(script.Boss);
            scalded.AddRange(script.Alive.Where(m => m != tethers.HolderOf(script.Boss)).OrderBy(m => M12sScript.Apart(m.Position, landing.Position)).Take(4));
            faults.LinesWent();
            foreach (var victim in scalded) script.Boss?.CastFromHelper(Actions.ScaldingWaves, default, landing.Face(victim.Position), originator: victim);
        });
        // It only turns to its tank where it has landed, however far they go.
        script.While(121.5f, 151.9f, _ => script.Boss?.KeepFacing(script.Aggro.Holder));
        script.At(151.97f, () =>
        {
            script.Boss?.KeepFacing(null);
            script.Aggro.TurnWithThem();
        });

        script.At(118.28f, () => OnEach(CloneAttack.Burst, (clone, _) => clone.Cast(Actions.ManaBurstCast)));
        script.BossCastsAt(118.28f, Actions.ManaBurstCast);
        script.At(119.2f, PickTheThird);
        script.At(119.55f, () => OnEach(CloneAttack.Burst, (clone, _) => tethers.LetGo(clone)));
        script.At(121.33f, () => OnEach(CloneAttack.Burst, (clone, _) => script.Goes(clone, TimelineId.CloneGoes)));

        script.At(Slams, () => OnEach(CloneAttack.Slam, SlamOn));
        script.At(Slams, () => OnEach(CloneAttack.Projection, (clone, _) => clone.Cast(Actions.GrotesquerieCast)));
        script.At(125.55f, Kick);
        script.At(125.7f, () => OnEach(CloneAttack.Slam, (clone, _) => tethers.LetGo(clone)));
        script.At(126.35f, () => OnEach(CloneAttack.Projection, (clone, holder) =>
        {
            tethers.LetGo(clone);
            if (holder.IsAlive()) script.Helper(Actions.GrotesquerieFacing, clone.Placement(), holder);
        }));
        script.At(126.89f, () => OnEach(CloneAttack.Projection, (_, holder) =>
        {
            if (holder.IsAlive()) script.Boss?.CastFromHelper(Actions.HemorrhagicProjection, originator: holder);
        }));
        script.At(128.15f, () => OnEach(CloneAttack.Projection, (clone, _) => script.Goes(clone, TimelineId.CloneGoes)));
        script.At(Slams + ImpactAfter, () => OnEach(CloneAttack.Slam, (clone, _) =>
        {
            script.Goes(clone, TimelineId.CloneGoes);
            if (slammedNobody.Contains(clone)) script.Helper(Actions.UnmitigatedImpact, clone.Placement());
        }));
        script.WhenResolved(resolved =>
        {
            if (resolved.Action == Actions.HeavySlamReenacted && resolved.Hits.Count == 0) script.World.Events.Add(RepeatedImpactAfter, () => script.Helper(Actions.UnmitigatedImpact, resolved.Origin));
        });
    }

    private void OnEach(CloneAttack attack, Action<SimEnemy, SimCharacter?> act)
    {
        foreach (var (clone, holder) in Clones(attack).ToList()) act(clone, holder);
    }

    // It stays where it lands.
    private void Splash()
    {
        if (script.Boss is not { } boss) return;
        script.Aggro.HoldStill();
        landing = boss.Placement();
        if (tethers.HolderOf(boss) is not { } holder || !holder.IsAlive()) return;
        landing = landing.Face(holder.Position) with { Position = holder.Position };
        faults.LandsOn(holder);
        boss.Cast(Actions.FirefallSplash, holder);
        script.World.Events.Add(0.4f, () => boss.SetPosition(landing));
    }

    // The third burst is on whoever is farthest from where it landed. If that is somebody with a tether, either those
    // without one stood wrong or the boss was brought down in the wrong place.
    private void PickTheThird()
    {
        if (script.Alive.MaxBy(m => M12sScript.Apart(m.Position, landing.Position)) is not { } third) return;
        var without = script.Alive.Where(HasNone).ToList();
        var bursts = Clones(CloneAttack.Burst).Select(b => b.Holder).OfType<SimCharacter>().ToList();
        if (without.Contains(third) && third is ISimPartyMember { Role: var role }) had[role] = [CloneAttack.Burst];
        else faults.ThirdWent(without, 0.38f);
        script.World.Events.Add(0.38f, () =>
        {
            foreach (var target in bursts.Append(third).Where(t => t.IsAlive()).ToList()) script.Helper(Actions.ManaBurst, landing, target);
        });

        bool HasNone(SimCharacter member) => Sources.All(s => tethers.HolderOf(s.Source) != member);
    }

    private void SlamOn(SimEnemy clone, SimCharacter? holder)
    {
        slammedNobody.Add(clone);
        if (holder is null || !holder.IsAlive()) return;
        slammedNobody.Remove(clone);
        var lands = clone.Placement().Face(holder.Position) with { Position = holder.Position };
        clone.Cast(Actions.HeavySlam, holder);
        script.World.Events.Add(0.4f, () => clone.SetPosition(lands));
    }

    // At anyone but the one it is on.
    private void Kick()
    {
        var kicked = script.Rolls.SnakingKick(second: true).Select(role => script.World.Party.Get(role)).OfType<SimCharacter>().FirstOrDefault(member => member.IsAlive() && member != script.Aggro.Holder);
        if (script.Boss is not { } boss || kicked is null) return;
        boss.SetRotation(boss.Placement().Face(kicked.Position).Rotation);
        boss.Cast(Actions.SnakingKick);
    }

    // -- The same once more --

    private void Reenact()
    {
        script.BossCastsAt(137.75f, Actions.Reenactment);
        script.At(141.99f, () => Each(understudy => understudy.Glows()));
        var far = script.Rolls.Netherwrath == Reach.Far;
        script.BossCastsAt(143.9f, far ? Actions.NetherwrathFar : Actions.NetherwrathNear);
        script.At(150.19f, () =>
        {
            if (script.Boss is not { } boss) return;
            var byDistance = script.Alive.OrderBy(m => M12sScript.Apart(m, boss) * (far ? -1f : 1f)).Take(2).ToList();
            faults.SpiteGoesOut(boss, far);
            foreach (var victim in byDistance) script.Helper(Actions.TimelessSpite, boss.Placement(), victim);
        });
        for (var turn = 0; turn < InTurn.Length; turn++)
        {
            var (first, second) = InTurn[turn];
            Reenact(Repeat[turn], first);
            Reenact(Repeat[turn], second);
        }
    }

    private void Reenact(float at, Direction place)
    {
        var understudy = At(place);
        var stands = M12sUnderstudy.At(place);
        // A clone comes there, facing out.
        var inFront = stands with { Position = M12sUnderstudy.At(place, CloneRadius).Position, Rotation = stands.Rotation + MathF.PI };
        var turns = new List<(CloneAttack Attack, SimEnemy? Clone)>();

        script.At(at - 0.09f, () =>
        {
            foreach (var attack in RoleOf(understudy) is { } role && had.TryGetValue(role, out var held) ? held : [])
                turns.Add((attack, clones.Count == 0 ? null : clones[nextClone++ % clones.Count]));
            foreach (var (_, clone) in turns) clone?.SetPosition(inFront);
        });
        On(at, CloneAttack.Projection, clone => clone?.Cast(Actions.GrotesquerieReenacted));
        On(at + 1.29f, CloneAttack.Projection, _ => script.Helper(Actions.GrotesquerieFacing, inFront, understudy.Body));
        On(at + 1.83f, CloneAttack.Projection, _ => script.Helper(Actions.HemorrhagicProjectionReenacted, stands));

        On(at, CloneAttack.Burst, clone => clone?.Cast(Actions.ManaBurstReenactedCast));
        On(at + 1.29f, CloneAttack.Burst, _ => script.Helper(Actions.ManaBurstReenacted, inFront, understudy.Body));

        On(at, CloneAttack.Slam, clone => clone?.Cast(Actions.HeavySlamReenactedCast, understudy.Body));
        On(at + 1.07f, CloneAttack.Slam, clone => clone?.SetPosition(inFront with { Position = stands.Position }));
        On(at + 1.51f, CloneAttack.Slam, _ => script.Helper(Actions.HeavySlamReenacted, stands));

        On(at, CloneAttack.Splash, clone => clone?.Cast(Actions.FirefallSplashReenacted, understudy.Body));
        On(at + 1.07f, CloneAttack.Splash, clone => clone?.SetPosition(inFront with { Position = stands.Position }));
        On(at + 1.51f, CloneAttack.Splash, _ =>
        {
            foreach (var victim in scalded.Where(m => m.IsAlive()))
                script.Boss?.CastFromHelper(Actions.ScaldingWavesReenacted, default, stands.Face(victim.Position), originator: victim);
        });

        script.At(at + 3.03f, () => DoneIf(lands: false));
        script.At(at + 5.03f, () => DoneIf(lands: true));

        void On(float time, CloneAttack attack, Action<SimEnemy?> act) => script.At(time, () =>
        {
            foreach (var turn in turns.Where(t => t.Attack == attack)) act(turn.Clone);
        });

        void DoneIf(bool lands)
        {
            if (turns.Any(t => t.Attack is CloneAttack.Slam or CloneAttack.Splash) == lands) understudy.IsDone();
        }
    }
}

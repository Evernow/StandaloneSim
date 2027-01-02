using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob.P2Nael;

// Nael deus Darnus, from Twintania leaving (or a start at the first quote or the divebombs)
// to the slowest real push, where she flies off with her dragons. She keeps her HP:
// nothing in P2 turns on it.
public sealed class UcobP2NaelScenario : IScenario<UcobP2Rolls>, IMultiplayerReplayable
{
    public string Name => "Nael";

    public IPhase Phase => UcobZone.P2;
    public FightMoment? Moment => new FightMoment(UcobZone.Opening, 3, P2Timeline.OriginOf(PickedStart) - P2Timeline.TwintaniaLeaves, P2Timeline.SincePull + P2Timeline.OriginOf(PickedStart), PickedStart switch
    {
        P2Start.Heavensfall or P2Start.BahamutsFavor => new(ActionId.BahamutsFavor, P2Timeline.BahamutsFavor - P2Timeline.OriginOf(PickedStart)),
        _ => new(ActionId.Ravensbeak, P2Timeline.Ravensbeaks[1] - P2Timeline.OriginOf(PickedStart)),
    });
    public bool SupportsMultiplayer => true;
    public object SettingsOverrides => settings;
    public IStartPoints? StartPoints => settings;
    public IReadOnlyList<string> SettingsSummary => TankWindow.Summary();
    public void DrawMultiplayerSettings() => TankWindow.Draw();
    public bool ShowsRoll(Roll roll) => QuotesSaid.Any(quote => quote.Roll == roll && P2Timeline.Plays(PickedStart, settings.KeepsGoing, quote.At));

    public IReadOnlyList<IScenarioAi> AiStrats => [.. P2Plan.All.Select(plan => new UcobP2Ai(plan))];

    public float BgmSecondsAtStart => P2Timeline.OriginOf(PickedStart) - P2Timeline.MusicStarts;
    public IReadOnlyList<KnownHit> KnownHits => UcobHits.P2Nael;
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];

    private const float AutoAttackInterval = 3f;
    private const float HoldAfterYell = 0.5f;
    private const float ReleaseAfterQuote = 3.2f;
    // UNVERIFIED
    public const float CleanseReach = 1.5f;
    private const float CleanseGoneAfterTaken = 3.3f;
    private const float SpentEObjFadeOut = 1f;
    public const float PuddleReach = 5f;
    private const float PuddleSteerMargin = 0.5f;
    private const uint FirstEObjArg = 0x50;

    private static readonly IReadOnlyList<(Roll Roll, float At)> QuotesSaid =
    [
        (UcobP2Rolls.FirstQuote, P2Timeline.QuoteYells[0]), (UcobP2Rolls.SecondQuote, P2Timeline.QuoteYells[1]), (UcobP2Rolls.ThirdQuote, P2Timeline.QuoteYells[2]),
        (UcobP2Rolls.DivebombQuote, P2Timeline.DivebombQuote),
        (UcobP2Rolls.FifthQuote, P2Timeline.LoopQuoteMoves[0][0] - P2Timeline.YellBeforeMove), (UcobP2Rolls.SixthQuote, P2Timeline.LoopQuoteMoves[1][0] - P2Timeline.YellBeforeMove),
    ];

    private readonly UcobSettings settings = new(P2Timeline.Starts);
    private UcobTankWindow TankWindow => new(settings, P2Timeline.Tanks, P2Timeline.Run(PickedStart, settings.KeepsGoing));
    private P2Start PickedStart => (P2Start)settings.Part;
    private SimWorld world = null!;
    private P2Plan plan = P2Plan.Naur;
    private UcobP2State state = null!;
    private UcobP2State? lastState;
    private UcobLimitGauge? limitGauge;
    private SimEnemy? voice;
    private SimEnemy? nael;
    private readonly Dictionary<DragonKind, SimEnemy> dragons = [];
    private NaelCopies copies = null!;
    private readonly List<Cleanse> cleanses = [];
    private readonly List<Puddle> puddles = [];
    private uint eObjCount;
    private bool gone;
    private float attacksFrom;
    private bool away;
    private bool attacking;

    private sealed class Cleanse(Vector3 spot, SimEventObject eObj)
    {
        public Vector3 Spot { get; } = spot;
        public SimEventObject EObj { get; } = eObj;
        public bool Works { get; set; }
    }

    private sealed class Puddle(Vector3 spot)
    {
        public Vector3 Spot { get; } = spot;
        public bool Burning { get; set; }
    }

    public void Run(SimWorld worldParam, Rolls<UcobP2Rolls> rolls, int? selectedAi)
    {
        world = worldParam;
        plan = selectedAi is { } idx && idx < P2Plan.All.Count ? P2Plan.All[idx] : P2Plan.Naur;
        state = new UcobP2State(PickedStart, settings.KeepsGoing, rolls, world.Party.ThirdHealer, UcobTanks.Of(settings, P2Timeline.Tanks, plan.Tanks, P2Timeline.Run(PickedStart, settings.KeepsGoing)));
        lastState = state;
        SettleTankHits(state);
        voice = null;
        limitGauge = new UcobLimitGauge(world, P2Timeline.LimitGauge, state.Origin, plan.LimitBreakForLastWave ? [P2Timeline.LimitBreakLands] : []);
        nael = null;
        dragons.Clear();
        copies = new NaelCopies(world);
        cleanses.Clear();
        puddles.Clear();
        eObjCount = 0;
        gone = false;
        attacksFrom = 0f;
        away = false;
        attacking = false;

        if (selectedAi is { } i && i < AiStrats.Count)
            ((IScenarioAi<UcobP2State>)AiStrats[i]).Run(state, world);

        world.Events.Add(0f, SetTheStage);
        ScheduleTransition();
        ScheduleNael();
        ScheduleDragons();
        ScheduleDivebombs();
        Schedule(P2Timeline.Push, Push);
    }

    private void Schedule(float fightTime, Action action)
    {
        if (state.Plays(fightTime)) world.Events.Add(state.At(fightTime), action);
    }

    private void SetTheStage()
    {
        voice = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Helper,
            NameId: BNpcNameId.NaelDeusDarnus,
            Level: Level,
            Targetable: false,
            EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.InvisibleHelper,
            Placement: new Placement(Vector3.Zero, 0f)));
        copies.Stand();
        var opening = state.Start == P2Start.Heavensfall;
        if (state.Origin > P2Timeline.DragonsArrive) SpawnDragons();
        SpawnNael(shown: !opening);
        LeaveTheTankWeak();
        foreach (var (role, scar) in state.Scars(state.Origin)) world.Party.Get(role)?.AddStatus(scar.Burning ? StatusId.Firescorched : StatusId.Icebitten, scar.Until - state.Origin);
        if (!opening) world.Events.Add(ActorReady, Engage);
    }

    // What the Ravensbeak before the start left on the tank it hit.
    private void LeaveTheTankWeak()
    {
        foreach (var beak in P2Timeline.Ravensbeaks.Where(beak => beak < state.Origin))
            if (beak + P2Timeline.RavensbeakLandsAfterCast + Actions.Ravensbeak.Timing.ImpactDelay + 45f - state.Origin is > 0f and var left)
                world.Party.Get(state.HolderAt(beak))?.AddStatus(StatusId.PiercingResistanceDown, left);
    }

    private void SpawnNael(bool shown)
    {
        nael = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.NaelDeusDarnus,
            NameId: BNpcNameId.NaelDeusDarnus,
            Level: Level,
            Targetable: shown,
            EnemyList: EnemyListMode.Manual,
            Visibility: shown ? SpawnVisibility.Visible : SpawnVisibility.HiddenUntilShown,
            Placement: shown ? new Placement(Ground(plan.NaelHeldAt(state.Origin)), Facing(plan.NaelHeldAt(state.Origin), Vector2.Zero)) : Backstage,
            LayoutId: BNpcLayoutId.NaelDeusDarnus,
            Statuses: state.Origin > P2Timeline.BahamutsFavor ? [new SpawnStatus(StatusId.DamageUp)] : []));
        if (nael is { } boss) boss.Provoked += _ => Chase();
    }

    private void Chase()
    {
        if (!away && !gone) nael?.Chase();
    }

    private void Engage()
    {
        if (nael is not { } boss || gone) return;
        boss.SetTargetable(true);
        boss.SetVisibleInEnemyList(true);
        boss.SetProvokable(true);
        boss.ShowsWhoHasIt = true;
        boss.SetTarget(Holder(), follow: false);
        Chase();
        if (attacking) return;
        attacking = true;
        AutoAttack();
    }

    private void AutoAttack()
    {
        if (gone || nael is not { Dead: false } boss) return;
        if (world.Events.Elapsed < attacksFrom)
        {
            NextAttackIn(attacksFrom - world.Events.Elapsed);
            return;
        }
        if (!away && !boss.IsCasting && boss.Target is { } target && target.IsAlive())
            boss.Cast(Actions.NaelAutoAttack, target);
        NextAttackIn(AutoAttackInterval);
    }

    private void NextAttackIn(float seconds)
    {
        if (state.Plays(world.Events.Elapsed + state.Origin + seconds)) world.Events.Add(seconds, AutoAttack);
    }

    private SimCharacter? Holder() => world.Party.Get(state.HolderAt(world.Events.Elapsed + state.Origin));

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    // -- Transition: Heavensfall's knockback, two sets of slices with a Meteor Stream on each of
    // four players, and Nael diving onto her tank as she arrives.

    private void ScheduleTransition()
    {
        Schedule(P2Timeline.Heavensfall,
            () => voice?.CastFromHelper(Actions.Heavensfall, at: new Placement(Vector3.Zero, 0f)));
        for (var set = 0; set < P2Timeline.ThermionicBursts.Length; set++)
        {
            var turn = set * MathF.PI / 8f;
            Schedule(P2Timeline.ThermionicBursts[set], () =>
            {
                for (var slice = 0; slice < 8; slice++)
                    voice?.CastFromHelper(Actions.ThermionicBurst, at: new Placement(Vector3.Zero, MathF.PI - (turn + slice * MathF.PI / 4f)));
            });
        }
        for (var stream = 0; stream < P2Timeline.MeteorStreams.Length; stream++)
        {
            var targets = state.MeteorTargets(stream);
            Schedule(P2Timeline.MeteorStreams[stream], () =>
            {
                foreach (var (copy, target) in targets.Select(Seat).OfType<SimCharacter>().Index()) copies.Dive(copy, target);
            });
        }
        // Her dive is what shows her.
        Schedule(P2Timeline.NaelPlaced, () =>
        {
            var at = Seat(state.HolderAt(P2Timeline.DalamudDive)) is { } tank ? tank.Position : Ground(plan.NaelSpot);
            nael?.TeleportTo(new Placement(at, Facing(Flat(at), Vector2.Zero)));
        });
        Schedule(P2Timeline.DalamudDive, () =>
        {
            if (nael is { } boss && Seat(state.HolderAt(P2Timeline.DalamudDive)) is { } tank) boss.Cast(Actions.DalamudDive, tank);
        });
        Schedule(0f, Engage);
    }

    // -- Nael: claws, quotes, Ravensbeaks.

    private void ScheduleNael()
    {
        foreach (var set in P2Timeline.ClawSets)
            for (var hit = 0; hit < P2Timeline.ClawsPerSet; hit++)
                Schedule(set + hit * P2Timeline.ClawInterval, () =>
                {
                    if (!away && nael is { } boss && boss.Target is { } target && target.IsAlive()) boss.Cast(Actions.BahamutsClaw, target);
                });
        Schedule(P2Timeline.BahamutsFavor, () => nael?.Cast(Actions.BahamutsFavor));
        Schedule(P2Timeline.BahamutsFavor + P2Timeline.DamageUpAfterFavor, () => nael?.AddStatus(StatusId.DamageUp));
        var yells = state.Yells().ToList();
        for (var q = 0; q < yells.Count; q++)
        {
            var (quote, yell) = yells[q];
            Schedule(yell, () => nael?.Yell(quote.Yell));
            if (q == state.Quotes.Count) continue;
            Schedule(yell + HoldAfterYell, Hold);
            Schedule(state.Moves[2 * q + 1].At + ReleaseAfterQuote, Release);
        }
        foreach (var move in state.Moves)
            Schedule(move.At, () => Move(move));
        foreach (var beak in P2Timeline.Ravensbeaks)
            Schedule(beak, () =>
            {
                attacksFrom = world.Events.Elapsed + P2Timeline.RavensbeakLandsAfterCast + P2Timeline.AttacksAfterRavensbeak;
                if (nael is { } boss && boss.Target is { } target && target.IsAlive()) boss.Cast(Actions.Ravensbeak, target);
            });
    }

    private void Move(P2Move move)
    {
        if (nael is not { } boss || gone) return;
        switch (move.Move)
        {
            case NaelMove.LunarDynamo:
                boss.Cast(Actions.LunarDynamo);
                break;
            case NaelMove.IronChariot:
                boss.Cast(Actions.IronChariot);
                break;
            case NaelMove.ThermionicBeam:
                if ((Seat(state.BeamTarget(move.Index)) ?? Holder()) is { } stacked) boss.Cast(Actions.ThermionicBeam, stacked);
                break;
            case NaelMove.RavenDive:
                RavenDive(boss, move);
                break;
            case NaelMove.MeteorStream:
                foreach (var (copy, target) in state.LateMeteorTargets.Select(Seat).OfType<SimCharacter>().Index()) copies.Dive(copy, target);
                break;
            case NaelMove.DalamudDive:
                DalamudDive(boss);
                break;
        }
    }

    // She stands still through a quote's moves, so a party moving out with her tank isn't chased
    // into her Iron Chariot.
    private void Hold()
    {
        if (!away && !gone && nael is { } boss) boss.Follow(null, 0f, 0f);
    }

    private void Release()
    {
        if (away || gone || nael is not { } boss) return;
        boss.SetTarget(Holder(), follow: false);
        Chase();
    }

    // She lands short of the player, on her side, and stays for her next move.
    private void RavenDive(SimEnemy boss, P2Move move)
    {
        if (Seat(state.RavenDiveTarget(move.Index, state.HolderAt(move.At))) is not { } target) return;
        var from = Flat(boss.Position);
        var to = Flat(target.Position);
        var back = from - to;
        var landing = to + (back.LengthSquared() > 0.01f ? Vector2.Normalize(back) : Vector2.UnitY) * P2Timeline.RavenLandsShort;
        boss.Follow(null, 0f, 0f);
        boss.TeleportTo(new Placement(Ground(landing), Facing(landing, to)));
        boss.Cast(Actions.RavenDive, target);
    }

    // Onto her tank, coming back from wherever she is.
    private void DalamudDive(SimEnemy boss)
    {
        if (Holder() is not { } tank || !tank.IsAlive()) return;
        if (away)
        {
            away = false;
            boss.TeleportTo(new Placement(tank.Position, Facing(Flat(tank.Position), Vector2.Zero)));
            boss.PlayActionTimeline(UcobConstants.ActionTimelineId.Show);
            world.Events.Add(0.5f, Engage);
        }
        boss.Cast(Actions.DalamudDive, tank);
    }

    // -- Her dragons: Iceclaw's and Firehorn's balls, Thunderwing's Chain Lightning, Tail of
    // Darkness's Doom and Fang of Light's Wings of Salvation.

    private void ScheduleDragons()
    {
        Schedule(P2Timeline.DragonsArrive, SpawnDragons);
        for (var i = 0; i < P2Timeline.Iceballs.Length; i++)
        {
            var target = state.IceTarget(i);
            Schedule(P2Timeline.Iceballs[i], () =>
            {
                if (Dragon(DragonKind.Iceclaw) is { } iceclaw && Seat(target) is { } member) iceclaw.Cast(Actions.Iceball, member);
            });
        }
        for (var i = 0; i < P2Timeline.Fireballs.Length; i++)
        {
            var target = state.FireTarget(i);
            var at = P2Timeline.Fireballs[i];
            SimTether? tether = null;
            Schedule(at - P2Timeline.TetherBeforeFireball, () =>
            {
                if (Dragon(DragonKind.Firehorn) is { } firehorn && Seat(target) is { } member)
                    tether = world.Tether(firehorn, member, TetherId.Fireball);
            });
            Schedule(at, () =>
            {
                if (Dragon(DragonKind.Firehorn) is { } firehorn && Seat(target) is { } member) firehorn.Cast(Actions.NaelFireball, member);
            });
            Schedule(at, () => tether?.Despawn());
        }
        for (var chain = 0; chain < P2Timeline.ChainLightnings.Length; chain++)
        {
            var targets = state.Thunderstruck(chain);
            var at = P2Timeline.ChainLightnings[chain];
            Schedule(at, () => Dragon(DragonKind.Thunderwing)?.Cast(Actions.ChainLightning));
            Schedule(at + P2Timeline.ThunderstruckAfterChain, () =>
            {
                foreach (var member in targets.Select(Seat).OfType<SimCharacter>())
                    member.AddStatus(StatusId.Thunderstruck, P2Timeline.ThunderstruckSeconds);
            });
            Schedule(at + P2Timeline.SplashAfterChain, () =>
            {
                if (Dragon(DragonKind.Thunderwing) is not { } thunderwing) return;
                foreach (var member in targets.Select(Seat).OfType<SimCharacter>())
                    thunderwing.CastFromHelper(Actions.ChainLightningSplash, member, at: member.Placement(), originator: member);
            });
        }
        for (var storm = 0; storm < P2Timeline.Deathstorms.Length; storm++)
        {
            var doomed = state.Doomed(storm);
            var seconds = P2Timeline.DoomSeconds[storm];
            Schedule(P2Timeline.Deathstorms[storm], () => Dragon(DragonKind.TailOfDarkness)?.Cast(Actions.Deathstorm));
            Schedule(P2Timeline.Deathstorms[storm] + P2Timeline.DoomAfterDeathstorm, () =>
            {
                for (var d = 0; d < doomed.Count; d++)
                    if (Seat(doomed[d]) is { } member) member.AddStatus(StatusId.Doom, seconds[d]);
            });
            for (var w = 0; w < P2Timeline.Wings[storm].Length; w++)
            {
                var target = state.WingsTarget(storm, w);
                Schedule(P2Timeline.Wings[storm][w], () => Wings(target));
            }
        }
    }

    private void SpawnDragons()
    {
        foreach (var dragon in state.Dragons)
        {
            var spot = dragon.Spot;
            if (world.SpawnEnemy(new EnemySpawnConfig(
                    BNpcBaseId: DragonBase(dragon.Kind),
                    NameId: DragonName(dragon.Kind),
                    Level: Level,
                    Targetable: false,
                    EnemyList: EnemyListMode.Never,
                    Visibility: SpawnVisibility.Visible,
                    Placement: new Placement(Ground(spot), Facing(spot, Vector2.Zero)))) is { } enemy)
                dragons[dragon.Kind] = enemy;
        }
    }

    private SimEnemy? Dragon(DragonKind kind) => !gone && dragons.TryGetValue(kind, out var dragon) ? dragon : null;

    internal static uint DragonBase(DragonKind kind) => kind switch
    {
        DragonKind.Firehorn => BNpcBaseId.Firehorn,
        DragonKind.Iceclaw => BNpcBaseId.Iceclaw,
        DragonKind.Thunderwing => BNpcBaseId.Thunderwing,
        DragonKind.TailOfDarkness => BNpcBaseId.TailOfDarkness,
        _ => BNpcBaseId.FangOfLight,
    };

    internal static uint DragonName(DragonKind kind) => kind switch
    {
        DragonKind.Firehorn => BNpcNameId.Firehorn,
        DragonKind.Iceclaw => BNpcNameId.Iceclaw,
        DragonKind.Thunderwing => BNpcNameId.Thunderwing,
        DragonKind.TailOfDarkness => BNpcNameId.TailOfDarkness,
        _ => BNpcNameId.FangOfLight,
    };

    // On where its player stands as the cast starts.
    private void Wings(PartyRole target)
    {
        if (Dragon(DragonKind.FangOfLight) is not { } fang) return;
        var on = Seat(target) ?? world.Party.ActiveMembers().FirstOrDefault(m => m.IsAlive());
        if (on is null) return;
        var spot = on.Position;
        fang.CastFromHelper(Actions.WingsOfSalvation, spot, at: new Placement(fang.Position, Facing(Flat(fang.Position), Flat(spot))));
    }

    // -- Divebombs: three marks, Hypernovas on the first two, each dragon diving the line it
    // locked onto its mark as its cast started; Nael flies off and comes back with her quote.

    private void ScheduleDivebombs()
    {
        for (var mark = 0; mark < P2Timeline.DivebombMarks.Length; mark++)
        {
            var index = mark;
            Schedule(P2Timeline.DivebombMarks[mark], () =>
            {
                if (Seat(Marks()[index]) is { } member) member.AttachLockonVfx(LockonId.Divebomb);
            });
        }
        for (var nova = 0; nova < P2Timeline.Hypernovas.Length; nova++)
        {
            var index = nova / 2;
            Schedule(P2Timeline.Hypernovas[nova], () =>
            {
                if (nael is { } boss && Seat(Marks()[index]) is { } member) boss.Cast(Actions.Hypernova, member);
            });
        }
        for (var wave = 0; wave < P2Timeline.Cauterizes.Length; wave++)
        {
            var index = wave;
            Schedule(P2Timeline.Cauterizes[wave], () => Cauterize(index));
        }
        Schedule(P2Timeline.AttacksStopForDive, () => attacksFrom = P2Timeline.AttacksResumeAfterDive - state.Origin);
        Schedule(P2Timeline.NaelLeavesForDive, () =>
        {
            if (nael is not { } boss) return;
            away = true;
            boss.SetTargetable(false);
            boss.SetTarget(null);
            boss.Follow(null, 0f, 0f);
            boss.PlayActionTimeline(UcobConstants.ActionTimelineId.Hide);
        });
    }

    private IReadOnlyList<PartyRole> Marks() => state.Marks(state.HolderAt(P2Timeline.DivebombMarks[0]));

    private void Cauterize(int wave)
    {
        if (Seat(Marks()[wave]) is not { } mark) return;
        foreach (var dragon in state.Wave(wave))
        {
            if (Dragon(dragon.Kind) is not { } diver) continue;
            var from = Flat(diver.Position);
            diver.Face(mark.Position);
            diver.CastFromHelper(Actions.Cauterize[(int)dragon.Kind], at: new Placement(diver.Position, Facing(from, Flat(mark.Position))), originator: mark);
        }
    }

    // -- The push: she and her dragons fly off.

    private void Push()
    {
        gone = true;
        foreach (var cleanse in cleanses) cleanse.EObj.Despawn();
        cleanses.Clear();
        if (nael is { } boss)
        {
            boss.SetTargetable(false);
            boss.SetTarget(null);
            boss.Follow(null, 0f, 0f);
            boss.SetProvokable(false);
            world.Events.Add(P2Timeline.LeaveTimelineAfterPush, () => boss.PlayActionTimeline(UcobConstants.ActionTimelineId.Hide));
            world.Events.Add(P2Timeline.NaelGoneAfterPush, boss.FadeOut);
        }
        foreach (var dragon in dragons.Values.ToList())
        {
            world.Events.Add(P2Timeline.LeaveTimelineAfterPush, () => dragon.PlayActionTimeline(UcobConstants.ActionTimelineId.DragonLeaves));
            world.Events.Add(P2Timeline.DragonsGoneAfterPush, dragon.FadeOut);
        }
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        switch (resolved.Action.ActionId)
        {
            case ActionId.WingsOfSalvation:
                var spot = resolved.Origin.Position;
                world.Events.Add(resolved.ReleaseDelay + P2Timeline.CleanseAfterLanding, () => SpawnCleanse(spot));
                break;
            case ActionId.Hypernova:
                var at = resolved.Origin.Position;
                world.Events.Add(resolved.ReleaseDelay + P2Timeline.HypernovaPuddleShows, () => SpawnPuddle(at));
                break;
        }
    }

    // Doom kills as it runs out.
    public void OnStatusLost(StatusLost lost)
    {
        if (lost is { StatusId: StatusId.Doom, Reason: StatusLossReason.Expired })
            lost.Holder.Die(ActionId.Deathstorm, "Doom ran out: walk into a white Wings of Salvation circle first");
    }

    private void SpawnCleanse(Vector3 spot)
    {
        if (gone || SpawnEObj(EObjId.WingsCleanse, spot) is not { } eObj) return;
        var cleanse = new Cleanse(spot, eObj);
        cleanses.Add(cleanse);
        world.Events.Add(P2Timeline.CleanseWorksAfterShowing, () => cleanse.Works = true);
        world.Events.Add(P2Timeline.CleanseLasts, () => Spend(cleanse));
    }

    private void SpawnPuddle(Vector3 spot)
    {
        if (gone || SpawnEObj(EObjId.HypernovaPuddle, spot) is not { } eObj) return;
        var puddle = new Puddle(spot);
        puddles.Add(puddle);
        var obstacle = world.Obstacles.Add(new CircleObstacle(Flat(spot), PuddleReach + PuddleSteerMargin));
        world.Events.Add(P2Timeline.HypernovaPuddleBurns, () => puddle.Burning = true);
        world.Events.Add(P2Timeline.HypernovaPuddleLasts, () =>
        {
            puddle.Burning = false;
            puddles.Remove(puddle);
            world.Obstacles.Remove(obstacle);
            eObj.DirectorEObjMod(7);
            world.Events.Add(SpentEObjFadeOut, eObj.Despawn);
        });
    }

    private SimEventObject? SpawnEObj(uint eObjId, Vector3 spot) => world.SpawnEventObject(new EventObjectSpawnConfig
    {
        EObjId = eObjId,
        Placement = new Placement(spot, 0f),
        EventId = DirectorEventId,
        TargetableStatus = 5,
        Arg2 = (FirstEObjArg + eObjCount++) << 16 | 3,
    });

    public void Tick(float delta, float elapsed)
    {
        CleanseDooms();
        BurnWhoeverStandsInAPuddle();
        limitGauge?.Tick(elapsed + state.Origin);
    }

    private void Spend(Cleanse cleanse)
    {
        if (!cleanses.Remove(cleanse)) return;
        cleanse.EObj.DirectorEObjMod(7);
        world.Events.Add(CleanseGoneAfterTaken, cleanse.EObj.Despawn);
    }

    // The first Doomed player to step into a cleanse takes it.
    private void CleanseDooms()
    {
        foreach (var member in Alive().Where(m => m.HasStatus(StatusId.Doom)).ToList())
        {
            var cleanse = cleanses.FirstOrDefault(c => c.Works && Vector2.Distance(Flat(member.Position), Flat(c.Spot)) <= CleanseReach);
            if (cleanse is null) continue;
            member.RemoveStatus(StatusId.Doom);
            Spend(cleanse);
        }
    }

    private void BurnWhoeverStandsInAPuddle()
    {
        foreach (var member in Alive().Where(m => puddles.Any(p => p.Burning && Vector2.Distance(Flat(m.Position), Flat(p.Spot)) <= PuddleReach)).ToList())
            member.Die(ActionId.Hypernova, "stood in a Hypernova puddle: keep moving once one lands on you");
    }

    private IEnumerable<SimCharacter> Alive() => world.Party.ActiveMembers().Where(m => m.IsAlive());

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector3 Ground(Vector2 spot) => new(spot.X, 0f, spot.Y);

    // Placement rotation facing from `from` toward `to`: 0 is south, π/2 east.
    private static float Facing(Vector2 from, Vector2 to)
    {
        var d = to - from;
        return d.LengthSquared() < 0.0001f ? MathF.PI : MathF.Atan2(d.X, d.Y);
    }

    public MechanicReview? Review(Pull pull) => lastState is { } ran ? new UcobP2Review(pull, ran, plan) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastState is { } s ? new UcobAiReplayStateMessage((int)s.Start, s.KeepsGoing, RollsWire.Write(UcobP2Rolls.All, s.Rolls), s.Tanks.ToWire()) : null;

    public void Hear(MpMessage message)
    {
        if (message is UcobAiReplayStateMessage msg && Heard(msg, null) is { } heard) SettleTankHits(heard);
    }

    private const float DiveLandsWithin = 2.5f;

    private void SettleTankHits(UcobP2State its)
    {
        // Her last Dalamud Dive comes first or second in its quote.
        var dives = its.Moves.Where(m => m.Move == NaelMove.DalamudDive).Select(m => m.At - P2Timeline.OriginOf(P2Start.Heavensfall)).ToList();
        var known = KnownHits.Where(h => h.ActionId != ActionId.DalamudDive || h.Share >= 1f || dives.Any(at => h.At - at is > 0f and < DiveLandsWithin)).ToList();
        RolledTankHits = UcobTankHits.Of(known, [ActionId.DalamudDive, ActionId.BahamutsClaw, ActionId.Ravensbeak], at => its.HolderAt(at + P2Timeline.OriginOf(P2Start.Heavensfall)));
    }

    private static UcobP2State? Heard(UcobAiReplayStateMessage msg, PartyRole? thirdHealer)
        => Enum.IsDefined((P2Start)msg.Start) && RollsWire.Read(UcobP2Rolls.All, msg.Rolls) is { } rolls && UcobTanks.FromWire(P2Timeline.Tanks, msg.Tanks) is { } tanks
            ? new UcobP2State((P2Start)msg.Start, msg.KeepsGoing, new Rolls<UcobP2Rolls>(rolls), thirdHealer, tanks) : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not UcobAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (Heard(msg, replayWorld.Party.ThirdHealer) is not { } shadow) return null;
        ((IScenarioAi<UcobP2State>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }

    // Each Hypernova puddle a peer is shown, for as long as the host steers around it.
    public void RebuildPeerObstacles(ObstacleField obstacles, IReadOnlyDictionary<int, SimEnemy> peerEnemies, IReadOnlyDictionary<int, SimEventObject> peerEventObjects, SimCharacter? localPlayer)
    {
        foreach (var puddle in peerEventObjects.Values.Where(o => o.EObjRowId == EObjId.HypernovaPuddle && o.Age < P2Timeline.HypernovaPuddleLasts))
            obstacles.Add(new CircleObstacle(new Vector2(puddle.Position.X, puddle.Position.Z), PuddleReach + PuddleSteerMargin));
    }
}

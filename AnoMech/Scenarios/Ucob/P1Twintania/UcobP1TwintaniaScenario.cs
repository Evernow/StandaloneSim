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

namespace AnoMech.Scenarios.Ucob.P1Twintania;

// Twintania, from the pull to her leaving at the slowest push. Her three loops give way at 74% and
// 44%, which come at a rolled pace (P1Pace); she drops a neurolink at each, and her HP runs down on
// that schedule.
public sealed class UcobP1TwintaniaScenario : IScenario<UcobP1Rolls>, IMultiplayerReplayable
{
    public string Name => "Twintania";

    public IPhase Phase => UcobZone.P1;
    public FightMoment? Moment => new FightMoment(UcobZone.Opening, 0, -P1Timeline.OpeningLead, -P1Timeline.OpeningLead, new(ActionId.Twister, P1Timeline.OpeningLead + P1Timeline.FirstTwister));
    public bool SupportsMultiplayer => true;
    public object SettingsOverrides => tankPicks;
    public IReadOnlyList<string> SettingsSummary => TankWindow.Summary();
    public void DrawMultiplayerSettings() => TankWindow.Draw();

    public IReadOnlyList<IScenarioAi> AiStrats => [.. P1Plan.All.Select(plan => new UcobP1Ai(plan))];

    public float BgmSecondsAtStart => P1Timeline.MusicBeforePull - P1Timeline.OpeningLead;
    public IReadOnlyList<KnownHit> KnownHits { get; private set; } = P1Hits.Typically;
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];

    private const float AutoAttackInterval = 3f;
    private const float NeurolinkReach = 2f;
    // The pools hurt from 3.1s after the drop, so a baiter can drop two on one spot.
    private const float PoolReach = 6f;
    private const float PoolBurnsAfterShowing = 3.1f - PoolShowsAfterDrop;
    private const float PoolStands = 11.8f;
    private const float PoolShowsAfterDrop = 1.25f;
    private const float SpentPoolFadeOut = 1f;
    private const float PoolSteerMargin = 0.5f;
    private const float TwisterReach = 1f;
    // Measured from the ActionEffect, which comes the cast's last 0.3s after the snapshot.
    private const float TwistersShowAfterSnapshot = P1Timeline.TwistersShowAfterResolve + CastSpec.ActionEffectOffset;
    private const float TwisterAvoidRadius = 2f;
    private const float TwisterDespawnAfterFade = 1.43f;
    private const float LeaveTimelineAfterUntargetable = 4.25f;
    private const float GoneAfterUntargetable = 6.23f;
    private const ushort LeaveTimeline = 0x1E3A;
    private const uint FirstEObjArg = 0x50;

    private readonly UcobTankPicks tankPicks = new();
    private UcobTankWindow TankWindow => new(tankPicks, P1Timeline.Tanks, duty: P1Timeline.FireballHealer);
    private SimWorld world = null!;
    private P1Plan plan = P1Plan.Naur;
    private UcobP1State state = null!;
    private UcobP1State? lastState;
    private UcobLimitGauge? limitGauge;
    private SimEnemy? twintania;
    private Twisters twisters = null!;
    private UcobOrbs orbs = null!;
    private P1Step? castingTwister;
    private bool left;
    private float attacksFrom;
    private float lastHp = -1f;
    private uint eObjCount;
    private readonly List<Vector3> links = [];
    private readonly List<Pool> pools = [];

    private sealed class Pool(Vector3 spot)
    {
        public Vector3 Spot { get; } = spot;
        public bool Burning { get; set; }
    }

    public void Run(SimWorld worldParam, Rolls<UcobP1Rolls> rolls, int? selectedAi)
    {
        world = worldParam;
        plan = selectedAi is { } idx && idx < P1Plan.All.Count ? P1Plan.All[idx] : P1Plan.Naur;
        state = new UcobP1State(rolls, world.Party.ThirdHealer, UcobTanks.Of(tankPicks, P1Timeline.Tanks, plan.Tanks, duty: P1Timeline.FireballHealer));
        lastState = state;
        SettleHits(state);
        twintania = null;
        limitGauge = new UcobLimitGauge(world, P1Timeline.LimitGauge, -P1Timeline.OpeningLead);
        castingTwister = null;
        left = false;
        attacksFrom = 0f;
        lastHp = -1f;
        eObjCount = 0;
        links.Clear();
        pools.Clear();
        orbs = new UcobOrbs(world, () => twintania);
        twisters = new Twisters(world, EObjId.Twister, DirectorEventId, TwistersShowAfterSnapshot, TwisterReach, TwisterAvoidRadius);

        if (selectedAi is { } i && i < AiStrats.Count)
            ((IScenarioAi<UcobP1State>)AiStrats[i]).Run(state, world);

        world.Events.Add(0f, SetTheStage);
        world.Events.Add(state.At(0f), Engage);
        foreach (var step in state.Steps)
            world.Events.Add(state.At(step.At), () => Do(step));
        var untargetable = P1Timeline.PushAt + P1Timeline.UntargetableAfterPush;
        world.Events.Add(state.At(untargetable), Leave);
        world.Events.Add(state.At(untargetable + LeaveTimelineAfterUntargetable), () => twintania?.PlayActionTimeline(LeaveTimeline));
        world.Events.Add(state.At(untargetable + GoneAfterUntargetable), () => twintania?.FadeOut());
    }

    private void SetTheStage()
    {
        var (spot, facing) = ParkedAt(0f);
        twintania = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Twintania,
            NameId: BNpcNameId.Twintania,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Visibility: SpawnVisibility.Visible,
            Placement: new Placement(Ground(spot), MathF.PI - facing),
            LayoutId: BNpcLayoutId.Twintania));
        UpdateHp(0f);
    }

    // Where the strat parks her at fight time `t`.
    public (Vector2 Spot, float Facing) ParkedAt(float t) => Parked(plan, state, t);

    public static (Vector2 Spot, float Facing) Parked(P1Plan plan, UcobP1State state, float t)
    {
        var band = P1Timeline.BandAt(state.Pace, t);
        return (plan.Spots[band], plan.Facings[band]);
    }

    private void Engage()
    {
        if (twintania is not { } boss) return;
        boss.SetProvokable(true);
        boss.ShowsWhoHasIt = true;
        boss.Provoked += _ => boss.Chase();
        boss.SetTarget(world.Party.Get(state.HolderAt(0f)), follow: false);
        boss.Chase();
        AutoAttack();
    }

    private void AutoAttack()
    {
        if (left || twintania is not { Dead: false } boss) return;
        if (world.Events.Elapsed < attacksFrom)
        {
            NextAttackIn(attacksFrom - world.Events.Elapsed);
            return;
        }
        if (!boss.IsCasting && boss.Target is { } target && target.IsAlive())
            boss.Cast(Actions.TwintaniaAutoAttack, target);
        NextAttackIn(AutoAttackInterval);
    }

    private void NextAttackIn(float seconds)
    {
        world.Events.Add(seconds, AutoAttack);
    }

    private void Do(P1Step step)
    {
        if (twintania is not { } boss || left) return;
        switch (step.Kind)
        {
            case P1Kind.Plummet:
                boss.Cast(Actions.Plummet, boss.Target ?? Holder());
                break;
            case P1Kind.DeathSentence:
                attacksFrom = world.Events.Elapsed + P1Timeline.DeathSentenceLandsAfterCast + P1Timeline.AttacksAfterDeathSentence;
                boss.Cast(Actions.DeathSentence, boss.Target ?? Holder());
                break;
            case P1Kind.Twister:
                castingTwister = step;
                boss.Cast(Actions.Twister);
                break;
            case P1Kind.Fireball:
                Fireball(step);
                break;
            case P1Kind.LiquidHell:
                LiquidHell();
                break;
            case P1Kind.Generate:
                Generate(step);
                break;
            case P1Kind.Neurolink:
                boss.PlayActionTimeline(UcobConstants.ActionTimelineId.Neurolink);
                world.Events.Add(P1Timeline.LinkAfterTimeline, () => SpawnLink(boss.Position));
                if (step.Band == 0) world.Events.Add(P1Timeline.LinkAfterTimeline + P1Timeline.HerStatusAfterLink, () => boss.AddStatus(StatusId.TwintaniasNeurolink));
                break;
        }
    }

    private SimCharacter? Holder() => world.Party.Get(state.HolderAt(0f));

    private void Fireball(P1Step step)
    {
        var rolled = state.FireballTarget(step);
        var order = UcobP1Rolls.NonTanks.SkipWhile(r => r != rolled).Concat(UcobP1Rolls.NonTanks.TakeWhile(r => r != rolled));
        if (order.Select(r => world.Party.Get(r)).FirstOrDefault(m => m.IsAlive()) is not { } target) return;
        target.AttachLockonVfx(LockonId.Fireball);
        world.Events.Add(P1Timeline.FireballLandsAfterMark(step.Band), () =>
        {
            if (!left) twintania?.Cast(Actions.Fireball, target);
        });
    }

    // Five drops on whoever stands farthest as the chain starts, each at their feet.
    private void LiquidHell()
    {
        if (twintania is not { } boss) return;
        var bait = Alive().OrderByDescending(m => Vector3.Distance(m.Position, boss.Position)).FirstOrDefault();
        if (bait is null) return;
        for (var i = 0; i < P1Timeline.LiquidHellDrops; i++)
            world.Events.Add(i * P1Timeline.LiquidHellInterval, () =>
            {
                if (!left && bait.IsAlive()) boss.Cast(Actions.LiquidHell, bait);
            });
    }

    private void Generate(P1Step step)
    {
        foreach (var role in state.GenerateTargets(step))
        {
            if (world.Party.Get(role) is not { } target || !target.IsAlive()) continue;
            target.AttachLockonVfx(LockonId.Generate);
            world.Events.Add(P1Timeline.GenerateCastAfterMark + UcobOrbs.ShowsAfterCast, () =>
            {
                if (!left && twintania is { } boss) orbs.Spawn(boss.Placement(), target);
            });
        }
        world.Events.Add(P1Timeline.GenerateCastAfterMark, () => twintania?.Cast(Actions.Generate));
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        switch (resolved.Action.ActionId)
        {
            case ActionId.Twister when castingTwister is { } step:
                castingTwister = null;
                var spots = state.TwisterTargets(step).Select(r => world.Party.Get(r)).Where(m => m.IsAlive()).Select(m => m!.Position).ToList();
                twisters.LeaveAt(spots);
                world.Events.Add(TwistersShowAfterSnapshot + P1Timeline.TwistersStand, twisters.Fade);
                world.Events.Add(TwistersShowAfterSnapshot + P1Timeline.TwistersStand + TwisterDespawnAfterFade, twisters.Despawn);
                break;
            case ActionId.LiquidHell:
                var spot = resolved.Origin.Position;
                world.Events.Add(PoolShowsAfterDrop, () => SpawnPool(spot));
                break;
        }
    }

    private void SpawnLink(Vector3 spot)
    {
        links.Add(spot);
        world.SpawnEventObject(new EventObjectSpawnConfig
        {
            EObjId = EObjId.Neurolink,
            Placement = new Placement(spot, 0f),
            EventId = DirectorEventId,
            TargetableStatus = 5,
            Arg2 = (FirstEObjArg + eObjCount++) << 16 | 3,
        });
    }

    private void SpawnPool(Vector3 spot)
    {
        if (world.SpawnEventObject(new EventObjectSpawnConfig
            {
                EObjId = EObjId.LiquidHell,
                Placement = new Placement(spot, 0f),
                EventId = DirectorEventId,
                TargetableStatus = 5,
                Arg2 = (FirstEObjArg + eObjCount++) << 16 | 3,
            }) is not { } eObj) return;
        var pool = new Pool(spot);
        pools.Add(pool);
        var obstacle = world.Obstacles.Add(new CircleObstacle(new Vector2(spot.X, spot.Z), PoolReach + PoolSteerMargin));
        world.Events.Add(PoolBurnsAfterShowing, () => pool.Burning = true);
        world.Events.Add(PoolStands, () =>
        {
            pool.Burning = false;
            world.Obstacles.Remove(obstacle);
            pools.Remove(pool);
            eObj.DirectorEObjMod(7);
            world.Events.Add(SpentPoolFadeOut, eObj.Despawn);
        });
    }

    // She stops fighting and drops the last neurolink; the Neurolink step plays it.
    // An unfinished Generate goes with her.
    private void Leave()
    {
        left = true;
        orbs.FadeUnhatched();
        if (twintania is not { } boss) return;
        boss.SetTargetable(false);
        boss.RemoveStatus(StatusId.TwintaniasNeurolink);
        boss.SetTarget(null);
        boss.Follow(null, 0f, 0f);
        boss.SetProvokable(false);
    }

    public void Tick(float delta, float elapsed)
    {
        UpdateHp(elapsed);
        limitGauge?.Tick(elapsed - P1Timeline.OpeningLead);
        twisters.SetOffSteppedInto((stepper, spot) => twintania?.CastFromHelper(Actions.TwisterBurst, stepper, at: new Placement(spot, 0f)));
        orbs.Tick();
        GrantNeurolinks();
        BurnWhoeverStandsInAPool();
    }

    private void UpdateHp(float elapsed)
    {
        if (twintania is not { } boss || state is null) return;
        // The push leaves her a sliver: she flies off rather than dying.
        var hp = Math.Max(P1Timeline.HpAt(state.Pace, elapsed - P1Timeline.OpeningLead), MinimumHp);
        if (Math.Abs(hp - lastHp) < HpStep) return;
        lastHp = hp;
        boss.SetHpFraction(hp);
    }

    private const float MinimumHp = 0.0001f;
    private const float HpStep = 0.001f;

    // Retail grants Neurolink for as long as one stands in a link, and takes it away as they step out.
    private void GrantNeurolinks()
    {
        foreach (var member in Alive())
        {
            var inside = links.Any(link => Flat(member.Position - link) <= NeurolinkReach);
            var holds = member.HasStatus(StatusId.Neurolink);
            if (inside && !holds) member.AddStatus(StatusId.Neurolink);
            else if (!inside && holds) member.RemoveStatus(StatusId.Neurolink);
        }
    }

    private void BurnWhoeverStandsInAPool()
    {
        foreach (var member in Alive().Where(m => pools.Any(p => p.Burning && Flat(m.Position - p.Spot) <= PoolReach)).ToList())
            member.Die(ActionId.LiquidHell, "stood in a Liquid Hell pool");
    }

    private IEnumerable<SimCharacter> Alive() => world.Party.ActiveMembers().Where(m => m.IsAlive());

    private static float Flat(Vector3 v) => new Vector2(v.X, v.Z).Length();

    private static Vector3 Ground(Vector2 spot) => new(spot.X, 0f, spot.Y);

    public MechanicReview? Review(Pull pull) => lastState is { } ran ? new UcobP1Review(pull, ran, plan) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastState is { } s ? new UcobAiReplayStateMessage(0, true, RollsWire.Write(UcobP1Rolls.All, s.Rolls), s.Tanks.ToWire()) : null;

    public void Hear(MpMessage message)
    {
        if (message is UcobAiReplayStateMessage msg && Heard(msg, null) is { } heard) SettleHits(heard);
    }

    private void SettleHits(UcobP1State its)
    {
        KnownHits = P1Hits.Of(its.Pace);
        RolledTankHits = UcobTankHits.Of(KnownHits, [ActionId.Plummet, ActionId.DeathSentence], at => its.HolderAt(at - P1Timeline.OpeningLead));
    }

    private static UcobP1State? Heard(UcobAiReplayStateMessage msg, PartyRole? thirdHealer)
        => RollsWire.Read(UcobP1Rolls.All, msg.Rolls) is { } rolls && UcobTanks.FromWire(P1Timeline.Tanks, msg.Tanks, P1Timeline.FireballHealer) is { } tanks ? new UcobP1State(new Rolls<UcobP1Rolls>(rolls), thirdHealer, tanks) : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not UcobAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (Heard(msg, replayWorld.Party.ThirdHealer) is not { } shadow) return null;
        ((IScenarioAi<UcobP1State>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }

    // Each twister and pool a peer is shown, for as long as the host steers around it.
    public void RebuildPeerObstacles(ObstacleField obstacles, IReadOnlyDictionary<int, SimEnemy> peerEnemies, IReadOnlyDictionary<int, SimEventObject> peerEventObjects, SimCharacter? localPlayer)
    {
        foreach (var twister in peerEventObjects.Values.Where(o => o.EObjRowId == EObjId.Twister && o.Age < P1Timeline.TwistersStand))
            obstacles.Add(new CircleObstacle(new Vector2(twister.Position.X, twister.Position.Z), TwisterAvoidRadius));
        foreach (var pool in peerEventObjects.Values.Where(o => o.EObjRowId == EObjId.LiquidHell && o.Age < PoolStands))
            obstacles.Add(new CircleObstacle(new Vector2(pool.Position.X, pool.Position.Z), PoolReach + PoolSteerMargin));
    }
}

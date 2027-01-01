using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// From the pull to the Fatebreaker's defeat.
public sealed class FruP1FatebreakerScenario : IScenario<FruP1FatebreakerRolls>, IMultiplayerReplayable
{
    private const float HealthEvery = 0.5f;
    private const float FirstBurnishedGloryUnderWay = 77.6f, BurnishedGloryLetsHimGo = 81.4f, SecondBurnishedGloryHits = 115.73f;
    private const float SecondBurnishedGloryAt = 109.48f, SecondBurnishedGloryLetsHimGo = 116.8f, SecondPowderMarkTrailAt = 117.99f;
    private const float BleedSeconds = 15f;
    // How long the leap to the centre takes him.
    private const float LeapSeconds = 0.9f;
    private const float LeapsFrom = 0.03f;

    public string Name => "Fatebreaker";
    public IPhase Phase => FruZone.P1;
    public FightMoment? Moment => FightMoment.Pull(FruZone.Opening).After(Picked.Start) with { Cue = OpeningCast };
    // The track starts with the pull.
    public float BgmSecondsAtStart => Picked.Start;
    public IReadOnlyList<KnownHit> KnownHits => FruHits.P1Fatebreaker;
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];
    public bool SupportsMultiplayer => true;
    public bool OneLimitBreakAtATime => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new FruP1FatebreakerAi(), new FruP1FatebreakerLpduAi(), new FruP1FatebreakerJpAi()];

    private readonly FruP1FatebreakerSettingsWindow settingsWindow = new();
    private FruP1FatebreakerSettings Settings => settingsWindow.Picked;
    public IStartPoints? StartPoints => Settings;
    public object SettingsOverrides => Settings;
    public IReadOnlyList<string> SettingsSummary => settingsWindow.Summary();
    public void DrawMultiplayerSettings() => settingsWindow.Draw();

    public bool ShowsRoll(Roll roll) => Settings.Plays(FruP1FatebreakerRolls.PartOf(roll));

    private P1PracticeEntry Picked => FruP1FatebreakerSettings.Of(Settings.Practice);

    // Fall of Faith opens on a different cast for each element, so its cue is the Burnished Glory after it.
    private CastCue? OpeningCast => Settings.Practice switch
    {
        P1Practice.FallOfFaith => Cue(ActionId.BurnishedGlory, SecondBurnishedGloryAt),
        P1Practice.LastTowers => Cue(ActionId.PowderMarkTrail, SecondPowderMarkTrailAt),
        _ => null,
    };

    private CastCue Cue(uint action, float at) => new(action, at + FruP1FatebreakerState.FirstCastAfterPull - Picked.Start);

    private SimWorld world = null!;
    private FruP1FatebreakerState state = null!;
    private FruP1FatebreakerMovementAi? strat;
    // Polled by the multiplayer host; null until Run has rolled it.
    public FruP1FatebreakerState? LastState { get; private set; }
    private FruP1FatebreakerAggro aggro = null!;
    private FruP1FatebreakerHealth health = null!;
    private FruP1FatebreakerGauge gauge = null!;
    private float nextHealth;
    private bool burnMarkWentOff;

    private SimEnemy? Boss => state.Objects.Fatebreaker;
    private float PhaseTime => world.Events.Elapsed - state.OnTheRunClock(0f);

    public void Run(SimWorld worldParam, Rolls<FruP1FatebreakerRolls> rolls, int? selectedAi)
    {
        world = worldParam;
        strat = selectedAi is { } idx && idx < AiStrats.Count ? (FruP1FatebreakerMovementAi)AiStrats[idx] : null;
        state = new FruP1FatebreakerState(rolls, Settings.Practice, Settings.KeepsGoing, FruP1TankPlan.Of(Settings, strat));
        LastState = state;
        RolledTankHits = state.Tanks.Trails(KnownHits);
        health = new FruP1FatebreakerHealth(world.Rng.Fork("fru-p1-fatebreaker-health"));
        nextHealth = 0f;
        burnMarkWentOff = false;
        strat?.Run(state, world);

        aggro = new FruP1FatebreakerAggro(world, state.Objects);
        var fromThePull = state.FromThePull;
        world.Events.Add(0f, () => SpawnTheFatebreaker(fromThePull));
        world.Events.Add(0f, () => state.Objects.SpawnImages(world, fromThePull));
        world.Events.Add(0f, aggro.HearProvokes);
        world.Events.Add(fromThePull ? 0.1f : 0f, () => aggro.Engage(strat is null ? null : state.HasHimFirst));
        SetUpTheGauge();

        var script = new FruP1Script(world, state, aggro);
        script.Begin(P1Practice.CyclonicBreak);
        FromThePull(script);

        script.Begin(P1Practice.FallOfFaith);
        if (state.Practice == P1Practice.FallOfFaith) script.At(FirstBurnishedGloryUnderWay, () => Boss?.Cast(Actions.BurnishedGloryUnderWay));
        script.At(BurnishedGloryLetsHimGo, aggro.TurnWithThem);
        SwingAt(script, 81.98f, 85.01f, 108.36f);
        FruP1FallOfFaith.Schedule(script);
        script.At(SecondBurnishedGloryAt, aggro.HoldStill);
        script.At(SecondBurnishedGloryAt, () => Boss?.Cast(Actions.BurnishedGlory));
        script.At(SecondBurnishedGloryLetsHimGo, aggro.TurnWithThem);

        script.Begin(P1Practice.LastTowers);
        if (state.Practice == P1Practice.LastTowers) world.Events.Add(0.1f, ComesInBleeding);
        SwingAt(script, 116.41f, 125.36f, 138.6f, 141.7f);
        script.At(SecondBurnishedGloryLetsHimGo, aggro.TurnWithThem);
        FruP1PowderMarkTrail.Schedule(script, SecondPowderMarkTrailAt, 139.08f);
        FruP1Towers.Schedule(script);
        script.At(138.6f, aggro.TurnWithThem);
        script.At(143.5f, () => state.Objects.Talk(world, 2));
        script.At(143.71f, () => Boss?.Cast(ActionId.BurnishedGloryEnrage));
        script.At(FruP1FatebreakerHealth.DiesAt, HeDies);
    }

    private void FromThePull(FruP1Script script)
    {
        script.At(-7.11f, () => state.Objects.Talk(world, 0));
        SwingAt(script, -7.16f, -4.12f, -1.09f);
        script.At(-6.95f, aggro.TurnWithThem);
        script.At(0f, aggro.HoldStill);
        CyclonicBreakBy(script, () => Boss, state.Rolls.FirstCyclonicBreak.Cast, 0f, 7.09f, state.Rolls.FirstCyclonicBreak);
        script.At(6.52f, () => Boss?.VoiceLine(VoiceLineId.CyclonicBreak));
        FruP1PowderMarkTrail.Schedule(script, 11.97f, 33.06f);
        script.At(19.36f, aggro.TurnWithThem);
        SwingAt(script, 19.36f, 22.4f);
        LeapToTheCentre(script, 21.06f);
        FruP1UtopianSky.Schedule(script);

        var image = () => state.Objects.CyclonicBreakImage;
        script.At(40.2f, () => FruP1FatebreakerObjects.Appear(world, image(), new Placement(Vector3.Zero, 0f)));
        CyclonicBreakBy(script, image, state.Rolls.SecondCyclonicBreak.ImageCast, 41.4f, 49.02f, state.Rolls.SecondCyclonicBreak);
        script.At(51.8f, () => FruP1FatebreakerObjects.Vanish(world, image()));

        FruP1TurnOfTheHeavens.Schedule(script);
        script.At(72.78f, () =>
        {
            Boss?.SetPosition(new Placement(Vector3.Zero, MathF.PI));
            Boss?.SetTargetable(true);
        });
        script.At(72.88f, () => Boss?.PlayActionTimeline(TimelineId.FatebreakerShow));
        SwingAt(script, 73.93f);
        script.At(74.03f, () => Boss?.Cast(Actions.BurnishedGlory));
        script.At(BurnishedGloryLetsHimGo, aggro.TurnWithThem);
    }

    private static void CyclonicBreakBy(FruP1Script script, Func<SimEnemy?> caster, uint cast, float castAt, float conesAt, CyclonicBreakKind kind)
    {
        script.At(castAt, () => caster()?.Cast(cast, animationLock: 3.44f));
        FruP1CyclonicBreak.Schedule(script, kind, caster, conesAt);
    }

    internal static void LeapToTheCentre(FruP1Script script, float at)
    {
        script.At(at, () =>
        {
            if (script.Boss is not { } boss) return;
            script.Aggro.HoldStill();
            // He keeps facing the way he leapt.
            if (boss.Position.Length() > LeapsFrom) boss.Face(Vector3.Zero);
            boss.Cast(ActionId.FatebreakerReposition, Vector3.Zero, animationLock: 2.44f);
        });
        script.At(at + LeapSeconds, () =>
        {
            if (script.Boss is { } boss) boss.SetPosition(new Placement(Vector3.Zero, boss.Rotation));
        });
    }

    private void SwingAt(FruP1Script script, params float[] times)
    {
        foreach (var time in times) script.At(time, aggro.AutoAttack);
    }

    public void Tick(float delta, float elapsed)
    {
        aggro.Tick();
        strat?.Tick(state, world, delta);
        FatedBurnMark();
        if (gauge.Advance(PhaseTime)) ShowGauge();
        if (elapsed < nextHealth || Boss is not { IsActive: true, Dead: false } boss) return;
        boss.SetHpFraction(health.FractionAt(PhaseTime));
        nextHealth = elapsed + HealthEvery;
    }

    public void OnActionResolved(ActionResolved resolved) => FruP1Towers.Resolve(state, world, resolved);

    // Bound of Faith's two carry a mark that takes everyone with them if they die before their stack is done.
    private void FatedBurnMark()
    {
        if (burnMarkWentOff || !state.FromThePull || PhaseTime is < 57f or > 73f) return;
        foreach (var role in state.Rolls.BoundOfFaith)
        {
            if (world.Party.Get(role) is not { } holder || holder.IsAlive()) continue;
            burnMarkWentOff = true;
            Boss?.CastFromHelper(Actions.FatedBurnMark, holder.Position, new Placement(Vector3.Zero, 0f));
            return;
        }
    }

    private void SpawnTheFatebreaker(bool fromThePull)
    {
        state.Objects.Fatebreaker = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Fatebreaker,
            NameId: BNpcNameId.Fatebreaker,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Placement: fromThePull ? new Placement(new Vector3(0f, 0f, -10f), 0f) : new Placement(Vector3.Zero, MathF.PI),
            LayoutId: LayoutId.Fatebreaker));
        if (Boss is not { } boss) return;
        boss.ShowsWhoHasIt = true;
        boss.TurnSendsSpeed = FruP1FatebreakerAggro.WalkSpeed;
    }

    private void ComesInBleeding()
    {
        var left = BleedSeconds - (PhaseTime - SecondBurnishedGloryHits);
        foreach (var member in world.Party.ActiveMembers().Where(m => m.IsAlive()))
            member.AddStatus(StatusId.BurnishedGloryBleeding, left);
    }

    private void HeDies()
    {
        Boss?.CancelCast(CastCancelReason.Interrupted);
        Boss?.SetHpFraction(0f);
        Boss?.Defeat();
    }

    private void SetUpTheGauge()
    {
        gauge = new FruP1FatebreakerGauge(PhaseTime);
        world.Events.Add(0f, ShowGauge);
        world.OnLimitBreakLanded(landing =>
        {
            if (gauge.Bars >= landing.Level) gauge.Spend(landing.Level);
            ShowGauge();
        });
    }

    private void ShowGauge() => world.Party.LimitBreak.Set(gauge.Bars);

    public MechanicReview? Review(Pull pull) => strat is { } ran ? FruP1FatebreakerReview.Of(pull, state, ran, aggro.Targets) : null;

    // -- Multiplayer --

    private sealed record Replay(FruP1FatebreakerState State, FruP1FatebreakerMovementAi Strat, SimWorld World);

    public MpMessage? BuildReplayStateMessage() => LastState?.ToMessage();

    public void Hear(MpMessage message)
    {
        if (message is FruP1FatebreakerAiReplayStateMessage msg && FruP1FatebreakerState.FromMessage(msg) is { } heard) RolledTankHits = heard.Tanks.Trails(KnownHits);
    }

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not FruP1FatebreakerAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count || FruP1FatebreakerState.FromMessage(msg) is not { } shadow) return null;
        var replayStrat = (FruP1FatebreakerMovementAi)AiStrats[aiIndex];
        replayStrat.Run(shadow, replayWorld);
        return new Replay(shadow, replayStrat, replayWorld);
    }

    public void TickReplay(object shadowState, float deltaSeconds)
    {
        if (shadowState is Replay replay) replay.Strat.Tick(replay.State, replay.World, deltaSeconds);
    }

    public void RefreshLiveHandles(object shadowState, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowState is Replay replay) replay.State.Objects.Fatebreaker ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Fatebreaker);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using static AnoMech.Scenarios.Fru.FruConstants;
using Actions = AnoMech.Scenarios.Fru.FruActions;

namespace AnoMech.Scenarios.Fru.P5Pandora;

public sealed class FruP5PandoraScenario : IMultiplayerReplayable
{
    private const float SwingLandsAfter = 0.71f;
    private const float HealthEvery = 0.5f;
    private const float PandoraIsThere = -3.76f;

    public string Name => "Pandora";
    public IPhase Phase => FruZone.P5;
    public FightMoment? Moment => new FightMoment(FruZone.Opening, 3, 76.9f, 866).After(Picked.Start) with { Cue = OpeningCast };
    public float BgmSecondsAtStart => 11.52f + Picked.Start;
    // Nobody to share Akh Morn, the towers or the line stacks with, so only the exalines play solo.
    public bool SupportsSolo => FruP5PandoraState.FulgentBladeParts.Contains(Picked.Practice) && settingsWindow.Overrides.Then != AfterStart.KeepGoing;
    public IReadOnlyList<KnownHit> KnownHits => FruHits.P5Pandora;
    public bool SupportsMultiplayer => true;
    public bool OneLimitBreakAtATime => true;

    public IReadOnlyList<IScenarioAi> AiStrats =>
        [new FruP5PandoraAi(() => new FruP5ParadiseRegainedAi()), new FruP5PandoraAi(() => new FruP5ParadiseRegainedJpAi()), new FruP5PandoraAi(() => new FruP5ParadiseRegainedAi(lpdu: true))];

    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IStartPoints? StartPoints => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsSummary => settingsWindow.Summary();
    private readonly FruP5PandoraSettingsWindow settingsWindow = new();

    private P5PracticeEntry Picked => FruP5PandoraPractice.Of(settingsWindow.Overrides.Practice);

    private CastCue OpeningCast => Picked.Practice switch
    {
        P5Practice.ParadiseRegainedOne or P5Practice.ParadiseRegainedTwo => new(ActionId.ParadiseRegained, 1.3f),
        P5Practice.PolarizingStrikesOne => new(ActionId.PolarizingStrikes, 1.55f),
        P5Practice.PolarizingStrikesTwo => new(ActionId.PolarizingStrikes, 1.54f),
        P5Practice.PandorasBox => new(ActionId.PandorasBox, 1.51f),
        P5Practice.ParadiseLost => new(ActionId.ParadiseLost, 1.5f),
        P5Practice.FulgentBladeTwo or P5Practice.FulgentBladeThree => new(ActionId.FulgentBlade, 1.5f),
        _ => new(ActionId.FulgentBlade, 1.5f - FruP5PandoraPractice.PartyIsFree),
    };

    private SimWorld world = null!;
    private FruP5PandoraState state = null!;
    private FruP5PandoraAi? strat;
    // Polled by the multiplayer host; null until Run has rolled it.
    public FruP5PandoraState? LastState { get; private set; }
    private IReadOnlyList<FruP5ParadiseRegained> paradisesRegained = [];
    private P5Practice section;
    private FruP5PandoraAggro aggro = null!;
    private FruP5PandoraGauge? gauge;
    private FruP5PandoraHealth health = null!;
    private float nextHealth;
    private readonly List<FruLimitBreak> limitBreaks = [];
    private readonly List<FruLimitBreakBar> limitBreakBars = [];

    private SimEnemy? Pandora => state.Objects.Pandora;

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        state = new FruP5PandoraState(world.Rng, settingsWindow.Overrides);
        LastState = state;
        health = new FruP5PandoraHealth(world.Rng.Fork("fru-p5-pandora-health"));
        nextHealth = 0f;
        limitBreaks.Clear();
        limitBreakBars.Clear();
        strat = selectedAi is { } idx && idx < AiStrats.Count ? (FruP5PandoraAi)AiStrats[idx] : null;
        strat?.Run(state, world);

        aggro = new FruP5PandoraAggro(world, state.Objects);
        world.Events.Add(0f, SpawnPandora);
        world.Events.Add(0f, aggro.HearProvokes);
        world.Events.Add(1f, () => aggro.Engage());
        // Every later start opens with a cast, which she makes facing north.
        world.Events.Add(1.6f, aggro.TurnWithThem);

        var fulgentBlades = state.FulgentBlades.Select(round => new FruP5FulgentBlade(world, round, state.Objects, aggro)).ToList();
        paradisesRegained = state.ParadisesRegained.Select(round => new FruP5ParadiseRegained(world, round, state.Objects, aggro)).ToList();
        var solo = selectedAi is null;
        SetUpTheGauge();

        Section(P5Practice.FulgentBladeOne);
        At(PandoraIsThere, () => Pandora?.SetTargetable(true));
        At(PandoraIsThere, () => aggro.Engage());
        At(PandoraIsThere, aggro.TurnWithThem);
        At(-2.78f, () => state.Objects.Talk(world, 0x24));
        SwingAt(-0.64f);
        if (Covered) fulgentBlades[0].Schedule(solo);

        Section(P5Practice.ParadiseRegainedOne);
        if (Covered) paradisesRegained[0].ScheduleTheTowers();
        if (state.Practice != P5Practice.ParadiseRegainedOne || state.KeepsGoing)
        {
            SwingAt(37.54f);
            SwingAt(62.42f);
            SwingAt(65.57f);
        }

        Section(P5Practice.PolarizingStrikesOne);
        if (Covered) paradisesRegained[0].ScheduleTheStrikes();

        Section(P5Practice.PandorasBox);
        At(90.45f, aggro.TurnWithThem);
        SwingAt(90.21f);
        At(91.81f, () => state.Objects.Talk(world, 0x2A, RyneBattleTalk));
        SwingAt(93.36f);
        At(96.51f, () => Pandora?.Cast(Actions.PandorasBox));
        At(96.61f, aggro.HoldStill);
        At(97.39f, () => state.Objects.Talk(world, 0x22));
        At(104.42f, () => state.Objects.Talk(world, 0x26));
        At(110.49f, () => world.Map.AddEffect(MapEffect.PandoraArenaBox, MapEffect.PandoraArena));

        At(114.64f, aggro.TurnWithThem);

        Section(P5Practice.FulgentBladeTwo);
        if (Covered) fulgentBlades[1].Schedule(solo);
        if (state.Plays(P5Practice.PandorasBox)) At(115.57f, () => world.Map.AddEffect(MapEffect.PandoraArenaAfterBox, MapEffect.PandoraArena));
        At(129.95f, () => state.Objects.Talk(world, 0x2B, RyneBattleTalk));
        At(134.95f, () => state.Objects.Talk(world, 0x2C, GaiaBattleTalk));
        At(142.02f, () => state.Objects.Talk(world, 0x25));

        Section(P5Practice.ParadiseRegainedTwo);
        SwingAt(150.73f);
        SwingAt(153.88f);
        if (Covered) paradisesRegained[1].ScheduleTheTowers();

        Section(P5Practice.PolarizingStrikesTwo);
        if (Covered) paradisesRegained[1].ScheduleTheStrikes();

        Section(P5Practice.FulgentBladeThree);
        At(202.5f, aggro.TurnWithThem);
        SwingAt(202.25f);
        if (Covered) fulgentBlades[2].Schedule(solo);
        At(230f, () => state.Objects.Talk(world, 0x2D, GaiaBattleTalk));
        At(235.04f, () => state.Objects.Talk(world, 0x2E, RyneBattleTalk));

        Section(P5Practice.ParadiseLost);
        At(240.04f, () => state.Objects.Talk(world, 0x2F));
        SwingAt(241.44f);
        SwingAt(244.58f);
        At(246.52f, () => state.Objects.Talk(world, 0x30));
        At(246.77f, () => Pandora?.Cast(ActionId.ParadiseLost, animationLock: 13.8f));
        At(246.77f, () => Pandora?.CastFromHelper(ActionId.ParadiseLostEnrage));
        At(252f, () => state.Objects.Talk(world, 0x31, GaiaBattleTalk));
        At(257.15f, () => state.Objects.Talk(world, 0x32, RyneBattleTalk));
        At(FruP5PandoraHealth.DiesAt, PandoraDies);
    }

    public void Tick(float delta, float elapsed)
    {
        aggro.Tick();
        strat?.Tick(state, world, delta);
        foreach (var paradise in paradisesRegained) paradise.Tick();
        if (gauge?.Advance(PhaseTime) == true) ShowGauge();
        NoteTheLimitBreakBar();
        if (elapsed < nextHealth || Pandora is not { IsActive: true, Dead: false } pandora) return;
        pandora.SetHpFraction(health.FractionAt(PhaseTime));
        nextHealth = elapsed + HealthEvery;
    }

    public void OnActionResolved(ActionResolved resolved)
        => Towers.ResolveTower(world, resolved, ActionId.ParadiseTowerExplosion, Actions.ParadiseTowerFailure, minSoakers: 2);

    private float PhaseTime => world.Events.Elapsed - state.OnTheRunClock(0f);

    private void Section(P5Practice part) => section = part;

    private bool Covered => state.Plays(section);

    // At a moment of the phase, unless the run doesn't play that part or starts later.
    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (Covered && state.OnTheRunClock(time) is >= 0f and var at) world.Events.Add(at, action, file, line);
    }

    private void SwingAt(float time)
    {
        if (state.OnTheRunClock(time) < 0f) return;
        At(time, state.Objects.Swing);
        At(time + SwingLandsAfter, aggro.AutoAttack);
    }

    private void SpawnPandora()
    {
        state.Objects.Pandora = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Pandora,
            NameId: BNpcNameId.Pandora,
            Level: Level,
            Targetable: !state.OpensThePhase,
            EnemyList: EnemyListMode.Always,
            Placement: new Placement(Vector3.Zero, state.OpensThePhase ? 0f : MathF.PI),
            LayoutId: LayoutId.PandoraP5));
        if (Pandora is { } pandora) pandora.ShowsWhoHasIt = true;
    }

    // Before the cast that would kill everyone goes off.
    private void PandoraDies()
    {
        foreach (var enrage in world.Children.OfType<SimEnemy>().Where(e => e.IsCasting && e.CastActionId == ActionId.ParadiseLostEnrage).ToList())
            enrage.CancelCast(CastCancelReason.Interrupted);
        Pandora?.SetHpFraction(0f);
        Pandora?.Defeat();
        world.Map.AddEffect(MapEffect.PandoraArenaEnd, MapEffect.PandoraArena);
    }

    // -- The limit break gauge, for a run that comes to a mechanic it's for --

    private void SetUpTheGauge()
    {
        gauge = null;
        if (!state.Plays(P5Practice.PandorasBox) && !state.Plays(P5Practice.ParadiseLost)) return;
        gauge = new FruP5PandoraGauge(FruP5PandoraPractice.Of(state.Practice).PhaseTime);
        world.Events.Add(0f, ShowGauge);
        world.OnLimitBreakLanded(landing =>
        {
            var counts = gauge.Bars >= landing.Level;
            limitBreaks.Add(new FruLimitBreak(PhaseTime, landing.Role, landing.Level, counts));
            if (counts) gauge.Spend(landing.Level);
            else DiagnosticLog.Info($"[FruP5Pandora] {landing.Role}'s LB{landing.Level} landed on a short gauge ({gauge.Units:F0}) and spends nothing.");
            ShowGauge();
        });
    }

    private void ShowGauge() => world.Party.LimitBreak.Set(gauge!.Bars);

    // For the review: a cast keeps the tank from pressing even if it never lands.
    private void NoteTheLimitBreakBar()
    {
        foreach (var (role, member) in world.Party.FilledSlots())
        {
            if (member.Proxy is not { IsCasting: true } caster || !LimitBreakHandler.IsLimitBreak(caster.CastActionId)) continue;
            var up = limitBreakBars.FindIndex(b => b.Role == role && PhaseTime - b.Until < 0.5f);
            if (up >= 0) limitBreakBars[up] = limitBreakBars[up] with { Until = PhaseTime };
            else limitBreakBars.Add(new FruLimitBreakBar(role, PhaseTime, PhaseTime));
        }
    }

    public MechanicReview? Review(Pull pull) => strat is { } ran ? FruP5PandoraReview.Of(pull, state, ran, aggro.Targets, limitBreaks, limitBreakBars) : null;

    // -- Multiplayer --

    private sealed record Replay(FruP5PandoraState State, FruP5PandoraAi Strat, SimWorld World);

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new FruP5PandoraAiReplayStateMessage(s.Practice, s.KeepsGoing,
                s.FulgentBlades.Select(b => new FruP5FulgentBladeRound(b.PositionIndex, b.RotationIndex, b.Mirrored, b.BotPacing)).ToArray(),
                s.ParadisesRegained.Select(p => new FruP5ParadiseRegainedRound(p.Rotation, p.DarkFirst, p.BotPacing)).ToArray(),
                s.TankLimitBreaker, s.MeleeLimitBreaker, s.BotPacing)
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not FruP5PandoraAiReplayStateMessage { FulgentBlades: { } blades, ParadisesRegained: { } paradises } msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        var shadowState = FruP5PandoraState.FromNetworkReplay(msg.Practice, msg.KeepsGoing,
            blades.Select(b => b is null ? null : FruP5FulgentBladeState.FromNetworkReplay(b.PositionIndex, b.RotationIndex, b.Mirrored, b.BotPacing)).ToList(),
            paradises.Select(p => p is null ? null : FruP5ParadiseRegainedState.FromNetworkReplay(p.Rotation, p.DarkFirst, p.BotPacing)).ToList(),
            msg.TankLimitBreaker, msg.MeleeLimitBreaker, msg.BotPacing);
        if (shadowState == null) return null;
        var replayStrat = (FruP5PandoraAi)AiStrats[aiIndex];
        replayStrat.Run(shadowState, replayWorld);
        return new Replay(shadowState, replayStrat, replayWorld);
    }

    public void TickReplay(object shadowState, float deltaSeconds)
    {
        if (shadowState is Replay replay) replay.Strat.Tick(replay.State, replay.World, deltaSeconds);
    }

    public void RefreshLiveHandles(object shadowState, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowState is Replay replay) replay.State.Objects.Pandora ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Pandora);
    }
}

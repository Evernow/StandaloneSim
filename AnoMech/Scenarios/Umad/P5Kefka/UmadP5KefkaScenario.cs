using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Orchestra;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Kefka;

public sealed class UmadP5KefkaScenario : IMultiplayerReplayable
{
    private const float FellForcesAfterTheSwing = 0.8f;
    private const float HealthEvery = 0.5f;
    private const float KefkaTurnsToThem = 0.48f;
    private const byte Level = 100;

    // When each set of stacks hits.
    public static readonly float[] OpeningSwings = [13.10f, 16.23f, 19.35f];
    public static readonly float[] SwingsAfterTheFirstOrchestra = [50.00f, 53.12f];
    public static readonly float[] SwingsBeforeTheFire = [94.99f, 98.16f];
    public static readonly float[] SwingsAfterTheSecondOrchestra = [142.07f, 145.19f, 148.31f];

    private static readonly Placement InTheMiddle = new(Vector3.Zero, MathF.PI);
    private static readonly ushort[] Invulnerabilities = [StatusId.HallowedGround, StatusId.Holmgang, StatusId.LivingDead, Mitigation.WalkingDead, Mitigation.UndeadRebirth, StatusId.Superbolide];

    public string Name => "Kefka";
    public IPhase Phase => UmadZone.P5;
    public FightMoment? Moment => new FightMoment(UmadZone.Opening, 4, 26.05f, 883.4f).After(Picked.Start) with { Cue = OpeningCast };
    public IReadOnlyList<KnownHit> KnownHits => UmadHits.P5Kefka;
    public float BgmSecondsAtStart => 15.28f + Picked.Start;
    // Everything else needs somebody to share a hit with.
    public bool SupportsSolo => Picked.Part is UmadP5Part.Flood or UmadP5Part.Exaflares && settingsWindow.Overrides.Then != AfterStart.KeepGoing;
    public bool SupportsMultiplayer => true;
    public bool OneLimitBreakAtATime => true;

    public IReadOnlyList<IScenarioAi> AiStrats =>
    [
        new UmadP5KefkaAi("Kefkabin", "NA", meleesSplit: true, startsNortheast: false),
        new UmadP5KefkaAi("LPDU", "EU", meleesSplit: false, startsNortheast: false),
        new UmadP5KefkaAi("Forsaken from northeast (JP)", "JP", meleesSplit: false, startsNortheast: true),
    ];

    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => settingsWindow.HasPerPlayerRows;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IStartPoints? StartPoints => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsSummary => settingsWindow.Summary();
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly UmadP5KefkaSettingsWindow settingsWindow = new();

    private UmadP5PracticeEntry Picked => UmadP5KefkaPractice.Of(settingsWindow.Overrides.Practice);

    private CastCue OpeningCast => Picked.Part switch
    {
        UmadP5Part.Flood => new(ActionId.FloodCast, 1f),
        UmadP5Part.OrchestraOne or UmadP5Part.OrchestraTwo => new(ActionId.MaddeningOrchestra, UmadP5Orchestra.CastAt),
        UmadP5Part.Celestriad => new(ActionId.Celestriad, 1f),
        UmadP5Part.Exaflares => new(ActionId.ChaosEnd1, 3f),
        UmadP5Part.Forsaken => new(ActionId.ForsakenP5Cast, UmadP5Forsaken.CastAt),
        _ => new(ActionId.UltimaRepeater, 3.12f - UmadP5KefkaPractice.PartyIsFree),
    };

    private SimWorld world = null!;
    private UmadP5KefkaState state = null!;
    private UmadP5KefkaAi? strat;
    // Polled by the multiplayer host; null until Run has rolled it.
    public UmadP5KefkaState? LastState { get; private set; }
    private UmadP5Part section;
    private BossAggro aggro = null!;
    private UmadP5KefkaGauge gauge = null!;
    private UmadP5KefkaHealth health = null!;
    private float nextHealth;
    private bool limitBreakLanded;
    private UmadP5ForsakenFloor floor = null!;
    // On the phase's clock.
    private readonly List<UmadLimitBreak> limitBreaks = [];

    private SimEnemy? Kefka => state.Objects.Kefka;

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        state = new UmadP5KefkaState(world.Rng, world.Party, settingsWindow.Overrides);
        LastState = state;
        health = new UmadP5KefkaHealth(world.Rng.Fork("umad-p5-kefka-health"));
        (nextHealth, limitBreakLanded) = (0f, false);
        limitBreaks.Clear();
        strat = selectedAi is { } idx && idx < AiStrats.Count ? (UmadP5KefkaAi)AiStrats[idx] : null;
        strat?.Run(state, world);
        var solo = selectedAi is null;

        aggro = new BossAggro(world, () => Kefka);
        floor = new UmadP5ForsakenFloor(world);
        floor.Fence();
        world.Events.Add(0f, SpawnKefka);
        world.Events.Add(0f, aggro.HearProvokes);
        if (!state.OpensThePhase) world.Events.Add(1f, () => aggro.Engage(state.TankAtTheStart));
        world.Events.Add(1.6f, aggro.TurnWithThem);
        SetUpTheGauge();

        Section(UmadP5Part.UltimaRepeater);
        At(0f, () => Kefka?.SetTargetable(true));
        At(KefkaTurnsToThem, () => aggro.Engage(state.TankAtTheStart));
        At(3.03f, () => state.Objects.Talk(world, 0x26));
        UltimaRepeaterAt(3.12f, 8.22f, 8.93f, 9.64f, 10.31f);
        FellForcesAt(OpeningSwings);

        Section(UmadP5Part.Flood);
        if (Covered) new UmadP5Flood(world, state.Flood, state.Objects).Schedule(solo);

        Section(UmadP5Part.OrchestraOne);
        if (Covered) new UmadP5Orchestra(world, state.Orchestras[0], state.Objects, aggro).Schedule();
        FellForcesAt(SwingsAfterTheFirstOrchestra);
        TheTankSwapIsOverAfter(SwingsAfterTheFirstOrchestra[1]);

        Section(UmadP5Part.Celestriad);
        if (Covered) new UmadP5Celestriad(world, state.Celestriad, state.Objects).Schedule(goesOn: state.ComesTo(UmadP5Part.Exaflares));

        Section(UmadP5Part.Exaflares);
        if (state.ComesTo(UmadP5Part.Exaflares))
        {
            UltimaRepeaterAt(85.05f, 90.13f, 90.85f, 91.52f, 92.23f);
            FellForcesAt(SwingsBeforeTheFire);
        }
        if (Covered) new UmadP5Exaflares(world, state.Exaflares, state.Objects).Schedule();

        Section(UmadP5Part.OrchestraTwo);
        if (Covered) new UmadP5Orchestra(world, state.Orchestras[1], state.Objects, aggro).Schedule();
        FellForcesAt(SwingsAfterTheSecondOrchestra);
        TheTankSwapIsOverAfter(SwingsAfterTheSecondOrchestra[1]);

        Section(UmadP5Part.Forsaken);
        if (!Covered) return;
        new UmadP5Forsaken(world, state.Forsaken, state.Objects, floor).Schedule();
        new UmadP5ForsakenNull(world, state.Objects, state.OnTheRunClock(UmadP5ForsakenNull.StartsAt)).Schedule(() => limitBreakLanded, KefkaDies);
    }

    public void Tick(float delta, float elapsed)
    {
        aggro.Tick();
        strat?.Tick(state, world, delta);
        if (gauge.Advance(PhaseTime)) ShowGauge();
        if (elapsed < nextHealth || Kefka is not { IsActive: true, Dead: false } kefka) return;
        kefka.SetHpFraction(health.FractionAt(PhaseTime, limitBreakLanded));
        nextHealth = elapsed + HealthEvery;
    }

    public void OnActionResolved(ActionResolved resolved) => UmadP5Celestriad.PunishEmptyTowers(world, resolved);

    private float PhaseTime => world.Events.Elapsed - state.OnTheRunClock(0f);

    private void Section(UmadP5Part part) => section = part;

    private bool Covered => state.Plays(section);

    // At a moment of the phase, unless the run doesn't play that part or starts later.
    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (Covered && state.OnTheRunClock(time) is >= 0f and var at) world.Events.Add(at, action, file, line);
    }

    private void UltimaRepeaterAt(float cast, params float[] hits)
    {
        At(cast, () => Kefka?.Cast(ActionId.UltimaRepeater, animationLock: 4.1f));
        foreach (var hit in hits) At(hit, () => Kefka?.CastFromHelper(UmadActions.UltimaRepeaterHit, at: InTheMiddle));
    }

    // One each on the tank who has him, on a healer and on a DPS.
    private void FellForcesAt(float[] hits)
    {
        foreach (var hit in hits)
        {
            At(hit - FellForcesAfterTheSwing, () => Kefka?.Cast(ActionId.FellForces, animationLock: 1.1f));
            At(hit, FellForces);
        }
    }

    private void TheTankSwapIsOverAfter(float swing) => At(swing + 0.1f, () => state.Objects.HadSurpriseHoly = null);

    private void FellForces()
    {
        if (aggro.Top(1) is [var tank]) Hit(MayTakeItAlone(tank) ? UmadActions.FellForcesTankAlone : UmadActions.FellForcesTanks, tank);
        if (AnyOf(PartyRole.RegenHealer, PartyRole.ShieldHealer) is { } healer) Hit(UmadActions.FellForcesHealers, healer);
        if (AnyOf(PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps) is { } dps) Hit(UmadActions.FellForcesDps, dps);
    }

    // Bots pass every mitigation check and people don't have to unless it's asked of them, so neither may
    // stand there alone unless the tank swap put them there.
    private bool MayTakeItAlone(SimCharacter tank)
        => Invulnerabilities.Any(status => tank.FindStatus(status) is not null)
           || !world.Party.IsBotDriven(tank) && (Mitigation.Required || tank == state.Objects.HadSurpriseHoly);

    private SimCharacter? AnyOf(params PartyRole[] roles)
        => world.Rng.Shuffle(roles).Select(role => world.Party.Get(role)).OfType<SimCharacter>().FirstOrDefault(member => member.IsAlive());

    private void Hit(EnemyAction action, SimCharacter target) => Kefka?.CastFromHelper(action, target, at: InTheMiddle);

    private void SpawnKefka()
    {
        state.Objects.Kefka = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.KefkaP5,
            NameId: BNpcNameId.Kefka,
            Level: Level,
            Targetable: !state.OpensThePhase,
            EnemyList: EnemyListMode.Always,
            Visibility: SpawnVisibility.Visible,
            Placement: InTheMiddle,
            LayoutId: BNpcLayoutId.KefkaP5));
        if (Kefka is { } kefka) kefka.ShowsWhoHasIt = true;
    }

    private void KefkaDies()
    {
        if (Kefka is { IsCasting: true } casting) casting.CancelCast(CastCancelReason.Interrupted);
        Kefka?.SetHpFraction(0f);
        Kefka?.Defeat();
    }

    private void SetUpTheGauge()
    {
        gauge = new UmadP5KefkaGauge(UmadP5KefkaPractice.Of(state.Practice).PhaseTime);
        world.Events.Add(0f, ShowGauge);
        world.OnLimitBreakLanded(landing =>
        {
            limitBreaks.Add(new UmadLimitBreak(PhaseTime, landing.Role, landing.Level, gauge.Bars >= landing.Level));
            if (gauge.Bars >= landing.Level)
            {
                gauge.Spend(landing.Level);
                limitBreakLanded |= landing.Level == 3 && landing.Role.IsDps();
            }
            else DiagnosticLog.Info($"[UmadP5Kefka] {landing.Role}'s LB{landing.Level} landed on a short gauge ({gauge.Units:F0}) and spends nothing.");
            ShowGauge();
        });
    }

    private void ShowGauge() => world.Party.LimitBreak.Set(gauge.Bars);

    public MechanicReview? Review(Pull pull) => strat is { } ran ? UmadP5KefkaReview.Of(pull, state, ran, aggro.Record, floor.Broke, limitBreaks) : null;

    // -- Multiplayer --

    private sealed record Replay(UmadP5KefkaState State, UmadP5KefkaAi Strat, SimWorld World);

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new UmadP5KefkaAiReplayStateMessage(s.Practice, s.KeepsGoing,
                new UmadP5FloodRound(s.Flood.NeSwReversed, s.Flood.NwSeReversed, s.Flood.NeSwFirst, s.Flood.StartQuadrant, s.Flood.RotationClockwise, s.Flood.BotPacing),
                s.Orchestras.Select(o => new UmadP5OrchestraRound(o.HolyOrder.ToArray(), o.BotPacing)).ToArray(),
                new UmadP5CelestriadRound(
                    s.Celestriad.DoubleElement.Select(UmadP5CelestriadState.ElementIndex).ToArray(),
                    s.Celestriad.PlayerDebuffElement.ToDictionary(kv => kv.Key, kv => UmadP5CelestriadState.ElementIndex(kv.Value)),
                    s.Celestriad.SetActiveTowers.Select(set => set.ToArray()).ToArray(),
                    s.Celestriad.AeroVariant.Select(UmadP5CelestriadState.ChoiceIndex).ToArray(),
                    s.Celestriad.TowerElementOrder.Select(UmadP5CelestriadState.ElementIndex).ToArray(),
                    s.Celestriad.BotPacing),
                new UmadP5ExaflaresRound(s.Exaflares.LeftOrder.ToArray(), s.Exaflares.RightOrder.ToArray(), s.Exaflares.BotPacing),
                s.Forsaken.BotPacing, s.LimitBreaker, s.BotPacing)
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not UmadP5KefkaAiReplayStateMessage { Flood: { } flood, Orchestras: { } orchestras, Celestriad: { } towers, Exaflares: { } fire } msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        var shadowState = UmadP5KefkaState.FromNetworkReplay(msg.Practice, msg.KeepsGoing,
            UmadP5FloodState.FromNetworkReplay(flood.NeSwReversed, flood.NwSeReversed, flood.NeSwFirst, flood.StartQuadrant, flood.RotationClockwise, flood.BotPacing),
            orchestras.Select(o => o is null ? null : UmadP5OrchestraState.FromNetworkReplay(o.HolyOrder, o.BotPacing)).ToList(),
            UmadP5CelestriadState.FromNetworkReplay(towers.DoubleElement, towers.PlayerDebuffElement, towers.SetActiveTowers, towers.AeroVariant, towers.TowerElementOrder, towers.BotPacing),
            UmadP5ExaflaresState.FromNetworkReplay(fire.LeftOrder, fire.RightOrder, fire.BotPacing),
            new UmadP5ForsakenState(msg.ForsakenBotPacing), msg.LimitBreaker, msg.BotPacing);
        if (shadowState == null) return null;
        var replayStrat = (UmadP5KefkaAi)AiStrats[aiIndex];
        replayStrat.Run(shadowState, replayWorld);
        return new Replay(shadowState, replayStrat, replayWorld);
    }

    public void TickReplay(object shadowState, float deltaSeconds)
    {
        if (shadowState is Replay replay) replay.Strat.Tick(replay.State, replay.World, deltaSeconds);
    }

    public void RefreshLiveHandles(object shadowState, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowState is Replay replay) replay.State.Objects.Kefka ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.KefkaP5);
    }
}

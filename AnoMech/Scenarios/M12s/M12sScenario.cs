using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.M12s.M12sConstants;

namespace AnoMech.Scenarios.M12s;

public sealed class M12sP1LindwurmScenario() : M12sScenario(M12sPart.FirstPhase)
{
    public override string Name => "Lindwurm";
}

public sealed class M12sP2LindwurmIIScenario() : M12sScenario(M12sPart.SecondPhase)
{
    public override string Name => "Lindwurm II";
}

// One of the two phases. The second is a checkpoint, so nothing plays on into it.
public abstract class M12sScenario(M12sPart wholePhase) : IScenario<M12sRolls>, IMultiplayerReplayable
{
    // Lindwurm II's, after whoever has it once they are that far away.
    private const float WalkSpeed = 9f, Reach = 2f, Leash = 2.5f;
    private const float HealthEvery = 0.5f;
    // The next cast begins right as the last one's animation ends: he doesn't turn in between.
    private static readonly (M12sPart Part, float At)[] CastsStraightOn =
        [(M12sPart.IdyllicDream, 283.61f), (M12sPart.IdyllicDream, 336.41f), (M12sPart.IdyllicDream, 342.56f), (M12sPart.IdyllicTowers, 423.34f)];

    public abstract string Name { get; }
    public IPhase Phase => Settings.Part switch
    {
        M12sPart.IdyllicTowers or M12sPart.ArcadianHell => M12sZone.P2Dreaming,
        M12sPart.CurtainCall => M12sZone.P1WithHoles,
        _ => IsTheSecond ? M12sZone.P2 : M12sZone.P1,
    };
    public float BgmSecondsAtStart => Picked.Start;
    public FightMoment? Moment => FightMoment.Pull(IsTheSecond ? M12sZone.SecondOpening : M12sZone.Opening).After(Picked.Start) with { Cue = OpeningCast };
    public bool SupportsMultiplayer => true;
    public bool OneLimitBreakAtATime => true;

    public IReadOnlyList<IScenarioAi> AiStrats => [new M12sNaStrat(Settings), new M12sEuStrat(Settings), new M12sJpStrat(Settings)];

    private readonly M12sSettingsWindow settingsWindow = new(wholePhase);
    private M12sSettings Settings => settingsWindow.Picked;
    private bool IsTheSecond => M12sSettings.IsInTheSecondPhase(wholePhase);
    public IStartPoints? StartPoints => Settings;
    public IReadOnlyList<KnownHit> KnownHits => M12sKnownHits.Of(IsTheSecond, inTheEuWay);
    public IReadOnlyList<KnownHit> KnownHitsIn(MitRegion region) => M12sKnownHits.Of(IsTheSecond, region == MitRegion.Eu);
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];
    public object SettingsOverrides => Settings;
    public IReadOnlyList<string> SettingsSummary => settingsWindow.Summary();
    public void DrawMultiplayerSettings() => settingsWindow.Draw();

    public bool ShowsRoll(Roll roll) => M12sRolls.PartsOf(roll).Any(Settings.Plays);

    private M12sStart Picked => M12sSettings.Of(Settings.Part);

    private CastCue OpeningCast
    {
        get
        {
            var (action, at) = Settings.Part switch
            {
                M12sPart.Act1 => (ActionId.GrotesquerieAct1, 56.74f),
                M12sPart.Act2 => (ActionId.GrotesquerieAct2, 106.48f),
                M12sPart.Act3 => (ActionId.GrotesquerieAct3, 192.81f),
                M12sPart.CurtainCall => (ActionId.GrotesquerieCurtainCall, 239.65f),
                M12sPart.SecondMortalSlayer => (ActionId.MortalSlayer, 293.46f),
                M12sPart.Slaughtershed => (ActionId.SlaughtershedFists, 326.71f),
                M12sPart.SecondPhase or M12sPart.Replication1 => (ActionId.ArcadiaAflame, 0f),
                M12sPart.Replication2 => (ActionId.Staging, 77.83f),
                M12sPart.MutatingCells => (ActionId.MutatingCells, 170.3f),
                M12sPart.IdyllicDream => (ActionId.IdyllicDream, 254.14f),
                M12sPart.IdyllicTowers => (ActionId.TwistedVision, 380.11f),
                M12sPart.ArcadianHell => (ActionId.IdyllicDream, 456.52f),
                _ => (ActionId.TheFixer, 0f),
            };
            return new(action, M12sState.OnTheRunClock(Settings.Part, at));
        }
    }

    private SimWorld world = null!;
    private M12sState state = null!;
    private M12sStrat? strat;
    private bool inTheEuWay;
    // Polled by the multiplayer host; null until Run has rolled it.
    public M12sState? LastState { get; private set; }
    private BossAggro aggro = null!;
    private M12sScript script = null!;
    private M12sHealth health = null!;
    private M12sGauge gauge = null!;
    private float nextHealth;

    public void Run(SimWorld worldParam, Rolls<M12sRolls> rolls, int? selectedAi)
    {
        world = worldParam;
        strat = selectedAi is { } index && index < AiStrats.Count ? (M12sStrat)AiStrats[index] : null;
        state = new M12sState(rolls, Settings.Part, Settings.KeepsGoing, M12sPlans.Of(Settings, (strat ?? new M12sNaStrat(Settings)).AsUsual, JobOf));
        LastState = state;
        KnowTheTanks(state);
        world.EnforceArenaBoundary(IsTheSecond ? M12sFloors.Stage : M12sFloors.Floor);
        strat?.Run(state, world);

        // Lindwurm stays as he is, whoever has him.
        aggro = new BossAggro(world, () => state.Boss, IsTheSecond ? (WalkSpeed, Reach, Leash) : null);
        if (IsTheSecond) aggro.TurnWithThem();
        world.Events.Add(0f, () => state.Objects.SpawnBosses(world, state));
        world.Events.Add(0f, aggro.HearProvokes);
        if (IsTheSecond) world.Events.Add(0f, aggro.HearShirks);

        health = new M12sHealth(world.Rng.Fork("m12s-health"));
        nextHealth = 0f;
        SetUpTheGauge();

        script = new M12sScript(world, state, aggro, world.Rng.Fork(IsTheSecond ? "m12s-2" : "m12s"));
        M12sSwings.Schedule(script);
        foreach (var (part, schedule) in Parts.Where(p => M12sSettings.IsInTheSecondPhase(p.Part) == IsTheSecond))
        {
            script.Begin(part);
            schedule(script);
        }
        // For Winged Scourge he only turns, however far away his tank is.
        script.At(M12sPart.Replication1, 20.66f, aggro.TurnOnTheSpot);
        foreach (var (part, at) in CastsStraightOn)
        {
            script.At(part, at - 0.1f, aggro.HoldStill);
            script.At(part, at + 0.1f, aggro.TurnOnTheSpot);
        }
        script.At(M12sPart.ArcadianHell, M12sHealth.LindwurmIIDies, ItDies);
    }

    private JobId JobOf(PartyRole role) => world.Party.Get(role) is ISimPartyMember seat ? (JobId)seat.ClassJob : JobId.Warrior;

    // In the order the fight comes to them.
    private static readonly (M12sPart Part, Action<M12sScript> Schedule)[] Parts =
    [
        (M12sPart.MortalSlayer, M12sTheFixer.Schedule),
        (M12sPart.MortalSlayer, script => M12sMortalSlayer.Schedule(script, second: false)),
        (M12sPart.Act1, M12sAct1.Schedule),
        (M12sPart.Act2, M12sAct2.Schedule),
        (M12sPart.Act3, M12sAct3.Schedule),
        (M12sPart.CurtainCall, M12sCurtainCall.Schedule),
        (M12sPart.SecondMortalSlayer, script => M12sMortalSlayer.Schedule(script, second: true)),
        (M12sPart.Slaughtershed, M12sSlaughtershed.Schedule),
        (M12sPart.Slaughtershed, M12sLindwurmsHeart.Schedule),
        (M12sPart.Replication1, M12sArcadiaAflame.Schedule),
        (M12sPart.Replication1, M12sReplication1.Schedule),
        (M12sPart.Replication2, M12sReplication2.Schedule),
        (M12sPart.MutatingCells, M12sMutatingCells.Schedule),
        (M12sPart.IdyllicDream, M12sIdyllicDream.Schedule),
        (M12sPart.IdyllicTowers, M12sIdyllicTowers.Schedule),
        (M12sPart.ArcadianHell, M12sArcadianHell.Schedule),
    ];

    public void Tick(float delta, float elapsed)
    {
        Engage(IsTheSecond ? state.Plans.DoubleSobat(state.Part >= M12sPart.IdyllicDream ? 2 : 0).Holder : PartyRole.MainTank);
        aggro.Tick();
        strat?.Tick(state, world, delta);

        if (gauge.Advance(state.PhaseTime(elapsed))) ShowGauge();
        if (elapsed < nextHealth) return;
        if (state.Boss is { IsActive: true, Dead: false } boss) boss.SetHpFraction(health.FractionAt(IsTheSecond, state.PhaseTime(elapsed)));
        nextHealth = elapsed + HealthEvery;
    }

    private void ItDies()
    {
        state.Boss?.SetHpFraction(0f);
        state.Boss?.Defeat();
    }

    private void SetUpTheGauge()
    {
        gauge = new M12sGauge(IsTheSecond, state.PhaseTime(0f));
        world.Events.Add(0f, ShowGauge);
        world.OnLimitBreakLanded(landing =>
        {
            if (gauge.Bars >= landing.Level) gauge.Spend(landing.Level);
            ShowGauge();
        });
    }

    private void ShowGauge() => world.Party.LimitBreak.Set(gauge.Bars);

    public void OnActionResolved(ActionResolved resolved) => script.Resolve(resolved);

    // Once the client has it: a target sent before that reaches nothing.
    private void Engage(PartyRole pulls)
    {
        if (aggro.Holder is not null || state.Boss is not { Targetable: true, PacketSpawnPending: false }) return;
        aggro.Engage(pulls);
    }

    public MechanicReview? Review(Pull pull) => strat is { } ran ? M12sFightReview.Of(pull, state, ran, aggro.Record) : null;

    // -- Multiplayer --

    private sealed record Replay(M12sState State, M12sStrat Strat, SimWorld World);

    public MpMessage? BuildReplayStateMessage() => LastState?.ToMessage();

    public void Hear(MpMessage message)
    {
        if (message is M12sAiReplayStateMessage msg && M12sState.FromMessage(msg) is { } heard) KnowTheTanks(heard);
    }

    private void KnowTheTanks(M12sState its)
    {
        inTheEuWay = its.Plans.Region == M12sRegion.Eu;
        RolledTankHits = M12sRolledTankHits.Of(its);
    }

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not M12sAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count || M12sState.FromMessage(msg) is not { } shadow) return null;
        var replayStrat = (M12sStrat)AiStrats[aiIndex];
        replayStrat.Run(shadow, replayWorld);
        return new Replay(shadow, replayStrat, replayWorld);
    }

    public void TickReplay(object shadowState, float deltaSeconds)
    {
        if (shadowState is Replay replay) replay.Strat.Tick(replay.State, replay.World, deltaSeconds);
    }

    public void RefreshLiveHandles(object shadowState, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowState is not Replay { State.Objects: var objects }) return;
        objects.Lindwurm ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.Lindwurm);
        objects.LindwurmII ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.LindwurmII);
    }
}

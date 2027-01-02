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
using AnoMech.Scenarios.Ucob.P5Exaflares;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Scenarios.Ucob.UcobSpots;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob.P5Golden;

// Golden Bahamut to the slowest real kill, which outlasts his enrage: he takes the party one at a
// time, by enmity, and falls with two of them left.
public sealed class UcobP5GoldenScenario : IScenario<UcobP5Rolls>, IMultiplayerReplayable
{
    public string Name => "Golden Bahamut";

    public IPhase Phase => UcobZone.P5;
    public FightMoment? Moment => new FightMoment(UcobZone.Opening, 5, P5Timeline.OriginOf(PickedStart) - P5Timeline.AddsFall, P5Timeline.SincePull + P5Timeline.OriginOf(PickedStart),
        new(P5Timeline.FirstCastOf(PickedStart).ActionId, P5Timeline.FirstCastOf(PickedStart).At - P5Timeline.OriginOf(PickedStart)));
    public bool SupportsMultiplayer => true;
    public object SettingsOverrides => settings;
    public IStartPoints? StartPoints => settings;
    public IReadOnlyList<string> SettingsSummary => TankWindow.Summary();
    public void DrawMultiplayerSettings() => TankWindow.Draw();
    public bool ShowsRoll(Roll roll) => P5Timeline.Plays(PickedStart, settings.KeepsGoing, P5Timeline.Exaflares[0]);

    public IReadOnlyList<IScenarioAi> AiStrats => [.. P5Plan.All.Select(plan => new UcobP5Ai(plan))];

    public float BgmSecondsAtStart => P5Timeline.OriginOf(PickedStart) - P5Timeline.MusicStarts;
    public IReadOnlyList<KnownHit> KnownHits => UcobHits.P5Golden;
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];

    private const float HpStep = 0.001f;

    private readonly UcobSettings settings = new(P5Timeline.Starts);
    private UcobTankWindow TankWindow => new(settings, P5Timeline.Tanks, P5Timeline.Run(PickedStart, settings.KeepsGoing));
    private P5Start PickedStart => (P5Start)settings.Part;
    private SimWorld world = null!;
    private P5Plan plan = P5Plan.Naur;
    private UcobP5State state = null!;
    private UcobP5State? lastState;
    private UcobLimitGauge? limitGauge;
    private SimEnemy? bahamut;
    private float attacksFrom;
    private float shownHp;

    public void Run(SimWorld worldParam, Rolls<UcobP5Rolls> rolls, int? selectedAi)
    {
        world = worldParam;
        plan = selectedAi is { } idx && idx < P5Plan.All.Count ? P5Plan.All[idx] : P5Plan.Naur;
        state = new UcobP5State(PickedStart, settings.KeepsGoing, rolls, UcobTanks.Of(settings, P5Timeline.Tanks, plan.Tanks, P5Timeline.Run(PickedStart, settings.KeepsGoing)));
        lastState = state;
        SettleTankHits(state);
        bahamut = null;
        limitGauge = new UcobLimitGauge(world, P5Timeline.LimitGauge, state.Origin);
        attacksFrom = float.MinValue;
        shownHp = -1f;

        if (selectedAi is { } i && i < AiStrats.Count)
            ((IScenarioAi<UcobP5State>)AiStrats[i]).Run(state, world);

        world.Events.Add(0f, SpawnBahamut);
        world.Events.Add(0f, BlessTheParty);
        for (var index = 0; index < P5Timeline.MornAfahs.Length; index++) ScheduleMornAfah(index);
        for (var index = 0; index < P5Timeline.AkhMorns.Length; index++) ScheduleAkhMorn(index);
        for (var set = 0; set < P5Timeline.Exaflares.Length; set++) ScheduleExaflares(set);
        ScheduleEnrage();
        Schedule(P5Timeline.BahamutFalls, () =>
        {
            ShowHp();
            bahamut?.Defeat();
        });
    }

    private void Schedule(float fightTime, Action action)
    {
        if (state.Plays(fightTime)) world.Events.Add(state.At(fightTime), action);
    }

    private float Now() => world.Events.Elapsed + state.Origin;

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private void BlessTheParty()
    {
        foreach (var member in world.Party.ActiveMembers()) member.AddStatus(StatusId.PhoenixsBlessing);
    }

    private void SpawnBahamut()
    {
        var opening = state.Start == P5Start.MornAfah1;
        bahamut = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.BahamutPrime,
            NameId: BNpcNameId.BahamutPrime,
            Level: Level,
            Targetable: !opening,
            EnemyList: EnemyListMode.Always,
            Visibility: SpawnVisibility.Visible,
            Placement: new Placement(Vector3.Zero, MathF.PI),
            LayoutId: BNpcLayoutId.BahamutPrime,
            Statuses: [new SpawnStatus(StatusId.LohsDaih, (ushort)LohsDaihTransformation)]));
        ShowHp();
        if (bahamut is { } body) body.Provoked += _ => Chase();
        var middle = !opening ? null : world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.Helper,
            NameId: BNpcNameId.BahamutPrime,
            Level: Level,
            Targetable: false,
            EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.InvisibleHelper,
            Placement: new Placement(Vector3.Zero, 0f)));
        Schedule(P5Timeline.GoldenGimmick, () => middle?.PlayActionTimeline(UcobConstants.ActionTimelineId.GoldenGimmick));
        Schedule(P5Timeline.BahamutLands, () => bahamut?.PlayActionTimeline(UcobConstants.ActionTimelineId.BahamutLands));
        if (opening) Schedule(P5Timeline.Targetable, Engage);
        else world.Events.Add(ActorReady, Engage);
    }

    private void Engage()
    {
        if (bahamut is not { } body) return;
        body.SetTargetable(true);
        body.SetProvokable(true);
        body.ShowsWhoHasIt = true;
        body.SetTarget(Seat(state.Tanks.Holder(Now())), follow: false);
        Chase();
        AutoAttack();
    }

    private void Chase()
    {
        if (bahamut is { Dead: false } body) body.Chase();
    }

    private void AutoAttack()
    {
        if (bahamut is not { Dead: false } body || Now() >= P5Timeline.Enrage) return;
        if (Now() < attacksFrom)
        {
            NextAttackIn(attacksFrom - Now());
            return;
        }
        if (!body.IsCasting && body.Target is { } target && target.IsAlive()) body.Cast(Actions.AutoAttack, target);
        NextAttackIn(P5Timeline.AutoAttackInterval);
    }

    private void NextAttackIn(float seconds)
    {
        if (state.Plays(Now() + seconds)) world.Events.Add(seconds, AutoAttack);
    }

    private void ScheduleMornAfah(int index)
    {
        Schedule(P5Timeline.MornAfahs[index], () =>
        {
            attacksFrom = P5Timeline.MornAfahs[index] + P5Timeline.MornAfahLandsAfterCast + P5Timeline.AttacksAfterMornAfah[index];
            if (state.MornAfahOrder(index).Select(Seat).FirstOrDefault(member => member is not null && member != bahamut?.Target) is { } target)
                bahamut?.Cast(Actions.MornAfah, target);
        });
    }

    private void ScheduleAkhMorn(int index)
    {
        var shared = state.Tanks.Ways[index] == TankWay.Together;
        var first = P5Timeline.AkhMorns[index];
        Schedule(first, () =>
        {
            attacksFrom = P5Timeline.AkhMornEnds(index) + P5Timeline.AttacksAfterAkhMorn;
            if (bahamut is { Target: { } target } body) body.Cast(shared ? Actions.AkhMornShared : Actions.AkhMornAlone, target);
        });
        foreach (var later in P5Timeline.HitsAfterFirst(index))
            Schedule(first + P5Timeline.AkhMornLandsAfterCast + later, () =>
            {
                if (bahamut is { Target: { } target } body && target.IsAlive()) body.Cast(shared ? Actions.AkhMornSharedAgain : Actions.AkhMornAloneAgain, target);
            });
    }

    private void ScheduleExaflares(int set)
    {
        if (!state.Plays(P5Timeline.Exaflares[set])) return;
        Schedule(P5Timeline.Exaflares[set], () => bahamut?.Cast(Actions.Exaflare));
        // Every line rolls to its end, past the end of a part played alone.
        var setStarts = P5Timeline.SetStarts(set);
        foreach (var line in state.ExaflareSets[set].Lines)
        {
            world.Events.Add(state.At(setStarts + line.TelegraphAt), () => bahamut?.CastFromHelper(Actions.ExaflareFirst, at: new Placement(line.Start, line.Rotation)));
            foreach (var hit in line.Hits.Skip(1))
                world.Events.Add(state.At(setStarts + hit.Time), () => bahamut?.CastFromHelper(Actions.ExaflareRest, at: new Placement(hit.Position, line.Rotation)));
        }
    }

    // -- The last Morn Afah: the tank holding him, the other, then everyone else by enmity.

    private void ScheduleEnrage()
    {
        var order = state.EnrageOrder(state.Tanks.Holder(P5Timeline.Enrage));
        Schedule(P5Timeline.Enrage, () =>
        {
            if (Seat(order[0]) is { } first) bahamut?.Cast(Actions.MornAfahEnrage, first);
        });
        for (var i = 0; i < P5Timeline.EnrageHits.Length; i++)
        {
            var role = order[i];
            var hits = P5Timeline.Enrage + P5Timeline.EnrageLandsAfterCast + P5Timeline.EnrageHits[i];
            if (i > 0)
                Schedule(hits, () =>
                {
                    if (Seat(role) is { } next) bahamut?.Cast(Actions.MornAfahEnrageAgain, next);
                });
            Schedule(hits + P5Timeline.EnrageKillsAfter, () =>
            {
                if (bahamut is { Dead: false }) Seat(role)?.GoDownOnCue();
            });
        }
    }

    private void ShowHp()
    {
        var hp = P5Timeline.HpAt(MathF.Min(Now(), state.EndsAt));
        if (bahamut is not { Dead: false } body || MathF.Abs(hp - shownHp) < HpStep) return;
        shownHp = hp;
        body.SetHpFraction(hp);
    }

    public void Tick(float delta, float elapsed)
    {
        limitGauge?.Tick(elapsed + state.Origin);
        if (state is not null) ShowHp();
    }

    public MechanicReview? Review(Pull pull) => lastState is { } ran ? new UcobP5Review(pull, ran, plan) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastState is { } s ? new UcobAiReplayStateMessage((int)s.Start, s.KeepsGoing, RollsWire.Write(UcobP5Rolls.All, s.Rolls), s.Tanks.ToWire()) : null;

    public void Hear(MpMessage message)
    {
        if (message is UcobAiReplayStateMessage msg && Heard(msg) is { } heard) SettleTankHits(heard);
    }

    private void SettleTankHits(UcobP5State its)
    {
        RolledTankHits = UcobTankHits.Of(KnownHits, [ActionId.AkhMorn, ActionId.AkhMornAgain], its.Tanks.Ways, h => P5Timeline.AkhMornAt(h.Decided + P5Timeline.OriginOf(P5Start.MornAfah1)));
    }

    private static UcobP5State? Heard(UcobAiReplayStateMessage msg)
        => Enum.IsDefined((P5Start)msg.Start) && RollsWire.Read(UcobP5Rolls.All, msg.Rolls) is { } rolls && UcobTanks.FromWire(P5Timeline.Tanks, msg.Tanks) is { } tanks
            ? new UcobP5State((P5Start)msg.Start, msg.KeepsGoing, new Rolls<UcobP5Rolls>(rolls), tanks) : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not UcobAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (Heard(msg) is not { } shadow) return null;
        ((IScenarioAi<UcobP5State>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }
}

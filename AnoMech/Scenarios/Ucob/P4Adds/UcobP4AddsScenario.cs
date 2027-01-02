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
using AnoMech.Scenarios.Ucob.P2Nael;
using AnoMech.Scenarios.Ucob.P3Bahamut;
using static AnoMech.Scenarios.Ucob.UcobConstants;
using static AnoMech.Scenarios.Ucob.UcobSpots;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob.P4Adds;

// Twintania and Nael together under Bahamut's Favor, until both have fallen. Their HP is scripted to
// the slowest real kill: one falls, and the other starts its Fury and falls too.
public sealed class UcobP4AddsScenario : IScenario<UcobP4Rolls>, IMultiplayerReplayable
{
    public string Name => "Twintania & Nael";

    public IPhase Phase => UcobZone.P4;
    // Counted as part of Bahamut's.
    public FightMoment? Moment => new FightMoment(UcobZone.Opening, 4, P3Timeline.Push - P3Timeline.NaelLeaves + P4Timeline.OriginOf(PickedStart), P3Timeline.SincePull + P3Timeline.Push + P4Timeline.OriginOf(PickedStart), PickedStart switch
    {
        P4Start.Busters => new(ActionId.DeathSentence, P4Timeline.DeathSentences[0] - P4Timeline.OriginOf(PickedStart)),
        _ => new(ActionId.Generate, P4Timeline.Generates[PickedStart == P4Start.LiquidHell1 ? 0 : 1] - P4Timeline.OriginOf(PickedStart)),
    });
    public bool SupportsMultiplayer => true;
    public object SettingsOverrides => settings;
    public IStartPoints? StartPoints => settings;
    public IReadOnlyList<string> SettingsSummary => TankWindow.Summary();
    public void DrawMultiplayerSettings() => TankWindow.Draw();
    public bool ShowsRoll(Roll roll) => P4Timeline.Plays(PickedStart, settings.KeepsGoing, P4Timeline.Quotes[roll == UcobP4Rolls.FirstQuote ? 0 : 1]);

    public IReadOnlyList<IScenarioAi> AiStrats => [.. P4Plan.All.Select(plan => new UcobP4Ai(plan))];

    // P3's music plays on.
    public float BgmSecondsAtStart => P3Timeline.Push - P3Timeline.MusicStarts + P4Timeline.OriginOf(PickedStart);
    public IReadOnlyList<KnownHit> KnownHits => UcobHits.P4Adds;
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];

    // An auto-attack's own, from the edge of her hitbox.
    private const float AutoAttackReach = 5f;
    // Nael stops following her tank so soon after a quote, to face them from where she stands.
    private const float NaelHoldsAfterQuote = 0.5f;
    private const float NaelFollowsAfterQuote = 3.2f;
    private const float FallenHp = 0.0001f;
    private const float HpStep = 0.001f;
    private const float GaugePerSecond = 10000f / (P4Timeline.GaugeFull - P4Timeline.Targetable);
    private static readonly Vector2 TwintaniaArrives = new(-5.5f, -11f);
    private static readonly Vector2 NaelArrives = new(5.5f, -11f);
    private static readonly Vector2 BahamutHovers = new(0f, -24f);

    private readonly UcobSettings settings = new(P4Timeline.Starts);
    private UcobTankWindow TankWindow => new(settings, P4Timeline.Tanks, P4Timeline.Run(PickedStart, settings.KeepsGoing));
    private P4Start PickedStart => (P4Start)settings.Part;
    private SimWorld world = null!;
    private P4Plan plan = P4Plan.Naur;
    private UcobP4State state = null!;
    private UcobP4State? lastState;
    private UcobLimitGauge? limitGauge;
    private UcobField field = null!;
    private SimEnemy? bahamut;
    private Add twintania = null!;
    private Add nael = null!;
    private readonly List<SimTether> favors = [];
    private readonly List<SimTether> furies = [];
    private IReadOnlyList<PartyRole> underTwisters = [];
    private bool naelHolds;

    private sealed class Add(EnemyAction autoAttack, EnemyAction fury, float falls)
    {
        public EnemyAction AutoAttack { get; } = autoAttack;
        public EnemyAction Fury { get; } = fury;
        public float Falls { get; } = falls;
        public SimEnemy? Body { get; set; }
        public bool Fallen { get; set; }
        public float Hp { get; set; } = -1f;
        public float AttacksFrom { get; set; }
    }

    public void Run(SimWorld worldParam, Rolls<UcobP4Rolls> rolls, int? selectedAi)
    {
        world = worldParam;
        plan = selectedAi is { } idx && idx < P4Plan.All.Count ? P4Plan.All[idx] : P4Plan.Naur;
        state = new UcobP4State(PickedStart, settings.KeepsGoing, rolls, world.Party.ThirdHealer, UcobTanks.Of(settings, P4Timeline.Tanks, plan.Tanks, P4Timeline.Run(PickedStart, settings.KeepsGoing)));
        lastState = state;
        SettleTankHits(state);
        bahamut = null;
        limitGauge = new UcobLimitGauge(world, P4Timeline.LimitGauge, state.Origin);
        twintania = new Add(Actions.TwintaniaAutoAttack, Actions.TwinFury, state.TwintaniaFalls);
        nael = new Add(Actions.NaelAutoAttack, Actions.WhiteFury, state.NaelFalls);
        field = new UcobField(world, () => twintania.Body);
        favors.Clear();
        furies.Clear();
        underTwisters = [];
        naelHolds = false;

        if (selectedAi is { } i && i < AiStrats.Count)
            ((IScenarioAi<UcobP4State>)AiStrats[i]).Run(state, world);

        world.Events.Add(0f, SetTheStage);
        ScheduleTwintania();
        ScheduleNael();
        ScheduleGauge();
        ScheduleFalls();
    }

    private void Schedule(float fightTime, Action action)
    {
        if (state.Plays(fightTime)) world.Events.Add(state.At(fightTime), action);
    }

    private void SetTheStage()
    {
        foreach (var link in plan.Links) field.SpawnLink(link);
        var opening = state.Start == P4Start.LiquidHell1;
        bahamut = Spawn(BNpcBaseId.BahamutPrime, BNpcNameId.BahamutPrime, BahamutHovers, layoutId: BNpcLayoutId.BahamutPrime);
        // Nael's is the one Bahamut's Favor gave her before the trios.
        IReadOnlyList<SpawnStatus> damageUp = [new(StatusId.DamageUp)];
        twintania.Body = Spawn(BNpcBaseId.Twintania, BNpcNameId.Twintania, opening ? TwintaniaArrives : plan.TwintaniaSpot, list: EnemyListMode.Always, layoutId: BNpcLayoutId.Twintania, holds: opening ? [] : damageUp);
        nael.Body = Spawn(BNpcBaseId.NaelDeusDarnus, BNpcNameId.NaelDeusDarnus, opening ? NaelArrives : plan.NaelSpot, list: EnemyListMode.Always, layoutId: BNpcLayoutId.NaelDeusDarnus, holds: damageUp);
        foreach (var add in Adds)
        {
            var held = add;
            if (add.Body is { } body) body.Provoked += _ => Chase(held);
        }
        ShowHp();
        LeaveTheTanksWeak();
        world.Events.Add(ActorReady, () =>
        {
            bahamut?.PlayActionTimeline(UcobConstants.ActionTimelineId.BahamutRises);
            foreach (var add in Adds)
                if (opening) favors.Add(world.Tether(add.Body, bahamut, TetherId.Favor));
                else Engage(add);
        });
    }

    // What busters before the start left on the tanks they hit.
    private void LeaveTheTanksWeak()
    {
        void Weaken(float cast, float impact, float lasts, ushort status, PartyRole tank)
        {
            var left = cast + P4Timeline.BusterLandsAfterCast + impact + lasts - state.Origin;
            if (cast < state.Origin && left > 0f) world.Party.Get(tank)?.AddStatus(status, left);
        }
        foreach (var cast in P4Timeline.DeathSentences) Weaken(cast, Actions.DeathSentence.Timing.ImpactDelay, 34f, StatusId.SlashingResistanceDown, state.TwintaniaHolder(cast));
        foreach (var cast in P4Timeline.Ravensbeaks) Weaken(cast, Actions.Ravensbeak.Timing.ImpactDelay, 45f, StatusId.PiercingResistanceDown, state.NaelHolder(cast));
    }

    private IReadOnlyList<Add> Adds => [twintania, nael];

    private SimEnemy? Spawn(uint baseId, uint nameId, Vector2 at, EnemyListMode list = EnemyListMode.Never, uint layoutId = 0, IReadOnlyList<SpawnStatus>? holds = null) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: nameId,
        Level: Level,
        Targetable: false,
        EnemyList: list,
        Placement: new Placement(Ground(at), 0f),
        LayoutId: layoutId,
        Statuses: holds));

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private IEnumerable<SimCharacter> Seats(IEnumerable<PartyRole> roles) => roles.Select(Seat).OfType<SimCharacter>();

    private IEnumerable<SimCharacter> Alive() => world.Party.ActiveMembers().Where(m => m.IsAlive());

    private float Now() => world.Events.Elapsed + state.Origin;

    // -- Both adds: each on its tank, attacking all the way.

    private void Engage(Add add)
    {
        if (add.Body is not { } body) return;
        body.SetTargetable(true);
        body.SetProvokable(true);
        body.ShowsWhoHasIt = true;
        body.SetTarget(Seat(add == twintania ? state.TwintaniaHolder(Now()) : state.NaelHolder(Now())), follow: false);
        Chase(add);
        AutoAttack(add);
    }

    private void Chase(Add add)
    {
        if (add.Fallen || add.Body is not { } body || body.Target is not { } tank) return;
        if (add == nael && naelHolds)
        {
            body.Follow(null, 0f, 0f);
            body.KeepFacing(tank);
        }
        else body.Chase();
    }

    private void AutoAttack(Add add)
    {
        if (add.Fallen || add.Body is not { Dead: false } body) return;
        if (Now() < add.AttacksFrom)
        {
            NextAttackIn(add.AttacksFrom - Now(), add);
            return;
        }
        if (!body.IsCasting && body.Target is { } target && target.IsAlive()
            && Vector2.Distance(Flat(body.Position), Flat(target.Position)) <= body.HitboxRadius + target.HitboxRadius + AutoAttackReach)
            body.Cast(add.AutoAttack, target);
        NextAttackIn(P4Timeline.AutoAttackInterval, add);
    }

    private void NextAttackIn(float seconds, Add add)
    {
        if (state.Plays(Now() + seconds)) world.Events.Add(seconds, () => AutoAttack(add));
    }

    private void OnTank(Add add, EnemyAction action)
    {
        if (!add.Fallen && add.Body is { } body && body.Target is { } target && target.IsAlive()) body.Cast(action, target);
    }

    private void Buster(Add add, EnemyAction action)
    {
        add.AttacksFrom = Now() + P4Timeline.BusterLandsAfterCast + P4Timeline.AttacksAfterBuster;
        OnTank(add, action);
    }

    // -- Twintania

    private void ScheduleTwintania()
    {
        Schedule(0f, () =>
        {
            bahamut?.CastFromHelper(Actions.BahamutsFavorOnAdds);
            foreach (var favor in favors) favor.Despawn();
            foreach (var add in Adds) add.Body?.AddStatus(StatusId.DamageUp);
        });
        Schedule(P4Timeline.Targetable, () => twintania.Body?.SetTargetable(true));
        Schedule(P4Timeline.TwintaniaAttacks, () => Engage(twintania));
        foreach (var plummet in P4Timeline.Plummets) Schedule(plummet, () => OnTank(twintania, Actions.Plummet));
        foreach (var chain in P4Timeline.LiquidHells) Schedule(chain, LiquidHell);
        for (var i = 0; i < P4Timeline.Generates.Length; i++)
        {
            var hatches = state.Hatches(i);
            Schedule(P4Timeline.Generates[i] - P4Timeline.GenerateMarkLead, () => Mark(hatches));
            Schedule(P4Timeline.Generates[i], () => twintania.Body?.Cast(Actions.Generate));
        }
        for (var i = 0; i < P4Timeline.Twisters.Length; i++)
        {
            var under = state.UnderTwisters(i);
            Schedule(P4Timeline.Twisters[i], () =>
            {
                underTwisters = under;
                twintania.Body?.Cast(Actions.Twister);
            });
        }
        foreach (var sentence in P4Timeline.DeathSentences) Schedule(sentence, () => Buster(twintania, Actions.DeathSentence));
    }

    // Five drops on whoever stands farthest as the chain starts, each at their feet.
    private void LiquidHell()
    {
        if (twintania.Body is not { } from) return;
        if (Alive().OrderByDescending(m => Vector3.Distance(m.Position, from.Position)).FirstOrDefault() is not { } bait) return;
        for (var i = 0; i < P4Timeline.LiquidHellDrops; i++)
            world.Events.Add(i * P4Timeline.LiquidHellInterval, () =>
            {
                if (!bait.IsAlive()) return;
                from.Cast(Actions.LiquidHell, bait);
                field.Leave(UcobPuddle.LiquidHell, bait.Position);
            });
    }

    private void Mark(IReadOnlyList<PartyRole> hatches)
    {
        if (twintania.Body is null) return;
        foreach (var member in Seats(hatches).ToList())
        {
            member.AttachLockonVfx(LockonId.Generate);
            world.Events.Add(P4Timeline.GenerateMarkLead + UcobOrbs.ShowsAfterCast, () =>
            {
                if (twintania.Body is { } from) field.Orbs.Spawn(from.Placement(), member);
            });
        }
    }

    // -- Nael

    private void ScheduleNael()
    {
        Schedule(P4Timeline.NaelAttacks, () => Engage(nael));
        foreach (var set in P4Timeline.ClawSets)
            for (var hit = 0; hit < P4Timeline.ClawsPerSet; hit++)
                Schedule(set + hit * P4Timeline.ClawInterval, () => OnTank(nael, Actions.BahamutsClaw));
        foreach (var beak in P4Timeline.Ravensbeaks) Schedule(beak, () => Buster(nael, Actions.Ravensbeak));
        foreach (var flare in P4Timeline.Megaflares) Schedule(flare, () => nael.Body?.Cast(Actions.Megaflare));
        for (var loop = 0; loop < P4Timeline.Quotes.Length; loop++)
        {
            var quote = state.Quotes[loop];
            var index = loop;
            Schedule(P4Timeline.Quotes[loop], () => nael.Body?.Yell(quote.Yell));
            Schedule(P4Timeline.Quotes[loop] + NaelHoldsAfterQuote, () => Hold(true));
            for (var move = 0; move < quote.Moves.Count; move++)
            {
                var step = quote.Moves[move];
                Schedule(P4Timeline.MoveAt(quote, loop, move), () => Move(step, index));
            }
            Schedule(P4Timeline.MoveAt(quote, loop, 2) + NaelFollowsAfterQuote, () => Hold(false));
        }
    }

    private void Hold(bool holds)
    {
        naelHolds = holds;
        if (!holds) nael.Body?.KeepFacing(null);
        Chase(nael);
    }

    private void Move(NaelMove move, int loop)
    {
        if (nael.Fallen || nael.Body is not { } body) return;
        switch (move)
        {
            case NaelMove.LunarDynamo:
                body.Cast(Actions.LunarDynamo);
                break;
            case NaelMove.IronChariot:
                body.Cast(Actions.IronChariot);
                break;
            case NaelMove.ThermionicBeam:
                if (Seats(state.BeamOrder(loop)).FirstOrDefault() is { } stacked) body.Cast(Actions.ThermionicBeam, stacked);
                break;
            case NaelMove.RavenDive:
                if (Seats(state.RavenDiveOrder(loop)).FirstOrDefault(m => m != body.Target) is { } target) RavenDive(body, target);
                break;
        }
    }

    // She lands short of the player, on her side, and stays there until she follows her tank again.
    private static void RavenDive(SimEnemy body, SimCharacter target)
    {
        var to = Flat(target.Position);
        var back = Flat(body.Position) - to;
        var landing = to + (back.LengthSquared() > 0.01f ? Vector2.Normalize(back) : Vector2.UnitY) * P2Timeline.RavenLandsShort;
        body.TeleportTo(new Placement(Ground(landing), Facing(landing, to)));
        body.Cast(Actions.RavenDive, target);
    }

    // -- The end: the gauge Teraflare waits for, and both adds falling.

    private void ScheduleGauge()
    {
        for (var t = P4Timeline.Targetable; t < P4Timeline.GaugeFull + 1f; t += 1f)
        {
            var filled = (uint)MathF.Min(10000f, (t - P4Timeline.Targetable) * GaugePerSecond);
            Schedule(t, () => world.Map.DirectorUpdate(Director.Gauge, Director.DalamudGauge, filled));
        }
    }

    private void ScheduleFalls()
    {
        foreach (var add in Adds)
        {
            Schedule(add.Falls, () => Fall(add));
            Schedule(add.Falls + P4Timeline.DiesAfterFalling, () => add.Body?.Defeat());
        }
        Schedule(state.NaelFalls + P4Timeline.NaelTalksAfterFall, () => nael.Body?.BattleTalk(BattleTalkId.NaelFalls, 3000));
    }

    private void Fall(Add add)
    {
        add.Fallen = true;
        add.Body?.Follow(null, 0f, 0f);
        add.Body?.CancelCast(CastCancelReason.Interrupted);
        ShowHp();
        EndFury();
        var other = add == twintania ? nael : twintania;
        if (other.Fallen || other.Body is not { } left || other.Falls - add.Falls < P4Timeline.FuryNeeds) return;
        foreach (var member in Alive()) furies.Add(world.Tether(member, left, TetherId.Fury));
        world.Events.Add(P4Timeline.FuryAfterFall, () => left.Cast(other.Fury));
    }

    private void EndFury()
    {
        foreach (var tether in furies) tether.Despawn();
        furies.Clear();
    }

    private void ShowHp()
    {
        foreach (var add in Adds)
        {
            var hp = MathF.Max(P4Timeline.HpAt(MathF.Min(Now(), state.EndsAt), add.Falls), FallenHp);
            if (add.Body is not { Dead: false } body || MathF.Abs(hp - add.Hp) < HpStep) continue;
            add.Hp = hp;
            body.SetHpFraction(hp);
        }
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        switch (resolved.Action.ActionId)
        {
            case ActionId.Twister:
                field.LeaveTwisters(Seats(underTwisters));
                break;
            case ActionId.TwinFury or ActionId.WhiteFury:
                EndFury();
                var add = resolved.Action.ActionId == ActionId.TwinFury ? twintania : nael;
                add.Body?.AddStatus(StatusId.DamageUp);
                add.Body?.AddStatus(StatusId.VulnerabilityDown);
                break;
        }
    }

    public void Tick(float delta, float elapsed)
    {
        field?.Tick();
        limitGauge?.Tick(elapsed + state.Origin);
        if (state is not null) ShowHp();
    }

    public MechanicReview? Review(Pull pull) => lastState is { } ran ? new UcobP4Review(pull, ran, plan) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastState is { } s ? new UcobAiReplayStateMessage((int)s.Start, s.KeepsGoing, RollsWire.Write(UcobP4Rolls.All, s.Rolls), s.Tanks.ToWire()) : null;

    public void Hear(MpMessage message)
    {
        if (message is UcobAiReplayStateMessage msg && Heard(msg, null) is { } heard) SettleTankHits(heard);
    }

    private void SettleTankHits(UcobP4State its)
    {
        var origin = P4Timeline.OriginOf(P4Start.LiquidHell1);
        RolledTankHits =
        [
            .. UcobTankHits.Of(KnownHits, [ActionId.Plummet, ActionId.DeathSentence], at => its.TwintaniaHolder(at + origin)),
            .. UcobTankHits.Of(KnownHits, [ActionId.BahamutsClaw, ActionId.Ravensbeak], at => its.NaelHolder(at + origin)),
        ];
    }

    private static UcobP4State? Heard(UcobAiReplayStateMessage msg, PartyRole? thirdHealer)
        => Enum.IsDefined((P4Start)msg.Start) && RollsWire.Read(UcobP4Rolls.All, msg.Rolls) is { } rolls && UcobTanks.FromWire(P4Timeline.Tanks, msg.Tanks) is { } tanks
            ? new UcobP4State((P4Start)msg.Start, msg.KeepsGoing, new Rolls<UcobP4Rolls>(rolls), thirdHealer, tanks) : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not UcobAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (Heard(msg, replayWorld.Party.ThirdHealer) is not { } shadow) return null;
        ((IScenarioAi<UcobP4State>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }

    public void RebuildPeerObstacles(ObstacleField obstacles, IReadOnlyDictionary<int, SimEnemy> peerEnemies, IReadOnlyDictionary<int, SimEventObject> peerEventObjects, SimCharacter? localPlayer)
        => UcobField.RebuildPeerObstacles(obstacles, peerEventObjects.Values);
}

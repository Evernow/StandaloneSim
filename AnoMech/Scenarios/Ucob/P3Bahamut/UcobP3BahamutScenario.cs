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
using static AnoMech.Scenarios.Ucob.UcobConstants;
using Actions = AnoMech.Scenarios.Ucob.UcobActions;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

// Bahamut Prime, from his arrival (or a start at any trio) to the end of Grand Octet.
// P3 is a fixed script, and nothing in it turns on his HP.
public sealed class UcobP3BahamutScenario : IScenario<UcobP3Rolls>, IMultiplayerReplayable
{
    public string Name => "Bahamut Prime";

    public IPhase Phase => UcobZone.P3;
    public FightMoment? Moment => new FightMoment(UcobZone.Opening, 4, P3Timeline.OriginOf(PickedStart) - P3Timeline.NaelLeaves, P3Timeline.SincePull + P3Timeline.OriginOf(PickedStart), PickedStart switch
    {
        P3Start.Quickmarch => new(ActionId.QuickmarchTrio, P3Timeline.Quickmarch - P3Timeline.OriginOf(PickedStart)),
        P3Start.Blackfire => new(ActionId.BlackfireTrio, P3Timeline.Blackfire - P3Timeline.OriginOf(PickedStart)),
        P3Start.Fellruin => new(ActionId.FellruinTrio, P3Timeline.Fellruin - P3Timeline.OriginOf(PickedStart)),
        P3Start.Heavensfall => new(ActionId.HeavensfallTrio, P3Timeline.Heavensfall - P3Timeline.OriginOf(PickedStart)),
        P3Start.Tenstrike => new(ActionId.TenstrikeTrio, P3Timeline.Tenstrike - P3Timeline.OriginOf(PickedStart)),
        P3Start.GrandOctet => new(ActionId.GrandOctet, P3Timeline.GrandOctet - P3Timeline.OriginOf(PickedStart)),
        _ => new(ActionId.Flatten, P3Timeline.Flattens[0] - P3Timeline.OriginOf(PickedStart)),
    });
    public bool SupportsMultiplayer => true;
    public object SettingsOverrides => settings;
    public IStartPoints? StartPoints => settings;
    public IReadOnlyList<string> SettingsSummary => TankWindow.Summary();
    public void DrawMultiplayerSettings() => TankWindow.Draw();
    public bool ShowsRoll(Roll roll) => P3Timeline.Plays(PickedStart, settings.KeepsGoing, roll == UcobP3Rolls.FellruinQuote ? P3Timeline.Fellruin : P3Timeline.Heavensfall);

    public IReadOnlyList<IScenarioAi> AiStrats => [.. P3Plan.All.Select(plan => new UcobP3Ai(plan))];

    public float BgmSecondsAtStart => P3Timeline.OriginOf(PickedStart) - P3Timeline.MusicStarts;
    // Twintania's and Nael's, in the trios.
    private static readonly uint[] FromTheOthers =
        [ActionId.AethericProfusion, ActionId.Heavensfall, ActionId.Fireball, ActionId.ThermionicBeam, ActionId.MeteorStream, ActionId.Hypernova, ActionId.LiquidHell, ActionId.RavenDive];
    private static readonly IReadOnlyList<KnownHit> Known = [.. UcobHits.P3Bahamut.Select(h => FromTheOthers.Contains(h.ActionId) ? h with { Aside = true } : h)];
    public IReadOnlyList<KnownHit> KnownHits => Known;
    public IReadOnlyList<TankHit> RolledTankHits { get; private set; } = [];

    private readonly List<(uint ActionId, float At, IReadOnlyList<PartyRole> Marked)> shown = [];

    public bool Spared(uint actionId, float at, PartyRole seat) => shown.Any(s => s.ActionId == actionId && MathF.Abs(s.At - at) < SameHit && !s.Marked.Contains(seat));

    private const float SameHit = 2f;

    private void Show(uint lockonId, uint actionId, float lands, IReadOnlyList<PartyRole> marked)
    {
        Mark(marked, lockonId);
        OnlyOn(actionId, lands, marked);
    }

    private void OnlyOn(uint actionId, float lands, IReadOnlyList<PartyRole> roles) => shown.Add((actionId, lands - P3Timeline.OriginOf(P3Start.Opening), roles));

    private const float AutoAttackInterval = 3f;
    private const float StackReach = 5f;
    private const float TetherHalfWidth = 0.5f;
    // Whoever just lost one can't take it straight back this soon. UNVERIFIED.
    private const float TetherGoesBackAfter = 0.5f;
    private const float DragonsFlyOffAfterCast = 6f;
    // Beside him as a trio starts: to his left and right, and behind.
    private static readonly Vector2 NaelBeside = new(-4.8f, 4.7f);
    private static readonly Vector2 TwintaniaBeside = new(5.6f, 6.0f);

    private readonly UcobSettings settings = new(P3Timeline.Starts);
    private UcobTankWindow TankWindow => new(settings, P3Timeline.Tanks, P3Timeline.Run(PickedStart, settings.KeepsGoing), P3Timeline.LimitBreakTank);
    private P3Start PickedStart => (P3Start)settings.Part;
    private SimWorld world = null!;
    private P3Plan plan = P3Plan.Naur;
    private UcobP3State state = null!;
    private UcobP3State? lastState;
    private UcobLimitGauge? limitGauge;
    private UcobField field = null!;
    private SimEnemy? bahamut;
    private SimEnemy? nael;
    private SimEnemy? twintania;
    private readonly List<SimEnemy> dragons = [];
    private NaelCopies copies = null!;
    private readonly List<SimTether> tethers = [];
    private IReadOnlyList<SimCharacter> tempestHit = [];
    private bool away;
    private bool leaving;
    private PartyRole? hasHim;
    private bool attacking;

    public void Run(SimWorld worldParam, Rolls<UcobP3Rolls> rolls, int? selectedAi)
    {
        world = worldParam;
        plan = selectedAi is { } idx && idx < P3Plan.All.Count ? P3Plan.All[idx] : P3Plan.Naur;
        state = new UcobP3State(PickedStart, settings.KeepsGoing, rolls, world.Party.ThirdHealer, UcobTanks.Of(settings, P3Timeline.Tanks, plan.Tanks, P3Timeline.Run(PickedStart, settings.KeepsGoing), P3Timeline.LimitBreakTank));
        lastState = state;
        SettleTankHits(state);
        field = new UcobField(world, () => bahamut);
        limitGauge = new UcobLimitGauge(world, P3Timeline.LimitGauge, state.Origin, P3Timeline.SeventhUmbralEra);
        bahamut = null;
        nael = null;
        twintania = null;
        dragons.Clear();
        copies = new NaelCopies(world);
        tethers.Clear();
        tempestHit = [];
        away = true;
        leaving = false;
        hasHim = null;
        attacking = false;

        if (selectedAi is { } i && i < AiStrats.Count)
            ((IScenarioAi<UcobP3State>)AiStrats[i]).Run(state, world);

        world.Events.Add(0f, SetTheStage);
        ScheduleOpening();
        ScheduleBusters();
        ScheduleTrios();
        ScheduleQuickmarch();
        ScheduleBlackfire();
        ScheduleFellruin();
        ScheduleHeavensfall();
        ScheduleTenstrike();
        ScheduleGrandOctet();
    }

    private float Now() => world.Events.Elapsed + state.Origin;

    private void Schedule(float fightTime, Action action)
    {
        if (state.Plays(fightTime)) world.Events.Add(state.At(fightTime), action);
    }

    private void SetTheStage()
    {
        foreach (var link in plan.Links) field.SpawnLink(link);
        copies.Stand();
        var opening = state.Start == P3Start.Opening;
        SpawnBahamut(shown: !opening);
        if (opening) return;
        world.Events.Add(ActorReady, () =>
        {
            Engage();
            Chase();
        });
    }

    private void SpawnBahamut(bool shown)
        => bahamut = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.BahamutPrime,
            NameId: BNpcNameId.BahamutPrime,
            Level: Level,
            Targetable: shown,
            EnemyList: EnemyListMode.Manual,
            Visibility: shown ? SpawnVisibility.Visible : SpawnVisibility.HiddenUntilShown,
            Placement: shown ? BahamutAppears() : Backstage,
            LayoutId: BNpcLayoutId.BahamutPrime));

    // Heavensfall finds him where Fellruin left him.
    private Placement BahamutAppears() => state.Start == P3Start.Heavensfall
        ? new Placement(Ground(state.FellruinBahamut.Spot), Facing(Vector2.Zero, state.FellruinBahamut.Spot))
        : new Placement(Vector3.Zero, 0f);

    private SimEnemy? SpawnDragon(uint baseId, uint nameId, Placement at) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId,
        NameId: nameId,
        Level: Level,
        Targetable: false,
        EnemyList: EnemyListMode.Never,
        Visibility: SpawnVisibility.Visible,
        Placement: at));

    private SimCharacter? Seat(PartyRole role) => world.Party.Get(role) is { } member && member.IsAlive() ? member : null;

    private IEnumerable<SimCharacter> Seats(IEnumerable<PartyRole> roles) => roles.Select(Seat).OfType<SimCharacter>();

    private IEnumerable<SimCharacter> Alive() => world.Party.ActiveMembers().Where(m => m.IsAlive());

    private void Mark(IEnumerable<PartyRole> roles, uint lockonId)
    {
        foreach (var member in Seats(roles)) member.AttachLockonVfx(lockonId);
    }

    // -- Bahamut: his arrival, his busters, and his going and coming round each trio.

    private void ScheduleOpening()
    {
        Schedule(P3Timeline.BahamutPlaced, () =>
        {
            bahamut?.TeleportTo(new Placement(Vector3.Zero, 0f));
            bahamut?.PlayActionTimeline(UcobConstants.ActionTimelineId.BahamutArrives);
        });
        Schedule(P3Timeline.SeventhUmbralEra, () => FromMiddle(Actions.SeventhUmbralEra));
        foreach (var flame in P3Timeline.CalamitousFlames) Schedule(flame, () => FromMiddle(Actions.CalamitousFlame));
        Schedule(P3Timeline.CalamitousBlaze, () => FromMiddle(Actions.CalamitousBlaze));
        Schedule(0f, () =>
        {
            Engage();
            Chase();
        });
    }

    private void FromMiddle(EnemyAction action) => bahamut?.CastFromHelper(action, at: new Placement(Vector3.Zero, 0f));

    private void Engage()
    {
        if (bahamut is not { } boss) return;
        away = false;
        leaving = false;
        boss.SetTargetable(true);
        boss.SetVisibleInEnemyList(true);
        boss.SetProvokable(true);
        boss.ShowsWhoHasIt = true;
        boss.SetTarget((hasHim is { } tank ? Seat(tank) : null) ?? Seat(state.Tanks.Holder(Now())), follow: false);
        if (attacking) return;
        attacking = true;
        AutoAttack();
    }

    private void Chase()
    {
        if (!away && !leaving) bahamut?.Chase();
    }

    private void AutoAttack()
    {
        if (!attacking || bahamut is not { Dead: false } boss) return;
        if (!away && !boss.IsCasting && boss.Target is { } target && target.IsAlive()) boss.Cast(Actions.AutoAttack, target);
        NextAttackIn(AutoAttackInterval);
    }

    private void NextAttackIn(float seconds)
    {
        if (state.Plays(world.Events.Elapsed + state.Origin + seconds)) world.Events.Add(seconds, AutoAttack);
    }

    private void ScheduleBusters()
    {
        foreach (var breath in P3Timeline.FlareBreaths) Schedule(breath, () => Buster(Actions.FlareBreath));
        foreach (var flatten in P3Timeline.Flattens) Schedule(flatten, () => Buster(Actions.Flatten));
    }

    private void Buster(EnemyAction action)
    {
        if (!away && bahamut is { } boss && boss.Target is { } target && target.IsAlive()) boss.Cast(action, target);
    }

    private void ScheduleTrios()
    {
        EnemyAction[] casts = [Actions.QuickmarchTrio, Actions.BlackfireTrio, Actions.FellruinTrio, Actions.HeavensfallTrio, Actions.TenstrikeTrio, Actions.GrandOctet];
        for (var i = 0; i < casts.Length; i++)
        {
            var cast = casts[i];
            var at = P3Timeline.Trios[i];
            Schedule(at, () =>
            {
                if (bahamut is not { } boss) return;
                leaving = true;
                boss.Follow(null, 0f, 0f);
                boss.Cast(cast);
                nael ??= world.StandingActor(BNpcBaseId.NaelDeusDarnus);
                twintania ??= world.StandingActor(BNpcBaseId.Twintania);
                Show(nael, Beside(boss, NaelBeside));
                Show(twintania, Beside(boss, TwintaniaBeside));
            });
            Schedule(at + P3Timeline.HidesAfterTrio, () =>
            {
                away = true;
                if (bahamut is { } boss)
                {
                    boss.SetTargetable(false);
                    hasHim = (boss.Target as ISimPartyMember)?.Role;
                    boss.SetTarget(null);
                    Hide(boss);
                }
                Hide(nael);
                Hide(twintania);
            });
        }
        foreach (var returns in P3Timeline.Returns) Schedule(returns, Engage);
        foreach (var follows in P3Timeline.Follows) Schedule(follows, Chase);
    }

    private static Placement Beside(SimEnemy boss, Vector2 offset)
    {
        var (sin, cos) = MathF.SinCos(boss.Rotation);
        // His forward is (sin, cos), his right (-cos, sin).
        var spot = Flat(boss.Position) + new Vector2(-cos, sin) * offset.X - new Vector2(sin, cos) * offset.Y;
        return new Placement(Ground(spot), boss.Rotation);
    }

    private void Hide(SimEnemy? enemy)
        => enemy?.PlayActionTimeline(enemy == twintania ? UcobConstants.ActionTimelineId.TwintaniaHides : UcobConstants.ActionTimelineId.Hide);

    private void Show(SimEnemy? enemy, Placement at)
    {
        if (enemy is null) return;
        enemy.TeleportTo(at);
        enemy.PlayActionTimeline(enemy == twintania ? UcobConstants.ActionTimelineId.TwintaniaShows : UcobConstants.ActionTimelineId.Show);
    }

    private void ShowAt(SimEnemy? enemy, Vector2 spot, Vector2 toward) => Show(enemy, new Placement(Ground(spot), Facing(spot, toward)));

    private void Return(float fightTime, Func<Vector2>? spot = null)
        => Schedule(fightTime, () => ShowAt(bahamut, spot?.Invoke() ?? Vector2.Zero, Vector2.Zero));

    // From where the boss hovers, at the player it marked as that player stood when marked.
    private void ScheduleDive(float mark, float cast, PartyRole marked, uint lockonId, EnemyAction action, Func<SimEnemy?> diver)
    {
        var aim = Vector2.Zero;
        Schedule(mark, () =>
        {
            if (Seat(marked) is not { } member) return;
            member.AttachLockonVfx(lockonId);
            aim = Flat(member.Position);
        });
        Schedule(cast, () =>
        {
            if (diver() is not { } boss) return;
            boss.TeleportTo(new Placement(boss.Position, Facing(Flat(boss.Position), aim)));
            boss.Cast(action);
        });
    }

    private void ScheduleTowers(float fightTime, Func<IEnumerable<Vector2>> spots) => Schedule(fightTime, () =>
    {
        foreach (var spot in spots())
            bahamut?.CastFromHelper(Actions.MegaflareTower, Ground(spot), at: new Placement(Ground(spot), Facing(spot, Vector2.Zero)));
    });

    private void SchedulePuddles(float fightTime, IReadOnlyList<PartyRole> under) => Schedule(fightTime, () =>
    {
        foreach (var member in Seats(under).ToList())
            bahamut?.CastFromHelper(Actions.MegaflarePuddle, member.Position, at: Backstage);
    });

    private void ScheduleTwisters(float dive, IReadOnlyList<PartyRole> under)
        => Schedule(dive + P3Timeline.LandsAfterCast + UcobField.TwistersLockAfterDive, () => field.LeaveTwisters(Seats(under)));

    // Each marked player it hasn't hit yet takes one, shared by all beside them.
    private void ScheduleStack(float marks, float stack, IReadOnlyList<PartyRole> marked, EnemyAction action)
    {
        Schedule(marks, () => Show(LockonId.MegaflareStack, ActionId.MegaflareStack, stack, marked));
        Schedule(stack, () =>
        {
            var left = Seats(marked).ToList();
            while (left.Count > 0)
            {
                var on = left[0];
                bahamut?.CastFromHelper(action, on, at: Backstage);
                left.RemoveAll(m => m == on || Vector2.Distance(Flat(m.Position), Flat(on.Position)) <= StackReach);
            }
        });
    }

    private void ScheduleShakers(float marks, float shakers, IReadOnlyList<PartyRole> marked)
    {
        Schedule(marks, () => Show(LockonId.EarthShaker, ActionId.EarthShakerCone, shakers, marked));
        Schedule(shakers, () =>
        {
            if (bahamut is not { } boss) return;
            boss.Cast(Actions.EarthShaker);
            foreach (var member in Seats(marked).ToList())
            {
                boss.CastFromHelper(Actions.EarthShakerCone, member, at: new Placement(boss.Position, Facing(Flat(boss.Position), Flat(member.Position))));
                field.Leave(UcobPuddle.EarthShaker, member.Position);
            }
        });
    }

    private void ScheduleHypernova(float fightTime, PartyRole on) => Schedule(fightTime, () =>
    {
        if (nael is not { } caster || Seat(on) is not { } member) return;
        caster.Cast(Actions.Hypernova, member);
        field.Leave(UcobPuddle.Hypernova, member.Position);
    });

    // Tethered to Bahamut until his Tempest Wing: whoever crosses one takes it over.
    private void ScheduleTempestWing(float tethered, float wing, float splash, IReadOnlyList<PartyRole> marked)
    {
        Schedule(tethered, () =>
        {
            foreach (var member in Seats(marked).ToList())
                tethers.Add(world.Tether(new Passed(world, member), bahamut, TetherId.TempestWing));
        });
        Schedule(wing, () => bahamut?.Cast(Actions.TempestWing));
        Schedule(splash, () =>
        {
            foreach (var member in tempestHit.Where(m => m.IsAlive()))
                bahamut?.CastFromHelper(Actions.TempestWingSplash, at: member.Placement(), originator: member);
            tempestHit = [];
            foreach (var tether in tethers) tether.Despawn();
            tethers.Clear();
        });
    }

    private void ScheduleGigaflare(float fightTime) => Schedule(fightTime, () => bahamut?.Cast(Actions.Gigaflare));

    // -- Quickmarch Trio

    private void ScheduleQuickmarch()
    {
        const float T = P3Timeline.Quickmarch;
        Schedule(T + P3Timeline.AddsShowAfterTrio, () =>
        {
            // Side by side, all facing the way he does.
            var ahead = -state.QuickmarchBahamut.Spot * 2f;
            ShowAt(bahamut, state.QuickmarchBahamut.Spot, state.QuickmarchBahamut.Spot + ahead);
            ShowAt(nael, state.QuickmarchNael, state.QuickmarchNael + ahead);
            ShowAt(twintania, state.QuickmarchTwintania, state.QuickmarchTwintania + ahead);
        });
        Schedule(T + P3Timeline.Qm.Dives, () =>
        {
            bahamut?.Cast(Actions.MegaflareDive);
            nael?.Cast(Actions.LunarDive);
            twintania?.Cast(Actions.TwistingDive);
        });
        ScheduleTwisters(T + P3Timeline.Qm.Dives, state.QuickmarchTwisters);
        SchedulePuddles(T + P3Timeline.Qm.Puddles, state.QuickmarchPuddles);
        Schedule(T + P3Timeline.Qm.Spread, () =>
        {
            foreach (var member in Seats(state.QuickmarchSpread).ToList())
                bahamut?.CastFromHelper(Actions.MegaflareSpread, member, at: Backstage);
        });
        Return(T + P3Timeline.Qm.BahamutShows);
        ScheduleStack(T + P3Timeline.Qm.StackMarks, T + P3Timeline.Qm.Stack, state.QuickmarchStack, Actions.MegaflareStackOfThree);
        ScheduleShakers(T + P3Timeline.Qm.ShakerMarks, T + P3Timeline.Qm.Shakers, state.QuickmarchShakers);
        ScheduleTempestWing(T + P3Timeline.Qm.Tethers, T + P3Timeline.Qm.TempestWing, T + P3Timeline.Qm.TempestSplash, state.QuickmarchTethers);
    }

    // -- Blackfire Trio

    private void ScheduleBlackfire()
    {
        const float T = P3Timeline.Blackfire;
        Schedule(T + P3Timeline.AddsShowAfterTrio, () =>
        {
            ShowAt(bahamut, state.BlackfireBahamut.Spot, Vector2.Zero);
            ShowAt(nael, state.BlackfireNael.Spot, Vector2.Zero);
            ShowAt(twintania, state.BlackfireTwintania.Spot, Vector2.Zero);
        });
        ScheduleDive(T + P3Timeline.Bf.DiveMark, T + P3Timeline.Bf.Dive, state.BlackfireDive, LockonId.MegaflareDive, Actions.MegaflareDive, () => bahamut);
        for (var i = 0; i < P3Timeline.Bf.LiquidHells.Length; i++)
        {
            var on = state.BlackfireLiquidHells[i];
            Schedule(T + P3Timeline.Bf.LiquidHells[i], () =>
            {
                if (twintania is not { } caster || Seat(on) is not { } member) return;
                caster.Cast(Actions.LiquidHellOnParty, member);
                field.Leave(UcobPuddle.LiquidHell, member.Position);
            });
        }
        Schedule(T + P3Timeline.Bf.Beam, () =>
        {
            if ((Seat(state.BlackfireBeam) ?? Alive().FirstOrDefault()) is { } on) nael?.Cast(Actions.ThermionicBeam, on);
        });
        Schedule(T + P3Timeline.Bf.TwintaniaHides, () => Hide(twintania));
        ScheduleTowers(T + P3Timeline.Bf.Towers, () => state.BlackfireTowers);
        ScheduleStack(T + P3Timeline.Bf.StackMarks, T + P3Timeline.Bf.Stack, state.BlackfireStack, Actions.MegaflareStackOfFour);
        for (var i = 0; i < P3Timeline.Bf.Hypernovas.Length; i++) ScheduleHypernova(T + P3Timeline.Bf.Hypernovas[i], state.BlackfireHypernovas[i]);
        Return(T + P3Timeline.Bf.BahamutShows);
        ScheduleGigaflare(T + P3Timeline.Bf.Gigaflare);
        Schedule(T + P3Timeline.Bf.NaelHides, () => Hide(nael));
    }

    // -- Fellruin Trio

    private void ScheduleFellruin()
    {
        const float T = P3Timeline.Fellruin;
        Schedule(T + P3Timeline.AddsShowAfterTrio, () =>
        {
            ShowAt(bahamut, state.FellruinBahamut.Spot, Vector2.Zero);
            ShowAt(nael, state.FellruinNael.Spot, Vector2.Zero);
            ShowAt(twintania, state.FellruinTwintania.Spot, Vector2.Zero);
        });
        Schedule(T + P3Timeline.Fr.Quote, () => nael?.Yell(state.FellruinQuote.Yell));
        var spreadFirst = state.FellruinQuote.SpreadFirst;
        Schedule(T + (spreadFirst ? P3Timeline.Fr.FirstMove : P3Timeline.Fr.SecondMove), RavenDive);
        Schedule(T + (spreadFirst ? P3Timeline.Fr.SecondMove : P3Timeline.Fr.FirstMove), () => nael?.Cast(Actions.LunarDynamo));
        ScheduleTempestWing(T + P3Timeline.Fr.Tethers, T + P3Timeline.Fr.TempestWing, T + P3Timeline.Fr.TempestSplash, state.FellruinTethers);
        Schedule(T + P3Timeline.Fr.Profusion, () => twintania?.Cast(Actions.AethericProfusion));
        Schedule(T + P3Timeline.Fr.NaelHides, () => Hide(nael));
        ScheduleGigaflare(T + P3Timeline.Fr.Gigaflare);
        const float meteors = T + P3Timeline.Fr.MeteorStream;
        Schedule(T + P3Timeline.Fr.Tethers, () => OnlyOn(ActionId.MeteorStream, meteors, [.. Enum.GetValues<PartyRole>().Where(r => r != state.Tanks.Holder(meteors))]));
        Schedule(meteors, () =>
        {
            foreach (var (copy, member) in Seats(state.FellruinMeteors(state.Tanks.Holder(Now()))).ToList().Index()) copies.Dive(copy, member);
        });
        Schedule(T + P3Timeline.Fr.TwintaniaHides, () => Hide(twintania));
    }

    // She lands short of the player, on her side, and stays there for her other move.
    private void RavenDive()
    {
        if (nael is not { } boss || Seat(state.FellruinRavenDive) is not { } target) return;
        var to = Flat(target.Position);
        var back = Flat(boss.Position) - to;
        var landing = to + (back.LengthSquared() > 0.01f ? Vector2.Normalize(back) : Vector2.UnitY) * P2Timeline.RavenLandsShort;
        boss.TeleportTo(new Placement(Ground(landing), Facing(landing, to)));
        boss.Cast(Actions.RavenDive, target);
    }

    // -- Heavensfall Trio

    private void ScheduleHeavensfall()
    {
        const float T = P3Timeline.Heavensfall;
        Schedule(T + P3Timeline.AddsShowAfterTrio, () =>
        {
            ShowAt(bahamut, state.HeavensfallBahamut.Spot, Vector2.Zero);
            ShowAt(nael, state.HeavensfallNael.Spot, Vector2.Zero);
            ShowAt(twintania, state.HeavensfallTwintania.Spot, Vector2.Zero);
        });
        ScheduleDive(T + P3Timeline.Hf.DiveMarks, T + P3Timeline.Hf.Dives, state.HeavensfallMegaflareDive, LockonId.MegaflareDive, Actions.MegaflareDive, () => bahamut);
        ScheduleDive(T + P3Timeline.Hf.DiveMarks, T + P3Timeline.Hf.Dives, state.HeavensfallTwistingDive, LockonId.TwistingDive, Actions.TwistingDive, () => twintania);
        ScheduleTwisters(T + P3Timeline.Hf.Dives, state.HeavensfallTwisters);
        ScheduleTowers(T + P3Timeline.Hf.Towers, () => state.HeavensfallTowers.Select(tower => tower.Spot));
        Schedule(T + P3Timeline.Hf.HeavensfallCast, () => nael?.Cast(Actions.HeavensfallCast));
        SchedulePuddles(T + P3Timeline.Hf.Puddles, state.HeavensfallPuddles);
        Schedule(T + P3Timeline.Hf.Heavensfall, () => nael?.CastFromHelper(Actions.HeavensfallOnTowers, at: new Placement(Vector3.Zero, 0f)));
        foreach (var (after, beatState, beat) in P3Timeline.Hf.Floor)
            Schedule(T + P3Timeline.Hf.Heavensfall + after, () => UcobZone.Instance.Piece4?.PlayBeat(beatState, beat));
        for (var pair = 0; pair < P3Timeline.Hf.Bursts.Length; pair++)
        {
            var bearing = state.HeavensfallBurst(pair) * MathF.PI / 180f;
            Schedule(T + P3Timeline.Hf.Bursts[pair], () =>
            {
                nael?.CastFromHelper(Actions.ThermionicBurst, at: new Placement(Vector3.Zero, MathF.PI - bearing));
                nael?.CastFromHelper(Actions.ThermionicBurst, at: new Placement(Vector3.Zero, -bearing));
            });
        }
        for (var i = 0; i < P3Timeline.Hf.Hypernovas.Length; i++) ScheduleHypernova(T + P3Timeline.Hf.Hypernovas[i], state.HeavensfallHypernovas[i]);
        Schedule(T + P3Timeline.Hf.TwintaniaShows, () => ShowAt(twintania, state.HeavensfallTwintania.Spot, Vector2.Zero));
        Schedule(T + P3Timeline.Hf.FireballMark, () => Mark([state.HeavensfallFireball], LockonId.Fireball));
        Schedule(T + P3Timeline.Hf.NaelHides, () => Hide(nael));
        Return(T + P3Timeline.Hf.BahamutShows);
        ScheduleGigaflare(T + P3Timeline.Hf.Gigaflare);
        Schedule(T + P3Timeline.Hf.Fireball, () =>
        {
            if (Seat(state.HeavensfallFireball) is { } on) twintania?.Cast(Actions.HeavensfallFireball, on);
        });
        Schedule(T + P3Timeline.Hf.TwintaniaHides, () => Hide(twintania));
    }

    // -- Tenstrike Trio

    private void ScheduleTenstrike()
    {
        const float T = P3Timeline.Tenstrike;
        Schedule(T + P3Timeline.Ts.TwintaniaShows, () => ShowAt(twintania, Vector2.Zero, Vector2.UnitY));
        for (var set = 0; set < P3Timeline.Ts.Generates.Length; set++)
        {
            Schedule(T + P3Timeline.Ts.Generates[set] + UcobOrbs.ShowsAfterCast, () =>
            {
                if (twintania is not { } from) return;
                foreach (var member in Seats(state.TenstrikeHatches).ToList()) field.Orbs.Spawn(from.Placement(), member);
            });
            Schedule(T + P3Timeline.Ts.GenerateMarks[set], () => Mark(state.TenstrikeHatches, LockonId.Generate));
            Schedule(T + P3Timeline.Ts.Generates[set], () => twintania?.Cast(Actions.Generate));
        }
        for (var i = 0; i < P3Timeline.Ts.MeteorStreams.Length; i++)
        {
            var on = state.TenstrikeMeteors[i];
            var copy = i % 4;
            Schedule(T + P3Timeline.Ts.MeteorStreams[i], () =>
            {
                if (Seat(on) is { } member) copies.Dive(copy, member);
            });
        }
        Schedule(T + P3Timeline.Ts.TwintaniaHides, () => Hide(twintania));
        Return(T + P3Timeline.Ts.BahamutShows);
        for (var set = 0; set < 2; set++) ScheduleShakers(T + P3Timeline.Ts.ShakerMarks[set], T + P3Timeline.Ts.Shakers[set], state.TenstrikeShakers(set));
        ScheduleGigaflare(T + P3Timeline.Ts.Gigaflare);
    }

    // -- Grand Octet

    private void ScheduleGrandOctet()
    {
        const float T = P3Timeline.GrandOctet;
        Schedule(T + P3Timeline.Go.DragonsPlaced, () =>
        {
            foreach (var dragon in state.OctetDragons)
                if (SpawnDragon(UcobP2NaelScenario.DragonBase(dragon.Kind), UcobP2NaelScenario.DragonName(dragon.Kind),
                        new Placement(Ground(dragon.Perch.Spot), Facing(dragon.Perch.Spot, Vector2.Zero))) is { } spawned)
                    dragons.Add(spawned);
        });
        Schedule(T + P3Timeline.AddsShowAfterTrio, () =>
        {
            ShowAt(bahamut, state.OctetBahamut.Spot, Vector2.Zero);
            ShowAt(nael, state.OctetNael.Spot, Vector2.Zero);
            ShowAt(twintania, state.OctetTwintania.Spot, Vector2.Zero);
        });
        ScheduleDive(T + P3Timeline.Go.LunarMark, T + P3Timeline.Go.LunarDive, state.OctetLunarMark, LockonId.LunarDive, Actions.LunarDive, () => nael);
        for (var dive = 0; dive < P3Timeline.Go.Cauterizes.Length; dive++)
        {
            var index = dive;
            var marked = state.OctetDragonMark(dive);
            Schedule(T + P3Timeline.Go.DragonMarks[dive], () => Mark([marked], LockonId.Divebomb));
            Schedule(T + P3Timeline.Go.Cauterizes[dive], () => Cauterize(index, marked));
        }
        ScheduleDive(T + P3Timeline.Go.MegaflareMark, T + P3Timeline.Go.MegaflareDive, state.OctetMegaflareMark, LockonId.MegaflareDive, Actions.MegaflareDive, () => bahamut);
        ScheduleTowers(T + P3Timeline.Go.Towers, () => state.OctetTowers);
        ScheduleStack(T + P3Timeline.Go.StackMarks, T + P3Timeline.Go.Stack, state.OctetStack, Actions.MegaflareStackOfFour);
        ScheduleDive(T + P3Timeline.Go.TwistingMark, T + P3Timeline.Go.TwistingDive, state.OctetTwistingMark, LockonId.TwistingDive, Actions.TwistingDive, () => twintania);
        ScheduleTwisters(T + P3Timeline.Go.TwistingDive, state.OctetTwisters);
    }

    // Down the line it takes to its mark as its cast starts.
    private void Cauterize(int dive, PartyRole marked)
    {
        if (dive >= dragons.Count || Seat(marked) is not { } mark) return;
        var dragon = dragons[dive];
        dragon.Face(mark.Position);
        dragon.CastFromHelper(Actions.Cauterize[(int)state.OctetDragons[dive].Kind],
            at: new Placement(dragon.Position, Facing(Flat(dragon.Position), Flat(mark.Position))), originator: mark);
        world.Events.Add(DragonsFlyOffAfterCast, dragon.FadeOut);
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        if (resolved.Action.ActionId == ActionId.TempestWing) tempestHit = resolved.Hits;
        Towers.ResolveTower(world, resolved, ActionId.MegaflareTower, Actions.MegaflareStrike, 1);
    }

    public void Tick(float delta, float elapsed)
    {
        field?.Tick();
        limitGauge?.Tick(elapsed + state.Origin);
    }

    private static Vector2 Flat(Vector3 v) => new(v.X, v.Z);

    private static Vector3 Ground(Vector2 spot) => new(spot.X, 0f, spot.Y);

    // Placement rotation facing from `from` toward `to`: 0 is south, π/2 east.
    private static float Facing(Vector2 from, Vector2 to)
    {
        var d = to - from;
        return d.LengthSquared() < 0.0001f ? MathF.PI : MathF.Atan2(d.X, d.Y);
    }

    public MechanicReview? Review(Pull pull) => lastState is { } ran ? new UcobP3Review(pull, ran, plan) : null;

    public MpMessage? BuildReplayStateMessage()
        => lastState is { } s ? new UcobAiReplayStateMessage((int)s.Start, s.KeepsGoing, RollsWire.Write(UcobP3Rolls.All, s.Rolls), s.Tanks.ToWire()) : null;

    public void Hear(MpMessage message)
    {
        if (message is UcobAiReplayStateMessage msg && Heard(msg, null) is { } heard) SettleTankHits(heard);
    }

    private void SettleTankHits(UcobP3State its)
    {
        shown.Clear();
        RolledTankHits = UcobTankHits.Of(KnownHits, [ActionId.FlareBreath, ActionId.Flatten], at => its.Tanks.Holder(at + P3Timeline.OriginOf(P3Start.Opening)), first: ActionId.Flatten);
    }

    private static UcobP3State? Heard(UcobAiReplayStateMessage msg, PartyRole? thirdHealer)
        => Enum.IsDefined((P3Start)msg.Start) && RollsWire.Read(UcobP3Rolls.All, msg.Rolls) is { } rolls && UcobTanks.FromWire(P3Timeline.Tanks, msg.Tanks, P3Timeline.LimitBreakTank) is { } tanks
            ? new UcobP3State((P3Start)msg.Start, msg.KeepsGoing, new Rolls<UcobP3Rolls>(rolls), thirdHealer, tanks) : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not UcobAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (Heard(msg, replayWorld.Party.ThirdHealer) is not { } shadow) return null;
        ((IScenarioAi<UcobP3State>)AiStrats[aiIndex]).Run(shadow, replayWorld);
        return shadow;
    }

    public void RebuildPeerObstacles(ObstacleField obstacles, IReadOnlyDictionary<int, SimEnemy> peerEnemies, IReadOnlyDictionary<int, SimEventObject> peerEventObjects, SimCharacter? localPlayer)
        => UcobField.RebuildPeerObstacles(obstacles, peerEventObjects.Values);

    private sealed class Passed(SimWorld world, SimCharacter first) : DynamicEnd
    {
        private readonly PassableEnd whoever = End.Passable(first, TetherHalfWidth, nearerAnchor: true);
        private (SimCharacter? By, float At) lost;

        public override SimCharacter? Resolve(SimCharacter? self, SimCharacter? other, TetherContext ctx)
        {
            var next = whoever.Resolve(self, other, ctx);
            if (self is null || next == self) return next;
            if (next == lost.By && world.Events.Elapsed - lost.At < TetherGoesBackAfter) return self;
            lost = (self, world.Events.Elapsed);
            return next;
        }
    }
}

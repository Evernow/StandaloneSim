using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Top.TopConstants;
using Actions = AnoMech.Scenarios.Top.TopActions;
using Step = AnoMech.Scenarios.Top.P6AlphaOmega.TopP6AlphaOmegaFastForward.Step;

namespace AnoMech.Scenarios.Top.P6AlphaOmega;

public sealed class TopP6AlphaOmegaScenario : IMultiplayerReplayable
{
    public string Name => "Alpha Omega";
    // A practice past the opening finds the arena edge already up, and past Cosmo Meteor the arena
    // it leaves.
    public IPhase Phase => Practiced.Practice > P6Practice.CosmoMeteor ? TopZone.P6AfterCosmoMeteor
        : Practiced.Start > 0f ? TopZone.P6 : TopZone.P6Opening;
    public bool SupportsSolo => true;
    public bool SupportsMultiplayer => true;
    public bool UsesZoneHelperPool => false;
    public float BgmSecondsAtStart => 9.73f + Practiced.Start;
    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsSummary => settingsWindow.Summary();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly TopP6AlphaOmegaSettingsWindow settingsWindow = new();

    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP6AlphaOmegaAi()];

    public TopP6AlphaOmegaState? LastState { get; private set; }

    private P6PracticeEntry Practiced => TopP6AlphaOmegaPractice.Of(settingsWindow.Overrides.Practice);

    // Alpha Omega aims every cast of its own here.
    private static readonly Vector3 CastLocation = new(-0.008f, -0.015f, -0.008f);
    // Alpha Omega turns north for Cosmo Meteor and doesn't turn again for the rest of the phase.
    private const float CosmoMeteorFacesNorth = 172.59f;
    // Once the engine has created the actor; an ActorControl or status sent before that is dropped.
    private const float SpawnSettles = 0.5f;
    private const int HelperCount = 32;

    // What the mechanics add to the gauge on top of its own fill.
    private static readonly (float At, float Units)[] GaugeFills =
    [
        (13.19f, 2400f), (15.47f, 9000f), (44.74f, 900f), (81.90f, 900f), (83.91f, 900f), (90.23f, 2100f),
        (115.71f, 900f), (117.71f, 900f), (124.04f, 2100f), (188.84f, 600f), (213.02f, 2400f),
    ];

    // Each outer band starts on its own edge and rolls across the arena; the centre cross splits
    // and runs out to both edges. Rest lines follow a line's first 2s apart, the first 7.5y on,
    // then 5y a step.
    private static readonly (Placement Origin, Vector3 Step)[] OuterBands =
    [
        (new(new Vector3(-20f, 0f, 15f), MathF.PI / 2), new(0f, 0f, -1f)),
        (new(new Vector3(15f, 0f, 20f), MathF.PI), new(-1f, 0f, 0f)),
        (new(new Vector3(20f, 0f, -15f), -MathF.PI / 2), new(0f, 0f, 1f)),
        (new(new Vector3(-15f, 0f, -20f), 0f), new(1f, 0f, 0f)),
    ];
    private static readonly (Placement Origin, Vector3 Step)[] CentreCross =
    [
        (new(new Vector3(-20f, 0f, 0f), MathF.PI / 2), new(0f, 0f, 1f)),
        (new(new Vector3(0f, 0f, -20f), 0f), new(1f, 0f, 0f)),
    ];
    private static readonly float[] ArrowSteps = [10.06f, 12.07f, 14.07f, 16.08f, 18.08f, 20.09f, 22.10f];

    // Four exaflares from 24y out about 1s apart; after a line's first explosion its next comes
    // 1.11s later, then one a second.
    private static readonly float[] ExaflareStarts = [0f, 1.025f, 2.005f, 3.03f];

    // Comets in the order they fell (NW, W, NE, SW, E, SE), each with its map-effect slot; the
    // meteors are N then S.
    private static readonly (Placement Placement, byte Slot)[] CometSpots =
    [
        (new(new Vector3(-6.5f, 0f, -11.26f), 0.5235f), 0x11),
        (new(new Vector3(-13f, 0f, 0f), 1.5708f), 0x10),
        (new(new Vector3(6.5f, 0f, -11.26f), -0.5236f), 0x0C),
        (new(new Vector3(-6.5f, 0f, 11.26f), 2.6179f), 0x0F),
        (new(new Vector3(13f, 0f, 0f), -1.5709f), 0x0D),
        (new(new Vector3(6.5f, 0f, 11.26f), -2.618f), 0x0E),
    ];
    private static readonly (Placement Placement, byte Slot)[] MeteorSpots =
    [
        (new(new Vector3(0f, 0f, -10f), 0f), 0x12),
        (new(new Vector3(0f, 0f, 10f), 0f), 0x13),
    ];

    // A caster's LB3 kills the comets it reaches one by one from this long after it lands; a
    // physical ranged one's line finishes the meteors it touches.
    private const float CometsFallAfter = 4.89f;
    private const float CometFallStep = 0.134f;
    private static readonly float[] MeteorsFallAfter = [3.16f, 3.43f];

    // Cosmo Meteor's puddle helpers stay where they were placed and cast the rest of it: each
    // round's leading spreads from the last four, the trailing ones from the first four, the stack
    // from the fifth and the flares from the last three.
    private const int LeadingSpreadHelper = 4;
    private const int StackHelper = 4;
    private const int FirstFlareHelper = 5;

    private static readonly (ushort Id, string Key)[] GimmickTimelines =
    [
        (10729, "mon_sp/gimmick/z3oz_boss_gimmick17"),
        (10730, "mon_sp/gimmick/z3oz_boss_gimmick18"),
        (10731, "mon_sp/gimmick/z3oz_boss_gimmick19"),
        (10732, "mon_sp/gimmick/z3oz_boss_gimmick20"),
        (10733, "mon_sp/gimmick/z3oz_boss_gimmick21"),
        (10734, "mon_sp/gimmick/z3oz_boss_gimmick22"),
        (10735, "mon_sp/gimmick/z3oz_boss_gimmick23"),
        (10764, "mon_sp/gimmick/z3oz_boss_gimmick26"),
        (4848, "mon_sp/gimmick/z2r2_boss3_gimmick02"),
        (6111, "mon_sp/gimmick/z3oa_boss_gimmick14"),
        (6109, "mon_sp/gimmick/z3oa_boss_gimmick13"),
        (6734, "mon_sp/gimmick/z3of_boss_gimmick04"),
    ];

    private SimWorld world = null!;
    private SimParty party = null!;
    private TopP6AlphaOmegaState state = null!;
    private P6PracticeEntry practice = TopP6AlphaOmegaPractice.Of(P6Practice.WholePhase);
    private P6Practice section;
    private bool solo;
    private SimEnemy? alphaOmega;
    private ScenarioHelperPool? helpers;
    private bool holdsHeading;
    private bool facesNorth;
    private readonly SimEnemy?[] comets = new SimEnemy?[6];
    private readonly SimEnemy?[] meteors = new SimEnemy?[2];
    private readonly List<SimEnemy> meteorPuddleHelpers = [];
    private TopP6AlphaOmegaGauge gauge = new();
    private TopP6AlphaOmegaFastForward fastForward = new(0f);

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = world.Party;
        state = new TopP6AlphaOmegaState(world.Rng, party, settingsWindow.Overrides);
        LastState = state;
        practice = TopP6AlphaOmegaPractice.Of(state.Practice);
        solo = selectedAi is null;
        alphaOmega = null;
        helpers = null;
        holdsHeading = false;
        facesNorth = false;
        Array.Clear(comets);
        Array.Clear(meteors);
        meteorPuddleHelpers.Clear();
        gauge = new TopP6AlphaOmegaGauge();
        fastForward = new TopP6AlphaOmegaFastForward(practice.Start);
        world.OnLimitBreakLanded(OnLimitBreakLanded);
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP6AlphaOmegaState>)AiStrats[idx]).Run(state, world);

        if (practice.Start > 0f)
            world.Events.Add(practice.Start, PickUpAtPractice);
        else
        {
            world.Events.Add(0f, () => SpawnAlphaOmega(0f));
            world.Events.Add(0f, SpawnHelpers);
            world.Events.Add(0f, GrantQuickeningDynamis);
            world.Events.Add(0f, PushGauge);
        }

        Section(P6Practice.CosmoMemory);
        At(0.09f, () => Talk(BattleTalkId.IAmTheOmega));
        At(4.45f, TargetMainTank);
        At(7.13f, () => Talk(BattleTalkId.PathThroughTheExpanse));
        At(7.22f, () => RaidwideNeedingTankLimitBreak(Actions.CosmoMemory));
        DynamisAt(15.47f);

        Section(P6Practice.CosmoArrowOne);
        At(17.34f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(18.14f, FlashGale);
        At(20.45f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(21.26f, FlashGale);
        At(21.48f, () => Talk(BattleTalkId.TenMillionSuns));
        At(21.57f, () => CosmoArrow(state.Arrows[0]));
        At(36.62f, () => Talk(BattleTalkId.VelocityOfAWyrm));
        At(36.71f, () => BossCast(Actions.CosmoDive));
        At(44.74f, () => CosmoDive(0));

        Section(P6Practice.UnlimitedWaveCannonOne);
        At(51.46f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(52.27f, FlashGale);
        At(54.58f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(55.39f, FlashGale);
        At(55.61f, () => Talk(BattleTalkId.FlamesOfTheDragonstar));
        At(55.70f, () => UnlimitedWaveCannon(state.Exaflares[0]));

        Section(P6Practice.WaveCannonOne);
        At(78.87f, () => WaveCannon(0));

        Section(P6Practice.CosmoArrowTwo);
        At(94.33f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(95.13f, FlashGale);
        At(97.45f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(98.26f, FlashGale);
        At(98.57f, () => CosmoArrow(state.Arrows[1]));
        At(112.68f, () => WaveCannon(1));

        Section(P6Practice.UnlimitedWaveCannonTwo);
        At(128.13f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(128.94f, FlashGale);
        At(131.25f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(132.06f, FlashGale);
        At(132.37f, () => UnlimitedWaveCannon(state.Exaflares[1]));

        Section(P6Practice.CosmoDiveTwo);
        At(150.54f, () => BossCast(Actions.CosmoDive));
        ThirdBarAt(state.ThirdBarReadyAt);
        At(158.57f, () => CosmoDive(1));
        At(165.20f, () => Talk(BattleTalkId.TestNearsItsConclusion));
        At(165.29f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(166.09f, FlashGale);
        At(168.40f, () => BossCast(Actions.AlphaOmegaAutoAttack));
        At(169.21f, FlashGale);

        Section(P6Practice.CosmoMeteor);
        At(172.55f, () => Talk(BattleTalkId.ImpactInvitingExtinction));
        At(CosmoMeteorFacesNorth, FaceNorthFromNowOn);
        At(172.64f, () => BossCast(Actions.CosmoMeteor));
        // The effect gives Alpha Omega its status and model state; the ActorControl repeating the
        // state comes 2.5s later.
        At(177.62f, () => alphaOmega?.AddStatusParam(StatusId.AlphaOmegaCosmoMeteor, 0x229));
        At(177.62f, () => alphaOmega?.SetModelState(0x1C));
        At(177.66f, DropMeteorPuddles);
        At(180.69f, ShowCosmoAdds);
        At(181.00f, () => world.Map.AddEffect(0x00020001, 0x15));
        At(181.09f, SpawnCosmoAdds);
        At(182.83f, () => MeteorSpreads(state.SpreadFirstWave[0], leadingWave: true));
        At(183.86f, () => MeteorSpreads(state.SpreadFirstWave[0], leadingWave: false));
        At(188.84f, () => MeteorSpreads(state.SpreadFirstWave[1], leadingWave: true));
        At(189.87f, () => MeteorSpreads(state.SpreadFirstWave[1], leadingWave: false));
        At(192.76f, MarkFlares);
        At(193.06f, () => AddsEnrage(comets));
        At(199.59f, () => Despawn(comets.Take(3)));
        At(199.96f, () => Despawn(comets.Skip(3)));
        At(200.86f, FlaresAndStack);
        At(201.89f, () => alphaOmega?.RemoveStatus(StatusId.AlphaOmegaCosmoMeteor));
        At(201.89f, () => BossCast(Actions.CosmoMeteorEnd));
        At(201.89f, () => alphaOmega?.SetModelState(0));
        At(203.19f, () => AddsEnrage(meteors));
        At(207.17f, () => Despawn(meteors));

        Section(P6Practice.MagicNumberOne);
        At(207.94f, () => Talk(BattleTalkId.MostFeebleOfSpecies));
        At(208.03f, () => RaidwideNeedingTankLimitBreak(Actions.MagicNumber));

        Section(P6Practice.MagicNumberTwo);
        At(224.11f, () => Talk(BattleTalkId.IncomprehensibleStrength));
        At(224.20f, () => RaidwideNeedingTankLimitBreak(Actions.MagicNumber));

        Section(P6Practice.RunDynamis);
        At(238.28f, () => Talk(BattleTalkId.UnmeasurableMight));
        At(238.37f, () => BossCast(Actions.RunMi));
        At(248.35f, () => Talk(BattleTalkId.ClaimingThisVictory));
        At(267.58f, () => alphaOmega?.Defeat());
        At(267.61f, () => world.Map.AddEffect(0x00080004, 0x00));
        At(267.61f, world.LowerArenaBoundary);
        At(267.61f, ClearDynamis);

        foreach (var (at, units) in GaugeFills)
            GaugeFillAt(at, units);
        foreach (var duty in state.LimitBreakDuties)
        {
            Section(TopP6AlphaOmegaPractice.MechanicAt(duty.At));
            if (!Covered && duty.At < practice.Start) fastForward.Press(duty);
        }
        if (practice.Start > 0f) world.Events.Advance(practice.Start);
    }

    public void RunInstanceEvents(SimWorld instanceWorld) => Natives.TimelinePreload.Preload(GimmickTimelines, "TopP6AlphaOmega");

    public void Tick(float delta, float elapsed)
    {
        if (gauge.Tick(world.Events.Elapsed)) PushGauge();
    }

    private void Section(P6Practice mechanic) => section = mechanic;

    private bool Covered => practice.Practice == P6Practice.WholePhase || practice.Practice == section;

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
    {
        if (Covered) world.Events.Add(time, action, file, line);
    }

    private void DynamisAt(float time)
    {
        if (Covered) world.Events.Add(time, ApplyDynamis);
        else if (time < practice.Start) fastForward.Dynamis(time);
    }

    private void ThirdBarAt(float time)
    {
        if (Covered) world.Events.Add(time, ReleaseThirdBar);
        else if (time < practice.Start) fastForward.ThirdBar(time);
    }

    private void GaugeFillAt(float time, float units)
    {
        Section(TopP6AlphaOmegaPractice.MechanicAt(time));
        if (Covered) world.Events.Add(time, () => AddGauge(units));
        else if (time < practice.Start) fastForward.Fill(time, units);
    }

    // The gauge, Dynamis and whatever is still owed as the phase would have left them; Alpha
    // Omega already turned as it would have.
    private void PickUpAtPractice()
    {
        facesNorth = practice.Start > CosmoMeteorFacesNorth;
        SpawnAlphaOmega(facesNorth ? MathF.PI : 0f);
        SpawnHelpers();
        fastForward.Run();
        gauge = fastForward.Gauge;
        PushGauge();
        world.Events.Add(SpawnSettles, () =>
        {
            TargetMainTank();
            if (fastForward.DynamisGiven) alphaOmega?.AddStatus(StatusId.CodeMi);
        });
        if (fastForward.DynamisGiven)
            foreach (var member in party.ActiveMembers().ToList())
                member.AddStatus(member is ISimPartyMember { Role: var role } && fastForward.Spark.Contains(role)
                    ? StatusId.SparkOfDynamis
                    : StatusId.BrilliantDynamis);
        else
            GrantQuickeningDynamis();
        foreach (var owed in fastForward.Owed)
            world.Events.Add(MathF.Max(0f, owed.At - world.Events.Elapsed), () => PayOwed(owed));
        DiagnosticLog.Info($"[TopP6AlphaOmega] Practice {practice.Label} from {practice.Start:F2}s: gauge {gauge.Units:F0} (third bar held: {gauge.ThirdBarHeld}), "
            + $"Spark on [{string.Join(",", fastForward.Spark)}], {fastForward.Owed.Count} owed ({string.Join(", ", fastForward.Owed.Select(o => $"{o.Step} {o.Role} at {o.At:F2}"))}).");
    }

    private void PayOwed(TopP6AlphaOmegaFastForward.Pending owed)
    {
        switch (owed.Step)
        {
            case Step.Fill:
                AddGauge(owed.Units);
                break;
            case Step.Dynamis:
                ApplyDynamis();
                break;
            case Step.ThirdBar:
                ReleaseThirdBar();
                break;
            case Step.Press:
                PressUnseen(owed.Role, owed.Kind, owed.Waited);
                break;
            case Step.Land:
                LandUnseen(owed.Role, owed.Kind);
                break;
            case Step.Refund:
                if (party.Get(owed.Role) is { } user) Refund(user, owed.Units);
                break;
        }
    }

    // A press a practice's start still owes lands unseen, after waiting on the gauge as a press does.
    private void PressUnseen(PartyRole role, LimitBreakKind kind, float waited)
    {
        if (gauge.Full)
            world.Events.Add(TopP6AlphaOmegaGauge.LandsAfter(kind), () => LandUnseen(role, kind));
        else if (waited < LimitBreakDuty.Patience)
            world.Events.Add(LimitBreakDuty.RetryEvery, () => PressUnseen(role, kind, waited + LimitBreakDuty.RetryEvery));
    }

    private void LandUnseen(PartyRole role, LimitBreakKind kind)
    {
        if (party.Get(role) is not { } user || !user.IsAlive() || !gauge.Full) return;
        Landed(user, kind, 3, null, null);
    }

    private void Talk(uint textId) => world.Map.BattleTalk(BNpcNameId.AlphaOmega, textId, 6000);

    private void SpawnAlphaOmega(float rotation)
    {
        alphaOmega = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.AlphaOmega,
            NameId: BNpcNameId.AlphaOmega,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Visibility: SpawnVisibility.Visible,
            LayoutId: BNpcLayoutId.AlphaOmega,
            Placement: new Placement(Vector3.Zero, rotation)));
        state.Objects.AlphaOmega = alphaOmega;
    }

    private void SpawnHelpers() => helpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.AlphaOmega, HelperCount);

    private SimCharacter? MainTank => party.Get(PartyRole.MainTank);

    private void TargetMainTank()
    {
        if (MainTank is not { } tank) return;
        alphaOmega?.SetTarget(tank, follow: false);
        if (!holdsHeading && !facesNorth) alphaOmega?.KeepFacing(tank);
    }

    // Cosmo Arrow holds Alpha Omega's heading into its next cast.
    private void BossCast(EnemyAction action)
    {
        if (holdsHeading)
        {
            holdsHeading = false;
            if (!facesNorth) alphaOmega?.KeepFacing(MainTank);
        }
        alphaOmega?.Cast(action, CastLocation);
    }

    private void FaceNorthFromNowOn()
    {
        facesNorth = true;
        alphaOmega?.KeepFacing(null);
        alphaOmega?.SetRotation(MathF.PI);
    }

    private void RaidwideNeedingTankLimitBreak(EnemyAction raidwide) => BossCast(solo ? raidwide with { Effects = [] } : raidwide);

    // Everyone comes out of P5 on three stacks, until Brilliant Dynamis takes their place.
    private void GrantQuickeningDynamis()
    {
        foreach (var member in party.ActiveMembers().ToList())
            member.AddStatus(StatusId.QuickeningDynamis, stacks: 3, overrideStacks: true);
    }

    private void ApplyDynamis()
    {
        alphaOmega?.AddStatus(StatusId.CodeMi);
        foreach (var member in party.ActiveMembers().ToList())
        {
            member.RemoveStatus(StatusId.QuickeningDynamis);
            member.AddStatus(StatusId.BrilliantDynamis);
        }
    }

    private void ClearDynamis()
    {
        foreach (var member in party.ActiveMembers().ToList())
        {
            member.RemoveStatus(StatusId.BrilliantDynamis);
            member.RemoveStatus(StatusId.SparkOfDynamis);
        }
    }

    // On the main tank and on whoever stands farthest.
    private void FlashGale()
    {
        if (solo || alphaOmega is not { } boss) return;
        var mainTank = MainTank is { } tank && tank.IsAlive() ? tank : null;
        foreach (var target in new[] { mainTank, party.Find.Farest(boss.Position) })
            if (target != null) helpers?.Next(boss.Placement())?.Cast(Actions.FlashGale, target);
    }

    private void CosmoArrow(ArrowPattern pattern)
    {
        BossCast(Actions.CosmoArrow);
        holdsHeading = true;
        alphaOmega?.KeepFacing(null);
        var (leading, trailing) = pattern.InFirst ? (CentreCross, OuterBands) : (OuterBands, CentreCross);
        StartArrowLines(leading);
        world.Events.Add(2.01f, () => StartArrowLines(trailing));
        ScheduleArrowRests(leading, cross: pattern.InFirst, firstStep: 0);
        ScheduleArrowRests(trailing, cross: !pattern.InFirst, firstStep: 1);
    }

    private void StartArrowLines((Placement Origin, Vector3 Step)[] lines)
    {
        foreach (var (origin, _) in lines)
        {
            helpers?.Next(origin)?.Cast(Actions.CosmoArrowOmen);
            helpers?.Next(origin)?.Cast(Actions.Inhale);
        }
    }

    private void ScheduleArrowRests((Placement Origin, Vector3 Step)[] lines, bool cross, int firstStep)
    {
        var steps = cross ? 3 : 6;
        for (var k = 0; k < steps; k++)
        {
            var offset = 7.5f + 5f * k;
            foreach (var (origin, step) in lines)
            {
                world.Events.Add(ArrowSteps[firstStep + k], () => ArrowRest(origin, step * offset));
                if (cross) world.Events.Add(ArrowSteps[firstStep + k], () => ArrowRest(origin, -step * offset));
            }
        }
    }

    private void ArrowRest(Placement origin, Vector3 shift)
        => helpers?.Next(new Placement(origin.Position + shift, origin.Rotation))?.Cast(Actions.CosmoArrowLine);

    // Its busters go on the two nearest, the stack on one of the rest. UNVERIFIED: which one.
    private void CosmoDive(int dive)
    {
        if (solo || alphaOmega is not { } boss) return;
        var byDistance = party.ActiveMembers().OrderBy(m => FlatDistance(m.Position, boss.Position)).ToList();
        var tankbuster = dive == 0 ? Actions.CosmoDiveTankbusterOne : Actions.CosmoDiveTankbusterTwo;
        foreach (var target in byDistance.Take(2))
            helpers?.Next(boss.Placement())?.Cast(tankbuster, target);
        var others = byDistance.Skip(2).ToList();
        if (others.Count > 0)
            helpers?.Next(boss.Placement())?.Cast(Actions.CosmoDiveStack, others[state.CosmoDiveStackPicks[dive] % others.Count]);
    }

    private void UnlimitedWaveCannon(ExaflareSweep sweep)
    {
        BossCast(Actions.UnlimitedWaveCannon);
        for (var i = 0; i < ExaflareStarts.Length; i++)
        {
            var octant = sweep.Octant(i);
            world.Events.Add(ExaflareStarts[i], () => LaunchExaflare(octant));
        }
        for (var wave = 0; wave < 6; wave++)
            world.Events.Add(10.033f + 2.005f * wave, DropPuddles);
    }

    private void LaunchExaflare(int octant)
    {
        var heading = -octant * MathF.PI / 4f;
        helpers?.Next(new Placement(OnOctant(octant, 24f), heading))?.Cast(Actions.ExaflareFirst);
        for (var k = 1; k < 7; k++)
        {
            var blast = new Placement(OnOctant(octant, 24f - 8f * k), RestHeading(heading));
            world.Events.Add(11.995f + 1.114f + 0.998f * (k - 1), () => helpers?.Next(blast)?.Cast(Actions.ExaflareRest));
        }
    }

    private static Vector3 OnOctant(int octant, float radius)
    {
        var point = Compass.Point(radius, 45f * octant);
        return new Vector3(point.X, 0f, point.Y);
    }

    // The explosions after a line's first face along its axis, folded into [-pi, 0].
    private static float RestHeading(float heading)
    {
        var folded = MathF.IEEERemainder(heading, MathF.Tau);
        if (folded < -MathF.PI + 0.001f) folded += MathF.Tau;
        return folded > 0.001f ? folded - MathF.PI : folded;
    }

    private void DropPuddles()
    {
        foreach (var member in party.ActiveMembers().ToList())
            helpers?.Next(new Placement(member.Position, 0f))?.Cast(Actions.WaveCannonPuddle);
    }

    private void WaveCannon(int round)
    {
        if (solo) return;
        BossCast(Actions.AlphaOmegaWaveCannon);
        var first = state.ProteanFirstWave[round];
        world.Events.Add(3.03f, () => Proteans(first));
        world.Events.Add(5.035f, () => Proteans(PerRole.All.Except(first).ToList()));
        world.Events.Add(11.36f, () => WildCharge(state.WildChargeTargets[round], round == 0 ? Actions.WaveCannonWildChargeOne : Actions.WaveCannonWildChargeTwo));
    }

    private void Proteans(IReadOnlyList<PartyRole> roles)
    {
        foreach (var role in roles)
            if (party.Get(role) is { } target && target.IsAlive())
                helpers?.Next(new Placement(Vector3.Zero, 0f))?.Cast(Actions.WaveCannonProtean, target);
    }

    private void WildCharge(PartyRole role, EnemyAction wildCharge)
    {
        var target = party.Get(role) is { } t && t.IsAlive() ? t : party.ActiveMembers().FirstOrDefault();
        if (target != null) alphaOmega?.Cast(wildCharge, target);
    }

    private void DropMeteorPuddles()
    {
        meteorPuddleHelpers.Clear();
        foreach (var member in party.ActiveMembers().ToList())
        {
            if (helpers?.Next(new Placement(member.Position, 0f)) is not { } helper) continue;
            helper.Cast(Actions.CosmoMeteorPuddle);
            meteorPuddleHelpers.Add(helper);
        }
    }

    private SimEnemy? PuddleHelper(int index)
        => meteorPuddleHelpers.Count > 0 && meteorPuddleHelpers[index % meteorPuddleHelpers.Count] is { IsActive: true } helper
            ? helper
            : helpers?.Next(new Placement(Vector3.Zero, 0f));

    private void ShowCosmoAdds()
    {
        if (solo) return;
        foreach (var (_, slot) in CometSpots) world.Map.AddEffect(0x00020004, slot);
        foreach (var (_, slot) in MeteorSpots) world.Map.AddEffect(0x00020004, slot);
    }

    private void SpawnCosmoAdds()
    {
        if (solo) return;
        for (var i = 0; i < CometSpots.Length; i++)
            comets[i] = SpawnAdd(BNpcBaseId.CosmoComet, BNpcNameId.CosmoComet, CometSpots[i].Placement);
        for (var i = 0; i < MeteorSpots.Length; i++)
            meteors[i] = SpawnAdd(BNpcBaseId.CosmoMeteor, BNpcNameId.CosmoMeteor, MeteorSpots[i].Placement);
    }

    private SimEnemy? SpawnAdd(uint bnpcBaseId, uint nameId, Placement placement)
        => world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: bnpcBaseId,
            NameId: nameId,
            Level: Level,
            Targetable: true,
            EnemyList: EnemyListMode.Always,
            Visibility: SpawnVisibility.Visible,
            Placement: placement));

    private void KillAdd(SimEnemy? add, byte slot)
    {
        if (!add.IsAlive()) return;
        add!.Defeat();
        world.Events.Add(0.04f, () => world.Map.AddEffect(0x00080004, slot));
    }

    // Any still standing at its enrage takes the whole party with it.
    private static void AddsEnrage(IEnumerable<SimEnemy?> adds)
    {
        foreach (var add in adds)
            if (add.IsAlive()) add!.Cast(Actions.CosmoMeteorEnrage);
    }

    private static void Despawn(IEnumerable<SimEnemy?> adds)
    {
        foreach (var add in adds) add?.Despawn();
    }

    // Four of each round's spreads land a second before the other four.
    private void MeteorSpreads(IReadOnlyList<PartyRole> leading, bool leadingWave)
    {
        if (solo) return;
        var roles = leadingWave ? leading : PerRole.All.Except(leading).ToList();
        for (var j = 0; j < roles.Count; j++)
            if (party.Get(roles[j]) is { } target && target.IsAlive())
                PuddleHelper(leadingWave ? LeadingSpreadHelper + j : j)?.Cast(Actions.CosmoMeteorSpread, target);
    }

    private void MarkFlares()
    {
        if (solo) return;
        foreach (var role in state.FlareTargets)
            party.Get(role)?.AttachLockonVfx(LockonId.OptimizedMeteor);
    }

    // The five without a flare share the stack.
    private void FlaresAndStack()
    {
        if (solo) return;
        if (party.Get(state.StackTarget) is { } stackTarget && stackTarget.IsAlive())
            PuddleHelper(StackHelper)?.Cast(Actions.CosmoMeteorStack, stackTarget);
        for (var k = 0; k < state.FlareTargets.Count; k++)
            if (party.Get(state.FlareTargets[k]) is { } flare && flare.IsAlive())
                PuddleHelper(FirstFlareHelper + k)?.Cast(Actions.CosmoMeteorFlare, flare);
    }

    // Two limit breaks cast together can't both spend one gauge: the second to land finds it short.
    // Anything short of an LB3 breaks the chain of Brilliant Dynamis refunds the later LB3s run on.
    private void OnLimitBreakLanded(LimitBreakLanding landing)
    {
        if (gauge.Units < landing.Level * TopP6AlphaOmegaGauge.BarUnits)
        {
            DiagnosticLog.Info($"[TopP6AlphaOmega] {landing.Role}'s {Natives.Data.ActionName(landing.ActionId)} (LB{landing.Level}) landed on a short gauge ({gauge.Units:F0}) and does nothing.");
            PushGauge();
            return;
        }
        Landed(landing.User, KindOf(landing.ActionId), landing.Level, landing.ActionId, landing.Aim);
        if (landing.Level < 3)
            party.WipeAllPlayers(landing.ActionId, "Previous LB was not an LB3, you did not wait for it to become an LB3");
    }

    private static LimitBreakKind KindOf(uint actionId) => Natives.Data.Action(actionId) switch
    {
        { CastSeconds: <= 0f } => LimitBreakKind.Tank,
        { TargetArea: true } => LimitBreakKind.Caster,
        { CanTargetSelf: true } => LimitBreakKind.Healer,
        { CastType: CastType.Rectangle or CastType.Rectangle2 } => LimitBreakKind.PhysRanged,
        _ => LimitBreakKind.Melee,
    };

    // Spends the bars of its level; a Brilliant Dynamis holder gets those back and turns to Spark
    // of Dynamis. Only an LB3 does what the mechanics ask of one.
    private void Landed(SimCharacter user, LimitBreakKind kind, int level, uint? actionId, LimitBreakAim? aim)
    {
        DiagnosticLog.Info($"[TopP6AlphaOmega] {(user as ISimPartyMember)?.Role}'s {kind} LB{level} landed{(aim is { } a ? $", aimed from ({a.Origin.X:F2},{a.Origin.Z:F2}) heading {a.Heading:F3}{(a.Location is { } at ? $" at ({at.X:F2},{at.Z:F2})" : "")}" : " unseen")}.");
        var bars = level * TopP6AlphaOmegaGauge.BarUnits;
        SpendGauge(bars);
        if (level == 3 && kind == LimitBreakKind.Healer) LiftMagicNumbers();
        if (level == 3 && actionId is { } id && aim is { } landedAim) BreakCosmoAdds(id, kind, landedAim, user);
        world.Events.Add(TopP6AlphaOmegaGauge.RefundDelay(kind), () => Refund(user, bars));
    }

    private void Refund(SimCharacter user, float bars)
    {
        if (!user.IsAlive() || !user.HasStatus(StatusId.BrilliantDynamis)) return;
        AddGauge(bars);
        user.RemoveStatus(StatusId.BrilliantDynamis);
        user.AddStatus(StatusId.SparkOfDynamis);
    }

    private void LiftMagicNumbers()
    {
        foreach (var member in party.ActiveMembers().ToList())
            member.RemoveStatus(StatusId.MagicNumber);
    }

    // A DPS LB3 reaches the adds its area touches as it lands: a caster's circle where it was placed
    // kills the comets, a physical ranged one's line from its user finishes the meteors. UNVERIFIED:
    // whether the line alone finishes a meteor the caster's missed.
    private void BreakCosmoAdds(uint actionId, LimitBreakKind kind, LimitBreakAim aim, SimCharacter user)
    {
        if (kind == LimitBreakKind.Caster && aim.Location is { } centre)
        {
            var circle = new AoeQuery(actionId, new Placement(centre, aim.Heading));
            for (var i = 0; i < comets.Length; i++)
            {
                if (!Reaches(circle, comets[i])) continue;
                var (comet, slot) = (comets[i], CometSpots[i].Slot);
                world.Events.Add(CometsFallAfter + CometFallStep * i, () => KillAdd(comet, slot));
            }
        }
        else if (kind == LimitBreakKind.PhysRanged)
        {
            var line = new AoeQuery(actionId, new Placement(aim.Origin, aim.Heading), casterHitboxRadius: user.HitboxRadius);
            for (var i = 0; i < meteors.Length; i++)
            {
                if (!Reaches(line, meteors[i])) continue;
                var (meteor, slot) = (meteors[i], MeteorSpots[i].Slot);
                world.Events.Add(MeteorsFallAfter[i], () => KillAdd(meteor, slot));
            }
        }
    }

    private static bool Reaches(AoeQuery area, SimEnemy? add)
        => add.IsAlive() && area.SignedDistance(add!.Position) is { } edge && edge <= add.HitboxRadius;

    private void ReleaseThirdBar()
    {
        gauge.ReleaseThirdBar();
        PushGauge();
    }

    private void SpendGauge(float units)
    {
        gauge.Spend(units, world.Events.Elapsed);
        PushGauge();
    }

    private void AddGauge(float units)
    {
        gauge.Add(units);
        PushGauge();
    }

    private void PushGauge() => party.LimitBreak.Set(gauge.Units / TopP6AlphaOmegaGauge.BarUnits);

    private static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new TopP6AlphaOmegaAiReplayStateMessage(s.Practice, s.Arrows.Select(a => a.InFirst).ToArray(),
                s.Exaflares.Select(e => e.StartOctant).ToArray(), s.Exaflares.Select(e => e.Turn).ToArray(), s.FlareTargets.ToArray(),
                s.LeftDiveTank, s.MeteorMiddleHealer, s.WaveCannonInvulns[0], s.CosmoMemoryTank, s.MagicNumber1Healer, s.FirstMelee,
                s.EnrageMelee, s.Reactions.ToArray())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP6AlphaOmegaAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP6AlphaOmegaState.FromNetworkReplay(msg.Practice, msg.ArrowsInFirst, msg.ExaflareStarts, msg.ExaflareTurns, msg.FlareTargets,
                msg.LeftDiveTank, msg.MeteorMiddleHealer, msg.FirstWaveCannonInvuln, msg.CosmoMemoryTank, msg.MagicNumber1Healer,
                msg.FirstMelee, msg.EnrageMelee, msg.Reactions) is not { } shadowState)
            return null;
        ((IScenarioAi<TopP6AlphaOmegaState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }

    public void RefreshLiveHandles(object shadowState, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowState is TopP6AlphaOmegaState shadow)
            shadow.Objects.AlphaOmega ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.AlphaOmega);
    }
}

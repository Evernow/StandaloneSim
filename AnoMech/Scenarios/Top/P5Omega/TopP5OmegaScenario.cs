using AnoMech.Core.Native.Interfaces;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using static AnoMech.Scenarios.Top.TopConstants;
using Actions = AnoMech.Scenarios.Top.TopActions;

namespace AnoMech.Scenarios.Top.P5Omega;

public sealed class TopP5OmegaScenario : IMultiplayerReplayable
{
    public string Name => "Omega";
    public IPhase Phase => TopZone.P5;
    public bool SupportsSolo => true;
    public bool SupportsMultiplayer => true;
    public float BgmSecondsAtStart => 190.62f;

    private SimWorld world = null!;
    private SimParty party = null!;

    TopP5OmegaState state = null!;
    private HelloWorldFailures helloWorldFailures = null!;
    private SimEnemy? omegaM, finalOmega;
    private SimCharacter? bossTarget;
    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly TopP5OmegaSettingsWindow settingsWindow = new();

    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP5OmegaAi()];

    // Exposed so MultiplayerManager can read the AI-relevant subset after a host Start and
    // broadcast it -- see UmadP3BlackHoleScenario.LastState for the pattern.
    public TopP5OmegaState? LastState { get; private set; }

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = worldParam.Party;
        state = new TopP5OmegaState(world.Rng, world.Party, settingsWindow.Overrides);
        LastState = state;
        omegaM = finalOmega = null;
        bossTarget = null;
        helloWorldFailures = new HelloWorldFailures(world, () => omegaM);
        var solo = selectedAi is null;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP5OmegaState>)AiStrats[idx]).Run(state, world);


        Run_Omega_M_4000A63C(solo);
        Run_Omega_F_4000A72A();
        if(!solo) Run_Omega_4000A72E();
        Run_Omega_4000A72F(solo);
        Run_Omega_4000A40B_1();
        Run_Omega_F_4000A40B_2(solo);
        if(!solo) Run_Omega_4000A409_1();
        Run_InstanceEvents();
        if (!solo) Run_OtherDebuffs();
    }

    public void RunInstanceEvents(SimWorld instanceWorld)
    {
        Natives.TimelinePreload.Preload(HelperHitTimelines, "TopP5Omega");
        instanceWorld.Events.Add(97.04f, instanceWorld.SilenceBgm);
    }

    // The gimmick rows the helpers' Hello World, monitor and Blaster hits play.
    private static readonly (ushort Id, string Key)[] HelperHitTimelines =
    [
        (10726, "mon_sp/gimmick/z3oz_boss_gimmick14"),
        (10727, "mon_sp/gimmick/z3oz_boss_gimmick15"),
        (10728, "mon_sp/gimmick/z3oz_boss_gimmick16"),
        (6738, "mon_sp/gimmick/z3of_boss_gimmick06"),
        (10713, "mon_sp/gimmick/z3oz_boss_gimmick01"),
        (1378, "mon_sp/gimmick/monster_hanyou_hitclip_nomi_saisoku"),
    ];

    private void Run_InstanceEvents()
    {
        world.Events.Add(30.96f, () => Natives.Director.ProcessDirectorUpdate(0x80000004U, 0x1517U));
    }

    private void Run_OtherDebuffs()
    {
        world.Events.Add(0.5f, () =>
        {
            party.ForEachActive(member => member.AddStatus(StatusId.QuickeningDynamis, stacks: 1));
            state.DoubleDynamicTargets.ForEach(member => member.AddStatus(StatusId.QuickeningDynamis, stacks: 1));
        });
        world.Events.Add(9.21f, () =>
        {
            ushort[] statuses1 = [StatusId.HelloNearWorld, StatusId.HelloDistantWorld, StatusId.HelloNearWorld, StatusId.HelloDistantWorld];
            float[] durations = [32f, 32f, 50f, 50f];
            ushort[] statuses2 = [StatusId.FirstInLine, StatusId.FirstInLine, StatusId.SecondInLine, StatusId.SecondInLine];
            state.HelloWorldTargets.ForEach((i, member) =>
            {
               member.AddStatus(statuses1[i], durations[i]);
               member.AddStatus(statuses2[i]);
            });
        });
        world.Events.Add(41.16f, () =>
        {
            state.HelloWorldTargets.Get(0)?.RemoveStatus(StatusId.FirstInLine);
            state.HelloWorldTargets.Get(1)?.RemoveStatus(StatusId.FirstInLine);
        });
        world.Events.Add(59.18f, () =>
        {
            state.HelloWorldTargets.Get(2)?.RemoveStatus(StatusId.SecondInLine);
            state.HelloWorldTargets.Get(3)?.RemoveStatus(StatusId.SecondInLine);
        });
    }

    public void OnActionResolved(ActionResolved resolved) => helloWorldFailures.OnActionResolved(resolved);
    public void OnStatusLost(StatusLost lost) => helloWorldFailures.OnStatusLost(lost);
    public void OnStatusAdded(StatusAdded added) => helloWorldFailures.OnStatusAdded(added);

    public void Tick(float delta, float elapsed)
    {
    }

    private void Run_Omega_M_4000A63C(bool solo)
    {
        world.Events.Add(0, () => omegaM = world.SpawnEnemy(new EnemySpawnConfig(InitialModeAttributeFlags: 0x32, BNpcBaseId: BNpcBaseId.OmegaMDynamis, NameId: BNpcNameId.OmegaMDynamis, Level: 90, Targetable: true, EnemyList: EnemyListMode.Always, Visibility: SpawnVisibility.Visible, LayoutId: BNpcLayoutId.OmegaMDynamis, Placement: new Placement(new Vector3(-000f, -0.000f, 0.000f), MathF.PI))));
        world.Events.Add(0.5f, () =>
        {
            omegaM?.AddStatusParam(StatusId.OmegaF, 492);
            if (omegaM is not null) omegaM.HelperName = BNpcNameId.OmegaFDynamis;
            omegaM?.SetModelState(0xB);
        });
        world.Events.Add(1.06f, () => world.Map.BattleTalk(BNpcNameId.OmegaFDynamis, BattleTalkId.BeginHypothesis, 6000));
        world.Events.Add(1.15f, () => omegaM?.Cast(Actions.RunMiOmegaVersion));
        var target = party.Get(PartyRole.MainTank) ?? party.Get(party.PlayerRole);
        bossTarget = target;
        world.Events.Add(6f, () => omegaM?.Follow(target));
        world.Events.Add(6.60f, () => AutoAttack(2.7f));
        world.Events.Add(9.68f, () => AutoAttack(0.1f));
        world.Events.Add(12.72f, () => AutoAttack(0.1f));
        world.Events.Add(15.77f, () => AutoAttack(0.1f));
        world.Events.Add(18.73f, () => AutoAttack(0.1f));
        world.Events.Add(21.82f, () => AutoAttack(0.1f));
        world.Events.Add(24.84f, () => AutoAttack(0.1f));
        world.Events.Add(27.83f, () => AutoAttack(0.1f));
        world.Events.Add(30.89f, () => AutoAttack(0.1f));
        world.Events.Add(31.54f, () => omegaM?.Follow());
        world.Events.Add(31.54f, () => omegaM?.SetTargetable(false));
        world.Events.Add(31.63f, () => omegaM?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(59.40f, () => omegaM?.SetPosition(new Placement(new Vector3(0.000f, 0.000f, 0.000f), 3.142f)));
        world.Events.Add(59.49f, () => omegaM?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(63.59f, () => omegaM?.SetTargetable(true));
        if (!solo)
        {
            world.Events.Add(67.73f, CastSolarRay);
            world.Events.Add(73.00f, SwapToOffTank);
            world.Events.Add(75.94f, CastSolarRayFollowUp);
            world.Events.Add(80.01f, () => AutoAttack(0.1f));
        }
        world.Events.Add(82.73f, LowerArenaEdge);
        world.Events.Add(82.86f, () => omegaM?.Cast(ActionId.Teleport7b43, Vector3.Zero, animationLock: 1.1f));
        world.Events.Add(84.16f, () => omegaM?.SetRotation(0f));
        world.Events.Add(84.20f, () => world.Map.BattleTalk(BNpcNameId.OmegaFDynamis, BattleTalkId.EvaluationFailed, 6000));
        world.Events.Add(84.29f, () => omegaM?.Cast(ActionId.BlindFaith, animationLock: 2.1f));
        world.Events.Add(94.27f, () => omegaM?.SetTargetable(false));
        world.Events.Add(94.36f, () => omegaM?.CastFromHelper(Actions.BlindFaith, at: new Placement(Vector3.Zero, 0f)));
    }

    // Any of its three swings.
    private void AutoAttack(float animationLock)
    {
        if (omegaM is not { IsActive: true, IsCasting: false } || bossTarget is not { } target || !target.IsAlive()) return;
        omegaM.SetTarget(target, follow: false);
        omegaM.Cast(ActionId.Unknown7c02, target, animationLock, (byte)world.Stream("omega-autos").NextInt(3));
    }

    private void CastSolarRay()
    {
        if (omegaM is not { IsActive: true } || bossTarget is not { } target || !target.IsAlive()) return;
        omegaM.SetTarget(target, follow: false);
        omegaM.Face(target);
        target.AttachLockonVfx(LockonId.SolarRay);
        omegaM.Cast(Actions.SolarRay, target);
    }

    private void SwapToOffTank()
    {
        if (party.Get(PartyRole.OffTank) is { } offTank && offTank.IsAlive()) bossTarget = offTank;
        if (omegaM is not { IsActive: true } || bossTarget is not { } target) return;
        omegaM.SetTarget(target, follow: false);
        omegaM.Face(target);
    }

    private void CastSolarRayFollowUp()
    {
        if (omegaM is not { IsActive: true } || bossTarget is not { } target || !target.IsAlive()) return;
        omegaM.Cast(Actions.SolarRayFollowUp, target);
    }

    // The edge comes down ahead of the closing knockback, and with it the death wall.
    private void LowerArenaEdge()
    {
        world.Map.AddEffect(0x00080004, 0x00);
        world.LowerArenaBoundary();
    }

    private void Run_Omega_F_4000A72A()
    {
        uint[] bNpcBaseIds = [BNpcBaseId.OmegaFDynamis, BNpcBaseId.OmegaM_3D69, BNpcBaseId.OmegaFDynamis, BNpcBaseId.OmegaM_3D69];
        uint[] bNpcNameIds = [BNpcNameId.OmegaFDynamis, BNpcNameId.OmegaMDynamis, BNpcNameId.OmegaFDynamis, BNpcNameId.OmegaMDynamis];
        uint[] layoutIds = [BNpcLayoutId.OmegaFDynamis, BNpcLayoutId.OmegaM_3D69, BNpcLayoutId.OmegaFDynamis, BNpcLayoutId.OmegaM_3D69];
        float[] timeOffset = [-3.95f, -3.95f, 0f, 0f];
        for (var i = 0; i < 4; i++)
        {
            var baseId = bNpcBaseIds[i];
            var nameId = bNpcNameIds[i];
            var layoutId = layoutIds[i];
            var attack = state.OmegaAttacks[i];
            var direction = state.AttackDirections[i];
            var offset = timeOffset[i];
            SimEnemy? omega_F_4000A72A = null;
            world.Events.Add(1.39f, () => omega_F_4000A72A = world.SpawnEnemy(new EnemySpawnConfig(InitialModeAttributeFlags: 0x10, BNpcBaseId: baseId, NameId: nameId, Level: 90, Targetable: false, EnemyList: EnemyListMode.OnlyWhenVisible, Visibility: SpawnVisibility.HiddenUntilShown, LayoutId: layoutId, Placement: direction.Apply(new Placement(new Vector3(0,  0, -10f), 0)))));
            if (attack.AttributeFlags != 0x10)
                world.Events.Add(9.21f, () =>
                {
                    omega_F_4000A72A?.SetModeAttributeFlags(attack.AttributeFlags);
                    omega_F_4000A72A?.SetModelState(0x4);
                });
            world.Events.Add(15.30f + offset, () => omega_F_4000A72A?.PlayActionTimeline(ActionTimelineId.WarpEnd));
            world.Events.Add(26.96f + offset, () => omega_F_4000A72A?.Cast(attack.Action));
            world.Events.Add(31.63f, () => omega_F_4000A72A?.PlayActionTimeline(ActionTimelineId.WarpStart));
            world.Events.Add(33.83f, () => omega_F_4000A72A?.Despawn());
        }
    }



    private void Run_Omega_4000A72E()
    {
        SimEnemy? omega_4000A72E = null;
        SimTether? tether1 = null;
        SimTether? tether2 = null;
        var placement =state.BettleSpawnDirection.Apply(new Placement(new Vector3(0.000f, 0.000f, -20.000f), 0));
        world.Events.Add(1.39f, () => omega_4000A72E = world.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: BNpcBaseId.BeetleHelper, NameId: BNpcNameId.OmegaBeetle, Level: 90, Targetable: false, EnemyList: EnemyListMode.OnlyWhenVisible, Visibility: SpawnVisibility.HiddenUntilShown, LayoutId: BNpcLayoutId.BeetleHelper, Placement: placement)));
        world.Events.Add(41.29f, () => omega_4000A72E?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(45.35f, () => tether1 = world.Tether(End.Passable(state.BlasterTetherTargets.Get(0)), omega_4000A72E, TetherId.PassableTether));
        world.Events.Add(45.35f, () => tether2 = world.Tether(End.Passable(state.BlasterTetherTargets.Get(1)), omega_4000A72E, TetherId.PassableTether));
        world.Events.Add(45.43f, () => omega_4000A72E?.Cast(ActionId.OmegaBlaster, animationLock: 0.2f));
        world.Events.Add(57.53f, () => omega_4000A72E?.Cast(ActionId.BlasterEffect, animationLock: 3.1f));
        world.Events.Add(60.65f, () => omega_4000A72E?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(63.07f, () => omega_4000A72E?.Despawn());
        
        for (int index = 0; index < 2; index++)
        {
            var i = index;
            world.Events.Add(57.58f, () =>
            {
                var tether = i == 0 ? tether1 : tether2;
                if (tether?.A == null) return;
                if (tether.A.IsAlive()) omega_4000A72E?.CastFromHelper(Actions.Blaster, tether.A, at: placement);
                tether.Despawn();
            });
        }
    }

    private void Run_Omega_4000A72F(bool solo)
    {
        var waveCannonId = state.FirstWaveCannonFront ? ActionId.OmegaDiffuseWaveCannonFront : ActionId.OmegaDiffuseWaveCannonSides;
        var repCannonId = state.FirstWaveCannonFront ? ActionId.OmegaDiffuseWaveCannonRepeatSides : ActionId.OmegaDiffuseWaveCannonRepeatFront;
        world.Events.Add(1.39f, () => finalOmega = world.SpawnEnemy(new EnemySpawnConfig(BNpcBaseId: BNpcBaseId.FinalHelper, NameId: BNpcNameId.OmegaFinal, Level: 90, Targetable: false, EnemyList: EnemyListMode.OnlyWhenVisible, Visibility: SpawnVisibility.HiddenUntilShown, LayoutId: BNpcLayoutId.FinalHelper, Placement: new Placement(new Vector3(0.000f, -0.000f, 0.000f), 3.140f))));
        world.Events.Add(11.34f, () => finalOmega?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(15.48f, () => finalOmega?.Cast(waveCannonId, animationLock: 4.1f));
        world.Events.Add(27.54f, () => finalOmega?.Cast(repCannonId, animationLock: 3.1f));
        if (solo) return;
        world.Events.Add(31.68f, () => finalOmega?.Cast(state.MonitorSide.ActionId, animationLock: 3.1f));
        world.Events.Add(44.81f, () => finalOmega?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(47.13f, () => finalOmega?.Despawn());
    }

    private void Run_Omega_4000A40B_1()
    {
        float[] timeOffset = [0f, 0f, 4f, 4f];
        float[] orientations = state.FirstWaveCannonFront
            ? [0, MathF.PI, MathF.PI / 2, -MathF.PI / 2]
            : [MathF.PI / 2, -MathF.PI / 2, 0, MathF.PI];
        
        for(var i = 0; i < 4; i++)
        {
            var offset = timeOffset[i];
            var orientation = orientations[i];
            world.Events.Add(23.58f + offset, () => finalOmega?.CastFromHelper(Actions.DiffuseWaveCannon, at: new Placement(Vector3.Zero, orientation)));
        }
    }

    private void Run_Omega_4000A409_1()
    {
        world.Events.Add(41.74f, () =>
        {
            // Every target is picked before the first circle lands, so a death can't change the later picks.
            var source = new Placement(new(0, 0, 0), MathF.PI);
            foreach (var target in party.Find.OnSide(source, state.MonitorSide.Mul))
                finalOmega?.CastFromHelper(Actions.OversampledWaveCannon, target, at: source);
        });
    }


    private void Run_Omega_F_4000A40B_2(bool solo)
    {
        var firstLegs = state.OmegaAttacks[0] == OmegaAttack.Legs;
        var secondLegs = state.OmegaAttacks[2] == OmegaAttack.Legs;
        EnemyAction?[] superliminalSteel =
        [
            firstLegs ? Actions.SuperliminalSteelR : null, firstLegs ? Actions.SuperliminalSteelL : null,
            secondLegs ? Actions.SuperliminalSteelR : null, secondLegs ? Actions.SuperliminalSteelL : null,
            null, null,
        ];
        Vector3[] superliminalTargets = [Geometry.LegsSideTargetR, Geometry.LegsSideTargetL, Geometry.LegsSideTargetR, Geometry.LegsSideTargetL, default, default];
        Direction[] superliminalDirections = [state.AttackDirections[0], state.AttackDirections[0], state.AttackDirections[2], state.AttackDirections[2], Direction.N, Direction.N];
        float[] superliminalOffset = [-4f, -4f, 0, 0, 0, 0];
        float[] dynamisOffsets = [0, 0, 1, 1, 2, 2, 3, 3];
        var near1 = helloWorldFailures.Chain(state.HelloWorldTargets[0], true);
        var far1 = helloWorldFailures.Chain(state.HelloWorldTargets[1], false);
        var near2 = helloWorldFailures.Chain(state.HelloWorldTargets[2], true);
        var far2 = helloWorldFailures.Chain(state.HelloWorldTargets[3], false);

        for (int i = 0; i < 6; i++)
        {
            var offset = superliminalOffset[i];
            var direction = superliminalDirections[i];
            var steel = superliminalSteel[i];
            var target = superliminalTargets[i];
            var chain1 = i % 2 == 0 ? near1 : far1;
            var chain2 = i % 2 == 0 ? near2 : far2;
            var dynamisOffset = dynamisOffsets[i];

            if (steel != null)
                world.Events.Add(26.96f + offset, () => omegaM?.CastFromHelper(steel, direction.Apply(target), at: direction.Apply(Geometry.LegsSideHelperPlacement)));

            if(solo) continue;
            world.Events.Add(41.25f + dynamisOffset, () => chain1.CastSpell(omegaM));
            world.Events.Add(59.27f + dynamisOffset, () => chain2.CastSpell(omegaM));
        }
    }

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s ? new TopP5OmegaAiReplayStateMessage(
            s.HelloWorldTargets.List, s.DoubleDynamicTargets.List, s.MonitorTargets.List, s.HelloWorld1JumpOrder.List,
            s.AttackDirections.Select(d => d.RadiansFromNorth).ToArray(), s.OmegaAttacks.ToArray(),
            s.BettleSpawnDirection.RadiansFromNorth, s.FirstWaveCannonFront, s.MonitorSide == MonitorSide.Left,
            s.HelloWorld2.ToArray())
        : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP5OmegaAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP5OmegaState.FromNetworkReplay(
                replayWorld.Party, msg.HelloWorldTargets, msg.DoubleDynamicTargets, msg.MonitorTargets, msg.HelloWorld1JumpOrder,
                msg.AttackDirectionsRadians, msg.OmegaAttacks, msg.BettleSpawnDirectionRadians, msg.FirstWaveCannonFront,
                msg.MonitorIsLeft, msg.HelloWorld2) is not { } shadowState) return null;
        ((IScenarioAi<TopP5OmegaState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }
}

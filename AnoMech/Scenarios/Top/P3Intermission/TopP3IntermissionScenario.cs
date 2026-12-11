using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Top.TopConstants;
using Actions = AnoMech.Scenarios.Top.TopActions;

namespace AnoMech.Scenarios.Top.P3Intermission;

// From P2's kill to Final Omega turning targetable. Nobody heals, and any hit a player should not
// take kills them: a ring, a hand, the void zone, someone else's spread, a second hit, a stack
// taken alone.
public sealed class TopP3IntermissionScenario : IMultiplayerReplayable
{
    public string Name => "Intermission";
    public IPhase Phase => TopZone.P3Intermission;
    public bool SupportsMultiplayer => true;
    public bool UsesZoneHelperPool => false;
    public float BgmSecondsAtStart => 142.91f;
    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP3IntermissionAi(automarkers: true), new TopP3IntermissionAi(automarkers: false)];
    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;

    private readonly TopP3IntermissionSettingsWindow settingsWindow = new();

    private static readonly Placement Centre = new(Vector3.Zero, MathF.PI);
    private static readonly Vector3 NorthOmegaSpot = new(0f, 0f, -10f);
    private const float ArmRadius = 14f;
    private const float DebuffSeconds = 19f;
    private const float GlideSeconds = 0.71f;
    private const float VoidzoneRadius = 6f;
    // UNVERIFIED: how long the void zone takes to kill.
    private const float VoidzoneKillDelay = 0.49f;
    private const uint VoidzoneEntityId = 0x4000EC00u;
    private const uint VoidzoneArg2 = (0x50u << 16) | 0x3u;
    private const uint VoidzoneOff = 7;
    private const int HelperCount = 16;

    // The helpers' gimmick rows (Superfluid's animation, the Wave Repeaters, the Sniper Cannons) and
    // the show timeline Final Omega's MergeEnd plays, the only thing that brings it into view.
    private static readonly (ushort Id, string Key)[] PreloadedTimelines =
    [
        (6758, "mon_sp/gimmick/z3of_boss_gimmick17"),
        (10715, "mon_sp/gimmick/z3oz_boss_gimmick03"),
        (10716, "mon_sp/gimmick/z3oz_boss_gimmick04"),
        (10717, "mon_sp/gimmick/z3oz_boss_gimmick05"),
        (10718, "mon_sp/gimmick/z3oz_boss_gimmick06"),
        (6728, "mon_sp/gimmick/z3of_boss_gimmick01"),
        (6730, "mon_sp/gimmick/z3of_boss_gimmick02"),
        (4561, "mon_sp/m0515/show/mon_sp001"),
    ];

    private SimWorld world = null!;
    private SimParty party = null!;
    private TopP3IntermissionState state = null!;
    private ScenarioHelperPool? helpers;
    private ScenarioHelperPool? omegaFHelper;
    private SimEnemy? centreOmega;
    private SimEnemy? northOmega;
    private SimEnemy? finalOmega;
    private SimEventObject? voidzone;
    private readonly SimEnemy?[] arms = new SimEnemy?[6];
    private SimCharacter? armsTarget;
    private readonly HashSet<SimCharacter> doomed = [];
    private readonly HashSet<SimCharacter> jumpVictims = [];
    private float glideStart;
    private bool gliding;
    private bool voidzoneActive;

    public TopP3IntermissionState? LastState { get; private set; }

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = worldParam.Party;
        state = new TopP3IntermissionState(world.Rng, party, settingsWindow.Overrides);
        LastState = state;
        helpers = null;
        omegaFHelper = null;
        centreOmega = null;
        northOmega = null;
        finalOmega = null;
        voidzone = null;
        Array.Clear(arms);
        armsTarget = null;
        doomed.Clear();
        jumpVictims.Clear();
        gliding = false;
        voidzoneActive = false;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP3IntermissionState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0f, SpawnP2Omegas);
        world.Events.Add(0f, SpawnHelpers);
        world.Events.Add(0.10f, TakeDownedForms);
        // Once the engine has surely created both; a cast or ActorControl sent before that is dropped.
        world.Events.Add(0.50f, ShowDownedModels);
        world.Events.Add(0.50f, () => northOmega?.Cast(Actions.LaserShower));
        world.Events.Add(0.68f, StopLaserShower);
        world.Events.Add(0.77f, () => northOmega?.Cast(ActionId.DieF, animationLock: 2.1f));
        world.Events.Add(2.24f, () => omegaFHelper?.At(0, new Placement(NorthOmegaSpot, 0f))?.Cast(ActionId.SuperfluidAnimationF, animationLock: 2.1f));
        world.Events.Add(2.42f, TurnSuperfluid);
        world.Events.Add(2.82f, () => northOmega?.Cast(ActionId.Unknown7b17, animationLock: 4.1f));
        world.Events.Add(3.45f, () => northOmega?.SetModelState(0x0B));
        world.Events.Add(6.97f, () => world.Map.BattleTalk(BNpcNameId.OmegaIntermission, BattleTalkId.ImitationOfMortalForm, 5000));
        world.Events.Add(7.19f, SpawnFinalOmega);
        world.Events.Add(7.19f, SpawnArms);
        world.Events.Add(10.00f, () => world.Map.AddEffect(0x00200010, 0x01));
        world.Events.Add(10.00f, ApplyDebuffs);
        world.Events.Add(10.09f, CastWaveRepeaterCircle);
        world.Events.Add(10.09f, MergeIntoTheCentre);
        world.Events.Add(10.71f, StartGlide);
        world.Events.Add(11.20f, () => centreOmega?.FadeOut());
        world.Events.Add(13.03f, () => world.Map.BattleTalk(BNpcNameId.OmegaIntermission, BattleTalkId.ReconfigurationSequence, 5000));
        world.Events.Add(13.08f, () => PlaceArms(0));
        world.Events.Add(13.12f, () => northOmega?.Cast(ActionId.IntermissionMergeStart, animationLock: 3.1f));
        world.Events.Add(13.13f, () => RevealArms(0));
        world.Events.Add(13.75f, () => northOmega?.SetModelState(0x1B));
        world.Events.Add(14.21f, () => TargetWithArms(0));
        world.Events.Add(16.06f, () => PlaceArms(1));
        world.Events.Add(16.06f, SpawnVoidzone);
        world.Events.Add(16.15f, () => finalOmega?.Cast(ActionId.IntermissionMergeEnd, animationLock: 3.1f));
        world.Events.Add(16.15f, () => northOmega?.FadeOut());
        world.Events.Add(16.17f, () => RevealArms(1));
        world.Events.Add(17.16f, () => CastWaveRepeaterRing(Actions.WaveRepeater2));
        world.Events.Add(17.28f, () => TargetWithArms(1));
        world.Events.Add(18.23f, CastWaveRepeaterCircle);
        world.Events.Add(19.09f, () => world.Map.BattleTalk(BNpcNameId.OmegaIntermission, BattleTalkId.BlipBloopBleep, 5000));
        world.Events.Add(19.09f, () => world.Map.AddEffect(0x00020004, 0x0B));
        world.Events.Add(19.09f, () => world.Map.AddEffect(0x00080004, 0x0A));
        world.Events.Add(19.21f, () => CastWaveRepeaterRing(Actions.WaveRepeater3));
        world.Events.Add(21.10f, () => world.Map.AddEffect(0x04000004, 0x01));
        world.Events.Add(21.27f, () => CastWaveRepeaterRing(Actions.WaveRepeater4));
        world.Events.Add(22.07f, () => world.Map.SetWeather(79, transition: 0.1f));
        world.Events.Add(25.15f, () => CastColossalBlows(0));
        world.Events.Add(25.31f, () => CastWaveRepeaterRing(Actions.WaveRepeater2));
        world.Events.Add(27.15f, () => world.Map.BattleTalk(BNpcNameId.OmegaFinal, BattleTalkId.ExperimentConcluded, 6000));
        world.Events.Add(27.36f, () => CastWaveRepeaterRing(Actions.WaveRepeater3));
        world.Events.Add(27.67f, () => CastColossalBlows(1));
        world.Events.Add(29.11f, FireSniperCannons);
        world.Events.Add(29.21f, () => ArmsLeave(0));
        world.Events.Add(29.42f, () => CastWaveRepeaterRing(Actions.WaveRepeater4));
        world.Events.Add(29.59f, () => ArmsDropTarget(0));
        world.Events.Add(31.60f, EndVoidzone);
        world.Events.Add(31.76f, () => ArmsLeave(1));
        world.Events.Add(32.64f, () => ArmsDropTarget(1));
        world.Events.Add(33.18f, () => finalOmega?.SetTargetable(true));
        world.Events.Add(34.09f, () => finalOmega?.KeepFacing(party.Get(PartyRole.MainTank)));
        world.Events.Add(34.20f, () => finalOmega?.SetVisibleInEnemyList(true));
        world.Events.Add(34.60f, TargetMainTank);
    }

    public void RunInstanceEvents(SimWorld instanceWorld)
    {
        Natives.TimelinePreload.Preload(PreloadedTimelines, "TopP3Intermission");
        instanceWorld.Events.Add(13.03f, () => instanceWorld.SwitchBgm(BgmId.TopP3));
    }

    public void Tick(float delta, float elapsed)
    {
        GlideIntoTheCentre();
        KillInVoidzone();
    }

    // P2's two Omegas as P2 ends: the one downed first at the centre, the other at north, still
    // in Omega-F's form until its kill plays out, and still targetable and casting P2's enrage
    // until the kill registers.
    private void SpawnP2Omegas()
    {
        centreOmega = SpawnP2Omega(BNpcBaseId.OmegaF, BNpcLayoutId.OmegaF, Vector3.Zero, 0x31, targetable: false);
        northOmega = SpawnP2Omega(BNpcBaseId.OmegaM, BNpcLayoutId.OmegaM, NorthOmegaSpot, 0x10, targetable: true);
    }

    private SimEnemy? SpawnP2Omega(uint baseId, uint layoutId, Vector3 position, byte modeAttributeFlags, bool targetable) => world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: baseId, NameId: BNpcNameId.OmegaM_1DD3, Level: Level, Targetable: targetable,
        EnemyList: EnemyListMode.Never, InitialModeAttributeFlags: modeAttributeFlags, LayoutId: layoutId,
        Placement: new Placement(position, 0f)));

    private void SpawnHelpers()
    {
        helpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaFinal, HelperCount);
        omegaFHelper = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaF, 1);
    }

    private void TakeDownedForms()
    {
        centreOmega?.AddStatus(StatusId.Superfluid, stacks: 493, overrideStacks: true);
        northOmega?.AddStatus(StatusId.OmegaF, stacks: 491, overrideStacks: true);
        ShowDownedModels();
    }

    private void ShowDownedModels()
    {
        centreOmega?.SetModelState(0x0B);
        northOmega?.SetModelState(0x0B);
    }

    private void StopLaserShower()
    {
        northOmega?.CancelCast(CastCancelReason.Cancelled);
        northOmega?.SetTargetable(false);
    }

    private void TurnSuperfluid()
    {
        northOmega?.SetModelState(0x05);
        northOmega?.RemoveStatus(StatusId.OmegaF);
        northOmega?.AddStatus(StatusId.Superfluid, stacks: 493, overrideStacks: true);
    }

    private void MergeIntoTheCentre()
    {
        centreOmega?.Cast(ActionId.IntermissionTeleportF, Vector3.Zero, animationLock: 1.1f);
        northOmega?.Cast(ActionId.IntermissionTeleportM, Vector3.Zero, animationLock: 1.1f);
    }

    private void StartGlide()
    {
        glideStart = world.Events.Elapsed;
        gliding = true;
    }

    // The server slides it in while the teleport's animation plays; a walk would wait out the lock.
    private void GlideIntoTheCentre()
    {
        if (!gliding || northOmega == null) return;
        var progress = MathF.Min(1f, (world.Events.Elapsed - glideStart) / GlideSeconds);
        northOmega.SetPosition(new Placement(Vector3.Lerp(NorthOmegaSpot, Vector3.Zero, progress), northOmega.Rotation));
        gliding = progress < 1f;
    }

    // Spawned unseen, as retail spawns it, until MergeEnd shows it.
    private void SpawnFinalOmega() => finalOmega = world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.OmegaFinal, NameId: BNpcNameId.OmegaFinal, Level: Level, Targetable: false,
        EnemyList: EnemyListMode.Manual, Visibility: SpawnVisibility.HiddenUntilShown, LayoutId: BNpcLayoutId.OmegaFinal,
        Placement: new Placement(Vector3.Zero, 0f)));

    private void TargetMainTank()
    {
        if (party.Get(PartyRole.MainTank) is { } tank && tank.IsAlive())
            finalOmega?.SetTarget(tank, follow: false);
    }

    // All six wait unseen in the centre; each set is moved out to its spots and appears there.
    private void SpawnArms()
    {
        for (var spot = 0; spot < arms.Length; spot++)
        {
            var left = state.LeftArms[spot];
            arms[spot] = world.SpawnEnemy(new EnemySpawnConfig(
                BNpcBaseId: left ? BNpcBaseId.LeftArmUnit : BNpcBaseId.RightArmUnit,
                NameId: left ? BNpcNameId.LeftArmUnit : BNpcNameId.RightArmUnit,
                Level: Level, Targetable: false, EnemyList: EnemyListMode.OnlyWhenVisible,
                Visibility: SpawnVisibility.HiddenUntilShown,
                LayoutId: left ? BNpcLayoutId.LeftArmUnit : BNpcLayoutId.RightArmUnit,
                Placement: Centre));
        }
    }

    private static Placement ArmPlacement(int spot)
    {
        var at = Compass.Point(ArmRadius, TopP3IntermissionState.SpotBearing(spot));
        return new Placement(new Vector3(at.X, 0f, at.Y), 0f).Face(Vector3.Zero);
    }

    private void PlaceArms(int set)
    {
        foreach (var spot in state.SetSpots(set))
            arms[spot]?.SetPosition(ArmPlacement(spot));
    }

    private void RevealArms(int set)
    {
        foreach (var spot in state.SetSpots(set))
            arms[spot]?.PlayActionTimeline(state.LeftArms[spot] ? ActionTimelineId.WarpEnd2 : ActionTimelineId.WarpEnd);
    }

    // The client hides each arm itself once its warp-out ends.
    private void ArmsLeave(int set)
    {
        foreach (var spot in state.SetSpots(set))
            arms[spot]?.PlayActionTimeline(state.LeftArms[spot] ? ActionTimelineId.WarpStart2 : ActionTimelineId.WarpStart);
    }

    // UNVERIFIED stand-in for the arms' top-enmity target, which is never a tank: the sim keeps no
    // enmity, so both sets go for the roll's first non-tank still standing.
    private void TargetWithArms(int set)
    {
        if (!armsTarget.IsAlive())
            armsTarget = state.ArmsTargets.Select(role => party.Get(role)).FirstOrDefault(member => member.IsAlive());
        if (armsTarget is not { } target) return;
        foreach (var spot in state.SetSpots(set))
            if (arms[spot] is { IsActive: true } arm) arm.SetTarget(target, follow: false);
    }

    private void ArmsDropTarget(int set)
    {
        foreach (var spot in state.SetSpots(set))
            if (arms[spot] is { IsActive: true } arm) arm.SetTarget(null);
    }

    private void CastColossalBlows(int set)
    {
        foreach (var spot in state.SetSpots(set))
            arms[spot]?.Cast(Actions.ColossalBlow);
    }

    private void CastWaveRepeaterCircle() => helpers?.Next(Centre)?.Cast(Actions.WaveRepeater1, Vector3.Zero);

    private void CastWaveRepeaterRing(EnemyAction ring) => helpers?.Next(Centre)?.Cast(ring);

    private void SpawnVoidzone()
    {
        voidzone = world.SpawnEventObject(new EventObjectSpawnConfig
        {
            EObjId = EObjId.IntermissionVoidzone,
            Placement = new Placement(Vector3.Zero, 0f),
            TargetableStatus = 5,
            EventId = EObjId.DirectorEventId,
            EntityId = VoidzoneEntityId,
            Arg2 = VoidzoneArg2,
        });
        voidzoneActive = true;
    }

    private void EndVoidzone()
    {
        voidzone?.DirectorEObjMod(VoidzoneOff);
        voidzoneActive = false;
    }

    private void KillInVoidzone()
    {
        if (!voidzoneActive) return;
        foreach (var member in party.Find.InsideCircle(Vector3.Zero, VoidzoneRadius))
            if (doomed.Add(member))
                world.Events.Add(VoidzoneKillDelay, () => member.Die(SimCharacterDeathExtensions.Environment, "the void zone in the middle"));
    }

    private void ApplyDebuffs()
    {
        foreach (var role in state.Spreads) Give(role, StatusId.SniperCannonFodder);
        foreach (var role in state.Stacks) Give(role, StatusId.HighPoweredSniperCannonFodder);
    }

    private void Give(PartyRole role, ushort fodder)
    {
        if (party.Get(role) is { } member && member.IsAlive()) member.AddStatus(fodder, DebuffSeconds);
    }

    // Spreads first: with every hit leaving Magic Vulnerability Up, the order decides who a
    // misplaced player dies to.
    private void FireSniperCannons()
    {
        foreach (var role in state.Spreads) FireAt(role, Actions.SniperCannon);
        foreach (var role in state.Stacks) FireAt(role, Actions.HighPoweredSniperCannon);
    }

    private void FireAt(PartyRole role, EnemyAction cannon)
    {
        if (party.Get(role) is { } holder && holder.IsAlive())
            helpers?.Next(Centre)?.Cast(cannon, holder);
    }

    // It goes off once: a debuff on someone it kills goes down with them. UNVERIFIED: that it goes
    // off the moment its holder dies.
    private void GoOffOnSomeoneElse(SimCharacter holder, EnemyAction cannon)
    {
        if (jumpVictims.Contains(holder)) return;
        var alive = party.ActiveMembers().ToArray();
        if (alive.Length == 0) return;
        helpers?.Next(Centre)?.Cast(cannon, state.PickRandom(alive));
    }

    public void OnStatusLost(StatusLost lost)
    {
        if (lost.Reason != StatusLossReason.Died) return;
        if (lost.StatusId == StatusId.SniperCannonFodder) GoOffOnSomeoneElse(lost.Holder, Actions.SniperCannonOnSomeoneElse);
        else if (lost.StatusId == StatusId.HighPoweredSniperCannonFodder) GoOffOnSomeoneElse(lost.Holder, Actions.HighPoweredSniperCannonOnSomeoneElse);
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        if (resolved.Action == Actions.SniperCannonOnSomeoneElse || resolved.Action == Actions.HighPoweredSniperCannonOnSomeoneElse)
            jumpVictims.UnionWith(resolved.Killed);
    }

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new TopP3IntermissionAiReplayStateMessage(s.Debuffs.ToArray(), s.FirstHands == FirstHands.North, s.Reactions.ToArray())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP3IntermissionAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP3IntermissionState.FromNetworkReplay(msg.Debuffs, msg.FirstHandsNorth, msg.Reactions) is not { } shadowState) return null;
        ((IScenarioAi<TopP3IntermissionState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }
}

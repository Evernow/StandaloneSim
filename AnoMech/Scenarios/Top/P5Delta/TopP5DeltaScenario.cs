using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Top.TopConstants;
using Actions = AnoMech.Scenarios.Top.TopActions;

namespace AnoMech.Scenarios.Top.P5Delta;

public sealed class TopP5DeltaScenario : IMultiplayerReplayable
{
    public string Name => "Delta";
    public IPhase Phase => TopZone.P5;
    public bool SupportsMultiplayer => true;
    // The real track starts 19.92s before Run: ****mi*.
    public float BgmSecondsAtStart => 17.92f;
    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly TopP5DeltaSettingsWindow settingsWindow = new();

    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP5DeltaAi()];


    private TopP5DeltaState state = null!;
    private SimWorld world = null!;
    private SimParty party = null!;

    // Exposed so MultiplayerManager can broadcast the AI-relevant subset after a host Start --
    // see UmadP3BlackHoleScenario.LastState. BeyondDefenseTarget resolves later (t=35.7s);
    // LastState aliasing `state` is what lets BuildMidRunUpdateMessage pick that change up.
    public TopP5DeltaState? LastState { get; private set; }

    // Edge-triggers BuildMidRunUpdateMessage -- see IMultiplayerReplayable.BuildMidRunUpdateMessage.
    private PartyRole? lastBroadcastBeyondDefenseTarget;

    private SimEnemy? omega;
    private SimEnemy? beetle;
    private SimEnemy? finalHelper;
    private SimEnemy? opticalUnit;
    private List<SimEnemy?>? rocketPunches;
    private List<Vector3>? punchSpots;
    private List<SimEnemy?>? armUnits;
    private Vector3? beyondDefenseApproach;
    private HelloWorld? nearSolver;
    private HelloWorld? farSolver;
    private HelloWorldFailures helloWorldFailures = null!;

    // The helpers' hits: Patch, the monitors' circles, and Hello World's hits, jumps and wipe.
    private static readonly (ushort Id, string Key)[] GimmickTimelines =
    [
        (6755, "mon_sp/gimmick/z3of_boss_gimmick15"),
        (6738, "mon_sp/gimmick/z3of_boss_gimmick06"),
        (10726, "mon_sp/gimmick/z3oz_boss_gimmick14"),
        (10727, "mon_sp/gimmick/z3oz_boss_gimmick15"),
        (10728, "mon_sp/gimmick/z3oz_boss_gimmick16"),
    ];

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = worldParam.Party;
        state = new TopP5DeltaState(world.Rng, settingsWindow.Overrides, party.PlayerRole);
        LastState = state;
        lastBroadcastBeyondDefenseTarget = null;
        helloWorldFailures = new HelloWorldFailures(world, () => omega);
        punchSpots = null;
        beyondDefenseApproach = null;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP5DeltaState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0.1f, SpawnOmega);
        world.Events.Add(0.58f, TeleportToTheCentre);
        world.Events.Add(0.6f, () => omega?.AddStatus(StatusId.OmegaM));
        world.Events.Add(1.34f, () => omega?.SetPosition(new Placement(Vector3.Zero, omega.Rotation)));
        world.Events.Add(1.87f, () => omega?.SetRotation(MathF.PI));
        world.Events.Add(1.91f, () => world.Map.BattleTalk(BNpcNameId.OmegaMDynamis, BattleTalkId.UnknownAugmentation, 6000));
        world.Events.Add(2f, () => omega?.Cast(Actions.RunMiDeltaVersion));
        world.Events.Add(2.1f, SpawnDeltaAdds);
        world.Events.Add(2.1f, SpawnArmUnits);
        world.Events.Add(10f, EyeSpawn);
        world.Events.Add(10f, () => omega?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(10f, () => omega?.SetTargetable(false));
        world.Events.Add(10.1f, ApplyDeltaTethers);
        world.Events.Add(10.1f, SpawnOpticalUnit);
        world.Events.Add(10.2f, RevealDeltaAdds);
        world.Events.Add(17.3f, () => beetle?.Cast(ActionId.PeripheralSynthesis, animationLock: 3.1f));
        world.Events.Add(18.25f, SpawnRocketPunches);
        world.Events.Add(19.05f, () => rocketPunches?.ForEach(punch => punch?.ActorControl.PopIn()));
        world.Events.Add(20.3f, () => finalHelper?.Cast(ActionId.ArchivePeripheral, animationLock: 3.1f));
        world.Events.Add(23.43f, WarpInArmUnits);
        world.Events.Add(25.3f, MarkArmUnitRotations);
        world.Events.Add(25.5f, () => armUnits?.ForEach(unit => unit?.SetVisibleInEnemyList(true)));
        world.Events.Add(26.1f, EyeStartCharging);
        world.Events.Add(28.1f, ApplyDeltaRealTethers);
        world.Events.Add(28.2f, OmegaFaceSouth);
        world.Events.Add(28.4f, () => omega?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(28.8f, EyeDoneCharging);
        world.Events.Add(28.9f, () => opticalUnit?.Cast(Actions.OpticalLaser));
        world.Events.Add(30.1f, StartPunchExplosions);
        world.Events.Add(30.36f, () => party.Get(state.PlayerMonitorRole)?.AddStatus(state.PlayerMonitorSide.MonitorDebuffId));
        world.Events.Add(30.5f, StartMonitors);
        world.Events.Add(33.9f, SlideFistsOntoTheirSpots);
        world.Events.Add(35.2f, FadeOutRocketPunches);
        world.Events.Add(35.6f, StartHyperPulse);
        world.Events.Add(35.7f, FireBeyondDefenseAoe);
        world.Events.Add(36.33f, CloseOnBeyondDefenseTarget);
        world.Events.Add(38.6f, NextHyperPulse);
        world.Events.Add(39.2f, NextHyperPulse);
        world.Events.Add(39.8f, NextHyperPulse);
        world.Events.Add(40.4f, NextHyperPulse);
        world.Events.Add(40.5f, FireMonitors);
        world.Events.Add(41.0f, NextHyperPulse);
        world.Events.Add(41.0f, FirePilePitch);
        world.Events.Add(41.5f, () => armUnits?.ForEach(unit => unit?.SetVisibleInEnemyList(false)));
        world.Events.Add(41.6f, WarpOutArmUnits);
        world.Events.Add(43.5f, StartSwivelCannon);
        world.Events.Add(43.5f, () => finalHelper?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(43.8f, EyeDespawn);
        world.Events.Add(44.1f, () => omega?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(44.5f, () => armUnits?.ForEach(unit => unit?.Despawn()));
        world.Events.Add(46.01f, () => finalHelper?.Despawn());
        world.Events.Add(54f, OmegaFaceNorth);
        world.Events.Add(54.1f, () => DropHelloPuddle(state.NearWorldRole, true));
        world.Events.Add(54.1f, () => DropHelloPuddle(state.FarWorldRole, false));
        world.Events.Add(54.2f, () => omega?.PlayActionTimeline(ActionTimelineId.WarpEnd));
        world.Events.Add(54.33f, () => beetle?.SetRotation(beetle.Rotation + MathF.PI));
        world.Events.Add(55.2f, () => HopHelloPuddle(true));
        world.Events.Add(55.2f, () => HopHelloPuddle(false));
        world.Events.Add(56.1f, () => HopHelloPuddle(true));
        world.Events.Add(56.1f, () => HopHelloPuddle(false));
        world.Events.Add(56.6f, () => beetle?.PlayActionTimeline(ActionTimelineId.WarpStart));
        world.Events.Add(58.2f, () => omega?.SetTargetable(true));
        world.Events.Add(59.03f, () => beetle?.Despawn());
        // Keeps the run open past the long tethers' expiry (64.1); the session ends once Events runs dry.
        world.Events.Add(67f, () => { });
    }
    
    public void OnTetherEnded(TetherEnded ended) => ResolveHwTether(ended);
    public void OnActionResolved(ActionResolved resolved) => helloWorldFailures.OnActionResolved(resolved);
    public void OnStatusLost(StatusLost lost) => helloWorldFailures.OnStatusLost(lost);
    public void OnStatusAdded(StatusAdded added) => helloWorldFailures.OnStatusAdded(added);

    public void RunInstanceEvents(SimWorld instanceWorld) => Natives.TimelinePreload.Preload(GimmickTimelines, "TopP5Delta");

    public void Tick(float delta, float elapsed)
    {
    }

    // UNVERIFIED for Expired: no pull lets a tether run out; every fail follows a holder's death.
    // A prep tether runs out into its real one, so only a death fails it.
    private void ResolveHwTether(TetherEnded ended)
    {
        var tetherId = ended.Tether.TetherId;
        if (tetherId is TetherId.HWPrepRemote or TetherId.HWPrepLocal)
        {
            if (ended.Reason == TetherEndReason.EndDied) ExplodeHwTether(ended.Tether, Actions.HwTetherFail);
            return;
        }
        if (tetherId is not (TetherId.HWRemote or TetherId.HWLocal)) return;
        ExplodeHwTether(ended.Tether, ended.Reason == TetherEndReason.Stretched ? Actions.HwTetherBreak : Actions.HwTetherFail);
    }

    // Off the centre, where the main tank held it, until the teleport.
    private void SpawnOmega()
    {
        omega = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OmegaMDynamis,
            NameId: BNpcNameId.OmegaMDynamis,
            Level: 90,
            Targetable: true,
            InitialModeAttributeFlags: 0x10,
            LayoutId: BNpcLayoutId.OmegaMDynamis,
            Placement: new Placement(new Vector3(0f, 0f, -2.94f), MathF.PI)));
    }

    private void TeleportToTheCentre()
    {
        omega?.Face(Vector3.Zero);
        omega?.Cast(ActionId.Teleport7b42, Vector3.Zero, animationLock: 1.1f);
    }

    private void SpawnDeltaAdds()
    {
        beetle = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.BeetleHelper,
            NameId: BNpcNameId.OmegaBeetle,
            Level: 90,
            Targetable: false,
            EnemyList: EnemyListMode.OnlyWhenVisible,
            Visibility: SpawnVisibility.HiddenUntilShown,
            LayoutId: BNpcLayoutId.BeetleHelper,
            Placement: state.EyeSpawn.Apply(new Placement(new Vector3(-20f, 0f, 0f), MathF.PI / 2f))));

        finalHelper = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.FinalHelper,
            NameId: BNpcNameId.OmegaFinal,
            Level: 90,
            Targetable: false,
            EnemyList: EnemyListMode.OnlyWhenVisible,
            Visibility: SpawnVisibility.HiddenUntilShown,
            LayoutId: BNpcLayoutId.FinalHelper,
            Placement: state.EyeSpawn.Apply(new Placement(new Vector3(20f, 0f, 0f), -MathF.PI / 2f))));
    }

    private void RevealDeltaAdds()
    {
        beetle?.PlayActionTimeline(ActionTimelineId.WarpEnd);
        finalHelper?.PlayActionTimeline(ActionTimelineId.WarpEnd);
    }

    private void SpawnOpticalUnit()
    {
        opticalUnit = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OpticalUnit,
            NameId: BNpcNameId.OpticalUnit,
            Level: 90,
            Targetable: false,
            EnemyList: EnemyListMode.Never,
            LayoutId: BNpcLayoutId.OpticalUnit,
            Placement: state.EyeSpawn.Apply(new Placement(new Vector3(0f, 0f, -45f), 0f))));
    }

    private void ApplyDeltaTethers()
    {
        var targets = new SimCharacter[8];
        for (int i = 0; i < 8; i++) targets[i] = party.Get(state.TetherOrder[i])!;

        world.Tether(targets[0], targets[1], TetherId.HWPrepRemote, 18f, StatusId.DeltaPrepRemoteTether);
        world.Tether(targets[2], targets[3], TetherId.HWPrepRemote, 18f, StatusId.DeltaPrepRemoteTether);
        world.Tether(targets[4], targets[5], TetherId.HWPrepLocal, 18f, StatusId.DeltaPrepLocalTether);
        world.Tether(targets[6], targets[7], TetherId.HWPrepLocal, 18f, StatusId.DeltaPrepLocalTether);

        targets[state.NearWorldTetherIndex].AddStatus(StatusId.HelloNearWorld, Duration.HelloWorldDebuff);
        targets[state.FarWorldTetherIndex].AddStatus(StatusId.HelloDistantWorld, Duration.HelloWorldDebuff);
    }

    private void SpawnRocketPunches()
    {
        rocketPunches = Enumerable.Range(0, 8).Select(i =>
        {
            var yellow = state.FistColors[i] == BNpcBaseId.RocketPunchYellow;
            return world.SpawnEnemy(new EnemySpawnConfig(
                BNpcBaseId: state.FistColors[i],
                NameId: yellow ? BNpcNameId.RocketPunchYellow : BNpcNameId.RocketPunchBlue,
                Level: 90,
                Targetable: false,
                Visibility: SpawnVisibility.HiddenUntilPopIn,
                EnemyList: EnemyListMode.Always,
                LayoutId: yellow ? BNpcLayoutId.RocketPunchYellow : BNpcLayoutId.RocketPunchBlue,
                Placement: party.Get(state.TetherOrder[i])!.Placement()));
        }).ToList();
    }

    private void SpawnArmUnits()
    {
        armUnits = Enumerable.Range(0, 6).Select(i => world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: state.ArmHandedness[i].ArmUnitId,
            NameId: state.ArmHandedness[i].ArmUnitNameId,
            Level: 90,
            Targetable: false,
            EnemyList: EnemyListMode.Manual,
            Visibility: SpawnVisibility.HiddenUntilShown,
            LayoutId: state.ArmHandedness[i].ArmUnitLayoutId,
            Placement: state.EyeSpawn.Apply(Geometry.ArmUnitPlacements[i])))).ToList();
    }

    private void WarpInArmUnits()
    {
        armUnits?.Select((unit, i) => (unit, i))
            .ToList()
            .ForEach(t => t.unit?.PlayActionTimeline(state.ArmHandedness[t.i].ArmUnitWarpEndTimelineId));
    }

    private void MarkArmUnitRotations()
    {
        armUnits?.Select((unit, i) => (unit, i))
            .ToList()
            .ForEach(t => t.unit?.AttachLockonVfx(state.ArmRotations[t.i].LockonId));
    }

    private void WarpOutArmUnits()
    {
        armUnits?.Select((unit, i) => (unit, i))
            .ToList()
            .ForEach(t => t.unit?.PlayActionTimeline(state.ArmHandedness[t.i].ArmUnitWarpStartTimelineId));
    }

    private void ApplyDeltaRealTethers()
    {
        var targets = new SimCharacter[8];
        for (int i = 0; i < 8; i++) targets[i] = party.Get(state.TetherOrder[i])!;

        world.Tether(targets[0], targets[1], TetherId.HWRemote, 12f, StatusId.DeltaRemoteTether)
            .BreaksWhen(t => t.StretchGt(Geometry.HwTetherBreakDistance));
        world.Tether(targets[2], targets[3], TetherId.HWRemote, 12f, StatusId.DeltaRemoteTether)
            .BreaksWhen(t => t.StretchGt(Geometry.HwTetherBreakDistance));
        world.Tether(targets[4], targets[5], TetherId.HWLocal,  36f, StatusId.DeltaLocalTether)
            .BreaksWhen(t => t.StretchLt(Geometry.HwTetherBreakDistance));
        world.Tether(targets[6], targets[7], TetherId.HWLocal,  36f, StatusId.DeltaLocalTether)
            .BreaksWhen(t => t.StretchLt(Geometry.HwTetherBreakDistance));
    }

    private void ExplodeHwTether(SimTether tether, EnemyAction explosion)
    {
        tether.Despawn();
        if (tether.A is not { } a || tether.B is not { } b) return;
        // Patch lands on the holder; a wipe lands on the spot.
        omega?.CastFromHelper(explosion, explosion == Actions.HwTetherBreak ? a : null, new Placement(a.Position, 0f));
        omega?.CastFromHelper(explosion, explosion == Actions.HwTetherBreak ? b : null, new Placement(b.Position, 0f));
    }

    private void StartMonitors()
    {
        omega?.Cast(ActionId.BeyondDefense, animationLock: 0.2f);
        finalHelper?.Cast(state.OmegaMonitorSide.DeltaOversampledWaveCannonActionId, animationLock: 3.1f);
    }

    private record RocketPunchTarget(Vector3 Position, float Rotation, uint FistColor) : IPositioned { }

    private void StartPunchExplosions()
    {
        if (rocketPunches is null) return;
        var punchTargets = Enumerable.Range(0, 8)
                                     .Select(i => party.Get(state.TetherOrder[i])!.Position)
                                     .ToList();
        punchSpots = punchTargets;
        for(var i = 0; i < 8; i++)
        {
            var punch = rocketPunches[i];
            if (punch is null) continue;
            var targets = Enumerable.Range(0, 8)
                                    .Where(k => k != i)
                                    .Select(k => new RocketPunchTarget(punchTargets[k], 0f, state.FistColors[k]))
                                    .ToList();
            var inRange = punch.Find(targets).InsideCircle(punchTargets[i], Geometry.RocketPunchAoeRadius);
            bool failed = inRange.Count != 1 || inRange[0].FistColor == state.FistColors[i];
            punch.Cast(failed ? Actions.DeltaUnmitigatedExplosion : Actions.DeltaExplosion, punchTargets[i]);
        }
    }

    private void FireBeyondDefenseAoe()
    {
        if (omega is null || PickBeyondDefenseTarget(omega) is not { } target) return;
        state.BeyondDefenseTarget = ((ISimPartyMember)target).Role;
        Plugin.Log.Info($"Beyond defense target {state.BeyondDefenseTarget}");
        beyondDefenseApproach = Approach(omega.Position, target.Position);
        omega.Cast(Actions.BeyondDefense, target);
    }

    private SimCharacter? PickBeyondDefenseTarget(SimEnemy caster)
    {
        if (state.ForcedBeyondDefenceRole is { } forced && party.Get(forced) is { } chosen && chosen.IsAlive())
            return chosen;
        if (state.BeyondDefenceExcluded.Count == 0)
            return party.Find.RandomClosestN(world.Rng, caster.Position, 2);
        var refused = state.BeyondDefenceExcluded.Select(party.Get).OfType<SimCharacter>().ToHashSet();
        var closest2 = party.Find.ClosestN(caster.Position, 2);
        // Someone within range has to eat it, so a refusal only counts while anyone else can.
        var allowed = closest2.Where(m => !refused.Contains(m)).ToList();
        if (allowed.Count == 0) allowed = closest2.ToList();
        return allowed.Count > 0 ? allowed[world.Rng.Next(allowed.Count)] : null;
    }

    // Where Omega-M stops when the target stands beyond its reach; null when it doesn't need to move.
    private static Vector3? Approach(Vector3 from, Vector3 target)
    {
        var offset = new Vector3(target.X - from.X, 0f, target.Z - from.Z);
        var distance = offset.Length();
        return distance > Geometry.BeyondDefenseReach ? target - offset / distance * Geometry.BeyondDefenseReach : null;
    }

    // A snap: Beyond Defense's lock holds Omega-M's own walk.
    private void CloseOnBeyondDefenseTarget()
    {
        if (beyondDefenseApproach is { } spot)
            omega?.SetPosition(new Placement(spot, omega.Rotation));
    }

    private void StartHyperPulse()
    {
        armUnits?.OfType<SimEnemy>()
            .Where(unit => unit.IsActive)
            .ToList()
            .ForEach(unit =>
            {
                if (party.Find.Closest(unit.Position) is { } target)
                    unit.Face(target.Position);
                unit.Cast(Actions.HyperPulseCharging);
            });
    }

    private void SlideFistsOntoTheirSpots()
    {
        if (rocketPunches is null || punchSpots is null) return;
        for (var i = 0; i < rocketPunches.Count; i++)
        {
            if (rocketPunches[i] is not { } punch) continue;
            punch.MoveTo(punchSpots[i], Vector3.Distance(punch.Position, punchSpots[i]), punch.Rotation);
        }
    }

    private void FadeOutRocketPunches()
    {
        rocketPunches?.ForEach(punch => punch?.FadeOut());
        rocketPunches = null;
    }

    private void NextHyperPulse()
    {
        armUnits?.Select((unit, i) => (unit, i))
            .Where((t, i) => t.unit is { IsActive: true })
            .ToList()
            .ForEach(t =>
            {
                var step = state.ArmRotations[t.i].Mul * Geometry.HyperPulseStep;
                t.unit!.SetPosition(new Placement(t.unit.Position, t.unit.Rotation + step));
                t.unit.Cast(Actions.HyperPulseShoot);
            });
    }

    // Every target is picked before the first circle lands, so a death can't change the later picks.
    private void FireMonitors()
    {
        var targets = new List<SimCharacter>();
        if (finalHelper is {} helper)
            targets.AddRange(MonitorTargets(helper.Placement(), state.OmegaMonitorSide, exclude: null));

        var playerMonitor = party.Get(state.TetherOrder[state.PlayerMonitorIndex])!;
        targets.AddRange(MonitorTargets(playerMonitor.Placement(), state.PlayerMonitorSide, exclude: playerMonitor));
        playerMonitor.RemoveStatus(state.PlayerMonitorSide.MonitorDebuffId);

        foreach (var member in targets.Take(4))
            finalHelper?.CastFromHelper(Actions.OversampledWaveCannon, member, at: new Placement(member.Position, 0f));
    }

    private IReadOnlyList<SimCharacter> MonitorTargets(Placement src, Side side, SimCharacter? exclude)
        => party.Find.OnSideN(world.Rng, src, side.Mul, count: 2, exclude: exclude);

    private void FirePilePitch()
    {
        if (omega is null || party.Find.RandomClosestN(world.Rng, omega.Position, 2) is not { } target) return;
        omega.Cast(Actions.PilePitch, target);
    }

    private void StartSwivelCannon()
        => beetle?.Cast(state.SwivelCannonSide == Side.Left ? Actions.SwivelCannonLeft : Actions.SwivelCannonRight);

    private void OmegaFaceSouth()
    {
        omega?.SetModeAttributeFlags(0x31);
        omega?.SetModelState(0x04);
        omega?.SetPosition(new Placement(Vector3.Zero, 0f));
    }

    private void OmegaFaceNorth()
    {
        omega?.SetModeAttributeFlags(0x32);
        omega?.SetModelState(0x00);
        omega?.SetPosition(new Placement(Vector3.Zero, MathF.PI));
    }

    private void DropHelloPuddle(PartyRole role, bool near)
    {
        if (near)
            nearSolver = helloWorldFailures.Chain(role, true);
        else
            farSolver = helloWorldFailures.Chain(role, false);
        HopHelloPuddle(near);
    }

    private void HopHelloPuddle(bool near)
    {
        (near ? nearSolver : farSolver)?.CastSpell(omega);
    }

    // The arena's eye slots sit one past each cardinal's octant: N 1, E 3, S 5, W 7.
    private byte EyeMapEffectIndex => (byte)(state.EyeSpawn.Index() + 1);

    private void EyeSpawn() => world.Map.AddEffect(0x00020001, EyeMapEffectIndex);
    private void EyeStartCharging() => world.Map.AddEffect(0x00800040, EyeMapEffectIndex);
    private void EyeDoneCharging() => world.Map.AddEffect(0x10000001, EyeMapEffectIndex);
    private void EyeDespawn() => world.Map.AddEffect(0x00080004, EyeMapEffectIndex);

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s ? new TopP5DeltaAiReplayStateMessage(
            s.TetherOrder.ToArray(), s.FistColors.ToArray(), s.PlayerMonitorIndex,
            s.PlayerMonitorSide == Side.Left, s.OmegaMonitorSide == Side.Left,
            s.EyeSpawn.RadiansFromNorth, s.SwivelCannonSide == Side.Left,
            s.ArmRotations.Select(rotation => rotation == ArmRotation.Clockwise).ToArray(),
            s.FarWorldRole, s.NearWorldRole, s.FarWorldTetherIndex)
        : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP5DeltaAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        // BeyondDefenseTarget starts null here, guaranteed set by ApplyMidRunUpdate before the
        // Ai reads it (t=35.7s < 36.2s).
        if (TopP5DeltaState.FromNetworkReplay(
                msg.TetherOrder, msg.FistColors, msg.PlayerMonitorIndex,
                msg.PlayerMonitorSideIsLeft, msg.OmegaMonitorSideIsLeft, msg.EyeSpawnRadians,
                msg.SwivelCannonSideIsLeft, msg.ArmRotatesClockwise, msg.FarWorldRole,
                msg.NearWorldRole, msg.FarWorldTetherIndex) is not { } shadowState)
            return null;
        ((IScenarioAi<TopP5DeltaState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }

    public MpMessage? BuildMidRunUpdateMessage()
    {
        if (LastState?.BeyondDefenseTarget is not { } target || lastBroadcastBeyondDefenseTarget == target) return null;
        lastBroadcastBeyondDefenseTarget = target;
        DiagnosticLog.Info($"[Multiplayer] Host: broadcasting P5 Delta BeyondDefenseTarget update -- {target}.");
        return new TopP5DeltaBeyondDefenseUpdateMessage(target);
    }

    public void ApplyMidRunUpdate(object shadowStateObj, MpMessage message)
    {
        if (shadowStateObj is TopP5DeltaState shadowState && message is TopP5DeltaBeyondDefenseUpdateMessage update)
            shadowState.BeyondDefenseTarget = update.BeyondDefenseTarget;
    }
}

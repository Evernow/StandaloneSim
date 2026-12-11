using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Scenarios.Top.P3Monitors;

// Scenario time 0 is 10s before Final Omega starts casting its monitor.
public sealed class TopP3MonitorsScenario : IMultiplayerReplayable
{
    public string Name => "Monitors";
    public IPhase Phase => TopZone.P3;
    public bool SupportsMultiplayer => true;
    public bool UsesZoneHelperPool => false;
    public float BgmSecondsAtStart => 139.2f;
    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly TopP3MonitorsSettingsWindow settingsWindow = new();

    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP3MonitorsAi(automarkers: true), new TopP3MonitorsAi(automarkers: false)];

    // Omega's monitor can take the whole party, and each player's takes two more.
    private const int MaxSpreads = 8 + 3 * 2;

    // Where Omega stands, facing north, from its teleport to its monitor's release.
    private static readonly Placement OmegaFiring = new(Vector3.Zero, MathF.PI);

    private static readonly (ushort Id, string Key)[] SpreadTimelines =
    [
        (6738, "mon_sp/gimmick/z3of_boss_gimmick06"),
    ];

    private SimWorld world = null!;
    private SimParty party = null!;
    private TopP3MonitorsState state = null!;
    private SimEnemy? omega;
    private ScenarioHelperPool? helpers;

    public TopP3MonitorsState? LastState { get; private set; }

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = worldParam.Party;
        state = new TopP3MonitorsState(world.Rng, party, settingsWindow.Overrides);
        LastState = state;
        omega = null;
        helpers = null;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP3MonitorsState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0f, () => HelloWorld.ApplyDebuggers(party, state.SynchronizationDebuggers));
        world.Events.Add(0.1f, SpawnOmega);
        world.Events.Add(0.1f, () => helpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaFinal, MaxSpreads));
        world.Events.Add(1.80f, () => omega?.KeepFacing(party.Get(PartyRole.MainTank)));
        world.Events.Add(2.04f, () => AutoAttack(state.AutoAttackSwings[0]));
        world.Events.Add(5.06f, () => AutoAttack(state.AutoAttackSwings[1]));
        world.Events.Add(8.09f, () => AutoAttack(state.AutoAttackSwings[2]));
        world.Events.Add(8.71f, () => omega?.Cast(ActionId.TeleportP3, OmegaFiring.Position, animationLock: 1.1f));
        world.Events.Add(9.91f, LoadMonitors);
        world.Events.Add(10.00f, CastOmegasMonitor);
        world.Events.Add(19.98f, ClearMonitors);
        world.Events.Add(20.07f, FireMonitors);
        world.Events.Add(20.07f, FollowMainTank);
        world.Events.Add(24.07f, () => AutoAttack(state.AutoAttackSwings[3]));
        // A walk still running as a cast begins resets the caster's animation.
        world.Events.Add(25.90f, () => omega?.Follow());
        world.Events.Add(26.10f, () => omega?.Cast(ActionId.IonEfflux));
        world.Events.Add(32.66f, CallOffIonEfflux);
        world.Events.Add(32.75f, () => omega?.Cast(ActionId.P3End, animationLock: 7.1f));
        world.Events.Add(33.55f, () => omega?.SetModelState(0x04));
        world.Events.Add(34.67f, () => world.Map.AddEffect(0x00020001, 0x14));
    }

    public void RunInstanceEvents(SimWorld instanceWorld) => Natives.TimelinePreload.Preload(SpreadTimelines, "TopP3Monitors");

    // Bots walk round Final Omega's hitbox, never through it.
    public void Tick(float delta, float elapsed)
    {
        world.Obstacles.Clear();
        AddHitbox(world.Obstacles, omega);
    }

    private static void AddHitbox(ObstacleField obstacles, SimEnemy? boss)
    {
        if (boss is { IsActive: true, HitboxRadius: > 0f })
            obstacles.Add(new CircleObstacle(new Vector2(boss.Position.X, boss.Position.Z), boss.HitboxRadius));
    }

    private void SpawnOmega()
        => omega = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OmegaFinal,
            NameId: BNpcNameId.OmegaFinal,
            Level: Level,
            Targetable: true,
            LayoutId: BNpcLayoutId.OmegaFinal,
            Placement: new Placement(Vector3.Zero, MathF.PI)));

    private void AutoAttack(byte swing) => TopActions.FinalOmegaAutoAttack(omega, party.Get(PartyRole.MainTank), swing);

    private void LoadMonitors()
    {
        for (var i = 0; i < state.Monitors.Count; i++)
            party.Get(state.Monitors[i])?.AddStatus(state.MonitorSides[i].LoadingStatusId);
    }

    // Its monitor fires to a side of its own facing, and nothing holds it between the bar's end
    // and the release, so it stops turning to its tank for the cast.
    private void CastOmegasMonitor()
    {
        omega?.KeepFacing(null);
        omega?.SetRotation(OmegaFiring.Rotation);
        omega?.Cast(state.BossSide.BossActionId, animationLock: 3.1f);
    }

    private void ClearMonitors()
    {
        for (var i = 0; i < state.Monitors.Count; i++)
            party.Get(state.Monitors[i])?.RemoveStatus(state.MonitorSides[i].LoadingStatusId);
    }

    // Every target is picked before the first spread lands, so a death can't change the later picks.
    private void FireMonitors()
    {
        if (omega is null) return;
        var targets = OmegasMonitorTargets().ToList();
        for (var i = 0; i < state.Monitors.Count; i++)
            if (party.Get(state.Monitors[i]) is { } monitor && monitor.IsAlive())
                targets.AddRange(party.Find.OnSideN(world.Rng, monitor.Placement(), state.MonitorSides[i].Mul, count: 2, exclude: monitor));
        foreach (var target in targets)
            helpers?.Next(OmegaFiring)?.Cast(TopActions.OversampledWaveCannon, target);
    }

    // UNVERIFIED: everyone on its side, topped up to two from the other side.
    private IReadOnlyList<SimCharacter> OmegasMonitorTargets()
    {
        var right = new Vector2(-MathF.Cos(OmegaFiring.Rotation), MathF.Sin(OmegaFiring.Rotation));
        var onSide = party.ActiveMembers()
                          .Where(member => Vector2.Dot(new Vector2(member.Position.X, member.Position.Z) - OmegaFiring.Position2, right) * state.BossSide.Mul < 0f)
                          .ToList();
        return onSide.Count >= 2 ? onSide : party.Find.OnSideN(world.Rng, OmegaFiring, state.BossSide.Mul, count: 2);
    }

    // Held by its release's lock, it then turns back to its tank and follows it.
    private void FollowMainTank()
    {
        omega?.KeepFacing(party.Get(PartyRole.MainTank));
        omega?.Follow(party.Get(PartyRole.MainTank));
    }

    private void CallOffIonEfflux()
    {
        omega?.CancelCast(CastCancelReason.Cancelled);
        omega?.SetTargetable(false);
        world.Map.BattleTalk(BNpcNameId.OmegaFinal, BattleTalkId.CriticalDamageDetected, 5000);
    }

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new TopP3MonitorsAiReplayStateMessage(
                s.BossSide == CleaveSide.Left, s.Monitors.ToArray(), s.MonitorSides.Select(side => side == CleaveSide.Left).ToArray(),
                s.DepartureLags.ToArray(), s.SettleLags.ToArray())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP3MonitorsAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP3MonitorsState.FromNetworkReplay(msg.BossIsLeft, msg.Monitors, msg.MonitorsAreLeft, msg.DepartureLags, msg.SettleLags) is not { } shadowState)
            return null;
        ((IScenarioAi<TopP3MonitorsState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }

    // A peer's bot steers round the boss its client shows.
    public void RebuildPeerObstacles(ObstacleField obstacles, IReadOnlyDictionary<int, SimEnemy> peerEnemies, IReadOnlyDictionary<int, SimEventObject> peerEventObjects, SimCharacter? localPlayer)
        => AddHitbox(obstacles, peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OmegaFinal));
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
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

namespace AnoMech.Scenarios.Top.P4BlueScreen;

// From P3's last moments to Blue Screen's raidwide. The boss's HP stays full: the DPS check is left out.
public sealed class TopP4BlueScreenScenario : IMultiplayerReplayable
{
    public string Name => "Blue Screen";
    public IPhase Phase => TopZone.P4;
    public bool SupportsMultiplayer => true;
    public bool UsesZoneHelperPool => false;
    public float BgmSecondsAtStart => 169.16f;
    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP4BlueScreenAi()];
    public void DrawSettings() => settingsWindow.Draw();
    public object SettingsOverrides => settingsWindow.Overrides;

    private readonly TopP4BlueScreenSettingsWindow settingsWindow = new();

    private static readonly Placement Centre = new(Vector3.Zero, MathF.PI);

    private SimWorld world = null!;
    private SimParty party = null!;
    private TopP4BlueScreenState state = null!;
    private ScenarioHelperPool? helpers;
    private PartyRole[][] lastBroadcastStackTargets = [];

    public TopP4BlueScreenState? LastState { get; private set; }

    private SimEnemy? Boss => state.Objects.Boss;

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = world.Party;
        state = new TopP4BlueScreenState(world.Rng, settingsWindow.Overrides);
        LastState = state;
        lastBroadcastStackTargets = state.StackTargets.Select(set => set.ToArray()).ToArray();
        helpers = null;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP4BlueScreenState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0f, SpawnBoss);
        world.Events.Add(0f, () => helpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaFinal, 32));
        world.Events.Add(0f, () => HelloWorld.ApplyDebuggers(party, state.SynchronizationDebuggers));
        // Once the engine has created the boss; a cast or ActorControl sent before that is dropped.
        world.Events.Add(0.5f, TargetTheMainTank);
        world.Events.Add(0.5f, () => Boss?.Cast(Actions.IonEffluxUnderWay));
        world.Events.Add(1.91f, () => Boss?.CancelCast(CastCancelReason.Cancelled));
        world.Events.Add(1.91f, () => Boss?.SetTargetable(false));
        world.Events.Add(1.91f, () => Talk(BattleTalkId.CriticalDamageDetected, 5000));
        world.Events.Add(2.00f, () => Boss?.Cast(ActionId.P3End, animationLock: 7.1f));
        world.Events.Add(2.80f, () => Boss?.SetModelState(0x04));
        world.Events.Add(3.92f, () => world.Map.AddEffect(0x00020001, 0x14));
        world.Events.Add(3.92f, () => world.Map.SetWeather(89, 2f));
        world.Events.Add(9.02f, () => Talk(BattleTalkId.InitiatingSystemReboot, 6000));
        world.Events.Add(9.11f, () => Boss?.Cast(ActionId.P4Begin, animationLock: 8.1f));
        world.Events.Add(9.11f, () => Boss?.AddStatus(StatusId.InfiniteLimit, 9999f));
        world.Events.Add(9.11f, () => Boss?.SetTargetable(true));
        world.Events.Add(9.91f, () => Boss?.SetModelState(0x0B));
        world.Events.Add(17.23f, () => Boss?.Cast(ActionId.TeleportP3, Vector3.Zero, animationLock: 1.1f));
        world.Events.Add(17.81f, () => Boss?.SetPosition(Vector3.Zero));
        world.Events.Add(18.56f, () => Talk(BattleTalkId.DefeatUnacceptable, 6000));
        world.Events.Add(18.65f, () => Boss?.SetRotation(MathF.PI));
        world.Events.Add(18.65f, () => Boss?.Cast(ActionId.P4WaveCannonVisualStart, animationLock: 5.1f));
        world.Events.Add(21.18f, () => MarkStackTargets(0));
        world.Events.Add(23.72f, AimLingeringLines);
        world.Events.Add(24.25f, FireProteans);
        world.Events.Add(26.66f, CastWaveRepeater);
        world.Events.Add(28.77f, () => Boss?.Cast(ActionId.P4WaveCannonVisual2, animationLock: 5.1f));
        world.Events.Add(29.20f, () => FireLineStacks(0));
        world.Events.Add(31.27f, () => MarkStackTargets(1));
        world.Events.Add(33.76f, () => WaveRepeaterRing(Actions.WaveRepeater2));
        world.Events.Add(33.86f, () => Boss?.Cast(ActionId.P4WaveCannonVisual2, animationLock: 5.1f));
        world.Events.Add(33.86f, AimLingeringLines);
        world.Events.Add(34.40f, FireProteans);
        world.Events.Add(35.81f, () => WaveRepeaterRing(Actions.WaveRepeater3));
        world.Events.Add(37.87f, () => WaveRepeaterRing(Actions.WaveRepeater4));
        world.Events.Add(38.99f, () => Boss?.Cast(ActionId.P4WaveCannonVisual1, animationLock: 5.1f));
        world.Events.Add(39.30f, () => FireLineStacks(1));
        world.Events.Add(39.77f, () => Boss?.SetModelState(0x05));
        world.Events.Add(41.52f, () => MarkStackTargets(2));
        world.Events.Add(44.02f, () => Talk(BattleTalkId.StructuralLimitationsExceeded, 4000));
        world.Events.Add(44.11f, () => Boss?.Cast(ActionId.P4WaveCannonVisual3, animationLock: 5.1f));
        world.Events.Add(44.11f, CastWaveRepeater);
        world.Events.Add(44.11f, AimLingeringLines);
        world.Events.Add(44.64f, FireProteans);
        world.Events.Add(49.23f, () => Boss?.Cast(ActionId.P4WaveCannonVisual4, animationLock: 5.1f));
        world.Events.Add(49.55f, () => FireLineStacks(2));
        world.Events.Add(50.03f, () => Boss?.SetModelState(0x06));
        world.Events.Add(51.20f, () => WaveRepeaterRing(Actions.WaveRepeater2));
        world.Events.Add(53.25f, () => WaveRepeaterRing(Actions.WaveRepeater3));
        world.Events.Add(55.31f, () => WaveRepeaterRing(Actions.WaveRepeater4));
        world.Events.Add(56.27f, () => Talk(BattleTalkId.StructuralFailureImminent, 6000));
        world.Events.Add(56.36f, () => Boss?.Cast(ActionId.BlueScreen, animationLock: 2.1f));
        world.Events.Add(64.33f, () => Boss?.SetTargetable(false));
        world.Events.Add(64.33f, () => HelloWorld.RemoveDebuggers(party));
        world.Events.Add(64.42f, () => helpers?.Next(Centre)?.Cast(Actions.BlueScreenAoe));
        world.Events.Add(66.34f, () => Talk(BattleTalkId.MustEvolve, 5000));
        world.Events.Add(66.34f, () => world.Map.AddEffect(0x00080004, 0x14));
        world.Events.Add(66.34f, () => world.Map.SetWeather(174, 0f));
    }

    // The gauge starts full for the melee LB3 the phase opens with.
    public void RunInstanceEvents(SimWorld instanceWorld)
    {
        Natives.TimelinePreload.Preload(GimmickTimelines, "TopP4BlueScreen");
        instanceWorld.Party.LimitBreak.Set(3f);
        instanceWorld.Events.Add(64.33f, instanceWorld.SilenceBgm);
    }

    // Where P3 left the boss, short of the centre it teleports to.
    private void SpawnBoss() => state.Objects.Boss = world.SpawnEnemy(new EnemySpawnConfig(
        BNpcBaseId: BNpcBaseId.OmegaFinal,
        NameId: BNpcNameId.OmegaFinal,
        Level: Level,
        Targetable: true,
        EnemyList: EnemyListMode.Always,
        LayoutId: BNpcLayoutId.OmegaFinal,
        Placement: new Placement(new Vector3(0f, 0f, -2.54f), MathF.PI)));

    private void TargetTheMainTank()
    {
        if (party.Get(PartyRole.MainTank) is { } tank) Boss?.SetTarget(tank, follow: false);
    }

    private void Talk(uint textId, uint durationMs) => world.Map.BattleTalk(BNpcNameId.OmegaFinal, textId, durationMs);

    private static Placement FromCentre(Vector3 toward) => new Placement(Vector3.Zero, 0f).Face(toward);

    // A dead player's line goes to a living one instead, who then takes two.
    private List<SimCharacter> LineTargets()
    {
        var alive = party.ActiveMembers().ToList();
        var targets = new List<SimCharacter>(alive);
        while (alive.Count > 0 && targets.Count < PerRole.All.Length) targets.Add(alive[world.Rng.NextInt(alive.Count)]);
        return targets;
    }

    // A target already dead is swapped for a living player, whom the marker then names.
    private void MarkStackTargets(int set)
    {
        var alive = PerRole.All.Where(r => party.Get(r).IsAlive()).ToList();
        var targets = state.StackTargets[set].ToArray();
        for (var i = 0; i < targets.Length; i++)
        {
            if (alive.Contains(targets[i])) continue;
            var spare = alive.Except(targets).ToList();
            if (spare.Count > 0) targets[i] = spare[world.Rng.NextInt(spare.Count)];
        }
        state.Retarget(set, targets);
        foreach (var role in state.StackTargets[set])
            if (party.Get(role) is { } target && target.IsAlive())
                helpers?.Next(Centre)?.Cast(ActionId.P4WaveCannonStackTarget, target, animationLock: 8.1f);
    }

    // Aimed where each player stands as the cast starts: the helper keeps that facing, so the line
    // never follows its player.
    private void AimLingeringLines()
    {
        foreach (var target in LineTargets())
            helpers?.Next(FromCentre(target.Position))?.Cast(Actions.P4WaveCannonProteanAoe);
    }

    // Each helper is its own animation target, as in the fight; the player is only hit.
    private void FireProteans()
    {
        foreach (var target in LineTargets())
            helpers?.Next(FromCentre(target.Position))?.Cast(Actions.P4WaveCannonProtean);
    }

    // Both go off together. A target who died before it went off has their stack go on someone random.
    private void FireLineStacks(int set)
    {
        foreach (var role in state.StackTargets[set])
        {
            var living = party.ActiveMembers().ToList();
            if (living.Count == 0) return;
            var target = party.Get(role) is { } marked && marked.IsAlive() ? marked : living[world.Rng.NextInt(living.Count)];
            helpers?.Next(FromCentre(target.Position))?.Cast(Actions.P4WaveCannonStack);
        }
    }

    private void CastWaveRepeater() => helpers?.Next(Centre)?.Cast(Actions.WaveRepeater1, Vector3.Zero);

    private void WaveRepeaterRing(EnemyAction ring) => helpers?.Next(Centre)?.Cast(ring);

    // Each hit's own timeline, the marker's included: one played before its resource has loaded drops.
    private static readonly (ushort Id, string Key)[] GimmickTimelines =
    [
        (7582, "mon_sp/gimmick/n4r1_boss2_gimmick06"),
        (6793, "mon_sp/gimmick/z3oe_boss_gimmick07"),
        (6742, "mon_sp/gimmick/z3of_boss_gimmick08"),
        (6094, "mon_sp/gimmick/z3oa_boss_gimmick05"),
        (10715, "mon_sp/gimmick/z3oz_boss_gimmick03"),
        (10716, "mon_sp/gimmick/z3oz_boss_gimmick04"),
        (10717, "mon_sp/gimmick/z3oz_boss_gimmick05"),
        (10718, "mon_sp/gimmick/z3oz_boss_gimmick06"),
        (1378, "mon_sp/gimmick/monster_hanyou_hitclip_nomi_saisoku"),
    ];

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new TopP4BlueScreenAiReplayStateMessage(s.StackTargets.SelectMany(t => t).ToArray(), s.MeleeLimitBreakBy, s.MeleeLimitBreakTiming)
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP4BlueScreenAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP4BlueScreenState.FromNetworkReplay(msg.StackTargets, msg.MeleeLimitBreakBy, msg.MeleeLimitBreakTiming) is not { } shadowState) return null;
        ((IScenarioAi<TopP4BlueScreenState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }

    // One message per re-picked Wave Cannon: the markers named someone the replayed roll doesn't.
    public MpMessage? BuildMidRunUpdateMessage()
    {
        if (LastState is not { } s) return null;
        for (var set = 0; set < lastBroadcastStackTargets.Length; set++)
        {
            if (s.StackTargets[set].SequenceEqual(lastBroadcastStackTargets[set])) continue;
            lastBroadcastStackTargets[set] = s.StackTargets[set].ToArray();
            DiagnosticLog.Info($"[Multiplayer] Host: broadcasting P4 Blue Screen stack targets {set} -- {string.Join(", ", lastBroadcastStackTargets[set])}.");
            return new TopP4BlueScreenStackTargetsUpdateMessage(set, lastBroadcastStackTargets[set]);
        }
        return null;
    }

    public void ApplyMidRunUpdate(object shadowStateObj, MpMessage message)
    {
        if (shadowStateObj is TopP4BlueScreenState shadow && message is TopP4BlueScreenStackTargetsUpdateMessage update)
            shadow.Retarget(update.Set, update.Targets);
    }

    // The boss may not have reached this client yet when StartReplay runs.
    public void RefreshLiveHandles(object shadowStateObj, IReadOnlyDictionary<int, SimEnemy> peerEnemies)
    {
        if (shadowStateObj is TopP4BlueScreenState shadow)
            shadow.Objects.Boss ??= peerEnemies.Values.FirstOrDefault(e => e.BNpcBaseId == BNpcBaseId.OmegaFinal);
    }
}

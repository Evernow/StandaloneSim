using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Top.TopConstants;

namespace AnoMech.Scenarios.Top.P1ProgramLoop;

public sealed class TopP1ProgramLoopScenario : IMultiplayerReplayable
{
    public string Name => "Program Loop";
    public IPhase Phase => TopZone.P1;
    public bool SupportsMultiplayer => true;
    public bool UsesZoneHelperPool => false;
    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP1ProgramLoopAi(automarkers: false), new TopP1ProgramLoopAi(automarkers: true)];
    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;

    private readonly TopP1ProgramLoopSettingsWindow settingsWindow = new();

    private static readonly (ushort Id, string Key)[] GimmickTimelines =
    [
        (6545, "mon_sp/gimmick/z3oe_boss_gimmick03"),
        (6547, "mon_sp/gimmick/z3oe_boss_gimmick04"),
        (10713, "mon_sp/gimmick/z3oz_boss_gimmick01"),
    ];

    private static readonly ushort[] InLineStatuses = [StatusId.FirstInLine, StatusId.SecondInLine, StatusId.ThirdInLine, StatusId.FourthInLine];
    private static readonly float[] LooperSeconds = [16f, 25f, 34f, 43f];
    private static readonly ushort[] TowerStates = [8, 16];
    private const ushort TimerState = 2;
    private const int HelperCount = 8;

    private static readonly Vector3 BeetleSpot = new(0.02f, 0f, 0.27f);
    private const float BeetleWalkSpeed = 4.2f;
    private const float AutoAttackReach = 15f;

    private SimWorld world = null!;
    private SimParty party = null!;
    private TopP1ProgramLoopState state = null!;
    private SimEnemy? beetle;
    private ScenarioHelperPool? helpers;
    private readonly List<SimTether> tethers = [];
    private readonly List<SimEventObject?>[] towerObjects = [[], [], [], []];

    public TopP1ProgramLoopState? LastState { get; private set; }

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = world.Party;
        state = new TopP1ProgramLoopState(world.Rng, party, settingsWindow.Overrides);
        LastState = state;
        beetle = null;
        helpers = null;
        tethers.Clear();
        foreach (var set in towerObjects) set.Clear();
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP1ProgramLoopState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0.10f, SpawnBeetle);
        world.Events.Add(0.10f, () => helpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaBeetle, HelperCount));
        world.Events.Add(0.20f, () => world.Map.BattleTalk(BNpcNameId.OmegaBeetle, BattleTalkId.InitiatingDirectAnalysis, 6000));
        world.Events.Add(0.20f, () => beetle?.SetTarget(party.Get(PartyRole.MainTank), follow: false));
        world.Events.Add(0.42f, WalkBeetleIn);
        world.Events.Add(3.20f, () => AutoAttack(0));
        world.Events.Add(6.22f, () => AutoAttack(1));
        world.Events.Add(9.25f, () => AutoAttack(2));
        world.Events.Add(10.32f, () => beetle?.Cast(ActionId.ProgramLoop, animationLock: 2.1f));
        world.Events.Add(15.05f, ApplyLoopDebuffs);
        world.Events.Add(16.34f, () => world.Map.AddEffect(0x00020001, 0x09));
        world.Events.Add(17.32f, () => AutoAttack(3));
        world.Events.Add(18.63f, () => SpawnTowers(0));
        world.Events.Add(20.36f, SpawnTethers);
        world.Events.Add(20.44f, () => beetle?.Cast(ActionId.Blaster, animationLock: 0.25f));
        world.Events.Add(27.66f, () => SpawnTowers(1));
        world.Events.Add(28.47f, () => ResolveTowers(0));
        world.Events.Add(28.55f, () => beetle?.Cast(ActionId.BlasterRepeat, animationLock: 9f));
        world.Events.Add(28.56f, ResolveBlasters);
        world.Events.Add(31.05f, () => ExpireLooper(1));
        world.Events.Add(31.35f, () => WalkLostMembersIntoWall(1));
        world.Events.Add(36.68f, () => SpawnTowers(2));
        world.Events.Add(37.47f, () => ResolveTowers(1));
        world.Events.Add(37.51f, () => beetle?.Cast(ActionId.BlasterRepeat, animationLock: 9f));
        world.Events.Add(37.52f, ResolveBlasters);
        world.Events.Add(40.05f, () => ExpireLooper(2));
        world.Events.Add(40.35f, () => WalkLostMembersIntoWall(2));
        world.Events.Add(45.67f, () => SpawnTowers(3));
        world.Events.Add(46.48f, () => ResolveTowers(2));
        world.Events.Add(46.48f, () => beetle?.Cast(ActionId.BlasterRepeat, animationLock: 9f));
        world.Events.Add(46.49f, ResolveBlasters);
        world.Events.Add(49.05f, () => ExpireLooper(3));
        world.Events.Add(49.35f, () => WalkLostMembersIntoWall(3));
        world.Events.Add(55.44f, () => beetle?.Cast(ActionId.BlasterLast, animationLock: 3.1f));
        world.Events.Add(55.44f, ResolveBlasters);
        world.Events.Add(55.45f, DespawnTethers);
        world.Events.Add(55.48f, () => ResolveTowers(3));
        world.Events.Add(58.05f, () => ExpireLooper(4));
        world.Events.Add(58.35f, () => WalkLostMembersIntoWall(4));
    }

    public void Tick(float delta, float elapsed) => PassTethersFromTheDead();

    public void RunInstanceEvents(SimWorld instanceWorld) => Natives.TimelinePreload.Preload(GimmickTimelines, "TopP1ProgramLoop");

    // It waits north of the middle after every reset.
    private void SpawnBeetle()
        => beetle = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OmegaBeetle, NameId: BNpcNameId.OmegaBeetle, Level: Level,
            Targetable: true, LayoutId: BNpcLayoutId.OmegaBeetle,
            Placement: new Placement(new Vector3(0f, 0f, -10f), 0f)));

    private void WalkBeetleIn()
    {
        beetle?.MoveTo(BeetleSpot, BeetleWalkSpeed);
        beetle?.KeepFacing(party.Get(PartyRole.MainTank));
    }

    // It reaches its main tank only from its hitbox's edge plus melee range, and swings only while
    // no cast or action holds it.
    private void AutoAttack(int swing)
    {
        if (beetle is not { IsActive: true, IsCasting: false, AnimationLock: false } || party.Get(PartyRole.MainTank) is not { } tank || !tank.IsAlive()) return;
        if (Vector3.Distance(beetle.Position, tank.Position) > AutoAttackReach) return;
        beetle.SetTarget(tank, follow: false);
        beetle.Cast(TopActions.AutoAttackP1, tank, state.AutoAttackVariations[swing]);
    }

    // Every seat gets an In Line number and a Looper that runs out after their set. The game
    // sends both with param 0.
    private void ApplyLoopDebuffs()
    {
        for (var number = 1; number <= 4; number++)
            foreach (var role in state.WithNumber(number))
            {
                if (party.Get(role) is not { } member || !member.IsAlive()) continue;
                member.AddStatusParam(InLineStatuses[number - 1], 0);
                member.AddStatusParam(StatusId.Looper, 0, LooperSeconds[number - 1]);
            }
    }

    private void SpawnTowers(int set)
    {
        var towers = state.Towers[set];
        foreach (var cardinal in towers.Cardinals)
        {
            var config = new EventObjectSpawnConfig
            {
                Placement = new Placement(towers.Position(cardinal), 0f),
                LayoutId = towers.LayoutId(cardinal),
                EventId = EObjId.DirectorEventId,
            };
            // UNVERIFIED: only a Looper holder lights it.
            towerObjects[set].Add(world.SpawnTower(config with { EObjId = EObjId.TowerSolo }, TowerStates, EObjId.TowerStateUnk,
                Geometry.TowerRadius, occupant: member => member.HasStatus(StatusId.Looper)));
            towerObjects[set].Add(world.SpawnEventObject(config with { EObjId = EObjId.TowerTimer, TimelineState = TimerState }));
        }
    }

    private void ResolveTowers(int set)
    {
        foreach (var tower in towerObjects[set]) tower?.Despawn();
        var towers = state.Towers[set];
        foreach (var cardinal in towers.Cardinals)
        {
            var at = new Placement(towers.Position(cardinal), 0f);
            var soaked = party.Find.InsideActionAoe(ActionId.StorageViolationSolo, at).Any(member => member.HasStatus(StatusId.Looper));
            helpers?.Next(at)?.Cast(soaked ? TopActions.LoopTower : TopActions.LoopObliteration);
        }
    }

    private void SpawnTethers()
    {
        foreach (var role in state.FirstTetherHolders)
            tethers.Add(world.Tether(End.Passable(party.Get(role)), beetle, TetherId.PassableTether));
    }

    // A holder's death passes its tether at once to a random living player holding none; with
    // nobody left, it drops.
    private void PassTethersFromTheDead()
    {
        for (var i = tethers.Count - 1; i >= 0; i--)
        {
            if (tethers[i].A.IsAlive()) continue;
            tethers[i].Despawn();
            if (NextTetherHolder() is not { } holder)
            {
                tethers.RemoveAt(i);
                continue;
            }
            tethers[i] = world.Tether(End.Passable(holder), beetle, TetherId.PassableTether);
        }
    }

    private SimCharacter? NextTetherHolder()
        => state.TetherPassOrder.Select(role => party.Get(role))
                .FirstOrDefault(member => member.IsAlive() && tethers.All(tether => tether.A != member));

    private void ResolveBlasters()
    {
        PassTethersFromTheDead();
        foreach (var holder in tethers.Select(tether => tether.A).OfType<SimCharacter>().ToList())
            helpers?.Next(beetle?.Placement() ?? default)?.Cast(TopActions.LoopBlaster, holder);
    }

    private void DespawnTethers()
    {
        foreach (var tether in tethers) tether.Despawn();
        tethers.Clear();
    }

    // An unsoaked Looper runs out into Memory Loss: the holder loses control and, 0.3s later,
    // runs straight ahead until the wall kills them. In Line, not Looper, tells who never soaked:
    // the Looper runs out on this same frame.
    private void ExpireLooper(int number)
    {
        foreach (var role in state.WithNumber(number))
        {
            if (party.Get(role) is not { } member || !member.IsAlive() || !member.HasStatus(InLineStatuses[number - 1])) continue;
            member.RemoveStatus(StatusId.Looper);
            foreach (var inLine in InLineStatuses) member.RemoveStatus(inLine);
            member.AddStatus(StatusId.DamageDown, 180f);
            member.AddStatus(StatusId.MemoryLoss, 15f);
            // A Memory Loss walk can outlast the timeline; this keeps the run open until it ends.
            world.Events.Add(15f, () => member.RemoveStatus(StatusId.MemoryLoss));
            world.Announce($"{role}'s Looper ran out: Memory Loss walks them into the wall.");
        }
    }

    private void WalkLostMembersIntoWall(int number)
    {
        foreach (var role in state.WithNumber(number))
            if (party.Get(role) is { } member && member.IsAlive() && member.HasStatus(StatusId.MemoryLoss))
                member.Walk(member.Rotation, DistanceToWall(member) + 1f, AiManager.RunSpeed);
    }

    private static float DistanceToWall(SimCharacter member)
    {
        var position = new Vector2(member.Position.X, member.Position.Z);
        var heading = new Vector2(MathF.Sin(member.Rotation), MathF.Cos(member.Rotation));
        var along = Vector2.Dot(position, heading);
        var radius = Geometry.ArenaRadius;
        return -along + MathF.Sqrt(MathF.Max(0f, along * along - position.LengthSquared() + radius * radius));
    }

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s
            ? new TopP1ProgramLoopAiReplayStateMessage(
                s.InLine.List,
                s.Towers.SelectMany(set => new[] { set.CardinalA, set.CardinalB }).ToArray(),
                s.Towers.Select(set => set.Shift).ToArray())
            : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP1ProgramLoopAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP1ProgramLoopState.FromNetworkReplay(replayWorld.Party, msg.InLine, msg.TowerCardinals, msg.TowerShifts) is not { } shadowState)
            return null;
        ((IScenarioAi<TopP1ProgramLoopState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Multiplayer;
using static AnoMech.Scenarios.Top.TopConstants;
using Actions = AnoMech.Scenarios.Top.TopActions;

namespace AnoMech.Scenarios.Top.P3HelloWorld;

public sealed class TopP3HelloWorldScenario : IMultiplayerReplayable
{
    public string Name => "Hello World";
    public IReadOnlyList<KnownHit> KnownHits => TopHits.P3HelloWorld;
    public IPhase Phase => TopZone.P3;
    public FightMoment? Moment { get; } = new(TopZone.Opening, 2, 33.8f, 310, new(ActionId.HelloWorld, 3));
    public bool SupportsMultiplayer => true;
    public bool UsesZoneHelperPool => false;
    public float BgmSecondsAtStart => 19.81f;
    public void DrawSettings() => settingsWindow.Draw();
    public bool HasPerPlayerSettings => true;
    public void DrawPerPlayerSettings() => settingsWindow.DrawPerPlayer();
    public object SettingsOverrides => settingsWindow.Overrides;
    public IReadOnlyList<string> SettingsConflicts => settingsWindow.Overrides.Validate().Problems;
    private readonly TopP3HelloWorldSettingsWindow settingsWindow = new();

    public IReadOnlyList<IScenarioAi> AiStrats => [new TopP3HelloWorldAi()];

    private static readonly float[] AutoAttackAt =
    [
        11.07f, 14.10f, 17.13f, 20.16f, 32.22f, 35.26f, 38.28f, 41.31f, 53.38f, 56.41f,
        59.43f, 62.46f, 74.53f, 77.56f, 80.59f, 83.62f, 98.73f, 101.76f, 104.78f, 107.81f,
    ];

    // A rot's burst, a tower debuff's wipe and a tether's break hits land this long after the
    // status that sets them off drops.
    private const float ExpiryHitDelay = 0.09f;

    // The server first measures a new tether this long after it goes live, so a pair already in
    // place breaks it no sooner.
    private const float TetherFirstCheck = 0.13f;

    private const float LoopStarts = 11.00f;
    private const float LoopEnds = 108.45f;

    private SimWorld world = null!;
    private SimParty party = null!;
    private TopP3HelloWorldState state = null!;

    public TopP3HelloWorldState? LastState { get; private set; }

    private SimEnemy? omega;
    private ScenarioHelperPool? towerHelpers;
    private ScenarioHelperPool? helpers;
    // The patch's four tower casters, and what each tower's cast caught once it has resolved.
    private readonly SimEnemy?[] towerCasters = new SimEnemy?[4];
    private readonly ActionResolved?[] towerResolves = new ActionResolved?[4];
    // Bug casts not yet resolved: who carried the bug, and who it reached goes into Next.
    private readonly List<(SimCharacter Caster, SimCharacter Holder, ushort Bug, ushort Debugger, List<SimCharacter> Next)> bugCasts = [];
    private readonly List<SimTether> prepTethers = [];
    private readonly List<SimTether> localTethers = [];
    private readonly List<SimTether> remoteTethers = [];
    private float tethersMeasuredFrom;
    private List<SimCharacter> stackHolders = [];
    private List<SimCharacter> defamationHolders = [];
    private readonly HashSet<SimCharacter> dead = [];
    private int resolvedPatch;
    private bool wiped;

    public void Run(SimWorld worldParam, int? selectedAi)
    {
        world = worldParam;
        party = worldParam.Party;
        state = new TopP3HelloWorldState(world.Rng, party, settingsWindow.Overrides, AutoAttackAt.Length);
        LastState = state;
        omega = null;
        towerHelpers = null;
        helpers = null;
        Array.Clear(towerCasters);
        Array.Clear(towerResolves);
        bugCasts.Clear();
        prepTethers.Clear();
        localTethers.Clear();
        remoteTethers.Clear();
        tethersMeasuredFrom = 0f;
        stackHolders = [];
        defamationHolders = [];
        dead.Clear();
        resolvedPatch = -1;
        wiped = false;
        if (selectedAi is { } idx && idx < AiStrats.Count)
            ((IScenarioAi<TopP3HelloWorldState>)AiStrats[idx]).Run(state, world);

        world.Events.Add(0.10f, SpawnOmega);
        world.Events.Add(0.10f, SpawnHelpers);
        world.Events.Add(1.00f, FaceMainTank);
        for (var k = 0; k < AutoAttackAt.Length; k++)
        {
            var swing = k;
            world.Events.Add(AutoAttackAt[k], () => AutoAttack(swing));
        }
        RealSwings.Add(world, TopActions.AutoAttackP3, () => omega, PartyRole.MainTank, 36.10f);
        world.Events.Add(2.91f, () => world.Map.BattleTalk(BNpcNameId.OmegaFinal, BattleTalkId.HelloWorld, 6000));
        world.Events.Add(3.00f, () => omega?.Cast(Actions.HelloWorld));
        world.Events.Add(7.96f, ApplyCodeSmells);
        world.Events.Add(8.01f, () => world.Map.SetWeather(176, 1f));
        world.Events.Add(8.01f, ApplyTetherCodeSmells);
        world.Events.Add(11.00f, ActivateBugs);
        world.Events.Add(11.00f, () => ShowPrepTethers(0));

        world.Events.Add(22.16f, () => CastPatch(0));
        world.Events.Add(30.99f, () => ActivateTethers(0));
        world.Events.Add(31.97f, () => ShowPrepTethers(1));
        world.Events.Add(32.12f, () => ResolvePatch(0));
        world.Events.Add(40.89f, CheckTethersExpired);

        world.Events.Add(43.21f, () => CastPatch(1));
        world.Events.Add(52.00f, () => ActivateTethers(1));
        world.Events.Add(52.98f, () => ShowPrepTethers(2));
        world.Events.Add(53.19f, () => ResolvePatch(1));
        world.Events.Add(61.90f, CheckTethersExpired);

        world.Events.Add(64.26f, () => CastPatch(2));
        world.Events.Add(73.00f, () => ActivateTethers(2));
        world.Events.Add(73.98f, () => ShowPrepTethers(3));
        world.Events.Add(74.26f, () => ResolvePatch(2));
        world.Events.Add(82.90f, CheckTethersExpired);

        world.Events.Add(85.30f, () => CastPatch(3));
        world.Events.Add(93.99f, () => ActivateTethers(3));
        world.Events.Add(95.34f, () => ResolvePatch(3));
        world.Events.Add(103.89f, CheckTethersExpired);

        world.Events.Add(108.45f, () => omega?.Cast(Actions.CriticalError));
        world.Events.Add(116.43f, () => world.Map.SetWeather(79, 1f));
    }

    public void Tick(float delta, float elapsed)
    {
        WipeOnAnyDeath();
        TickTethers(remoteTethers, tether => tether.StretchGt(Geometry.HwTetherBreakDistance));
        TickTethers(localTethers, tether => tether.StretchLt(Geometry.HwTetherBreakDistance));
        SpreadRots();
    }

    private void SpawnOmega()
    {
        omega = world.SpawnEnemy(new EnemySpawnConfig(
            BNpcBaseId: BNpcBaseId.OmegaFinal,
            NameId: BNpcNameId.OmegaFinal,
            Level: Level,
            Targetable: true,
            LayoutId: BNpcLayoutId.OmegaFinal,
            Placement: new Placement(Vector3.Zero, MathF.PI)));
    }

    // Casts on a helper spawned the same frame play no animation, so the pools exist well before
    // their first cast.
    private void SpawnHelpers()
    {
        towerHelpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaFinal, 4);
        helpers = new ScenarioHelperPool(world, BNpcBaseId.OmegaHelper, BNpcNameId.OmegaFinal, 16);
    }

    private void FaceMainTank()
    {
        if (party.Get(PartyRole.MainTank) is not { } tank) return;
        omega?.SetTarget(tank, follow: false);
        omega?.KeepFacing(tank);
    }

    private void AutoAttack(int swing) => Actions.FinalOmegaAutoAttack(omega, party.Get(PartyRole.MainTank), state.AutoAttackSwings[swing]);

    private IEnumerable<SimCharacter> Members(HelloWorldRole role, int patch)
        => state.WithRole(role, patch).Select(party.Get).OfType<SimCharacter>();

    private HelloWorldRole? RoleOf(SimCharacter member, int patch)
        => member is ISimPartyMember { Role: var role } ? state.RoleIn(role, patch) : null;

    private static string Who(SimCharacter member) => member is ISimPartyMember { Role: var role } ? role.ToString() : "someone";

    private static string CompassName(Vector3 at) => new Direction(Compass.Bearing(new Vector2(at.X, at.Z)) * MathF.PI / 180f).Name();

    // It is not viable to capture how every wipe can occur accurately, instead, when something doesn't happen that is supposed to happen (like rot not passing), we just wipe, instead of simulating the effects of that happening later on, I doubt I can capture accurately what happens anyways, and it wouldn't be very useful anyways? Feel like just wiping the moment something goes wrong here is better than wiping at the next pass or worse at the raidwide, makes it less obvious what would happen.
    private void Wipe(uint actionId, string reason)
    {
        if (AnnounceWipe(reason)) party.WipeAllPlayers(actionId, $"Hello World wipe: {reason}");
    }

    // Once per run: false when the party is already going down.
    private bool AnnounceWipe(string reason)
    {
        if (wiped) return false;
        wiped = true;
        DiagnosticLog.Info($"[TopP3HelloWorld] Wipe: {reason}.");
        world.Announce($"Hello World wipe: {reason}.");
        return true;
    }

    // The loop needs every player for every patch.
    private void WipeOnAnyDeath()
    {
        foreach (var member in party.AllMembers())
        {
            if (member.IsAlive() || !dead.Add(member)) continue;
            if (world.Events.Elapsed is >= LoopStarts and <= LoopEnds)
                Wipe(Actions.HelloWorld.ActionId, $"{Who(member)} died, and the loop can't go on without them");
        }
    }

    // Everyone must share a stack before Latent Synchronization Bug runs out; the first Christmas
    // pair must take a defamation before Latent Defect does.
    private void ApplyCodeSmells()
    {
        party.ForEachActive(member => GiveDeadline(member, StatusId.HWNeedStack, 69f, Actions.LatentSynchronizationDefect));
        foreach (var member in Members(HelloWorldRole.Local, 0))
            GiveDeadline(member, StatusId.HWNeedDefamation, 27f, Actions.LatentDefectExpired);
        foreach (var member in Members(HelloWorldRole.Defamation, 0))
        {
            member.AddStatus(StatusId.HWPrepDefamation, 3f);
            member.AddStatus(state.DefamationColor.PrepStatusId, 3f);
        }
        foreach (var member in Members(HelloWorldRole.Stack, 0))
        {
            member.AddStatus(StatusId.HWPrepStack, 3f);
            member.AddStatus(state.StackColor.PrepStatusId, 3f);
        }
    }

    private void GiveDeadline(SimCharacter member, ushort statusId, float duration, EnemyAction expiry)
    {
        if (member.AddStatus(statusId, duration) is { } deadline)
            deadline.RanOut = () => helpers?.Next(member.Placement())?.Cast(expiry, member);
    }

    // A tether's code smell counts down to the patch whose tether it becomes.
    private void ApplyTetherCodeSmells()
    {
        foreach (var role in PerRole.All)
        {
            if (party.Get(role) is not { } member) continue;
            for (var patch = 0; patch < 4; patch++)
            {
                var statusId = state.RoleIn(role, patch) switch
                {
                    HelloWorldRole.Local => StatusId.HWPrepLocalTether,
                    HelloWorldRole.Remote => StatusId.HWPrepRemoteTether,
                    _ => (ushort)0,
                };
                if (statusId != 0) member.AddStatus(statusId, 23f + 21f * patch);
            }
        }
    }

    private void ActivateBugs()
    {
        defamationHolders = Members(HelloWorldRole.Defamation, 0).ToList();
        stackHolders = Members(HelloWorldRole.Stack, 0).ToList();
        foreach (var member in defamationHolders)
        {
            GiveBug(member, StatusId.HWDefamation, StatusId.HWImmuneDefamation);
            GiveRot(member, state.DefamationColor);
        }
        foreach (var member in stackHolders)
        {
            GiveBug(member, StatusId.HWStack, StatusId.HWImmuneStack);
            GiveRot(member, state.StackColor);
        }
    }

    // A bug's debugger comes on the moment the bug runs out, a beat before the bug's own hit.
    private static void GiveBug(SimCharacter member, ushort bugStatusId, ushort debuggerStatusId)
    {
        if (member.AddStatus(bugStatusId, 21f) is { } bug)
            bug.RanOut = () => GiveDebugger(member, debuggerStatusId);
    }

    private static void GiveDebugger(SimCharacter holder, ushort debuggerStatusId)
    {
        if (!holder.HasStatus(debuggerStatusId)) holder.AddStatus(debuggerStatusId);
    }

    private void GiveRot(SimCharacter member, RotColor color)
    {
        if (member.AddStatus(color.RotStatusId, 27f) is { } rot)
            rot.RanOut = () => RotRanOut(member, color);
    }

    private void ShowPrepTethers(int patch)
    {
        var locals = Members(HelloWorldRole.Local, patch).ToArray();
        var remotes = Members(HelloWorldRole.Remote, patch).ToArray();
        if (locals.Length == 2) prepTethers.Add(world.Tether(locals[0], locals[1], TetherId.HWPrepLocal));
        if (remotes.Length == 2) prepTethers.Add(world.Tether(remotes[0], remotes[1], TetherId.HWPrepRemote));
    }

    private void CastPatch(int patch)
    {
        omega?.Cast(ActionId.LatentDefect, animationLock: 4.1f);
        var towers = state.Towers[patch];
        Array.Clear(towerResolves);
        for (var i = 0; i < 4; i++)
        {
            towerCasters[i] = towerHelpers?.At(i, new Placement(towers.Position(i), 0f).Face(Vector3.Zero));
            towerCasters[i]?.Cast(towers.ColorOf(i).Tower);
        }
    }

    public void OnActionResolved(ActionResolved resolved)
    {
        TowerResolved(resolved);
        BugResolved(resolved);
    }

    private void TowerResolved(ActionResolved resolved)
    {
        if (RotColor.Both.FirstOrDefault(color => resolved.Action == color.Tower) is not { } color) return;
        var i = Array.IndexOf(towerCasters, resolved.Caster as SimEnemy);
        if (i < 0) return;
        towerResolves[i] = resolved;
        if (resolved.Hits.Count == 0) towerCasters[i]?.Cast(color.TowerUnsoaked);
    }

    private void ActivateTethers(int patch)
    {
        var locals = Members(HelloWorldRole.Local, patch).ToArray();
        var remotes = Members(HelloWorldRole.Remote, patch).ToArray();
        foreach (var tether in prepTethers.Where(tether => locals.Contains(tether.A) || remotes.Contains(tether.A)).ToList())
        {
            tether.Despawn();
            prepTethers.Remove(tether);
        }
        if (locals.Length == 2) localTethers.Add(world.Tether(locals[0], locals[1], TetherId.HWLocal, 10f, StatusId.HWLocalTether));
        if (remotes.Length == 2) remoteTethers.Add(world.Tether(remotes[0], remotes[1], TetherId.HWRemote, 10f, StatusId.HWRemoteTether));
        tethersMeasuredFrom = world.Events.Elapsed + TetherFirstCheck;
    }

    // Longer than a hit waits for a guest (EnemyActionHandler.LongestWait).
    private const float TowersLatest = 0.5f;

    // With a simulated ping the towers are decided as they show, up to 0.04s after this is due.
    private void ResolvePatch(int patch)
    {
        var due = world.Events.Elapsed;
        void Try()
        {
            if (!world.Party.SimulatesPing) JudgePatch(patch);
            else if (world.Events.Elapsed - due < TowersLatest && towerResolves.Contains(null)) world.Events.Add(0.001f, Try);
            else world.Events.Backdated(due, () => JudgePatch(patch));
        }
        Try();
    }

    // An unsoaked tower's own raidwide is already on its way.
    private void JudgePatch(int patch)
    {
        resolvedPatch = patch;
        var towers = state.Towers[patch];
        if (Array.FindIndex(towerResolves, tower => tower is { Hits.Count: 0 }) is var unsoaked and >= 0)
        {
            AnnounceWipe($"the {towers.ColorOf(unsoaked)} tower at {CompassName(towers.Position(unsoaked))} went unsoaked");
            return;
        }
        CheckTowerSoakers(patch);
        CheckWhoTheBugsReach(patch);
        var nextStacks = ResolveBugs(stackHolders, Actions.CriticalSynchronizationBug, StatusId.HWStack, StatusId.HWImmuneStack);
        var nextDefamations = ResolveBugs(defamationHolders, Actions.CriticalOverflowBug, StatusId.HWDefamation, StatusId.HWImmuneDefamation);
        stackHolders = nextStacks;
        defamationHolders = nextDefamations;
    }

    // A soaker's tower debuff is spent by their own rot's burst; one that runs out first wipes.
    private void CheckTowerSoakers(int patch)
    {
        var towers = state.Towers[patch];
        for (var i = 0; i < towerResolves.Length; i++)
        {
            if (towerResolves[i] is not { } tower) continue;
            var color = towers.ColorOf(i);
            foreach (var soaker in tower.Hits.Except(tower.Killed))
            {
                if (!soaker.HasStatus(color.RotStatusId))
                    Wipe(color.Tower.ActionId, $"{Who(soaker)} stood in the {color} tower at {CompassName(towers.Position(i))} without its rot");
                else if (soaker.FindStatus(color.TowerStatusId) is { } debuff)
                    debuff.RanOut = () => world.Events.Add(ExpiryHitDelay, () => ExpireTowerDebuff(soaker, color));
            }
        }
    }

    private void ExpireTowerDebuff(SimCharacter holder, RotColor color)
    {
        if (!holder.IsAlive()) return;
        AnnounceWipe($"{Who(holder)}'s {color} tower debuff ran out before their rot did");
        helpers?.Next(holder.Placement())?.Cast(color.TowerExpired, holder);
    }

    // Each stack is shared by its holder and one blue tether, each defamation taken by one Christmas
    // tether; in the last patch every tether stacks and no one takes a defamation.
    private void CheckWhoTheBugsReach(int patch)
    {
        var lastPatch = patch == 3;
        var stack = Actions.CriticalSynchronizationBug.ActionId;
        var stacksTaken = new Dictionary<SimCharacter, int>();
        foreach (var holder in stackHolders.Where(holder => holder.IsAlive()))
        {
            var reached = party.Find.InsideActionAoe(stack, holder.Placement()).Where(hit => hit != holder).ToList();
            if (reached.Count == 0) Wipe(stack, $"no one shared {Who(holder)}'s stack");
            foreach (var hit in reached)
            {
                var role = RoleOf(hit, patch);
                if (role != HelloWorldRole.Remote && !(lastPatch && role == HelloWorldRole.Local))
                    Wipe(stack, $"{Who(holder)}'s stack reached {Who(hit)}");
                stacksTaken[hit] = stacksTaken.GetValueOrDefault(hit) + 1;
            }
        }
        if (!lastPatch)
            foreach (var remote in Members(HelloWorldRole.Remote, patch).Where(member => member.IsAlive()))
            {
                var taken = stacksTaken.GetValueOrDefault(remote);
                if (taken == 0) Wipe(stack, $"{Who(remote)} didn't take a stack");
                else if (taken > 1) Wipe(stack, $"{Who(remote)} took both stacks");
            }

        var defamation = Actions.CriticalOverflowBug.ActionId;
        var defamationsTaken = new Dictionary<SimCharacter, int>();
        foreach (var holder in defamationHolders.Where(holder => holder.IsAlive()))
            foreach (var hit in party.Find.InsideActionAoe(defamation, holder.Placement()).Where(hit => hit != holder))
            {
                if (lastPatch || RoleOf(hit, patch) != HelloWorldRole.Local)
                    Wipe(defamation, $"{Who(holder)}'s defamation reached {Who(hit)}");
                defamationsTaken[hit] = defamationsTaken.GetValueOrDefault(hit) + 1;
            }
        if (lastPatch) return;
        foreach (var local in Members(HelloWorldRole.Local, patch).Where(member => member.IsAlive()))
        {
            var taken = defamationsTaken.GetValueOrDefault(local);
            if (taken == 0) Wipe(defamation, $"{Who(local)} didn't take a defamation");
            else if (taken > 1) Wipe(defamation, $"{Who(local)} took both defamations");
        }
    }

    // Whoever a bug reaches takes it on, unless that bug's debugger turns it away and is spent.
    private List<SimCharacter> ResolveBugs(List<SimCharacter> holders, EnemyAction bug, ushort bugStatusId, ushort debuggerStatusId)
    {
        var next = new List<SimCharacter>();
        foreach (var holder in holders.Where(holder => holder.IsAlive()))
        {
            holder.RemoveStatus(bugStatusId);
            GiveDebugger(holder, debuggerStatusId);
            if (helpers?.Next(holder.Placement()) is not { } helper) continue;
            bugCasts.Add((helper, holder, bugStatusId, debuggerStatusId, next));
            helper.Cast(bug, holder);
        }
        return next;
    }

    private void BugResolved(ActionResolved resolved)
    {
        if (resolved.Action != Actions.CriticalSynchronizationBug && resolved.Action != Actions.CriticalOverflowBug) return;
        var index = bugCasts.FindIndex(bug => bug.Caster == resolved.Caster);
        if (index < 0) return;
        var (_, holder, bugStatusId, debuggerStatusId, next) = bugCasts[index];
        bugCasts.RemoveAt(index);
        foreach (var hit in resolved.Hits.Except(resolved.Killed).Where(hit => hit != holder))
        {
            if (hit.HasStatus(debuggerStatusId))
                hit.RemoveStatus(debuggerStatusId);
            else if (!next.Contains(hit))
            {
                GiveBug(hit, bugStatusId, debuggerStatusId);
                next.Add(hit);
            }
        }
    }

    // Anyone who touches a rot catches their own copy, unless that colour's debugger or a copy of
    // it is already on them.
    private void SpreadRots()
    {
        foreach (var color in RotColor.Both)
            foreach (var holder in party.ActiveMembers().Where(member => member.HasStatus(color.RotStatusId)).ToList())
                foreach (var other in party.Find.InsideCircle(holder.Position, Geometry.HwRotPassRadius))
                {
                    if (other == holder || other.HasStatus(color.RotStatusId) || other.HasStatus(color.DebuggerStatusId)) continue;
                    if (!MeantToTake(other, color))
                    {
                        Wipe(color.Burst.ActionId, $"{Who(holder)}'s {color} rot passed to {Who(other)}");
                        return;
                    }
                    GiveRot(other, color);
                }
    }

    private bool MeantToTake(SimCharacter member, RotColor color)
    {
        if (resolvedPatch is < 0 or >= 3) return false;
        var taker = color == state.DefamationColor ? HelloWorldRole.Local : HelloWorldRole.Remote;
        return RoleOf(member, resolvedPatch) == taker;
    }

    // The holder gets its debugger as the rot runs out, and the burst follows; by then both tether
    // players meant to take that colour must have it.
    private void RotRanOut(SimCharacter holder, RotColor color)
    {
        CheckRotsTaken(holder, color);
        GiveDebugger(holder, color.DebuggerStatusId);
        world.Events.Add(ExpiryHitDelay, () =>
        {
            if (holder.IsAlive()) helpers?.Next(holder.Placement())?.Cast(color.Burst, holder);
        });
    }

    private void CheckRotsTaken(SimCharacter holder, RotColor color)
    {
        if (resolvedPatch is < 0 or >= 3) return;
        var takers = RoleOf(holder, resolvedPatch) switch
        {
            HelloWorldRole.Defamation when color == state.DefamationColor => HelloWorldRole.Local,
            HelloWorldRole.Stack when color == state.StackColor => HelloWorldRole.Remote,
            _ => (HelloWorldRole?)null,
        };
        if (takers is not { } role) return;
        foreach (var member in Members(role, resolvedPatch).Where(member => member.IsAlive() && !member.HasStatus(color.RotStatusId)))
            Wipe(color.Burst.ActionId, $"{Who(member)} never took a {color} rot before {Who(holder)}'s ran out");
    }

    private void TickTethers(List<SimTether> tethers, Predicate<SimTether> breaks)
    {
        if (world.Events.Elapsed < tethersMeasuredFrom) return;
        foreach (var tether in tethers.Where(tether => breaks(tether)).ToList())
        {
            tethers.Remove(tether);
            BreakTether(tether);
        }
    }

    // The regression drops as the tether breaks; the hits follow, from a helper put on each end.
    // Each leaves two stacks of a short Magic Vulnerability Up and Thrice-come Ruin, so a second
    // break before they fall off is lethal.
    private void BreakTether(SimTether tether)
    {
        if (!tether.IsActive || tether.A is not { } a || tether.B is not { } b) return;
        tether.Despawn();
        Placement[] ends = [a.Placement(), b.Placement()];
        world.Events.Add(ExpiryHitDelay, () =>
        {
            foreach (var end in ends) helpers?.Next(end)?.Cast(Actions.HwTetherBreak);
        });
    }

    private void FailTether(SimTether tether)
    {
        if (!tether.IsActive) return;
        tether.Despawn();
        AnnounceWipe($"{(tether.A is { } a ? Who(a) : "?")} and {(tether.B is { } b ? Who(b) : "?")}'s {TetherName(tether)} didn't break in time");
        helpers?.Next(tether.A?.Placement() ?? default)?.Cast(Actions.HwTetherFail);
    }

    private string TetherName(SimTether tether)
        => localTethers.Contains(tether) ? "Christmas tether" : remoteTethers.Contains(tether) ? "blue tether" : "tether";

    private void CheckTethersExpired()
    {
        foreach (var tether in localTethers.Concat(remoteTethers).ToList()) FailTether(tether);
        localTethers.Clear();
        remoteTethers.Clear();
    }

    public MpMessage? BuildReplayStateMessage()
        => LastState is { } s ? new TopP3HelloWorldAiReplayStateMessage(
            s.Pairs.List, s.DefamationColor == RotColor.Red,
            s.Towers.Select(towers => towers.Intercardinal).ToArray(), s.Towers.Select(towers => towers.RedStart).ToArray())
        : null;

    public object? StartReplay(MpMessage message, int aiIndex, PartyRole myRole, SimWorld replayWorld)
    {
        if (message is not TopP3HelloWorldAiReplayStateMessage msg || aiIndex < 0 || aiIndex >= AiStrats.Count) return null;
        if (TopP3HelloWorldState.FromNetworkReplay(replayWorld.Party, msg.Pairs, msg.DefamationIsRed, msg.Intercardinal, msg.RedStart) is not { } shadowState)
            return null;
        ((IScenarioAi<TopP3HelloWorldState>)AiStrats[aiIndex]).Run(shadowState, replayWorld);
        return shadowState;
    }
}

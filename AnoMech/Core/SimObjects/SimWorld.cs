using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios;
using Dalamud.Game.Text;
using System.Numerics;
using AnoMech.Core;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Map;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.SimObjects;

// Holds the live game state Game manipulates, in two lifetimes: Map and Party last the zone stay,
// the children (enemies, tethers, waymarks, ...) one run, gone in Despawn. Spawn entry points
// (ApplyParty, SpawnEnemy, Tether, PlaceWaymarks, EnforceArenaBoundary) construct the SimObject
// and register it for teardown. Zone loading and map effects go through world.Map.
public sealed class SimWorld : ISimObject, IDisposable
{
    // Ownership
    private readonly SimChildren children = new();
    private readonly EnemyList enemyList = new();
    internal int NextEnemyListTurn() => enemyList.NextTurn();
    private readonly PartyEnmity partyEnmity = new();

    // Zone loading and map effects entry point.
    public MapController Map { get; } = new();

    // Scenario geometry: areas party bots steer around while moving. Empty by
    // default (straight-line movement). Scenarios mutate it over their timeline
    // (Add/Remove/Clear); bots hold this one instance across runs, cleared on Despawn.
    public ObstacleField Obstacles { get; } = new();

    // No members outside a zone stay. Ticked before the children, which reference it.
    public SimParty Party { get; } = new();
    public IEnumerable<ISimObject> Children => children;
    // Root container — Game owns its lifetime; no parent reaps it.
    public bool IsActive => true;
    public EventScheduler Events { get; }

    // This run's, on every client in it; null while nobody's HP moves.
    internal FightNumbers? Numbers { get; set; }

    // The level those numbers are for.
    internal int FightLevel { get; set; }

    // What an action of a player, a bot or a pet does some time after it. Apart from Events: it runs on in a
    // frozen run, and a run ends without waiting for it.
    internal EventScheduler PressEvents { get; } = new();
    // The zone's origin for as long as an InstanceSession holds it; outlives the runs inside it.
    public Vector3 ScenarioOrigin { get; set; }

    // The run's mechanic randomness; engine noise draws from a named Stream instead, so it
    // can't shift these rolls. Replaced per run by Game (see Reseed).
    public Rng Rng { get; private set; } = Rng.Detached;
    private readonly Dictionary<string, Rng> streams = new();

    public void Reseed(int seed)
    {
        Rng = new Rng(seed);
        streams.Clear();
    }

    // This run's independent stream for one consumer, created on first use.
    public Rng Stream(string name)
    {
        if (!streams.TryGetValue(name, out var stream))
            streams[name] = stream = Rng.Fork(name);
        return stream;
    }

    // Converts between scenario-local coordinates (the SimXxx public API) and
    // world/global coordinates (the engine's GameObject->Position). Shared by
    // every SimCharacter (injected as a protected field) and used by spawners
    // for the pre-construction native writes. Reads ScenarioOrigin live.
    public Coordinates Coordinates { get; }

    public SimWorld(EventScheduler events)
    {
        Events = events;
        SimEvents = new SimEvents(events);
        Coordinates = new Coordinates(() => ScenarioOrigin);
    }

    // A fixed end is just the character; dynamic ends are End.Passable(...) /
    // End.FarthestPlayer(). `from` hosts the channeling VFX (drawn from → to), so
    // argument order picks the visual direction. The overload pair enforces "at
    // least one fixed end" at compile time: two dynamic ends match neither overload
    // (nor the both-character convenience) and won't compile — no runtime guard.
    public SimTether Tether(SimCharacter? from, ITetherEnd to, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(End.Fixed(from), to, tetherId, duration, debuffStatusId);
    public SimTether Tether(DynamicEnd from, SimCharacter? to, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(from, End.Fixed(to), tetherId, duration, debuffStatusId);
    public SimTether Tether(SimCharacter? a, SimCharacter? b, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(End.Fixed(a), End.Fixed(b), tetherId, duration, debuffStatusId);
    public SimTether TetherFarestPlayer(SimCharacter? a, ushort tetherId, float duration = 0f, ushort debuffStatusId = 0)
        => CreateTether(End.Fixed(a), End.FarthestPlayer(), tetherId, duration, debuffStatusId);


    private SimTether CreateTether(ITetherEnd from, ITetherEnd to, ushort tetherId, float duration, ushort debuffStatusId)
    {
        var tether = new SimTether(from, to, new TetherContext(Party.Find, tetherId, Rng, OnTether), debuffStatusId, duration, SimEvents);
        children.Add(tether);
        return tether;
    }

    private bool OnTether(SimCharacter member, ushort tetherId)
    {
        foreach (var child in children)
            if (child is SimTether { IsActive: true } tether && tether.TetherId == tetherId
                && (ReferenceEquals(tether.A, member) || ReferenceEquals(tether.B, member)))
                return true;
        return false;
    }

    
    public SimEnemy? SpawnEnemy(EnemySpawnConfig config)
    {
        var enemy = SimEnemy.Spawn(config, this);
        if (enemy != null) children.Add(enemy);
        return enemy;
    }

    // The zone's helpers, spawned at the start of every run as retail spawns them at every pull's.
    internal void SpawnHelperPool(HelperPool pool)
    {
        var config = new EnemySpawnConfig(BNpcBaseId: pool.BNpcBaseId, Level: 1, EnemyList: EnemyListMode.Never,
            Visibility: SpawnVisibility.InvisibleHelper);
        var helpers = Enumerable.Range(0, pool.Count).Select(_ => SpawnEnemy(config)).OfType<SimEnemy>().ToList();
        children.SetSingleton(new SimHelperPool(helpers));
    }

    private readonly Dictionary<uint, SimEnemy> standingActors = [];

    // Hidden, untargetable and never listed, whatever `actors` says of it.
    internal void SpawnStandingActors(IReadOnlyList<EnemySpawnConfig> actors)
    {
        foreach (var actor in actors)
        {
            if (children.OfType<SimEnemy>().Any(e => e.BNpcBaseId == actor.BNpcBaseId)) continue;
            var config = actor with { Targetable = false, EnemyList = EnemyListMode.Never, Visibility = SpawnVisibility.HiddenUntilShown };
            if (SpawnEnemy(config) is { } standing) standingActors[actor.BNpcBaseId] = standing;
        }
    }

    // The zone's standing actor of that base, for a scenario that brings it in: spawning its own
    // would leave two. Null when the scenario spawned one at the start.
    public SimEnemy? StandingActor(uint bnpcBaseId) => standingActors.GetValueOrDefault(bnpcBaseId);

    // A pooled cast dropped because every helper was still busy: the zone's pool is too small for
    // what the scenario casts at once.
    public event Action<uint>? HelperPoolExhausted;

    internal void CastFromHelper(SimEnemy parent, EnemyAction action, CastTarget target, Placement at, byte animationVariation)
    {
        if (children.Singleton<SimHelperPool>()?.Cast(parent, action, target, at, animationVariation) == true) return;
        DiagnosticLog.Warn($"Helper pool exhausted: {Natives.Data.ActionName(action.ActionId)} ({action.ActionId}) for {parent.DisplayName} dropped.");
        HelperPoolExhausted?.Invoke(action.ActionId);
    }

    internal void HelperCastCancelled(SimEnemy helper) => children.Singleton<SimHelperPool>()?.Unlink(helper);

    // Allocates an EventObject actor in EventObjectManager's 40-slot pool and
    // wires it to the given EObj sheet row. Mirror of SpawnEnemy for the EObj
    // side of the engine — see SimEventObject / EventObjectSpawn for details.
    public SimEventObject? SpawnEventObject(EventObjectSpawnConfig config)
    {
        var eo = SimEventObject.Spawn(config, Coordinates, Events);
        if (eo != null) children.Add(eo);
        return eo;
    }

    internal SimAreaObject? SpawnAreaObject(AreaObjectSpawnConfig config)
    {
        var area = SimAreaObject.Spawn(config, Coordinates);
        if (area != null) children.Add(area);
        return area;
    }

    // EventObject tower variant — picks `states[count]` each tick based on how
    // many party members stand within `radius` of the EObj (counts past the
    // array length clamp to the last entry), only those `occupant` accepts when
    // given. Bound to the current Party so AI and scenario movement drive the visual.
    public SimTower? SpawnTower(EventObjectSpawnConfig config, ushort[] states, uint stateUnk, float radius,
        Func<SimCharacter, bool>? occupant = null)
    {
        var tower = SimTower.Spawn(config, Coordinates, Events, states, stateUnk, radius, Party, occupant);
        if (tower != null) children.Add(tower);
        return tower;
    }

    // Places the scenario's waymark layout (scenario-local offsets), replacing any markers already
    // placed.
    public void PlaceWaymarks(IReadOnlyList<Waymark> layout)
        => children.GetOrAdd(() => new SimWaymarks(Coordinates)).Place(layout);

    // Per-frame arena fence centered on ScenarioOrigin. Kills any active
    // party member (player included) who leaves `shape`, except whoever `spares` says is over it, not on it.
    // `fell` is told of everyone it kills.
    public void EnforceArenaBoundary(IArenaShape shape, string cause = "Walked out of arena", Func<SimCharacter, bool>? spares = null, Action<SimCharacter>? fell = null)
        => children.SetSingleton(new SimArenaBoundary(Party, shape, cause, spares, fell));

    // The fence stops killing for the rest of the run, as a death wall does when its arena edge
    // comes down.
    public void LowerArenaBoundary() => children.Singleton<SimArenaBoundary>()?.Lower();

    // The run's arena ring, fencing or lowered; null when the run has none.
    public float? ArenaRingRadius => children.Singleton<SimArenaBoundary>()?.Shape switch
    {
        CircleArena ring => ring.Radius,
        HoledArena floor => floor.Radius,
        _ => null,
    };

    // Where the server stops an NPC a knockback pushes: a circle this far from ScenarioOrigin. Set by
    // the zone for the run; without it a push goes its full distance.
    public float? NpcKnockbackStopRadius { get; private set; }

    public void StopNpcKnockbacksAt(float radius) => NpcKnockbackStopRadius = radius;

    // How far an NPC at `position` (scenario-local) pushed away from `from` goes, at most `distance`.
    public float NpcPushDistance(Vector3 position, Vector3 from, float distance)
    {
        if (NpcKnockbackStopRadius is not { } radius) return distance;
        var start = new Vector2(position.X, position.Z);
        var away = start - new Vector2(from.X, from.Z);
        if (away == Vector2.Zero) return distance;
        var direction = Vector2.Normalize(away);
        var along = Vector2.Dot(start, direction);
        var discriminant = along * along - (start.LengthSquared() - radius * radius);
        var toCircle = discriminant <= 0f ? 0f : MathF.Max(0f, -along + MathF.Sqrt(discriminant));
        return MathF.Min(distance, toCircle);
    }

    // Plays for the rest of the run, replacing any track already playing.
    public void PlayBgm(ushort bgmId, float secondsIn = 0f)
        => children.SetSingleton(new SimBgm()).Play(bgmId, secondsIn);

    // The fight's own change of track (IBgm.Switch); nothing while music is suppressed. Each client
    // plays its own music, so these belong in RunInstanceEvents.
    public void SwitchBgm(ushort bgmId) => children.Singleton<SimBgm>()?.Switch(bgmId);

    public void SilenceBgm() => children.Singleton<SimBgm>()?.Silence();

    // True when `local` (scenario-local) is outside the active arena fence; false
    // when the current scenario enforces no boundary.
    public bool IsOutsideArena(Vector3 local)
        => children.Singleton<SimArenaBoundary>()?.Shape.IsOutside(local) ?? false;

    // A scenario message the whole party should see (which arrow was missed, why everyone just
    // died). Printed here and mirrored to peers, which have no other channel for mid-run text.
    public event Action<string>? Announced;

    public void Announce(string text)
    {
        Plugin.ChatGui.Print(new XivChatEntry { Type = XivChatType.SystemMessage, Message = $"[AnoMech] {text}" });
        Announced?.Invoke(text);
    }

    // The run failed without anyone dying, e.g. a puzzle retail only punishes minutes later. Play
    // the mechanic out as retail does; `freeze` when the scenario can't go on from here, which
    // freezes the run 5s later as a death does.
    public event Action<string, bool>? Failed;

    public void Fail(string reason, bool freeze = false) => Failed?.Invoke(reason, freeze);

    internal SimEvents SimEvents { get; }

    private readonly List<Action<LimitBreakLanding>> limitBreakRules = [];

    // For the rest of the run, `handler` hears every limit break as it lands, whoever used it: what
    // it hits is the scenario's to decide.
    public void OnLimitBreakLanded(Action<LimitBreakLanding> handler) => limitBreakRules.Add(handler);

    // The local player's instant limit break lands inside the client's own action hook, where an
    // exception would reach the game.
    internal void RunLimitBreakRules(LimitBreakLanding landing)
    {
        foreach (var handler in limitBreakRules.ToList())
        {
            try { handler(landing); }
            catch (Exception e) { DiagnosticLog.Warn($"[SimWorld] A limit break handler threw: {e}"); }
        }
    }

    // A one-shot VFX sheet row at a scenario-local point, e.g. FRU's Return marker (1013) under each
    // player. Shown on this client only.
    public void PlaceGroundVfx(uint vfxId, Vector3 position)
        => Party.Player?.ActorControl.PlaceGroundVfx(vfxId, Coordinates.ToGlobal(position));

    // Seats the run's roster, spawning only the seats that changed since the last run. Must be
    // called after ScenarioOrigin is set and the run reseeded: the spawn ring draws from it.
    public void ApplyParty(IReadOnlyList<PartySlot?> roster)
    {
        SeatParty(roster);
        Party.EnterCombat();
    }

    // ApplyParty without entering combat: the party standing in the zone before a run starts.
    public void SeatParty(IReadOnlyList<PartySlot?> roster) => Party.Apply(roster, this);

    public void Tick(float deltaSeconds)
    {
        PressEvents.Tick(deltaSeconds);
        Map.Tick();
        Party.Tick(deltaSeconds);
        children.Update(deltaSeconds);
        enemyList.Tick(children.OfType<SimEnemy>(), Party.Player, deltaSeconds);
        partyEnmity.Tick(children.OfType<SimEnemy>(), Party, deltaSeconds);
        SimEvents.Dispatch();
    }

    // A frozen run holds the fight, not the players' buttons: what they give anyone still lands, shows and
    // runs out, and their pets go on.
    internal void TickFrozen(float deltaSeconds)
    {
        PressEvents.Tick(deltaSeconds);
        foreach (var member in Party.AllMembers()) member.TickFrozen(deltaSeconds);
        foreach (var enemy in children.OfType<SimEnemy>().Where(e => e.IsActive)) enemy.TickFrozen(deltaSeconds);
        Party.Pets.Tick(deltaSeconds);
    }

    // The run's teardown; the party stays. The listener goes first, so the teardown raises nothing.
    public void Despawn()
    {
        SimEvents.Clear();
        PressEvents.Clear();
        children.Despawn();
        standingActors.Clear();
        enemyList.Clear();
        partyEnmity.Clear();
        Obstacles.Clear();
        limitBreakRules.Clear();
        NpcKnockbackStopRadius = null;
        Party.EndRun();
        Numbers = null;
    }

    public void DespawnParty() => Party.Despawn();

    public void Dispose()
    {
        Despawn();
        DespawnParty();
    }
}

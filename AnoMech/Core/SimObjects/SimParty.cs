using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.EnemyActions;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects.Pets;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects;

// Fixed-size 8-slot party indexed by PartyRole. Each slot holds either a
// SimPartyNpc (spawned doppel) or the SimPlayer (the player's own role) — both
// ISimPartyMember. Slots are stored/returned as SimCharacter so they thread
// straight into the character-typed engine APIs (world.Tether, AddStatus, ...);
// the party-slot facets (Role, Knockback) are reached by casting to
// ISimPartyMember.
//
// HUD mirroring is owned by SimWorld (not SimParty) — see SimWorld.partyHud —
// so the addon-lifecycle listener has the same lifespan as the plugin and the
// SimParty.Empty sentinel doesn't accidentally register one at static init.
public sealed class SimParty : ISimObject
{
    public static readonly SimParty Empty = new();

    private readonly SimCharacter?[] slots = new SimCharacter?[8];

    public SimParty()
    {
        Find = new CharacterFind<SimCharacter>(ActiveMembers);
        LimitBreak = new LimitBreakGauge(() => Player?.ActorControl);
    }

    public CharacterFind<SimCharacter> Find { get; }

    public LimitBreakGauge LimitBreak { get; }

    public PartyPets Pets { get; } = new();

    // Null while nobody's HP moves.
    public PartyHealth? Health { get; private set; }

    internal void StartHealth(FightNumbers numbers)
    {
        EndHealth();
        if (world is { } w) Health = new PartyHealth(w, numbers);
    }

    private void EndHealth()
    {
        Health?.End();
        Health = null;
        foreach (var (member, max) in ownMax) member.Proxy?.SetMaxHealth(max);
        ownMax.Clear();
    }

    // What a guest's own client had before the host's numbers.
    private readonly Dictionary<SimCharacter, uint> ownMax = [];

    internal void ShowMaxHealth(SimCharacter member, uint max)
    {
        if (max == 0 || member.Proxy is not { Exists: true } chara || chara.MaxHealth == max) return;
        ownMax.TryAdd(member, chara.MaxHealth);
        chara.SetMaxHealth(max);
    }

    // The DPS seat a three-healer strat made a healer this run.
    public PartyRole? ThirdHealer { get; set; }

    // An order to the seat in `role` to use its job's limit break at the level the gauge holds, at
    // `target`: a bot casts it as a player does, the debug bot presses the local player's LB3 through
    // the client, and a human, here or remote, is left to press their own. A limit break the
    // mechanic itself doesn't need is mitigation, which bots press only while mitigation is
    // required, or hits take real HP. False if refused, as while another limit break is being cast.
    public bool UseLimitBreak(PartyRole role, CastTarget target = default, bool mechanic = false)
    {
        if (!mechanic && !Mitigation.Required && world?.Numbers is null) return false;
        if (world is not { } w || Get(role) is not { } member || !member.IsAlive()) return false;
        if (LimitBreakHandler.IsBeingCast(this))
        {
            DiagnosticLog.Info($"[SimParty] {role} limit break skipped: another is being cast.");
            return false;
        }
        if (member is SimPlayer player) return DebugBotControl.Enabled && player.PressLimitBreakThree(target, mechanic);
        if (member is not SimPartyNpc bot) return false;
        var level = LimitBreak.FilledBars;
        if (level == 0)
        {
            DiagnosticLog.Info($"[SimParty] {role} limit break skipped: no bar is filled.");
            return false;
        }
        return bot.CastLimitBreak(w, level, target) != 0;
    }

    public SimCharacter? Get(int roleId)
        => roleId >= 0 && roleId < slots.Length ? slots[roleId] : null;

    public SimCharacter? Get(PartyRole role) => Get((int)role);

    // The role of the slot currently holding the SimPlayer — set by SetSlot
    // when it receives one. Falls back to MainTank if no SimPlayer has been
    // placed (no scenario hits this today).
    public PartyRole PlayerRole { get; private set; } = PartyRole.MainTank;

    public SimPlayer? Player => Get(PlayerRole) as SimPlayer;

    private void SetSlot(PartyRole role, ISimPartyMember slot)
    {
        slot.Role = role;
        slots[(int)role] = (SimCharacter)slot;
        if (slot is SimPlayer) PlayerRole = role;
    }

    // What each seat was last spawned from, so Apply respawns only the seats that changed.
    private readonly PartySlot?[] seated = new PartySlot?[8];
    private SimPlayer? player;

    // A kept bot goes back to its spawn-ring spot; puppets stay where their owners stand.
    internal void Apply(IReadOnlyList<PartySlot?> roster, SimWorld world)
    {
        this.world = world;
        for (int i = 0; i < slots.Length; i++)
        {
            var role = (PartyRole)i;
            var slot = roster[i];
            var placement = PartyCreator.RingPlacement(role);
            if (Equals(slot, seated[i]) && slots[i] is { IsActive: true } kept)
            {
                if (slot is BotSlot) kept.SetPosition(placement);
                continue;
            }
            // The player only changes seats.
            if (slots[i] is { } leaving) actionHandlers.Remove(leaving);
            if (slots[i] is not SimPlayer) slots[i]?.Despawn();
            slots[i] = null;
            seated[i] = slot;
            if (slot is PlayerSlot)
            {
                player ??= new SimPlayer(world.Coordinates, world.Obstacles);
                SetSlot(role, player);
            }
            else if (slot is not null && PartyCreator.Spawn(slot, world, role, placement) is { } member)
            {
                SetSlot(role, member);
            }
        }
        foreach (var member in slots)
            if (member is not null) member.SimEvents = world.SimEvents;
        Pets.Seat(world, AllMembers().ToList());
    }

    private SimWorld? world;
    private readonly Dictionary<SimCharacter, EnemyActionHandler> actionHandlers = new();

    // A member using an action as an enemy does: its ActionEffect, area hits, damage and deaths.
    public void Act(SimCharacter member, EnemyAction action, CastTarget target = default)
    {
        if (!actionHandlers.TryGetValue(member, out var handler))
        {
            var w = world ?? throw new InvalidOperationException("SimParty.Act before the party was seated.");
            actionHandlers[member] = handler = new EnemyActionHandler(member, member.Casting, w);
        }
        handler.Start(action, target, 0);
    }

    internal void ForEachActive(Action<SimCharacter> action)
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] is { } m && m.IsAlive()) action(m);
    }

    // Kills every alive member with the given cause. Raidwide wipe primitive
    // used by mechanics whose failure is unsurvivable.
    public void WipeAllPlayers(uint actionId, string? explanation = null)
        => ForEachActive(m => { if (m.IsAlive()) m.Die(actionId, explanation); });

    // The seats people play: this client's own, and the other players' puppets.
    internal IEnumerable<SimCharacter> Players() => AllMembers().Where(m => m is SimPlayer or SimNetworkPuppet);

    // Slots nothing real presses buttons for: a bot, the local player under DebugBotControl (which
    // drives movement only), or a remote seat a bot plays on its own client.
    public bool IsBotDriven(SimCharacter member)
        => member is SimNetworkPuppet puppet ? puppet.BotDriven : !ReferenceEquals(member, Player) || DebugBotControl.Enabled;

    // Whether anyone in it is judged as late as their ping would have it.
    internal bool SimulatesPing => DecidesLate || Array.Exists(slots, m => m?.Ping is not null);

    // For a test: hits are decided the way a simulated ping needs them to be, with nobody having one.
    internal bool DecidesLate { get; set; }

    // The guests as the server has them now, before anything is judged in a frame.
    internal void JudgeGuestsAt(float runTime)
    {
        foreach (var guest in slots.OfType<SimNetworkPuppet>()) guest.JudgeAt(runTime);
    }

    // Whether what decides a hit at that run time has come from every guest it could still come from.
    internal bool HeardFromGuests(float runTime) => slots.OfType<SimNetworkPuppet>().All(g => !g.IsAlive() || g.HeardUpTo(runTime));

    // The seats this client's orders move: its own bots, and its player under DebugBotControl. A
    // remote seat is moved by its own client, whoever plays it.
    public bool IsDrivenHere(SimCharacter member)
        => member is not SimNetworkPuppet && !WalkedByPeople.Contains(member) && (!ReferenceEquals(member, Player) || DebugBotControl.Enabled);

    // Seats without a client of their own that somebody walks all the same: the people a test puts among the bots.
    internal HashSet<SimCharacter> WalkedByPeople { get; } = [];

    internal void TraceStratPaths(ObstacleField obstacles)
    {
        foreach (var member in AllMembers())
        {
            member.StratPath = new StratPath(member, obstacles);
            member.StratPath.PlaceOnSeat();
        }
    }

    internal void EndStratPaths()
    {
        foreach (var member in AllMembers()) member.StratPath = null;
    }

    // Whether an order from the strat goes anywhere: to a bot driven here, or to where a review says
    // a person should have been.
    public bool StratMoves(SimCharacter member) => IsDrivenHere(member) || member.StratPath is not null;

    // Where the strat has a seat, for working out its next order: a person's own spot isn't on the
    // strat's way.
    public Vector3 StratPosition(SimCharacter member)
        => IsDrivenHere(member) ? member.Live.Position : member.StratPath?.Position ?? member.Position;

    internal IEnumerable<SimCharacter> ActiveMembers()
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] is { } m && m.IsAlive()) yield return m;
    }

    // All filled slots with their role index, alive or dead. Used by PartyFinder
    // proximity queries (which follow the same no-alive-filter contract the old
    // FindClosest* methods had).
    internal IEnumerable<(PartyRole role, SimCharacter member)> FilledSlots()
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] is { } m) yield return ((PartyRole)i, m);
    }

    // Every filled slot, alive or dead. Used by the party HUD so dead members
    // keep their slot (HP=0 is the visible "dead" state) instead of being
    // silently dropped — and so other members don't shift up the list when
    // someone dies. Mechanic resolvers should keep using ActiveMembers.
    internal IEnumerable<SimCharacter> AllMembers()
    {
        for (int i = 0; i < slots.Length; i++)
            if (slots[i] is { } m) yield return m;
    }

    public bool IsAlive
    {
        get
        {
            for (int i = 0; i < slots.Length; i++)
                if (slots[i] is { } m && m.IsAlive()) return true;
            return false;
        }
    }

    // The party persists for the whole scenario and is torn down only by Reset /
    // Despawn — a wipe (every member dead) must NOT reap it, so this is not wired
    // to IsAlive.
    public bool IsActive => true;

    // Each confused member's current chase target, null while held.
    private readonly Dictionary<SimCharacter, SimCharacter?> confusedChases = new();

    // The server walks a confused player after their nearest live ally, retargeting as that
    // changes, for as long as its last ActorControl 0x52 said Confused. Whenever an ally stands in
    // the swing and nothing locks it, the confused player swings at them.
    private void TickConfusedChases()
    {
        foreach (var member in AllMembers())
        {
            if (!member.IsAlive() || !member.ActorControl.Confused)
            {
                if (confusedChases.Remove(member)) member.ForceFollow(null);
                continue;
            }
            if (!member.ConfusedChaseHeld && !member.Casting.IsBusy && Find.Closest(member.Position, member) is { } nearest)
                SwingIfInReach(member, nearest);
            var target = member.ConfusedChaseHeld ? null : Find.Closest(member.Position, member);
            if (confusedChases.TryGetValue(member, out var current) && ReferenceEquals(current, target)) continue;
            confusedChases[member] = target;
            member.ForceFollow(target);
        }
    }

    // The swing aimed at `nearest`, as it would resolve; the chase stands still for its lock.
    private void SwingIfInReach(SimCharacter member, SimCharacter nearest)
    {
        var attack = CommonActions.ConfusedAttack;
        var aim = member.Placement().Face(nearest.Position);
        var query = new AoeQuery(attack.ActionId, aim, attack.Cast.Rotation, attack.Area.Size, attack.Area.CastTypeOverride, member.HitboxRadius);
        if (!query.Run(Find).Any(h => h != member)) return;
        Act(member, attack, nearest);
        member.HoldConfusedChase(attack.Cast.AnimationLock);
    }

    public void Tick(float deltaSeconds)
    {
        TickConfusedChases();
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i] is null) continue;
            slots[i]!.Tick(deltaSeconds);
            // Reap a slot only if its member is fully gone (handle released).
            // A KO'd doppel keeps IsActive == true, so this is a safety net,
            // not the normal-path death behaviour.
            if (!slots[i]!.IsActive)
            {
                slots[i]!.Despawn();
                slots[i] = null;
            }
        }
        if (framesToCombat > 0 && --framesToCombat == 0) SetInCombat(true);
        Pets.Tick(deltaSeconds);
        Health?.Tick(deltaSeconds);
        Natives.PartyHud.Refresh(this);
    }

    public bool InCombat { get; private set; }

    // A restart ends one fight and starts the next in the same frame. Other plugins look once a frame,
    // and start a fight over only after seeing the player out of combat.
    private const int FramesOutOfCombat = 3;
    private int framesToCombat;

    // The whole party, the local player included, is in combat for the whole run.
    internal void EnterCombat()
    {
        InCombat = true;
        framesToCombat = FramesOutOfCombat;
    }

    internal void SetInCombat(bool inCombat)
    {
        InCombat = inCombat;
        framesToCombat = 0;
        foreach (var member in AllMembers()) member.ActorControl.SetInCombat(inCombat);
    }

    public void Mark(Sign sign, SimCharacter target) => Player?.ActorControl.Mark(sign, target.GameObjectId);

    public void ClearMark(Sign sign) => Player?.ActorControl.ClearMark(sign);

    public void ClearMarks() => Player?.ActorControl.ClearMarks();

    // The signs are read off this client's own marker table, so they are what its party list shows,
    // whoever placed them.
    public bool IsSignFree(Sign sign) => Natives.Markings.SignTarget(sign) == 0;

    public SimCharacter? MarkedWith(Sign sign)
        => Natives.Markings.SignTarget(sign) is not 0 and var entityId ? AllMembers().FirstOrDefault(m => m.EntityId == entityId) : null;

    public Sign? SignOn(SimCharacter member)
    {
        foreach (var sign in Enum.GetValues<Sign>())
            if (ReferenceEquals(MarkedWith(sign), member)) return sign;
        return null;
    }

    // Between runs of one zone stay: the members stay spawned, what the run left on them goes.
    internal void EndRun()
    {
        EndHealth();
        Pets.EndRun();
        ClearMarks();
        SetInCombat(false);
        LimitBreak.Restore();
        EndStratPaths();
        foreach (var member in AllMembers()) member.ClearRunState();
        confusedChases.Clear();
    }

    public void Despawn()
    {
        EndHealth();
        Pets.Despawn();
        ClearMarks();
        SetInCombat(false);
        LimitBreak.Restore();
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i]?.Despawn();
            slots[i] = null;
            seated[i] = null;
        }
        player = null;
        confusedChases.Clear();
        actionHandlers.Clear();
        Natives.PartyHud.Clear();
    }

    public SimCharacter? GetRandom(Rng rng)
    {
        return Get(rng.Next(8));
    }
}

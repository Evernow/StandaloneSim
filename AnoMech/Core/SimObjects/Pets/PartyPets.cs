using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Core.SimObjects.Pets;

// Every party member's pet, as the server keeps them. A pet is three things retail sends: the
// spawn (SimPet), ActorControlSelf 257 naming it as its owner's (to every client; mine on the owner's
// own), and 260 setting the owner's own client's PetInfo row, which that client's action gates read.
// 260 reaches only a player's own client: the local player's, or a remote seat's through the relay.
// Summons, removals, returns and the pets' own actions follow the owners' presses with retail's
// delays (PartyPets.Jobs); a multiplayer peer's sim spawns none of them, the host does.
public sealed partial class PartyPets
{
    private const uint NoTarget = 0xE0000000;

    // Retail, from batched replays (+-0.3 s): spawn to PopIn and Targetable, or to a walk-in's
    // FadeIn and Targetable (median of 134 zone-ins); removal to the corpse fade and the despawn;
    // 260 re-sent without the zone-in flag after a walk-in.
    private const float RevealDelay = 0.85f;
    private const float WalkInRevealDelay = 0.95f;
    private const float CorpseFadeDelay = 2.1f;
    private const float DespawnDelay = 3.65f;
    private const float ZoneInSettleDelay = 1.5f;
    // A landing a job handler waits on runs from the owner if no pet action came by then.
    // Longer than any of them takes (Phoenix's Everlasting Flight 1.03 s).
    private const float LandingTimeout = 1.5f;

    private sealed class Owned(SimCharacter owner)
    {
        public SimCharacter Owner { get; } = owner;
        public SimPet? Pet;
        public PetKind? Coming;
        // Bumped by every summon and removal: what was scheduled for the pet before doesn't run.
        public int Generation;
        public byte Order = PetIdentities.Heel, Stance, Sic;
        public bool Dead;
        public float NextAuto;
        // When its pet came out, and when the lock of its last action ends.
        public float OutAt, BusyUntil;
        // A demi's: when it was summoned, whether its owner has hit something since, its attacks so far, and when
        // it next looks for one.
        public float SummonedAt, NextLook;
        public bool OwnerHit;
        public int DemiAttacks;
        // A robot's: when its last attack begins by itself. An Overdrive from then on does nothing.
        public float FinisherAt;
        // A fairy's: the orders she has yet to carry out or land, when a summoned one is ready for the first, and
        // whom she is tethered to by Fey Union.
        public readonly List<FairyOrder> Orders = [];
        public float ReadyAt;
        public SimCharacter? Union;
        public float UnionUntil;
        public SimCharacter? Target;
        // Bunshin's shadow: the stacks it has left to strike with, Phantom Kamaitachi Ready, whether it is
        // shown, and its last strike.
        public int ShadowStrikes;
        public bool ShadowKamaitachi, ShadowShown;
        public int ShadowStrike;
        // A star's or a bell's: when it was put down, and whether it has gone off.
        public float PutDownAt;
        public bool WentOff;
    }

    private sealed class FairyOrder(uint actionId, uint petActionId)
    {
        public uint ActionId { get; } = actionId;
        public uint PetActionId { get; } = petActionId;
        // Null until she plays it.
        public float? LandsAt { get; set; }
    }

    private readonly record struct Timer(float At, Owned? Owner, int Generation, Action Run);

    private readonly record struct Landing(float At, SimCharacter Owner, uint PetActionId, Action<SimCharacter> Land);

    private readonly Dictionary<SimCharacter, Owned> owners = new();
    private readonly List<Timer> timers = [];
    private readonly List<Landing> landings = [];
    private readonly List<SimPet> fading = [];
    // A multiplayer peer's copies of the host's pets.
    private readonly List<SimPet> mirrors = [];
    private SimWorld? world;
    private float clock;
    private readonly HashSet<SimCharacter> staleCleared = [];
    // Seats whose pet was sent Away: retail zones them in without one until they summon again. Kept
    // through runs and stays.
    private readonly HashSet<(PartyRole Role, PetKind Kind)> sentAway = [];
    private IReadOnlyList<SimCharacter> seated = [];
    private bool walkInsHeld;

    // The live pet of `owner` in this world, not one already sent off.
    public SimPet? PetOf(SimCharacter owner)
        => owners.GetValueOrDefault(owner)?.Pet ?? mirrors.LastOrDefault(m => ReferenceEquals(m.Owner, owner) && m.IsAlive());

    public IEnumerable<SimPet> Pets => owners.Values.Select(o => o.Pet).OfType<SimPet>();

    // The kind of `owner`'s pet out or on its way.
    public PetKind? KindOf(SimCharacter owner) => owners.GetValueOrDefault(owner) is { } o ? o.Pet?.Kind ?? o.Coming : PetOf(owner)?.Kind;

    // What 257 last named as the member's pet, for the party list's UpdateParty.
    public uint PetEntityIdOf(uint ownerEntityId)
        => owners.Values.FirstOrDefault(o => o.Owner.EntityId == ownerEntityId)?.Pet is { EntityId: not 0 and var id } ? id : NoTarget;

    private static bool Spawns => Natives.BattleCharas.SpawnsOwnNpcs;

    // ── Seating and teardown ─────────────────────────────────────────────────

    // After every seating. The firewall kept the last real zone's pet updates out, so the first
    // seating clears what each client still holds; a Scholar or Summoner walks in with its pet.
    internal void Seat(SimWorld w, IReadOnlyList<SimCharacter> members)
    {
        world = w;
        if (!Spawns) return;
        foreach (var gone in owners.Keys.Where(o => !members.Contains(o)).ToList()) Drop(owners[gone]);
        seated = members;
        walkInsHeld = true;
        WalkInSeated();
    }

    // The server sends a walk-in with its owner's zone-in, to every client: a multiplayer host's
    // waits only until its recording knows the seats, and goes to its peers with the seating.
    private void WalkInSeated()
    {
        if (!walkInsHeld || !Natives.BattleCharas.SpawnsReachEveryClient) return;
        walkInsHeld = false;
        Natives.BattleCharas.ReachEveryClient(WalkInEachSeated);
    }

    private void WalkInEachSeated()
    {
        foreach (var member in seated)
        {
            if (TakesPetInfo(member) && staleCleared.Add(member))
            {
                member.ActorControl.SetBuddy(member.EntityId, 0, NoTarget, member is SimPlayer);
                member.ActorControl.SetPetInfo(0, PetIdentities.Heel, 0, 0);
            }
            if (WalkIn(member) is not { } kind || !member.IsAlive()) continue;
            if (member is ISimPartyMember { Role: var role } && sentAway.Contains((role, kind))) continue;
            var o = Get(member);
            if (o.Pet is null && o.Coming is null) WalkInWith(o, kind);
        }
    }

    // Between runs of one stay: every pet goes at once, as a zone-out takes them; the next seating
    // walks the Scholar's and Summoner's back in.
    internal void EndRun()
    {
        foreach (var o in owners.Values.ToList()) Drop(o);
        owners.Clear();
        timers.Clear();
        landings.Clear();
        foreach (var body in fading) body.Despawn();
        fading.Clear();
    }

    internal SimPet? Mirror(SimWorld w, SimCharacter owner, EnemySpawnConfig config)
    {
        if (SimPet.Mirror(w, config, owner) is not { } pet) return null;
        mirrors.Add(pet);
        return pet;
    }

    internal void Unmirror(SimPet pet)
    {
        mirrors.Remove(pet);
        pet.Despawn();
    }

    internal void Despawn()
    {
        EndRun();
        foreach (var mirror in mirrors) mirror.Despawn();
        mirrors.Clear();
        staleCleared.Clear();
        seated = [];
        walkInsHeld = false;
        world = null;
    }

    // ── Ticking ──────────────────────────────────────────────────────────────

    internal void Tick(float deltaSeconds)
    {
        clock += deltaSeconds;
        WalkInSeated();
        RunTimers();
        foreach (var o in owners.Values.ToList())
        {
            if (o.Owner.Dead != o.Dead)
            {
                o.Dead = o.Owner.Dead;
                // Retail removes the pet in the tick of its owner's death, and nothing brings it back.
                if (o.Dead && IsPutDown(o)) LeaveWithOwner(o);
                else if (o.Dead) Remove(o);
            }
            if (o.Pet is { } pet)
            {
                pet.Tick(deltaSeconds);
                TickAuto(o, pet);
                TickDemi(o, pet);
            }
        }
        for (var i = fading.Count - 1; i >= 0; i--) fading[i].Tick(deltaSeconds);
        foreach (var mirror in mirrors) mirror.Tick(deltaSeconds);
        RunLandings();
    }

    private void RunTimers()
    {
        while (true)
        {
            var due = timers.FindIndex(t => t.At <= clock);
            if (due < 0) return;
            var timer = timers[due];
            timers.RemoveAt(due);
            if (timer.Owner is null || timer.Owner.Generation == timer.Generation) timer.Run();
        }
    }

    // The moment a pet called before the run started is being brought up to; null otherwise.
    private float? catchingUpTo;
    private const float CatchUpStep = 0.05f;

    // `owner`'s pet as it is some time after the press that called it: what it has done by then stays undone,
    // the rest comes when it is due.
    internal void Resume(SimCharacter owner, PetOut pet, ulong targetId)
    {
        if (!Spawns || world is null || owner.Dead) return;
        if (owners.TryGetValue(owner, out var was)) Drop(was);
        var now = clock;
        catchingUpTo = now;
        clock = now - pet.Age;
        OwnerAction(owner, pet.Action, targetId);
        while (clock < now)
        {
            clock = MathF.Min(clock + CatchUpStep, now);
            RunTimers();
        }
        catchingUpTo = null;
        var o = Get(owner);
        (o.ShadowStrikes, o.ShadowKamaitachi) = (pet.Strikes, pet.Kamaitachi);
        o.DemiAttacks = Math.Clamp((int)MathF.Floor((pet.Age - DemiFirstAttack) / DemiAttackEvery) + 1, 0, DemiAttacksPerTrance);
        o.OwnerHit = o.DemiAttacks > 0;
        o.NextLook = MathF.Max(o.NextLook, now);
    }

    private void After(Owned? o, float seconds, Action run) => timers.Add(new Timer(clock + seconds, o, o?.Generation ?? 0, run));

    private void RunLandings()
    {
        for (var i = landings.Count - 1; i >= 0; i--)
        {
            if (landings[i].At > clock || StillToPlay(landings[i])) continue;
            var landing = landings[i];
            landings.RemoveAt(i);
            landing.Land(landing.Owner);
        }
    }

    // ── Summons and removals ─────────────────────────────────────────────────

    private Owned Get(SimCharacter owner)
    {
        if (!owners.TryGetValue(owner, out var o)) owners[owner] = o = new Owned(owner) { Dead = owner.Dead };
        return o;
    }

    private static PetKind? WalkIn(SimCharacter member) => (member as ISimPartyMember)?.ClassJob switch
    {
        (byte)JobId.Scholar => PetKind.Eos,
        (byte)JobId.Summoner => PetKind.Carbuncle,
        _ => null,
    };

    // A player's own client is the one that takes 260: here the local player's, or through the relay
    // a remote seat's (PacketRules keeps it off the host's own client).
    private static bool TakesPetInfo(SimCharacter owner) => owner is SimPlayer or SimNetworkPuppet;

    private static void SendPetInfo(Owned o, PetIdentity identity, bool zoneIn = false)
    {
        if (!TakesPetInfo(o.Owner)) return;
        o.Order = PetIdentities.Heel;
        o.Stance = identity.FairyOrders ? PetIdentities.Guard : (byte)0;
        o.Sic = identity.FairyOrders ? PetIdentities.Sic : (byte)0;
        o.Owner.ActorControl.SetPetInfo(identity.Row, o.Order, o.Stance, o.Sic, zoneIn);
    }

    private static void SendBuddy(Owned o, byte row, uint pet) => o.Owner.ActorControl.SetBuddy(o.Owner.EntityId, row, pet, o.Owner is SimPlayer);

    // Zone-in with the pet out: 260 flagged as a zone-in, the pet spawned hidden and faded in, then
    // 260 again without the flag once it has settled.
    private void WalkInWith(Owned o, PetKind kind)
    {
        var identity = PetIdentities.Of(kind);
        o.Generation++;
        SendPetInfo(o, identity, zoneIn: true);
        if (!Embody(o, identity, displayPopsIn: false, summoned: false)) return;
        After(o, ZoneInSettleDelay, () => Natives.BattleCharas.ReachEveryClient(() => SendPetInfo(o, identity)));
    }

    // Retail's summon: 260 in the press tick, then after `spawnDelay` the spawn, with 257 naming it
    // and 260 repeated, then PopIn and Targetable once it has landed. Retail sends 257 before the
    // spawn with the id it will have; here the id is known only once the spawn has taken a slot, so
    // 257 follows it in the same tick.
    private void Summon(Owned o, PetKind kind, float spawnDelay)
    {
        if (!Spawns || world is null || o.Owner.Dead) return;
        if (o.Owner is ISimPartyMember { Role: var role }) sentAway.RemoveWhere(a => a.Role == role);
        Remove(o);
        var identity = PetIdentities.Of(kind);
        SendPetInfo(o, identity);
        o.Coming = kind;
        After(o, spawnDelay, () =>
        {
            o.Coming = null;
            // One that has been out a while fades in, as at zone-in.
            if (catchingUpTo is null) Embody(o, identity, identity.PopsIn, summoned: true);
            else if (Embody(o, identity, displayPopsIn: false, summoned: false)) SendPetInfo(o, identity);
        });
    }

    // Every pet spawns hidden (DisplayFlags 0x20): a summoned one, the Rook and Seraph too, is
    // revealed by PopIn, one already out at zone-in by FadeIn.
    private bool Embody(Owned o, PetIdentity identity, bool displayPopsIn, bool summoned)
    {
        if (world is null) return false;
        var level = LevelOf(o.Owner);
        if (SimPet.Spawn(world, identity, o.Owner, level, displayPopsIn, SimPet.BesideOwner(o.Owner)) is not { } pet)
        {
            DiagnosticLog.Warn($"[PartyPets] {identity.Kind} for 0x{o.Owner.EntityId:X} didn't spawn -- clearing what the client was told.");
            SendBuddy(o, 0, NoTarget);
            if (TakesPetInfo(o.Owner)) o.Owner.ActorControl.SetPetInfo(0, o.Order, o.Stance, o.Sic);
            return false;
        }
        o.Pet = pet;
        o.NextAuto = clock + (identity.Kind == PetKind.Seraph ? SeraphFirstHeal : AutoFirstDelay);
        o.ReadyAt = identity.Kind == PetKind.Seraph ? clock + SeraphReady : clock;
        o.OutAt = clock;
        o.BusyUntil = clock;
        SendBuddy(o, identity.Row, pet.EntityId);
        if (summoned) SendPetInfo(o, identity);
        Station(o, pet);
        After(o, (catchingUpTo ?? clock) - clock + (summoned ? RevealDelay : WalkInRevealDelay), () =>
        {
            if (summoned) pet.ActorControl.PopIn();
            else pet.ActorControl.FadeIn();
            pet.SetTargetable(true);
            if (o.Target is { } target && Melee(identity.Kind)) pet.ActorControl.SetTarget(target.GameObjectId);
        });
        return true;
    }

    private static bool Melee(PetKind kind) => kind is PetKind.Queen or PetKind.Esteem;

    // Melee pets run at their target; the Rook stays where it landed; the rest keep to heel.
    private static void Station(Owned o, SimPet pet)
    {
        if (Melee(pet.Kind) && o.Target is { } target) pet.Chase(target);
        else if (pet.Kind == PetKind.Rook) pet.Stay();
        else pet.Heel();
    }

    // Retail's removal: 257 cleared and 260 zeroed in the tick, the pet's death on it, its corpse
    // faded and despawned 3.65 s later. Anything scheduled for the pet is dropped.
    private void Remove(Owned o)
    {
        if (IsShadow(o))
        {
            ShadowLeaves(o);
            return;
        }
        o.Generation++;
        LoseOrders(o);
        o.Union = null;
        var had = o.Pet is not null || o.Coming is not null;
        var putDown = IsPutDown(o);
        o.Coming = null;
        if (had)
        {
            SendBuddy(o, 0, NoTarget);
            if (TakesPetInfo(o.Owner) && !putDown) o.Owner.ActorControl.SetPetInfo(0, o.Order, o.Stance, o.Sic);
        }
        if (o.Pet is not { } body) return;
        o.Pet = null;
        body.Dismiss();
        fading.Add(body);
        After(null, CorpseFadeDelay, () => body.ActorControl.FadeCorpse());
        After(null, DespawnDelay, () =>
        {
            fading.Remove(body);
            body.Despawn();
        });
    }

    // At once, as a zone-out: the client is told only that the pet is gone.
    private void Drop(Owned o)
    {
        o.Generation++;
        if (o.Pet is not null || o.Coming is not null)
        {
            SendBuddy(o, 0, NoTarget);
            if (TakesPetInfo(o.Owner) && !IsShadow(o) && !IsPutDown(o)) o.Owner.ActorControl.SetPetInfo(0, o.Order, o.Stance, o.Sic);
        }
        o.Coming = null;
        o.Pet?.Despawn();
        o.Pet = null;
        owners.Remove(o.Owner);
    }

    // The owner's level: the local player's as its client holds it, everyone else synced to the duty.
    private byte LevelOf(SimCharacter owner)
        => owner is SimPlayer ? Natives.PlayerActionState.Level : Natives.Data.DutyLevel(world?.Map.TerritoryId ?? 0) ?? 100;

    // ── Commands (PetAction, UseAction type 11) ──────────────────────────────

    private const uint Away = 1, HeelCommand = 2, Place = 3, StayCommand = 4, GuardCommand = 5, Steady = 6, SicCommand = 7, Obey = 8;

    // The pet hotbar's orders, which retail sends the server and the firewall drops: the pet's
    // movement, and 260 carrying the order, stance or sic byte now set.
    public void Command(SimCharacter owner, uint petActionId, Vector3? location)
    {
        if (!owners.TryGetValue(owner, out var o) || o.Pet is not { } pet || IsPutDown(o)) return;
        switch (petActionId)
        {
            // Away is no order (no 260 in any replay carries order 1): the pet leaves the field, as
            // retail's every other removal, and nothing brings it back but a summon.
            case Away:
                Remove(o);
                if (owner is ISimPartyMember { Role: var role } && WalkIn(owner) is { } walkIn) sentAway.Add((role, walkIn));
                return;
            case HeelCommand:
                o.Order = (byte)petActionId;
                pet.Heel();
                pet.SetOrder(o.Order);
                break;
            case StayCommand:
                o.Order = (byte)petActionId;
                pet.SetOrder(o.Order);
                pet.Stay();
                break;
            case Place when location is { } point && world is not null:
                o.Order = (byte)petActionId;
                pet.SetOrder(o.Order);
                pet.Place(world.Coordinates.ToLocal(point));
                break;
            case GuardCommand or Steady:
                o.Stance = (byte)petActionId;
                break;
            case SicCommand or Obey:
                o.Sic = (byte)petActionId;
                break;
            default:
                return;
        }
        if (TakesPetInfo(owner)) owner.ActorControl.SetPetInfo(pet.Identity.Row, o.Order, o.Stance, o.Sic);
    }

    // ── A job handler's statuses on a pet's action ───────────────────────────

    // Runs `land` when `owner`'s pet plays `petActionId`, with the pet as the centre of its area, or
    // from the owner if it played none within LandingTimeout. False when no pet here acts for the
    // owner (a multiplayer peer, or none out): the caller lands it from the owner itself.
    public bool WhenActs(SimCharacter owner, uint petActionId, Action<SimCharacter> land)
    {
        if (!Spawns || !owners.TryGetValue(owner, out var o) || o.Pet is null && o.Coming is null) return false;
        landings.Add(new Landing(clock + LandingTimeout, owner, petActionId, land));
        return true;
    }

    private void Landed(SimCharacter owner, uint petActionId, SimCharacter centre)
    {
        for (var i = 0; i < landings.Count; i++)
        {
            if (!ReferenceEquals(landings[i].Owner, owner) || landings[i].PetActionId != petActionId) continue;
            var landing = landings[i];
            landings.RemoveAt(i);
            landing.Land(centre);
            return;
        }
    }
}

using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.SimObjects.Pets;

// A job's pet, spawned the way retail spawns one (EnemySpawnConfig.Pet) and driven by PartyPets: it
// keeps to its owner's heel, stays put, walks to a placed point or runs at the target its orders
// name, and plays its own actions as ActionEffects from its own entity.
public sealed class SimPet : SimNpc
{
    // Carbuncle's spot in retail captures: 1.4-2.0 y from its owner. The fairy's exact offset is
    // UNVERIFIED.
    public const float HeelDistance = 1.7f;
    // A player's run speed (ActorMove speed byte 60).
    public const float RunSpeed = 6f;
    // Melee pets (Queen, Esteem) close to their target's hitbox edge.
    private const float MeleeReach = 0.5f;

    private readonly SimulatedMotion motion;

    public PetIdentity Identity { get; }
    public PetKind Kind => Identity.Kind;
    public SimCharacter Owner { get; }
    // Sent off: playing its death until its body despawns.
    public bool Dismissed { get; private set; }
    public byte Order { get; private set; } = PetIdentities.Heel;

    private SimPet(IBattleCharaProxy proxy, Coordinates coordinates, PetIdentity identity, SimCharacter owner)
        : base(proxy, coordinates,
            self => new SimulatedMotion(() => self.Proxy, coordinates, self.ActorControl, ObstacleField.Empty, turnSpeed: null, npc: true))
    {
        motion = (SimulatedMotion)Motion;
        Identity = identity;
        Owner = owner;
    }

    // Null when the engine refused the spawn (no slot, or a sheet row missing). appearance: the
    // looks a pet drawn from its owner's carries.
    internal static SimPet? Spawn(SimWorld world, PetIdentity identity, SimCharacter owner, byte level, bool popsIn, Placement placement,
        NpcAppearance? appearance = null)
    {
        var health = owner.Proxy?.Health ?? 0;
        var maxHealth = owner.Proxy?.MaxHealth ?? 0;
        var config = new EnemySpawnConfig(identity.BNpcBase, identity.NameId, level, Targetable: false, EnemyList: EnemyListMode.Never,
            Visibility: identity.PutDown ? SpawnVisibility.Visible : SpawnVisibility.HiddenUntilPopIn, Placement: placement, ModelCharaId: identity.ModelChara,
            DisplayFlags: identity.PutDown ? PutDownDisplayFlags : popsIn ? (uint)SpawnVisibility.HiddenUntilPopIn : PresentDisplayFlags, IsHostile: false, Appearance: appearance ?? identity.Look,
            Pet: new PetSpawn(owner.EntityId, identity.Row, health, maxHealth, identity.Behavior));
        if (Natives.BattleCharas.SpawnBattleNpcFromPacket(config, world.Coordinates.ToGlobal(placement), out var entityId) is not { } chara) return null;
        var pet = new SimPet(chara, world.Coordinates, identity, owner);
        pet.BeginPacketSpawn(entityId, placement);
        return pet;
    }

    // A multiplayer peer's copy of the host's pet, from the host's spawn.
    internal static SimPet? Mirror(SimWorld world, EnemySpawnConfig config, SimCharacter owner)
    {
        if (Natives.BattleCharas.SpawnBattleNpcFromPacket(config, world.Coordinates.ToGlobal(config.Placement), out var entityId) is not { } chara) return null;
        var identity = PetIdentities.OfBase(config.BNpcBaseId) ?? PetIdentities.Of(PetKind.Eos) with { BNpcBase = config.BNpcBaseId };
        var pet = new SimPet(chara, world.Coordinates, identity, owner);
        pet.BeginPacketSpawn(entityId, config.Placement);
        return pet;
    }

    // Retail's DisplayFlags for a pet that is there without popping in: one out at zone-in, Seraph,
    // the Rook.
    public const uint PresentDisplayFlags = 0x40028;
    private const uint PutDownDisplayFlags = 0x40008;

    // Behind the owner, facing as they do.
    internal static Placement BesideOwner(SimCharacter owner)
    {
        var back = new Vector3(-System.MathF.Sin(owner.Rotation), 0f, -System.MathF.Cos(owner.Rotation)) * HeelDistance;
        return new Placement(owner.Position + back, owner.Rotation);
    }

    public void Heel()
    {
        Order = PetIdentities.Heel;
        if (!Dismissed) motion.Heel(Owner, RunSpeed, HeelDistance);
    }

    public void Stay()
    {
        motion.Follow(null, 0f);
        motion.Stop();
    }

    public void Place(Vector3 point)
    {
        motion.Follow(null, 0f);
        if (!Dismissed) motion.MoveTo(point, RunSpeed, null);
    }

    public void SetOrder(byte order) => Order = order;

    public void Chase(SimCharacter target)
    {
        if (!Dismissed) motion.Follow(target, RunSpeed, MeleeReach);
    }

    // The pet's own action from its own entity at `at` (an enemy, a member, or itself when null), listing
    // what `result` collected while it resolved; where that is nothing, the members it reached. marker:
    // the action's own 0x1B entry closing the first list, as Bunshin's shadow's carry.
    public void Act(uint actionId, float animationLock, SimCharacter? at, ActionResult result, IReadOnlyList<SimCharacter> reached, bool marker = false)
    {
        if (Dismissed || Proxy is not { Exists: true }) return;
        if (at is not null && !ReferenceEquals(at, this)) Face(at.Position);
        var animationTarget = (at ?? this).GameObjectId;
        var targets = result.Build(animationTarget, comboMarker: marker ? actionId : null);
        if (targets.Count == 0) targets = reached.Count > 0 ? reached.Select(m => new ActionEffectTarget(m.GameObjectId)).ToList() : [new ActionEffectTarget(animationTarget)];
        var sequence = Casting.NativeActionEffect(actionId, animationLock, (ushort)actionId, 0, ActionType.Action, 0,
            animationTargetId: animationTarget, targets: targets);
        result.Confirm(sequence, direct: false);
    }

    // Retail's removal on the pet: its death animation, mode Dead and an empty status list.
    internal void Dismiss()
    {
        if (Dismissed) return;
        Dismissed = true;
        Stay();
        GoDown(byEnvironment: false);
    }
}

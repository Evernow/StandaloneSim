using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.SimObjects.Pets;

namespace AnoMech.Tests;

// CharacterManager's slots and the local player, with BattleCharas' spawn recipes reduced to the
// fields the sim reads back.
internal sealed class FakeBattleCharas : IBattleCharas
{
    private const int SlotCount = 100;
    private const uint DoppelEntityIdBase = 0x10FFFE00u;
    private const uint PacketSpawnEntityIdBase = 0x4000FE00u;
    private const uint DoppelMaxHealth = 100_000;
    private const uint EnemyMaxHealth = 1_000_000;
    private const uint HiddenDisplayFlag = 0x20;
    private const float DoppelHitboxRadius = 0.5f;
    private const uint DemihumanSkeletonIdBase = 10000;
    private const byte IsTargetable = 0x02;

    private readonly FakeCharacter?[] slots = new FakeCharacter?[SlotCount];
    private readonly Dictionary<uint, (uint Caster, uint ActionId)> effects = new();
    private readonly Dictionary<uint, EffectResults> results = new();
    private readonly HashSet<int> reserved = [];
    private readonly List<(int Slot, FakeCharacter Actor, int Frames)> arriving = [];
    private readonly Random arrivals = new(17);

    // Where this client hands out slots from, so two clients' actors get different entity ids,
    // as two real clients' do.
    public int SlotOffset { get; set; }

    // How many frames a spawn packet's actor takes to arrive, as the engine's handler takes; none
    // by default.
    public (int Min, int Max) PacketSpawnFrames { get; set; }
    // A despawn doesn't stop a character still on its way. UNVERIFIED which of the two the client does.
    public bool DespawnMissesArrivals { get; set; }

    // Instead: a little slower than the game does it, from the second frame on and three a frame, in the order they were asked for.
    public bool SpawnsAtTheGamesPace { get; set; }
    private const int SpawnsPerFrame = 3, FirstSpawnFrame = 2;

    // The client's own MarkingController, which 0x1F6 on the player writes.
    public FakeMarkings? Markings { get; init; }

    // The client's own UIState.Buddy, which 257 and 260 write.
    public FakeBuddy Buddy { get; } = new();

    // Dalamud's PetBuddy.GameObject: the object table's actor for the own pet's entity.
    public FakeCharacter? PetBuddyObject => Buddy.HasPetBuddy ? Find(Buddy.PetEntityId) : null;

    // A doppel's looks as BattleCharas.SpawnDoppel writes them (an adult Plainsfolk Lalafell); the
    // player has looks of their own, which any will stand in for.
    private static readonly NpcAppearance DoppelLooks =
        new(Customize: [3, 1, 1, 50, 5, 1, 1, 0, 1, 1, 1, 1, 0, 1, 1, 1, 0, 1, 1, 0, 1, 50, 1, 50, 0, 1]);

    public FakeCharacter Player { get; } = new(0x10000001u, "Player")
        { MaxHealth = 100_000, Health = 100_000, HitboxRadius = 0.5f, HasDrawObject = true, IsDrawObjectVisible = true, Appearance = DoppelLooks };

    public IBattleCharaProxy LocalPlayer { get; }

    // What the player's own character wears; none by default, as a client with no character.
    public PlayerLook? LocalPlayerLook { get; set; }

    public SimTimeline Timeline { get; }

    public FakeBattleCharas(SimTimeline? timeline = null)
    {
        Timeline = timeline ?? new SimTimeline();
        LocalPlayer = new FakeBattleChara(this, -1);
    }

    internal FakeCharacter? Find(uint entityId)
        => Player.EntityId == entityId ? Player : slots.FirstOrDefault(a => a?.EntityId == entityId);

    // An ActionEffect's global sequence, until the first party EffectResult names it (its impact).
    internal void RecordEffect(uint sequence, uint caster, uint actionId)
    {
        effects[sequence] = (caster, actionId);
        results[sequence] = new EffectResults(caster);
    }

    internal (uint Caster, uint ActionId)? TakeEffect(uint sequence)
        => effects.Remove(sequence, out var effect) ? effect : null;

    // An EffectResult for the ActionEffect with this global sequence, as the replay's `results`
    // column: the target's class and the statuses an enemy gave it that the packet carries. Written
    // on the impact row once there is one.
    internal void RecordResult(uint sequence, uint target, IReadOnlyList<EffectResultStatus>? statuses,
        Dictionary<string, string>? impactRow = null)
    {
        if (!results.TryGetValue(sequence, out var entry)) return;
        var cls = target >> 28 == 1 ? "party" : target == entry.Caster ? "self" : "enemy";
        var carried = (statuses ?? [])
            .Where(s => s.Status.StatusId != 0 && s.Status.SourceEntityId >> 28 == 4)
            .Select(s => $"{s.Status.StatusId}.{s.Status.Param}")
            .ToList();
        entry.Results.Add($"{cls}:" + (carried.Count > 0 ? string.Join(",", carried) : "-"));
        entry.ImpactRow ??= impactRow;
        if (entry.ImpactRow is { } row) row["results"] = string.Join(" ", entry.Results);
    }

    private sealed class EffectResults(uint caster)
    {
        public uint Caster { get; } = caster;
        public List<string> Results { get; } = [];
        public Dictionary<string, string>? ImpactRow { get; set; }
    }

    internal FakeCharacter? ActorAt(int slot) => slot < 0 ? Player : slots[slot];

    // The text of a gain over a character: from a GainEffect, or an ActionEffect's entry once an EffectResult
    // confirms it.
    internal Action<uint, ushort>? GainTold;

    private readonly Dictionary<uint, (uint Caster, IReadOnlyList<ActionEffectTarget> Targets)> unconfirmed = [];

    // Every ActorCast the client was sent.
    internal Action<uint, ActorCastData>? CastSent;

    internal FakeAttackLists AttackLists { get; } = new();

    // Every ActionEffect the client was sent, whoever it is from.
    internal Action<uint, ActionEffectData>? EffectSent;

    internal void Sent(uint sequence, uint caster, ActionEffectData effect)
    {
        EffectSent?.Invoke(caster, effect);
        if (effect.Targets?.Any(t => t.Effects?.Any(e => e.GivesStatus) == true) == true) unconfirmed[sequence] = (caster, effect.Targets);
    }

    internal void Confirmed(uint sequence, byte index, uint who)
    {
        if (!unconfirmed.TryGetValue(sequence, out var effect) || effect.Targets.ElementAtOrDefault(index) is not { Effects: { } entries } target) return;
        foreach (var entry in entries.Where(e => e.GivesStatus && who == (e.AtSource ? effect.Caster : target.Id.ObjectId))) GainTold?.Invoke(who, entry.Value);
    }

    // What broke the player's own casts: after one the client refuses every button until the game is left.
    internal List<uint> CastsBroken { get; } = [];
    internal bool StuckCasting => CastsBroken.Count > 0;

    private float clock;
    // When the player, done with their last press, could have begun another spell.
    private float? freeAt;
    private const float LockSeconds = 0.6f, GcdSeconds = 2.5f, Slack = 0.05f;
    private const byte GcdGroup = 58, AutoAttack = 1;

    internal void ActionShown(FakeCharacter who, ActionEffectData effect)
    {
        var name = $"{Natives.Data.ActionName(effect.ActionId)} ({effect.ActionId})";
        var row = Natives.Data.Action(effect.ActionId);
        if (ReferenceEquals(who, Player) && effect.SourceSequence != 0)
        {
            // Its own cast, if it had one, has just run out.
            var gcd = row is { CooldownGroup: GcdGroup } or { AdditionalCooldownGroup: GcdGroup };
            freeAt = MathF.Max(freeAt ?? 0f, clock + (gcd ? MathF.Max(GcdSeconds - row!.CastSeconds, LockSeconds) : LockSeconds));
        }
        // The client drops its own player's cast on an action of theirs that answers no press, and stays in Casting.
        else if (ReferenceEquals(who, Player) && who.IsCasting)
        {
            PlayerTrouble.Note($"{who.Name} did {name} without pressing it while casting {Natives.Data.ActionName(who.CastActionId)}: the cast is gone and no button works again");
            who.IsCasting = false;
            who.CastActionId = 0;
            CastsBroken.Add(effect.ActionId);
        }
        else if (ReferenceEquals(who, Player) && row?.ActionCategory != AutoAttack && clock > freeAt + Slack)
            PlayerTrouble.Note($"{who.Name} did {name} without pressing it, {clock - freeAt:F1} s after they could have begun a spell for it to break");

        if (row is not ({ IsPlayerAction: true } or { ClassJobLevel: > 0 }) || PartyPets.PetActionIds.Contains(effect.ActionId))
            AnimationShown(who, DataminingGameData.AnimationEnd(effect.ActionId), name);
    }

    private const float StaysHidden = 45f;

    // On a player only: an enemy leaves with these.
    internal void AnimationShown(FakeCharacter who, int timeline, string what)
    {
        if (who.EntityId >> 28 != 1 || !HidingAnimations.Contains(timeline)) return;
        PlayerTrouble.Note($"{who.Name} played {what}, which hides whoever plays it (timeline {timeline})");
        who.Hide(StaysHidden);
    }

    // Every EffectResult any proxy of this table was sent, whatever the sequence.
    internal Action<SentResult>? ResultSent;

    // Every character in the table but the local player: doppels and NPCs.
    internal int Live => slots.Count(s => s != null);

    internal IEnumerable<uint> LiveEntityIds => slots.OfType<FakeCharacter>().Select(s => s.EntityId);

    // The NPCs spawned from a packet, drawn from their ModelChara: no doppel.
    internal IEnumerable<FakeCharacter> LiveNpcs => slots.OfType<FakeCharacter>().Where(s => s.EntityId >= PacketSpawnEntityIdBase);

    internal void Free(int slot)
    {
        slots[slot] = null;
        reserved.Remove(slot);
        if (!DespawnMissesArrivals) arriving.RemoveAll(a => a.Slot == slot);
    }

    // In its slot now, or once its frames have passed; until then the slot is held.
    private void Place(int slot, FakeCharacter actor)
    {
        var frames = SpawnsAtTheGamesPace ? FirstSpawnFrame : PacketSpawnFrames.Max > 0 ? arrivals.Next(PacketSpawnFrames.Min, PacketSpawnFrames.Max + 1) : 0;
        if (frames == 0)
        {
            slots[slot] = actor;
            return;
        }
        reserved.Add(slot);
        arriving.Add((slot, actor, frames));
    }

    public IBattleCharaProxy? SpawnBattleNpcFromPacket(EnemySpawnConfig config, Placement placement, out uint entityId)
    {
        entityId = 0;
        if (Natives.Data.BNpcBase(config.BNpcBaseId) is not { } bnpc) return null;
        if (Natives.Data.ModelChara(config.ModelCharaId != 0 ? config.ModelCharaId : bnpc.ModelChara) is not { } modelChara) return null;
        var slot = FindFreeSlot();
        if (slot < 0) return null;
        entityId = PacketSpawnEntityIdBase + (uint)slot;
        var name = Natives.Data.BNpcName(config.NameId) ?? $"BNpc {config.BNpcBaseId:X}";
        var actor = new FakeCharacter(entityId, name)
        {
            Position = placement.Position,
            Rotation = placement.Rotation,
            HitboxRadius = NativeHitboxRadius(modelChara, bnpc.Scale),
            MaxHealth = config.Pet?.MaxHealth ?? EnemyMaxHealth,
            Health = config.Pet?.Health ?? EnemyMaxHealth,
            ListedHealth = config.Pet?.Health ?? EnemyMaxHealth,
            OwnerId = config.Pet?.OwnerId ?? 0xE0000000,
            SubKind = config.Pet is not null ? (byte)2 : config.Part is { } whole ? whole.SubKind : (byte)5,
            ObjectType = config.Pet?.ObjectType ?? config.Part?.WholeEntityId ?? 0,
            BaseId = config.BNpcBaseId,
            ModelCharaId = modelChara.Id,
            Appearance = config.Appearance,
            HasDrawObject = true,
            // A pet is drawn as its DisplayFlags say: 0x20 keeps it hidden until PopIn or FadeIn.
            IsDrawObjectVisible = config.Pet is null
                ? config.Visibility == SpawnVisibility.Visible
                : ((config.DisplayFlags ?? (uint)config.Visibility) & HiddenDisplayFlag) == 0,
        };
        Place(slot, actor);
        Timeline.Add("spawn", entityId, name, config.BNpcBaseId.ToString(), "BNpcBase", position: placement.Position,
            rotation: placement.Rotation,
            detail: $"bnpcname={config.NameId} visibility={config.Visibility} display_flags=0x{config.DisplayFlags ?? (uint)config.Visibility:X} layout=0x{config.LayoutId:X} model={config.ModelCharaId} sheet_model={bnpc.ModelChara} "
                    + $"level={config.Level} battalion={(config.IsHostile ? 4 : 0)} targetable={(config.Targetable ? 1 : 0)} enemy_list={config.EnemyList}"
                    + (config.InitialModeAttributeFlags is { } flags ? $" mode_attr=0x{flags:X}" : "")
                    + (config.ModelState != 0 ? $" model_state=0x{config.ModelState:X}" : "")
                    + (config.AnimationState != 0 ? $" animation_state=0x{config.AnimationState:X}" : "")
                    + (config.ModelScale != 0 ? $" model_scale={config.ModelScale}" : "")
                    + (AppearanceText(config.Appearance) is { Length: > 0 } appearance ? $" appearance={appearance}" : "")
                    + (config.Pet is { } pet ? $" sub_kind=2 object_type=0x{pet.ObjectType:X} behavior={pet.Behavior}" : ""),
            data: new SpawnData(config, placement));
        var statusSlot = 0;
        foreach (var status in config.Statuses ?? [])
        {
            if (Natives.Data.Status(status.StatusId) is not null && statusSlot < actor.StatusSlots.Length)
                actor.StatusSlots[statusSlot++] = new StatusSlot(status.StatusId, status.StatusParam, 0f, status.SourceEntityId);
            Timeline.Add("status_gain", entityId, name, status.StatusId.ToString(), "", detail: $"dur=0.0 param={status.StatusParam} on_spawn");
        }
        return new FakeBattleChara(this, slot);
    }

    // The form replay_timeline.py's npc_appearance_text writes, so spawn rows compare as text.
    private static string AppearanceText(NpcAppearance? appearance)
    {
        if (appearance is null) return "";
        var parts = new List<string>();
        if (appearance.MainHand != 0) parts.Add($"mh:0x{appearance.MainHand:X}");
        if (appearance.OffHand != 0) parts.Add($"oh:0x{appearance.OffHand:X}");
        var equipment = appearance.Equipment ?? [];
        for (var i = 0; i < Math.Min(equipment.Length, 10); i++)
            if (equipment[i] != 0) parts.Add($"eq{i}:0x{equipment[i]:X}");
        var customize = new byte[26];
        (appearance.Customize ?? []).AsSpan(0, Math.Min(appearance.Customize?.Length ?? 0, 26)).CopyTo(customize);
        if (customize.Any(c => c != 0)) parts.Add($"cust:{Convert.ToHexString(customize)}");
        if (appearance.Extras is { } extras)
            parts.Add($"extras:{Convert.ToHexString(extras.SecondDyes)},{string.Join('+', extras.Glasses)}{(extras.HatHidden ? ",hat_hidden" : "")}{(extras.VisorToggled ? ",visor" : "")}");
        return string.Join("/", parts);
    }

    public IBattleCharaProxy? SpawnDoppel(PartyMemberPreset preset, byte level, Placement placement, out uint entityId)
    {
        entityId = 0;
        var slot = FindFreeSlot();
        if (slot < 0) return null;
        entityId = DoppelEntityIdBase + (uint)slot;
        Timeline.Add("spawn_doppel", entityId, preset.Name, preset.ClassJob.ToString(), "ClassJob", position: placement.Position,
            rotation: placement.Rotation, detail: preset.Look is { } look ? $"look={Convert.ToHexString(look.Customize)}" : "");
        Place(slot, new FakeCharacter(entityId, preset.Name)
        {
            ClassJob = preset.ClassJob,
            Appearance = DoppelLooks,
            Look = preset.Look,
            Position = placement.Position,
            Rotation = placement.Rotation,
            HitboxRadius = DoppelHitboxRadius,
            MaxHealth = DoppelMaxHealth,
            Health = DoppelMaxHealth,
            TargetableStatus = IsTargetable,
            // Spawned hidden, as the real one's DisplayFlags say, until its zone-in.
            HasDrawObject = true,
        });
        return new FakeBattleChara(this, slot);
    }

    public bool IsInCharacterManager(uint entityId)
        => Player.EntityId == entityId || slots.Any(a => a?.EntityId == entityId);

    public void ReleaseSlot(int slot) => reserved.Remove(slot);

    internal void Tick(float deltaSeconds)
    {
        clock += deltaSeconds;
        var came = 0;
        for (var i = 0; i < arriving.Count; i++)
        {
            var (slot, actor, frames) = arriving[i];
            if (frames > 1 || SpawnsAtTheGamesPace && came == SpawnsPerFrame)
            {
                arriving[i] = (slot, actor, frames - 1);
                continue;
            }
            arriving.RemoveAt(i--);
            slots[slot] = actor;
            came++;
        }
        Player.Tick(deltaSeconds);
        foreach (var actor in slots) actor?.Tick(deltaSeconds);
    }

    // UNVERIFIED: assumes the engine's packet handler sizes the actor the way
    // ModelContainer.UpdateHitboxRadius does.
    // ModelContainer.UpdateHitboxRadius: Scale × CalculateUnscaledRadius, which prefers the
    // ModelChara row's radius over its skeleton's. Type 2 and the skeleton-less types are UNVERIFIED.
    private static float NativeHitboxRadius(ModelCharaRow modelChara, float scale)
    {
        if (modelChara.Radius > 0f) return modelChara.Radius * scale;
        var skeletonId = modelChara.Type switch
        {
            2 => modelChara.Model + DemihumanSkeletonIdBase,
            3 => modelChara.Model,
            _ => 0u,
        };
        return (Natives.Data.ModelSkeleton(skeletonId)?.Radius ?? 0f) * scale;
    }

    private int FindFreeSlot()
    {
        for (var k = 0; k < slots.Length; k++)
        {
            var i = (SlotOffset + k) % slots.Length;
            if (slots[i] == null && !reserved.Contains(i)) return i;
        }
        return -1;
    }
}

internal sealed record SentResult(uint EntityId, uint Sequence, byte TargetIndex, uint Health, IReadOnlyList<EffectResultStatus>? Statuses);

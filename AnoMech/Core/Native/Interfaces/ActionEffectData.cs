using System.Collections.Generic;
using System.Numerics;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Object;

namespace AnoMech.Core.Native.Interfaces;

// The server's ActionEffect packet: plays the action's release animation and VFX, and queues each
// target's effects until that target's EffectResult confirms them. No targets sends none; some
// actions only animate with one. World space.
public readonly record struct ActionEffectData(
    uint ActionId,
    ActionType ActionType,
    float AnimationLock,
    ushort SpellId,
    byte AnimationVariation,
    byte Flags,
    float Rotation,
    Vector3 Position,
    GameObjectId? AnimationTarget = null,
    IReadOnlyList<ActionEffectTarget>? Targets = null,
    GameObjectId? Ballista = null,
    // The local player's request this answers (ActionManager.LastUsedActionSequence); 0 for none.
    ushort SourceSequence = 0);

// A target's index in ActionEffectData.Targets is what its EffectResult names. At most 8 effects.
public readonly record struct ActionEffectTarget(GameObjectId Id, IReadOnlyList<ActionEffectEntry>? Effects = null);

// One effect entry as the server sends it.
public readonly record struct ActionEffectEntry(byte Type, byte Param0, byte Param1, byte Param2, byte Param3, byte Param4, ushort Value)
{
    private const byte DodgeType = 0x01;
    private const byte DamageType = 0x03;
    private const byte HealType = 0x04;
    private const byte InvulnerableType = 0x07;
    private const byte MpGainType = 0x0B;
    private const byte StatusGainSourceType = 0x0F;
    private const byte FullResistStatusType = 0x37;
    // Damage Param0 bits; a heal's crit is its Param1 bit.
    private const byte CritFlag = 0x20;
    private const byte DirectHitFlag = 0x40;
    private const byte StatusGainType = 0x0E;
    private const byte StatusLossType = 0x10;
    private const byte StatusRefreshType = 0x14;
    private const byte KnockbackType = 0x1F;
    private const byte ActionMarkerType = 0x1B;
    private const byte InstakillType = 0x36;
    private const byte UnknownType3D = 0x3D;
    private const byte AnimationStateType = 0x48;
    private const byte ModelStateType = 0x49;
    // Param4 bit: Param3 carries bits 16-23 of the amount.
    private const byte LargeValueFlag = 0x40;
    // Param4 bit: the effect applies to the source.
    private const byte AtSourceFlag = 0x80;

    public bool GivesStatus => Type is StatusGainType or StatusGainSourceType;
    public bool IsHeal => Type == HealType;
    // Of a hit or a heal.
    public uint Amount => Value | ((Param4 & LargeValueFlag) != 0 ? (uint)Param3 << 16 : 0u);
    public bool AtSource => (Param4 & AtSourceFlag) != 0;

    // attackType and aspect as in the Action sheet; both 0 is a typeless hit.
    // A hit that takes HP.
    public bool IsDamage => Type == DamageType && (Value | Param3) != 0;

    public static ActionEffectEntry Damage(uint amount, byte attackType, byte aspect) => new(
        DamageType, 0, (byte)(aspect << 4 | (attackType & 0x0F)),
        0, (byte)(amount >> 16), amount > ushort.MaxValue ? LargeValueFlag : (byte)0, (ushort)amount);

    // A player's hit: crit / direct hit in Param0, the log's bonus % (positional, combo) in Param2.
    public static ActionEffectEntry Damage(uint amount, byte attackType, byte aspect, bool crit, bool directHit, sbyte bonusPercent = 0) => new(
        DamageType, (byte)((crit ? CritFlag : 0) | (directHit ? DirectHitFlag : 0)), (byte)(aspect << 4 | (attackType & 0x0F)),
        (byte)bonusPercent, (byte)(amount >> 16), amount > ushort.MaxValue ? LargeValueFlag : (byte)0, (ushort)amount);

    // A hit on an enemy that can't be damaged.
    public static ActionEffectEntry Invulnerable() => new(InvulnerableType, 0, 0, 0, 0, 0, 0);

    // Heals never direct-hit. atSource: a lifesteal, in the enemy's list.
    public static ActionEffectEntry Heal(uint amount, bool crit, bool atSource = false) => new(
        HealType, 0, crit ? CritFlag : (byte)0, 0, (byte)(amount >> 16),
        (byte)((amount > ushort.MaxValue ? LargeValueFlag : 0) | (atSource ? AtSourceFlag : 0)), (ushort)amount);

    // In the caster's own list, at source (retail Kerachole).
    public static ActionEffectEntry MpGain(uint amount) => new(MpGainType, 0, 0, 0, 0, AtSourceFlag, (ushort)amount);

    // StatusGain's layout, for the caster's own gain riding on the list of whoever the action hit.
    public static ActionEffectEntry StatusGainSource(ushort statusId, ushort param = 0, int amplitude = 0)
        => new(StatusGainSourceType, (byte)amplitude, 0, (byte)param, 0, AtSourceFlag, statusId);

    // The status was resisted outright (2 = stun on an immune target); Wrath blacklists it.
    public static ActionEffectEntry FullResistStatus(ushort statusId) => new(FullResistStatusType, 0, 0, 0, 0, 0, statusId);

    public static ActionEffectEntry Dodge() => new(DodgeType, 0, 0, 0, 0, 0, 0);

    // The target dies, with no damage number (FFLogs' instakill). All zero.
    public static ActionEffectEntry Instakill() => new(InstakillType, 0, 0, 0, 0, 0, 0);

    // The gain flytext; the status list or the EffectResult puts it on the character. param is the
    // status's param, of which retail sends the low byte. Param0 is the low byte of the status's
    // amplitude (EnemyActionEffects.ApplyStatus).
    public static ActionEffectEntry StatusGain(ushort statusId, ushort param = 0, int amplitude = 0)
        => new(StatusGainType, (byte)amplitude, 0, (byte)param, 0, 0, statusId);

    // A gain that changes nothing (SimStatus.IsUnchangedBy). The amplitude moves to param2. UNVERIFIED:
    // the param in param0, and what the client does differently from StatusGain.
    public static ActionEffectEntry StatusRefresh(ushort statusId, ushort param = 0, int amplitude = 0)
        => new(StatusRefreshType, (byte)param, 0, (byte)amplitude, 0, 0, statusId);

    // The loss of a status the target holds, with the low byte of its param.
    public static ActionEffectEntry StatusLoss(ushort statusId, ushort param = 0) => new(StatusLossType, (byte)param, 0, 0, 0, 0, statusId);

    // All zero, followed by nothing; retail sends it on most UCOB and TEA casts. Meaning unknown.
    public static ActionEffectEntry Unknown3D() => new(UnknownType3D, 0, 0, 0, 0, 0, 0);

    // The caster's ModelState / AnimationState slot, on the first target's list; the server's
    // ActorControl follows at impact.
    public static ActionEffectEntry ModelState(byte state) => new(ModelStateType, 0, 0, 0, 0, AtSourceFlag, state);

    public static ActionEffectEntry AnimationState(byte slot, byte value) => new(AnimationStateType, value, 0, 0, 0, AtSourceFlag, slot);

    public static ActionEffectEntry Knockback(uint knockbackRow) => new(KnockbackType, 0, 0, 0, 0, 0, (ushort)knockbackRow);

    // Retail ends every target's list of an enemy action with it. On the local player's own action it
    // sets ActionManager.Combo to the value, starter or later step alike: the client reads only the
    // value and the source flag, and retail sends params 0-3 as zero.
    public static ActionEffectEntry ActionMarker(uint actionId) => new(ActionMarkerType, 0, 0, 0, 0, AtSourceFlag, (ushort)actionId);
}

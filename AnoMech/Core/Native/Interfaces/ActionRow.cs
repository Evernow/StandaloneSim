namespace AnoMech.Core.Native.Interfaces;

// The Action-sheet columns the sim reads. Omen paths are the Omen sheet's raw Path (usually a bare
// name under vfx/omen/eff/); null when the action has none.
public sealed record ActionRow(
    uint Id,
    string Name,
    float CastSeconds,
    CastType CastType,
    byte EffectRange,
    byte XAxisModifier,
    string? OmenPath,
    string? OmenAltPath,
    uint ActionCategory,
    bool CanTargetSelf,
    bool CanTargetParty,
    sbyte AttackType,
    byte Aspect,
    // Aimed at a ground point: the server's ActionEffect then carries no animation target.
    bool TargetArea,
    bool IsPlayerAction,
    byte ClassJobLevel,
    uint ClassJobCategory,
    // What a player's action costs, combos from and recasts with.
    uint ActionCombo = 0,
    bool PreservesCombo = false,
    // Moves its user, or whoever it's used on.
    bool AffectsPosition = false,
    byte PrimaryCostType = 0,
    ushort PrimaryCostValue = 0,
    byte SecondaryCostType = 0,
    ushort SecondaryCostValue = 0,
    float RecastSeconds = 0f,
    byte CooldownGroup = 0,
    byte AdditionalCooldownGroup = 0,
    byte MaxCharges = 0,
    sbyte ClassJob = -1,
    bool IsRoleAction = false,
    bool IsPvP = false,
    bool CanTargetHostile = false,
    uint Icon = 0);

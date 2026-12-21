using System;

namespace AnoMech.Core.Game.Party;

// A real player's character as their own client draws it, glamour and dyes included, for the copy
// the rest of a multiplayer session sees: DrawData's own values.
public sealed record PlayerLook(
    // The 26 CustomizeData bytes.
    byte[] Customize,
    // WeaponModelId.Value.
    ulong MainHand,
    ulong OffHand,
    // EquipmentModelId.Value per DrawDataContainer slot: id | variant << 16 | dye << 24 | second dye << 32.
    ulong[] Equipment,
    ushort[] Glasses,
    bool HatHidden = false,
    bool WeaponHidden = false,
    bool VisorToggled = false)
{
    public const int CustomizeBytes = 26;
    public const int EquipmentSlots = 10;
    public const int GlassesSlots = 2;

    private const int RaceByte = 0;
    private const int SexByte = 1;
    private const int BodyTypeByte = 2;
    private const int TribeByte = 4;
    private const byte AdultBody = 1;
    private const byte MaxRace = 8;

    // Off the wire. Null, with the reason, for a body no player can have or arrays of another
    // build's sizes: the copy then wears its seat's stand-in look.
    public static PlayerLook? Checked(PlayerLook? look, out string? problem)
    {
        problem = null;
        if (look is null) return null;
        if (look.Customize is not { Length: CustomizeBytes } customize
            || look.Equipment is not { Length: EquipmentSlots } || look.Glasses is not { Length: GlassesSlots })
        {
            problem = $"arrays of {look.Customize?.Length ?? 0}/{look.Equipment?.Length ?? 0}/{look.Glasses?.Length ?? 0}, not {CustomizeBytes}/{EquipmentSlots}/{GlassesSlots}";
            return null;
        }
        var race = customize[RaceByte];
        if (race is < 1 or > MaxRace || customize[SexByte] > 1 || customize[BodyTypeByte] != AdultBody || (customize[TribeByte] + 1) / 2 != race)
        {
            problem = $"no player's body (customize {Convert.ToHexString(customize)})";
            return null;
        }
        return look with
        {
            Customize = (byte[])customize.Clone(),
            Equipment = (ulong[])look.Equipment.Clone(),
            Glasses = (ushort[])look.Glasses.Clone(),
        };
    }

    // By content: a re-read of an unchanged look equals the one announced.
    public bool Equals(PlayerLook? other) =>
        other is not null
        && Customize.AsSpan().SequenceEqual(other.Customize) && MainHand == other.MainHand && OffHand == other.OffHand
        && Equipment.AsSpan().SequenceEqual(other.Equipment) && Glasses.AsSpan().SequenceEqual(other.Glasses)
        && HatHidden == other.HatHidden && WeaponHidden == other.WeaponHidden && VisorToggled == other.VisorToggled;

    public override int GetHashCode() => HashCode.Combine(Convert.ToHexString(Customize ?? []), MainHand, OffHand);
}

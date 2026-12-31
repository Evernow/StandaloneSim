using System;
using System.Linq;

namespace AnoMech.Core.SimObjects.Pets;

public enum PetKind
{
    Eos,
    Seraph,
    Carbuncle,
    DemiBahamut,
    DemiPhoenix,
    SolarBahamut,
    IfritEgi,
    TitanEgi,
    GarudaEgi,
    RubyIfrit,
    TopazTitan,
    EmeraldGaruda,
    Rook,
    Queen,
    Esteem,
    Bunshin,
    EarthlyStar,
    LiturgicBell,
}

// What retail's spawn of each pet names: the Pet sheet row (ObjectType's low byte, 260's DataId),
// BNpcBase, BNpcName, ModelChara and the spawn's Behavior. Fairy orders: Eos, Seraph and Carbuncle
// carry stance Guard (5) and sic 7 in 260, every other pet 0 and 0. PopsIn: spawned 0x4002B, else
// 0x40028 (Seraph, Rook); both stay hidden (0x20) until PopIn, or a walk-in's FadeIn. Bunshin's
// shadow is drawn from its owner's looks (ModelChara 0) and shown only for its attacks. Look: the
// spawn's looks for a human model, which the client otherwise draws as a bare default body. PutDown:
// stands where its owner put it, shown from its spawn, and takes no orders.
public sealed record PetIdentity(PetKind Kind, byte Row, uint BNpcBase, uint NameId, uint ModelChara, ushort Behavior, bool FairyOrders, bool PopsIn,
    NpcAppearance? Look = null, bool PutDown = false);

public static class PetIdentities
{
    // A peer spawns only ids its allowlist knows; SimAssets harvests these by their field names.
    public static readonly uint[] PetBNpcBaseIds = Enum.GetValues<PetKind>().Select(k => Of(k).BNpcBase).ToArray();
    public static readonly uint[] PetModelCharaIds = Enum.GetValues<PetKind>().Select(k => Of(k).ModelChara).ToArray();

    // The same for every owner.
    private static readonly NpcAppearance EsteemLook = new(MainHand: 0x10001063F, Equipment: [0x0, 0x123D6],
        Customize: [0x01, 0x00, 0x01, 0x32, 0x01, 0x06, 0x6C, 0x01, 0xFF, 0x29, 0x1F, 0x00, 0x00, 0x00, 0x00, 0x29, 0x02, 0x05, 0x01, 0x80, 0xA9, 0x32]);

    public static PetIdentity Of(PetKind kind) => kind switch
    {
        PetKind.Eos => new(kind, 6, 1008, 1398, 407, 624, true, true),
        PetKind.Seraph => new(kind, 15, 10487, 8227, 2619, 4901, true, false),
        PetKind.Carbuncle => new(kind, 23, 13498, 10261, 411, 629, true, true),
        PetKind.DemiBahamut => new(kind, 10, 6982, 6566, 1930, 0, false, true),
        PetKind.DemiPhoenix => new(kind, 14, 10488, 8228, 2620, 0, false, true),
        PetKind.SolarBahamut => new(kind, 46, 16926, 13159, 4038, 0, false, true),
        PetKind.IfritEgi => new(kind, 27, 13502, 1402, 415, 0, false, true),
        PetKind.TitanEgi => new(kind, 28, 13503, 1403, 416, 0, false, true),
        PetKind.GarudaEgi => new(kind, 29, 13504, 1404, 417, 0, false, true),
        PetKind.RubyIfrit => new(kind, 30, 13505, 10262, 3122, 0, false, true),
        PetKind.TopazTitan => new(kind, 31, 13507, 10264, 3124, 0, false, true),
        PetKind.EmeraldGaruda => new(kind, 32, 13506, 10263, 3123, 0, false, true),
        PetKind.Rook => new(kind, 8, 3256, 3666, 1027, 1433, false, false),
        PetKind.Queen => new(kind, 18, 10490, 8230, 2618, 629, false, true),
        PetKind.Esteem => new(kind, 17, 10489, 8229, 2621, 0, false, true, EsteemLook),
        PetKind.EarthlyStar => new(kind, 11, 7245, 6565, 2023, 0, false, false, PutDown: true),
        PetKind.LiturgicBell => new(kind, 33, 13961, 10349, 3437, 0, false, false, PutDown: true),
        _ => new(kind, 19, 10897, 8313, 0, 0, false, true),
    };

    public static PetIdentity? OfBase(uint bnpcBase)
    {
        foreach (var kind in System.Enum.GetValues<PetKind>())
            if (Of(kind) is { } identity && identity.BNpcBase == bnpcBase) return identity;
        return null;
    }

    // PetAction rows: Heel (order) and Guard / Sic (stance, sic) as retail's 260 carries them.
    public const byte Heel = 2, Guard = 5, Sic = 7;
}

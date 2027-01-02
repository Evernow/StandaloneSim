using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Ucob.P5Golden;

// One strat's P5, true north (+x east, +y south).
public sealed record P5Plan(
    string Name,
    string Region,
    PartyRole? ThirdHealerSeat,
    // What its groups' tanks usually do, for each of P5Timeline.Tanks.
    IReadOnlyList<TankWay> Tanks,
    // Whether he's turned north for every Akh Morn, or taken the way he already faces.
    bool AlwaysNorth,
    IReadOnlyDictionary<PartyRole, Vector2> EnrageSpread)
{
    private static readonly IReadOnlyList<TankWay> OneAloneEach = [TankWay.Together, TankWay.MainTank, TankWay.OffTank, TankWay.Together];

    // Tanks and melee at his hitbox, everyone else a step out between them.
    private static readonly IReadOnlyDictionary<PartyRole, Vector2> HitboxAndCorners = new Dictionary<PartyRole, Vector2>
    {
        [PartyRole.MainTank] = new(0f, -5.8f),
        [PartyRole.OffTank] = new(0f, 5.8f),
        [PartyRole.MeleeDpsA] = new(-5.8f, 0f),
        [PartyRole.MeleeDpsB] = new(5.8f, 0f),
        [PartyRole.RegenHealer] = new(-8.6f, -8.6f),
        [PartyRole.ShieldHealer] = new(8.6f, 8.6f),
        [PartyRole.CasterDps] = new(8.6f, -8.6f),
        [PartyRole.PhysRangedDps] = new(-8.6f, 8.6f),
    };

    public static readonly P5Plan Naur = new("NAUR", "NA", null, OneAloneEach, false, HitboxAndCorners);

    public static readonly P5Plan Jp = new(
        "JP",
        "JP",
        PartyRole.MeleeDpsB,
        OneAloneEach,
        true,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = new(0f, -6.3f),
            [PartyRole.MeleeDpsA] = new(-8.4f, 0f),
            [PartyRole.CasterDps] = new(8.4f, 0f),
            [PartyRole.OffTank] = new(0f, 6.3f),
            [PartyRole.RegenHealer] = new(-10.4f, 8.7f),
            [PartyRole.MeleeDpsB] = new(10.4f, 8.7f),
            [PartyRole.PhysRangedDps] = new(-6.1f, 16.7f),
            [PartyRole.ShieldHealer] = new(6.1f, 16.7f),
        });

    public static readonly P5Plan Lpdu = new("LPDU", "EU", null, OneAloneEach, false, HitboxAndCorners);

    public static readonly IReadOnlyList<P5Plan> All = [Naur, Jp, Lpdu];
}

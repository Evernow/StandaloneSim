using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using static AnoMech.Scenarios.Ucob.UcobSpots;

namespace AnoMech.Scenarios.Ucob.P3Bahamut;

// One strat's P3. Spots are drawn with the trio's own north up (+x east, +y south) unless marked
// true north. A side's seats and spots run from the bosses outward: drawn for the right, mirrored
// for the left.
public sealed record P3Plan(
    string Name,
    string Region,
    PartyRole? ThirdHealerSeat,
    // What its groups' tanks usually do, for each of P3Timeline.Tanks.
    IReadOnlyList<TankWay> Tanks,
    // The neurolinks P1 left, true north.
    IReadOnlyList<Vector2> Links,
    // Where the party waits out Bahamut's arrival, true north; then the side his tank takes, the
    // party across from it, and the one it takes after Heavensfall (null: where the three came down in it).
    // From Tenstrike's end on it is south for all.
    Vector2 OpeningWait,
    float OpeningTankBearing,
    float? HeavensfallTankBearing,

    // Quickmarch, Bahamut's dive at north.
    IReadOnlyList<PartyRole> QuickmarchLeft,
    IReadOnlyList<PartyRole> QuickmarchRight,
    IReadOnlyList<Vector2> QuickmarchRim,
    IReadOnlyList<Vector2> QuickmarchStep,
    IReadOnlyList<Vector2> QuickmarchCollapse,
    IReadOnlyDictionary<PartyRole, Vector2> HealerShakers,
    Vector2 DpsShaker,
    // Where each tank waits out the Earth Shakers, in one at most.
    IReadOnlyDictionary<PartyRole, Vector2> TankShakers,
    Vector2 QuickmarchStack,
    // MT's side of him from here on, OT's, and everyone else's.
    float QuickmarchTankBearing,
    Vector2 QuickmarchOffTank,
    Vector2 QuickmarchParty,

    // Blackfire, Nael at north: who goes to her left and to her right. The first of a side left
    // unmarked takes the tower near her, the second the far one.
    IReadOnlyList<PartyRole> BlackfireLeft,
    IReadOnlyList<PartyRole> BlackfireRight,

    // Fellruin, the party's link at south: under Nael, or the one across from Bahamut.
    bool FellruinLinkIsNaels,
    IReadOnlyDictionary<PartyRole, Vector2> FellruinSpread,

    // Heavensfall: on the right the tower under Nael and on clockwise, on the left the next ones
    // the other way.
    IReadOnlyList<PartyRole> HeavensfallLeft,
    IReadOnlyList<PartyRole> HeavensfallRight,
    // With Nael at an end of the three, neither side crosses the other.
    bool HeavensfallSidesStay,

    // Tenstrike, true north, and each set of Earth Shakers clockwise from there; the rest wait.
    IReadOnlyDictionary<PartyRole, Vector2> TenstrikeSpread,
    IReadOnlyList<Vector2> FirstShakers,
    Vector2 FirstShakersWait,
    IReadOnlyList<Vector2> SecondShakers,
    Vector2 SecondShakersWait)
{
    // Clockwise from north.
    public IReadOnlyList<PartyRole> Clockwise => [.. QuickmarchRight, .. QuickmarchLeft.Reverse()];

    public static Vector2 Mirrored(Vector2 spot) => new(-spot.X, spot.Y);

    private static readonly IReadOnlyList<TankWay> TradedTwice = [TankWay.MainTank, TankWay.MainTank, TankWay.OffTank, TankWay.MainTank, TankWay.OffTank, TankWay.MainTank];
    private static readonly IReadOnlyList<TankWay> NeverTraded = [TankWay.MainTank, TankWay.MainTank, TankWay.MainTank, TankWay.MainTank, TankWay.MainTank, TankWay.MainTank];

    // NAUR: tank, healer, melee, ranged each side; links N, SW, SE.
    public static readonly P3Plan Naur = new(
        "NAUR",
        "NA",
        null,
        TradedTwice,
        [new(0f, -8f), new(-8f, 5f), new(8f, 5f)],
        new Vector2(0f, 9f),
        0f,
        180f,
        [PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps],
        [PartyRole.OffTank, PartyRole.ShieldHealer, PartyRole.MeleeDpsB, PartyRole.CasterDps],
        [Polar(50f, 20f), Polar(72f, 20f), Polar(102f, 20f), Polar(125f, 20f)],
        [new(11.4f, -9.8f), new(12f, -3.6f), new(12f, 5f), new(9.5f, 12.8f)],
        [new(3f, -3f), new(7f, 0f), new(3f, 4f), new(1f, 8.5f)],
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.RegenHealer] = new(-12f, -7.5f),
            [PartyRole.ShieldHealer] = new(12f, -7.5f),
        },
        new Vector2(7.5f, 6.8f),
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = new(-4.3f, -2.5f),
            [PartyRole.OffTank] = new(4.3f, -2.5f),
        },
        new Vector2(-5.5f, 6.2f),
        0f,
        new Vector2(7f, 1.5f),
        new Vector2(-2f, 7f),
        [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps],
        [PartyRole.MainTank, PartyRole.OffTank, PartyRole.RegenHealer, PartyRole.ShieldHealer],
        false,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = new(-3.8f, -5.3f),
            [PartyRole.OffTank] = new(3.8f, -5.3f),
            [PartyRole.RegenHealer] = new(-6.5f, 0f),
            [PartyRole.ShieldHealer] = new(6.5f, 0f),
            [PartyRole.MeleeDpsA] = new(-5f, 5.6f),
            [PartyRole.MeleeDpsB] = new(5f, 5.6f),
            [PartyRole.PhysRangedDps] = new(-3.8f, 11f),
            [PartyRole.CasterDps] = new(3.8f, 11f),
        },
        [PartyRole.MainTank, PartyRole.RegenHealer, PartyRole.MeleeDpsA, PartyRole.PhysRangedDps],
        [PartyRole.OffTank, PartyRole.ShieldHealer, PartyRole.MeleeDpsB, PartyRole.CasterDps],
        false,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = Polar(336f, 9f),
            [PartyRole.RegenHealer] = Polar(302f, 9f),
            [PartyRole.MeleeDpsA] = Polar(268f, 9f),
            [PartyRole.PhysRangedDps] = Polar(211f, 9f),
            [PartyRole.OffTank] = Polar(20f, 9f),
            [PartyRole.ShieldHealer] = Polar(58f, 9f),
            [PartyRole.MeleeDpsB] = Polar(94f, 9f),
            [PartyRole.CasterDps] = Polar(151f, 9f),
        },
        [Polar(68f, 16f), Polar(131f, 16f), Polar(225f, 16f), Polar(291f, 16f)],
        new Vector2(0f, -10f),
        [Polar(72f, 11f), Polar(135f, 11f), Polar(228f, 11f), Polar(293f, 11f)],
        new Vector2(0f, -8f));

    private const PartyRole H1 = PartyRole.RegenHealer;
    private const PartyRole H2 = PartyRole.ShieldHealer;
    private const PartyRole H3 = PartyRole.MeleeDpsB;
    private const PartyRole D1 = PartyRole.MeleeDpsA;
    private const PartyRole D2 = PartyRole.CasterDps;
    private const PartyRole D3 = PartyRole.PhysRangedDps;

    // 新みんとっと with three healers: they take every Quickmarch Earth Shaker. The page has no spots
    // for Heavensfall's dives or Tenstrike's hatches: NAUR's stand in, by this strat's sides.
    public static readonly P3Plan Jp = new(
        "JP",
        "JP",
        H3,
        NeverTraded,
        [new(-9f, -6.1f), new(9f, -6.1f), new(0f, 9f)],
        new Vector2(0f, 9f),
        0f,
        null,
        [H1, PartyRole.MainTank, PartyRole.OffTank, H2],
        [D1, D2, D3, H3],
        [Polar(55f, 20f), Polar(70f, 20f), Polar(85f, 20f), Polar(100f, 20f)],
        [new(13.1f, -15.4f), new(13.5f, -7.6f), new(14.6f, -1f), new(18.2f, 7.9f)],
        [new(3f, -10f), new(8f, -2.5f), new(8.5f, 0.5f), new(2f, 7f)],
        new Dictionary<PartyRole, Vector2>
        {
            [H1] = new(0f, -19f),
            [H2] = new(-18f, 1f),
            [H3] = new(3f, 18.5f),
        },
        new Vector2(9f, 0f),
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = new(-4.5f, 0f),
            [PartyRole.OffTank] = new(0.4f, 4.5f),
        },
        new Vector2(9f, 0f),
        270f,
        new Vector2(0f, 6f),
        new Vector2(7.5f, 0f),
        [H1, H2, H3],
        [D1, D2, D3, PartyRole.MainTank, PartyRole.OffTank],
        true,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = new(-8.5f, -5f),
            [PartyRole.OffTank] = new(8.5f, -5f),
            [H1] = new(0f, 9f),
            [H2] = new(0f, 3.6f),
            [H3] = new(7.2f, 10.3f),
            [D3] = new(-7.2f, 10.3f),
            [D1] = new(-6.3f, 4.5f),
            [D2] = new(6.3f, 4.5f),
        },
        [H2, PartyRole.MainTank, PartyRole.OffTank, D3],
        [H1, H3, D1, D2],
        false,
        new Dictionary<PartyRole, Vector2>
        {
            [H1] = new(-7.1f, -1.9f),
            [PartyRole.MainTank] = new(-5.1f, 1.9f),
            [PartyRole.OffTank] = new(-3.7f, 5.8f),
            [H2] = new(-2.4f, 9.8f),
            [D1] = new(6.9f, -2.5f),
            [D2] = new(5.2f, 1.6f),
            [D3] = new(4f, 5.6f),
            [H3] = new(2.5f, 9.8f),
        },
        [Polar(45f, 18.5f), Polar(100f, 18.5f), Polar(260f, 18.5f), Polar(315f, 18.5f)],
        new Vector2(0f, 9f),
        [Polar(80f, 12f), Polar(135f, 12f), Polar(225f, 12f), Polar(280f, 12f)],
        new Vector2(0f, -8f));

    // Light DC PF: NAUR's sides, with links on the bosses, the party knocked back from its first link
    // and Bahamut held to the east after it, Quickmarch's healers straight out west and east of the
    // stack line, and Heavensfall's sides never crossing.
    public static readonly P3Plan Lpdu = Naur with
    {
        Name = "LPDU",
        Region = "EU",
        Links = [new(-7.4f, -4.3f), new(7.4f, -4.2f), new(0f, 9.2f)],
        OpeningWait = new Vector2(-7.3f, -4f),
        OpeningTankBearing = 90f,
        HealerShakers = new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.RegenHealer] = new(-16.5f, 0f),
            [PartyRole.ShieldHealer] = new(16.5f, 0f),
        },
        DpsShaker = new Vector2(0f, -8.5f),
        QuickmarchStack = new Vector2(0f, 6.5f),
        QuickmarchParty = new Vector2(0f, 7f),
        FellruinLinkIsNaels = true,
        HeavensfallSidesStay = true,
    };

    public static readonly IReadOnlyList<P3Plan> All = [Naur, Jp, Lpdu];
}

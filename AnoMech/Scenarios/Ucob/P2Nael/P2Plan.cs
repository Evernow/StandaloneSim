using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using static AnoMech.Scenarios.Ucob.UcobSpots;

namespace AnoMech.Scenarios.Ucob.P2Nael;

public enum WingsDrops
{
    // The party drops each puddle, then steps on clockwise round Nael.
    Clockwise,
    // Each puddle on the next waymark of a fixed route.
    Waymarks,
}

// One strat's P2: where each seat stands, in arena coordinates (+x east, +y south). Offsets
// marked "from Nael" are added to where she stands.
public sealed record P2Plan(
    string Name,
    string Region,
    PartyRole? ThirdHealerSeat,
    // What its groups' tanks usually do, for each of P2Timeline.Tanks.
    IReadOnlyList<TankWay> Tanks,
    // Where the party takes Heavensfall's knockback, and where the tanks do.
    Vector2 KnockbackStack,
    Vector2 TanksKnockbackStack,
    IReadOnlyDictionary<PartyRole, Vector2> FirstBursts,
    IReadOnlyDictionary<PartyRole, Vector2> SecondBursts,
    // Where her tank holds her up to the last Wings and the way to the party, in her hitbox; from
    // there to the divebombs, and wherever her dive lands her, the party is south of her. Her tank
    // stands on her other side.
    Vector2 NaelSpot,
    Vector2 PartySide,
    Vector2 NaelSpotForDives,
    // Where all go for her Iron Chariot (null: straight out past the party).
    Vector2? OutSpot,
    IReadOnlyList<PartyRole> ThunderPriority,
    IReadOnlyDictionary<PartyRole, Vector2> RavenSpread,
    WingsDrops Wings,
    // The routes for WingsDrops.Waymarks, from Nael's feet and from out of her Iron Chariot: the
    // party waits on the first and steps to the next as each Wings is cast.
    IReadOnlyList<Vector2> WingsRouteIn,
    IReadOnlyList<Vector2> WingsRouteOut,
    // Divebombs: the stack the unmarked take for a Thermionic Beam, their spread for a Meteor
    // Stream (slots in seat order, the last for Nael's tank), and where Nael's tank takes her dive.
    Vector2 DiveStack,
    IReadOnlyList<Vector2> DiveSpread,
    Vector2 DiveTank,
    // Where each mark would rather bait, or near it (null: the clear spot nearest MarkBearing on the rim), and
    // whether the last wave lands on the party under a tank's limit break.
    IReadOnlyList<Vector2?> MarkSpots,
    float MarkBearing,
    bool LimitBreakForLastWave)
{
    public const float ArenaRadius = 22f;
    public const float RimRadius = 19.5f;

    // Once the last Wings' puddles are down.
    private const float TurnsForDives = 103.9f;

    public Vector2 NaelHeldAt(float t) => t < TurnsForDives ? NaelSpot : t < P2Timeline.NaelLeavesForDive ? NaelSpotForDives : DiveTank;

    public Vector2 PartySideAt(float t) => t < TurnsForDives ? PartySide : Vector2.UnitY;

    private static readonly Vector2 AetherD = new(0f, 9f);
    private static readonly Vector2 AetherFour = Vector2.Zero;

    private static readonly IReadOnlyList<PartyRole> SeatOrder =
    [
        PartyRole.MainTank, PartyRole.OffTank, PartyRole.RegenHealer, PartyRole.ShieldHealer,
        PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps,
    ];

    // NAUR: the knockback taken on D, light parties split west/east for the slices, Nael held on D
    // with the party in front of her, Wings puddles dropped going round her clockwise, divebombs
    // baited out east with the unmarked mid (Beam) or spread west (Meteor Stream).
    public static readonly P2Plan Naur = new(
        "NAUR",
        "NA",
        null,
        [TankWay.OffTank, TankWay.OffTank],
        AetherD,
        AetherD,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = Polar(202.5f, 8f),
            [PartyRole.RegenHealer] = Polar(202.5f, 18.5f),
            [PartyRole.MeleeDpsA] = Polar(247.5f, 9f),
            [PartyRole.PhysRangedDps] = Polar(247.5f, 18.5f),
            [PartyRole.OffTank] = Polar(157.5f, 9f),
            [PartyRole.ShieldHealer] = Polar(157.5f, 18.5f),
            [PartyRole.MeleeDpsB] = Polar(112.5f, 10f),
            [PartyRole.CasterDps] = Polar(112.5f, 18.5f),
        },
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.OffTank] = AetherD,
            [PartyRole.MainTank] = Polar(225f, 9f),
            [PartyRole.RegenHealer] = Polar(225f, 18.5f),
            [PartyRole.MeleeDpsA] = Polar(270f, 10f),
            [PartyRole.PhysRangedDps] = Polar(270f, 18f),
            [PartyRole.ShieldHealer] = Polar(180f, 19f),
            [PartyRole.MeleeDpsB] = Polar(90f, 10f),
            [PartyRole.CasterDps] = Polar(135f, 18f),
        },
        AetherD,
        -Vector2.UnitY,
        new Vector2(0f, 1f),
        null,
        SeatOrder,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.OffTank] = new(0f, -5.2f),
            [PartyRole.MainTank] = new(5.2f, -0.6f),
            [PartyRole.MeleeDpsA] = new(-6.1f, 2.5f),
            [PartyRole.MeleeDpsB] = new(0.4f, 6.5f),
            [PartyRole.RegenHealer] = new(-2.6f, -10.9f),
            [PartyRole.ShieldHealer] = new(3.7f, -11f),
            [PartyRole.PhysRangedDps] = new(-7.9f, -9.4f),
            [PartyRole.CasterDps] = new(6.9f, -5.7f),
        },
        WingsDrops.Clockwise,
        [],
        [],
        new(0f, 3f),
        [new(-11.6f, -6.3f), new(-10.2f, -12.4f), new(-11f, -1.1f), new(-5.7f, -5.7f), new(-3f, 0.6f), new(4.9f, 0.5f), new(3.4f, -10.6f)],
        new(0f, -3.6f),
        [null, null, null],
        90f,
        false);

    private static readonly Vector2 JpNael = new(0f, -3.8f);
    private static readonly Vector2 JpRavenMiddle = new(0f, -2.6f);
    private static readonly Vector2 JpA = new(0f, -9.6f);
    private static readonly Vector2 JpB = new(19f, -7.5f);
    private static readonly Vector2 JpC = new(-7.7f, 19.6f);
    private static readonly Vector2 JpTwo = new(9f, -6.1f);
    private static readonly Vector2 JpThree = new(0f, 9f);

    // 新みんとっと: the knockback taken on 3, two to a gap moving on counter-clockwise, ST taking
    // the first Dalamud Dive, Nael held between A and 4 with the party on 4, Wings puddles on the
    // waymark route, marks to B and C, and everything that lands under a tank's LB3 taken on 4 by
    // all: her quote's two moves and the last wave. The page gives no Wings target rule for Nael's tank.
    public static readonly P2Plan Jp = new(
        "JP",
        "JP",
        PartyRole.MeleeDpsB,
        [TankWay.OffTank, TankWay.MainTank],
        JpThree,
        JpThree,
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = Polar(202.5f, 7.3f),
            [PartyRole.RegenHealer] = Polar(202.5f, 18.5f),
            [PartyRole.OffTank] = Polar(157.5f, 7.3f),
            [PartyRole.ShieldHealer] = Polar(157.5f, 18.5f),
            [PartyRole.MeleeDpsB] = Polar(112.5f, 18.5f),
            [PartyRole.CasterDps] = Polar(112.5f, 9.4f),
            [PartyRole.MeleeDpsA] = Polar(247.5f, 9.4f),
            [PartyRole.PhysRangedDps] = Polar(247.5f, 18.5f),
        },
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = Polar(180f, 7.3f),
            [PartyRole.RegenHealer] = Polar(180f, 18.5f),
            [PartyRole.OffTank] = Polar(135f, 7.3f),
            [PartyRole.ShieldHealer] = Polar(135f, 18.5f),
            [PartyRole.MeleeDpsB] = Polar(90f, 18.5f),
            [PartyRole.CasterDps] = Polar(90f, 9.4f),
            [PartyRole.MeleeDpsA] = Polar(225f, 9.4f),
            [PartyRole.PhysRangedDps] = Polar(225f, 18.5f),
        },
        JpNael,
        Vector2.UnitY,
        JpNael,
        JpThree,
        [
            PartyRole.MainTank, PartyRole.OffTank, PartyRole.RegenHealer, PartyRole.ShieldHealer, PartyRole.MeleeDpsB,
            PartyRole.MeleeDpsA, PartyRole.CasterDps, PartyRole.PhysRangedDps,
        ],
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.OffTank] = JpRavenMiddle + Polar(0f, 5.1f) - JpNael,
            [PartyRole.MainTank] = JpRavenMiddle - JpNael,
            [PartyRole.MeleeDpsA] = JpRavenMiddle + Polar(308.6f, 5.1f) - JpNael,
            [PartyRole.CasterDps] = JpRavenMiddle + Polar(51.4f, 5.1f) - JpNael,
            [PartyRole.PhysRangedDps] = JpRavenMiddle + Polar(257.1f, 5.1f) - JpNael,
            [PartyRole.MeleeDpsB] = JpRavenMiddle + Polar(154.3f, 5.1f) - JpNael,
            [PartyRole.RegenHealer] = JpRavenMiddle + Polar(205.7f, 5.1f) - JpNael,
            [PartyRole.ShieldHealer] = JpRavenMiddle + Polar(102.9f, 5.1f) - JpNael,
        },
        WingsDrops.Waymarks,
        [AetherFour, JpA, JpTwo, AetherFour],
        [JpThree, AetherFour, JpA, AetherFour],
        AetherFour,
        [Polar(156f, 7f), Polar(208f, 7f), Polar(104f, 7f), Polar(260f, 7f), Polar(52f, 7f), Polar(312f, 7f), Polar(0f, 7f)],
        AetherFour,
        [JpB, JpC, AetherFour],
        90f,
        true);

    private static readonly Vector2 LpduNael = new(0f, -7.8f);
    private static readonly Vector2 LpduD = new(19.3f, -7.2f);
    private static readonly Vector2 LpduTwo = new(6.6f, 19.8f);

    // Light DC PF: the tanks knocked back north and the party south, everyone one gap on clockwise
    // for the second slices, Nael held in the north with the party towards the middle. Fires
    // in-out-in-in and the clockwise turn round her are NAUR's. The first two dragon marks go to D and 2.
    public static readonly P2Plan Lpdu = Naur with
    {
        Name = "LPDU",
        Region = "EU",
        KnockbackStack = new(0f, 8.5f),
        TanksKnockbackStack = new(0f, -7.5f),
        FirstBursts = new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = Polar(337.5f, 18.5f),
            [PartyRole.OffTank] = Polar(22.5f, 8f),
            [PartyRole.MeleeDpsA] = Polar(247.5f, 12f),
            [PartyRole.MeleeDpsB] = Polar(67.5f, 13f),
            [PartyRole.RegenHealer] = Polar(202.5f, 9f),
            [PartyRole.ShieldHealer] = Polar(157.5f, 8f),
            [PartyRole.PhysRangedDps] = Polar(202.5f, 19.5f),
            [PartyRole.CasterDps] = Polar(112.5f, 17f),
        },
        SecondBursts = new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = Polar(0f, 17f),
            [PartyRole.OffTank] = Polar(0f, 8f),
            [PartyRole.MeleeDpsA] = Polar(270f, 9.5f),
            [PartyRole.MeleeDpsB] = Polar(90f, 10f),
            [PartyRole.RegenHealer] = Polar(225f, 7.5f),
            [PartyRole.ShieldHealer] = Polar(180f, 8f),
            [PartyRole.PhysRangedDps] = Polar(225f, 19f),
            [PartyRole.CasterDps] = Polar(135f, 19f),
        },
        NaelSpot = LpduNael,
        PartySide = Vector2.UnitY,
        NaelSpotForDives = new(0f, -5f),
        RavenSpread = new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.OffTank] = new Vector2(0f, -11f) - LpduNael,
            [PartyRole.MainTank] = new Vector2(4.6f, -8.8f) - LpduNael,
            [PartyRole.MeleeDpsA] = new Vector2(-4f, -5f) - LpduNael,
            [PartyRole.MeleeDpsB] = new Vector2(3.8f, -4.2f) - LpduNael,
            [PartyRole.RegenHealer] = new Vector2(-6f, 0f) - LpduNael,
            [PartyRole.ShieldHealer] = new Vector2(6.8f, 0f) - LpduNael,
            [PartyRole.PhysRangedDps] = new Vector2(-4f, 4.8f) - LpduNael,
            [PartyRole.CasterDps] = new Vector2(5f, 4.6f) - LpduNael,
        },
        DiveStack = AetherFour,
        DiveTank = LpduNael,
        MarkSpots = [LpduD, LpduTwo, null],
    };

    public static readonly IReadOnlyList<P2Plan> All = [Naur, Jp, Lpdu];
}

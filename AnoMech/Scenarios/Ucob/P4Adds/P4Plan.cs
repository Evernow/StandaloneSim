using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios.Ucob.P3Bahamut;

namespace AnoMech.Scenarios.Ucob.P4Adds;

// Everyone's spot for one spread; the tanks' go by the add they hold.
public sealed record P4Spread(Vector2 OnTwintania, Vector2 OnNael, IReadOnlyDictionary<PartyRole, Vector2> Party);

// One strat's P4, true north (+x east, +y south).
public sealed record P4Plan(
    string Name,
    string Region,
    PartyRole? ThirdHealerSeat,
    // What its groups' tanks usually do, for each of P4Timeline.Tanks.
    IReadOnlyList<TankWay> Tanks,
    // The neurolinks P1 left.
    IReadOnlyList<Vector2> Links,
    // Where the adds end up once their tanks hold them.
    Vector2 TwintaniaSpot,
    Vector2 NaelSpot,
    P4Spread Waits,
    // Liquid Hell's bait: along the rim, one bearing a drop.
    IReadOnlyList<float> BaitBearings,
    // Whose link each Hatch is; the caster takes that of whoever goes unmarked.
    IReadOnlyDictionary<PartyRole, int> HatchLinks,
    P4Spread TwisterSpread,
    // Raven Dive straight after Lunar Dynamo, from under Nael; and from the middle.
    P4Spread SpreadFromNael,
    P4Spread SpreadFromMiddle,
    // Thermionic Beam after a quote that opens with Lunar Dynamo; any other is taken in the middle.
    Vector2 BeamAfterIn,
    // Who sits Lunar Dynamo out past its far edge instead of going in.
    PartyRole? DynamoFromAfar = null,
    Vector2 AfarSpot = default)
{
    // NAUR: the adds between 1 and 3, the far link 2.
    public static readonly P4Plan Naur = new(
        "NAUR",
        "NA",
        null,
        [TankWay.MainTank],
        P3Plan.Naur.Links,
        new Vector2(9.5f, -5f),
        new Vector2(11f, -5f),
        new P4Spread(new(12.4f, -7f), new(12.6f, -2.8f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(6f, -5.5f),
            [PartyRole.MeleeDpsB] = new(7.5f, -1.5f),
            [PartyRole.RegenHealer] = new(2f, -11.5f),
            [PartyRole.ShieldHealer] = new(6.5f, 2f),
            [PartyRole.CasterDps] = new(0.5f, -5.5f),
            [PartyRole.PhysRangedDps] = new(3f, 6f),
        }),
        [153f, 167f, 181f, 195f, 209f],
        new Dictionary<PartyRole, int> { [PartyRole.MeleeDpsA] = 0, [PartyRole.PhysRangedDps] = 1, [PartyRole.MeleeDpsB] = 2 },
        new P4Spread(new(13.8f, -11.6f), new(16.8f, -6.5f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.RegenHealer] = new(-7.5f, -14.1f),
            [PartyRole.ShieldHealer] = new(13.6f, 10.8f),
            [PartyRole.MeleeDpsA] = new(6.5f, -11.3f),
            [PartyRole.MeleeDpsB] = new(15f, -0.5f),
            [PartyRole.CasterDps] = new(-12.8f, -2.3f),
            [PartyRole.PhysRangedDps] = new(-6.1f, 11.5f),
        }),
        new P4Spread(new(8.5f, -9.8f), new(14.5f, -4f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(3.4f, -7f),
            [PartyRole.MeleeDpsB] = new(9f, 0.8f),
            [PartyRole.RegenHealer] = new(-2.6f, -4f),
            [PartyRole.ShieldHealer] = new(4f, 4f),
            [PartyRole.CasterDps] = new(2.6f, -1.6f),
            [PartyRole.PhysRangedDps] = new(-2f, 2f),
        }),
        new P4Spread(new(9.9f, -8f), new(12.5f, -3.6f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(3.4f, -7.7f),
            [PartyRole.MeleeDpsB] = new(8.5f, 0.6f),
            [PartyRole.RegenHealer] = new(-5.8f, -10.5f),
            [PartyRole.ShieldHealer] = new(6.7f, 11.1f),
            [PartyRole.CasterDps] = new(-8.6f, -1.1f),
            [PartyRole.PhysRangedDps] = new(-4.1f, 7.4f),
        }),
        Vector2.Zero);

    private const PartyRole H1 = PartyRole.RegenHealer;
    private const PartyRole H2 = PartyRole.ShieldHealer;
    private const PartyRole H3 = PartyRole.MeleeDpsB;
    private const PartyRole D1 = PartyRole.MeleeDpsA;
    private const PartyRole D2 = PartyRole.CasterDps;
    private const PartyRole D3 = PartyRole.PhysRangedDps;

    // 新みんとっと: the adds on A, ST opening on Twintania, and every Hatch on D1, D2 and D3 in that order.
    public static readonly P4Plan Jp = new(
        "JP",
        "JP",
        H3,
        [TankWay.OffTank],
        P3Plan.Jp.Links,
        new Vector2(0f, -10f),
        new Vector2(1f, -12.5f),
        new P4Spread(new(-1.8f, -14f), new(4.2f, -13.2f), new Dictionary<PartyRole, Vector2>
        {
            [D1] = new(-1.6f, -6f),
            [D2] = new(3f, -3f),
            [H1] = new(-6.5f, -5f),
            [H2] = new(6.5f, 1.5f),
            [H3] = new(5f, -7.5f),
            [D3] = new(-4.5f, 2f),
        }),
        [245f, 233f, 221f, 209f, 197f],
        new Dictionary<PartyRole, int> { [D1] = 0, [D2] = 1, [D3] = 2 },
        new P4Spread(new(-4f, -14.4f), new(3.1f, -16.2f), new Dictionary<PartyRole, Vector2>
        {
            [H1] = new(-13.6f, 0f),
            [H3] = new(13.6f, 0f),
            [H2] = new(5.9f, 5.9f),
            [D1] = new(-9.9f, -11.2f),
            [D2] = new(8.3f, -10.2f),
            [D3] = new(-11.1f, 7.8f),
        }),
        new P4Spread(new(-4.5f, -14f), new(4.8f, -15.6f), new Dictionary<PartyRole, Vector2>
        {
            [D1] = new(-8.5f, -9f),
            [D2] = new(8.5f, -9f),
            [H1] = new(-5.5f, -3.5f),
            [H3] = new(6f, -3f),
            [H2] = new(1f, -0.5f),
            [D3] = new(-3f, 9f),
        }),
        new P4Spread(new(-3.5f, -7f), new(4f, -7.5f), new Dictionary<PartyRole, Vector2>
        {
            [D1] = new(-9f, -3f),
            [D2] = new(10f, -2.4f),
            [H1] = new(0f, -1f),
            [H3] = new(8f, 4.6f),
            [D3] = new(-3.8f, 6.8f),
            [H2] = new(2.6f, 8.4f),
        }),
        Vector2.Zero,
        D3,
        new Vector2(-3f, 13f));

    // Light DC PF: the adds north, and a Thermionic Beam that follows Lunar Dynamo on the north marker.
    public static readonly P4Plan Lpdu = new(
        "LPDU",
        "EU",
        null,
        [TankWay.MainTank],
        P3Plan.Lpdu.Links,
        new Vector2(-0.5f, -10f),
        new Vector2(1f, -11f),
        new P4Spread(new(-2.2f, -13f), new(2.4f, -13.4f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(-2.2f, -6.4f),
            [PartyRole.MeleeDpsB] = new(2.6f, -6.6f),
            [PartyRole.RegenHealer] = new(-7.5f, -6f),
            [PartyRole.ShieldHealer] = new(7.5f, -4.5f),
            [PartyRole.CasterDps] = new(0.2f, -3.5f),
            [PartyRole.PhysRangedDps] = new(8f, 4f),
        }),
        [99f, 113f, 127f, 141f, 155f],
        new Dictionary<PartyRole, int> { [PartyRole.MeleeDpsA] = 0, [PartyRole.MeleeDpsB] = 1, [PartyRole.PhysRangedDps] = 2 },
        new P4Spread(new(-3f, -16.5f), new(4.5f, -16f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.RegenHealer] = new(-15.5f, -6f),
            [PartyRole.ShieldHealer] = new(15.5f, -7f),
            [PartyRole.MeleeDpsA] = new(-10.5f, -13f),
            [PartyRole.MeleeDpsB] = new(11f, -13f),
            [PartyRole.CasterDps] = new(9f, 6f),
            [PartyRole.PhysRangedDps] = new(-5f, 11.5f),
        }),
        new P4Spread(new(-4.6f, -13.6f), new(5.8f, -13.6f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(-5f, -7.6f),
            [PartyRole.MeleeDpsB] = new(5.8f, -7.6f),
            [PartyRole.RegenHealer] = new(-5.6f, -2f),
            [PartyRole.ShieldHealer] = new(6.4f, -2f),
            [PartyRole.CasterDps] = new(0.4f, -5f),
            [PartyRole.PhysRangedDps] = new(0.4f, 0.8f),
        }),
        new P4Spread(new(-4.5f, -9f), new(3.4f, -10f), new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(-5f, -2.4f),
            [PartyRole.MeleeDpsB] = new(5.6f, -3f),
            [PartyRole.RegenHealer] = new(-9.6f, 3f),
            [PartyRole.ShieldHealer] = new(10.4f, 1.6f),
            [PartyRole.CasterDps] = new(5f, 6.6f),
            [PartyRole.PhysRangedDps] = new(-4f, 8f),
        }),
        new Vector2(0.3f, -7.8f));

    public static readonly IReadOnlyList<P4Plan> All = [Naur, Jp, Lpdu];
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Ucob.P1Twintania;

// Where a strat keeps Twintania and the party, and who does what. Spots are (right, back) of
// Twintania as the strat faces her: +right her right hand, +back behind her.
public sealed record P1Plan(
    string Name,
    string Region,
    PartyRole? ThirdHealerSeat,
    // What its groups' tanks usually do, for each of P1Timeline.Tanks.
    IReadOnlyList<TankWay> Tanks,
    // Per HP band: where she is parked, so where that band's neurolink drops; and the way she faces.
    IReadOnlyList<Vector2> Spots,
    IReadOnlyList<float> Facings,
    IReadOnlyDictionary<PartyRole, Vector2> Spread,
    bool TanksSwapSpots,
    // Who baits Liquid Hell, then who if they're busy with a Hatch.
    IReadOnlyList<PartyRole> Baiters,
    // Per band: the bearing each Liquid Hell chain starts from on the rim, and which way it walks.
    IReadOnlyList<IReadOnlyList<float>> ChainStarts,
    float ChainStep,
    // Hatch targets take neurolinks in this order: the first named takes the first link.
    IReadOnlyList<PartyRole> HatchOrder,
    FireballRule Fireballs,
    Vector2 Gather)
{
    public const float TankReach = 4.3f;
    public const float RimRadius = 19f;

    public static readonly P1Plan Naur = new(
        "NAUR",
        "NA",
        null,
        [TankWay.MainTank],
        [new(0f, -8f), new(-8f, 5f), new(8f, 5f)],
        [0f, Deg(215f), Deg(127f)],
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(-5.5f, 1.5f),
            [PartyRole.MeleeDpsB] = new(5.5f, 1.5f),
            [PartyRole.RegenHealer] = new(-8.5f, 6f),
            [PartyRole.ShieldHealer] = new(8.5f, 6f),
            [PartyRole.PhysRangedDps] = new(-3.5f, 14f),
            [PartyRole.CasterDps] = new(3f, 9.5f),
        },
        TanksSwapSpots: true,
        [PartyRole.PhysRangedDps, PartyRole.CasterDps, PartyRole.RegenHealer],
        // Both chains of a band walk on counter-clockwise.
        [[], [123f, 45f], [340f, 260f, 330f, 260f]],
        ChainStep: -13f,
        [PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps],
        FireballRule.Naur,
        new(0f, 9f));

    // 新みんとっと: links on an inverted triangle, Twintania turned out from the centre on each, H2 baits
    // Liquid Hell.
    public static readonly P1Plan Jp = new(
        "JP",
        "JP",
        PartyRole.MeleeDpsB,
        [TankWay.MainTank],
        [new(-9f, -6.1f), new(9f, -6.1f), new(0f, 9f)],
        [Deg(325f), Deg(90f), Deg(180f)],
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MainTank] = new(-3.9f, -1.6f),
            [PartyRole.OffTank] = new(3.9f, -1.6f),
            [PartyRole.MeleeDpsA] = new(-5.2f, 0f),
            [PartyRole.CasterDps] = new(5.2f, 0f),
            [PartyRole.RegenHealer] = new(-7.8f, 2.9f),
            [PartyRole.MeleeDpsB] = new(7.9f, 2.9f),
            [PartyRole.PhysRangedDps] = new(-2.5f, 6.9f),
            [PartyRole.ShieldHealer] = new(2.5f, 6.9f),
        },
        TanksSwapSpots: false,
        [PartyRole.ShieldHealer, PartyRole.RegenHealer],
        // Out to the rim across from her, and along it: the second chain carries on past the first
        // one's pools.
        [[], [160f, 222f], [287f, 349f]],
        ChainStep: 13f,
        [PartyRole.MeleeDpsA, PartyRole.CasterDps, PartyRole.PhysRangedDps],
        FireballRule.Jp,
        new(0f, 9f));

    // Light DC PF: links clockwise from the north-west on LPDU's A/B/C, 5-6-full Fireball stacks, R1 walking
    // Liquid Hell clockwise from 2 toward 3. Its Hatch order isn't public: NAUR's stands in.
    public static readonly P1Plan Lpdu = new(
        "LPDU",
        "EU",
        null,
        [TankWay.MainTank],
        [new(-7.4f, -4.3f), new(7.4f, -4.2f), new(0f, 9.2f)],
        [Deg(25f), Deg(90f), Deg(180f)],
        new Dictionary<PartyRole, Vector2>
        {
            [PartyRole.MeleeDpsA] = new(-5f, 2.5f),
            [PartyRole.MeleeDpsB] = new(4.5f, 3f),
            [PartyRole.RegenHealer] = new(-5f, 8.5f),
            [PartyRole.ShieldHealer] = new(8.5f, 5f),
            [PartyRole.PhysRangedDps] = new(-1f, 13f),
            [PartyRole.CasterDps] = new(5.5f, 7.5f),
        },
        TanksSwapSpots: true,
        Naur.Baiters,
        [[], [176f, 250f], [318f, 60f, 357f, 60f]],
        ChainStep: 13f,
        Naur.HatchOrder,
        FireballRule.Lpdu,
        new(0f, 9f));

    public static readonly IReadOnlyList<P1Plan> All = [Naur, Jp, Lpdu];

    public static float Deg(float degrees) => degrees * MathF.PI / 180f;

    // Unit vector on the ground for a bearing (0 north, clockwise).
    public static Vector2 Bearing(float radians) => new(MathF.Sin(radians), -MathF.Cos(radians));

    public static Vector2 Relative(Vector2 boss, float facing, Vector2 rightBack)
    {
        var forward = Bearing(facing);
        var right = new Vector2(-forward.Y, forward.X);
        return boss + right * rightBack.X - forward * rightBack.Y;
    }

    public static Vector2 OnRim(float bearingDegrees) => Bearing(Deg(bearingDegrees)) * RimRadius;

    // The four spots of a Liquid Hell chain: the first two drops land on the first.
    public IReadOnlyList<Vector2> ChainSpots(int band, int chain)
    {
        var starts = ChainStarts[band];
        var start = starts.Count == 0 ? 0f : starts[chain % starts.Count];
        return Enumerable.Range(0, 4).Select(i => OnRim(start + i * ChainStep)).ToList();
    }

    // Spot the band's Liquid Hell drop i lands on.
    public static int ChainSpotOfDrop(int drop) => Math.Max(0, drop - 1);
}

public enum FireballRule
{
    // The first takes five, no tanks and one healer out, for the limit break; every later one all.
    Naur,
    // The pull's first two take the five other than MT, ST and one healer (D3 out if that one has it); later ones
    // everyone but the Liquid Hell bait.
    Jp,
    // Five, then six, then all.
    Lpdu,
}

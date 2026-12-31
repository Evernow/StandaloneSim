using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Core.Scenarios.Rolls;

namespace AnoMech.Scenarios.M12s;

// Where the strat's group stands in Act 1. Its corner and the middle of its edge are those of the side Ravenous Reach leaves.
internal sealed class M12sAct1Places(Rolls<M12sRolls> rolls, M12sRegion region)
{
    private readonly bool isJp = region == M12sRegion.Jp;

    public float Safe => rolls.RavenousReachSafe == Direction.W ? -1f : 1f;
    public bool CornerIsSafe => (rolls.BurstsLeave == Direction.NE) == (Safe > 0f);

    public Vector3 Bait(int nth) => (nth, isJp) switch
    {
        (0, true) => Spot(-13.6f, -13.3f),
        (1, true) => Spot(-11.3f, -7.6f),
        (2, true) => Spot(-6.5f, -2.9f),
        (_, true) => Spot(0.3f, -1.3f),
        (0, _) => Spot(-15.1f, -12.4f),
        (1, _) => Spot(-8.9f, -12.5f),
        (2, _) => Spot(-1.4f, -12.4f),
        _ => Spot(-0.4f, -5.1f),
    };

    public bool Spreads(PartyRole role) => rolls.Bursting.Contains(role);

    // From the north to the south.
    public static int AsAgreed(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.MeleeDpsA => 0,
        PartyRole.OffTank or PartyRole.MeleeDpsB => 1,
        PartyRole.RegenHealer or PartyRole.PhysRangedDps => 2,
        _ => 3,
    };

    public Vector3 Place(bool spreads, int nth) => (spreads, nth, isJp) switch
    {
        (true, 0, _) => Toward(3.9f, -13.7f),
        (true, 1, false) => Toward(9.2f, -5.1f),
        (true, 1, true) => Toward(10f, -5.3f),
        (true, 2, false) => Toward(18.1f, 0.5f),
        (true, 2, true) => Toward(12f, 5f),
        (true, _, false) => Toward(11f, 11.7f),
        (true, _, true) => Toward(10f, 13.1f),
        (false, 0, _) => Toward(14.7f, -13.8f),
        (false, 1, _) => Toward(16.1f, -13.8f),
        (false, 2, false) => Toward(18f, -13f),
        (false, 2, true) => Toward(18.4f, -13.8f),
        _ => Toward(18f, -11.5f),
    };

    // Which way the cone of whoever stands there goes.
    public float ConeFrom(bool spreads, int nth) => (spreads, nth) switch
    {
        (true, 1) => -Safe * MathF.PI / 2f,
        (true, 3) => 0f,
        (true, 2) or (false, 2 or 3) => Safe * MathF.PI / 2f,
        _ => MathF.PI,
    };

    public Vector3 LastStack => CornerIsSafe
        ? Safe > 0f ? Spot(18.8f, -13.3f) : Spot(-17.9f, -13.1f)
        : Safe > 0f ? Spot(18.5f, 0.2f) : Spot(-18.3f, 0.4f);

    public Vector3 Toward(float x, float z) => Spot(Safe * x, z);

    private static Vector3 Spot(float x, float z) => new(x, 0f, z);

    // -- Whose mistake it was --

    private const float Near = 4f, StackReaches = 6f, RightWay = MathF.PI / 4f;

    public bool IsAtTheBait(int nth, Vector3 at) => M12sScript.Apart(at, Bait(nth)) <= Near;

    // Of the four for those who spread it's the nearest: a pair can swap.
    private int PlaceOf(PartyRole role, Vector3 at) => Spreads(role) ? Enumerable.Range(0, 4).MinBy(nth => M12sScript.Apart(at, Place(true, nth))) : AsAgreed(role);

    public bool IsInPlace(PartyRole role, Vector3 at) => M12sScript.Apart(at, Place(Spreads(role), PlaceOf(role, at))) <= Near;

    public bool GoesTheRightWay(PartyRole role, Vector3 at, float cone) => MathF.Abs(MathF.IEEERemainder(cone - ConeFrom(Spreads(role), PlaceOf(role, at)), MathF.Tau)) <= RightWay;

    // Whether whoever has the stack left this one, who stands where it belongs.
    public bool WasLeft(Vector3 at, Vector3 holder, bool isLast)
    {
        var belongs = isLast ? LastStack : Place(false, 1);
        return M12sScript.Apart(at, belongs) <= StackReaches && M12sScript.Apart(holder, belongs) > StackReaches;
    }

    public bool IsOnTheirSide(Vector3 at) => at.X * Safe > 0f;
}

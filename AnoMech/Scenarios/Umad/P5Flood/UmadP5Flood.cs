using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using AnoMech.Core.Game;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Flood;

// The first exawave mechanic of the phase. Kefka casts FloodCast (a pure windup) while two crossing diagonal
// lines each march across the arena through 4 fixed points over 4 ticks (~1.02s apart), one
// diagonal per tick, alternating; each tick also lands ChaoticFlood, a 6y stack on a random
// non-tank.
internal sealed class UmadP5Flood(SimWorld world, UmadP5FloodState state, UmadP5KefkaObjects objects)
{
    private const float FloodCastStart = 1.0f;
    private const float FirstTelegraphAt = 1.1f;
    private const float TelegraphStagger = 1.02f;
    // Waves land 6.05s after the pair's telegraph cast start; the tick's Chaotic Flood 0.12s
    // before the waves.
    private const float ResolveDelayAfterTelegraph = 6.05f;
    private const float StackLeadBeforeWaves = 0.12f;
    public const int TickCount = 4;

    public static float TelegraphAt(int wave) => FirstTelegraphAt + wave * TelegraphStagger;
    public static float WaveAt(int wave) => TelegraphAt(wave) + ResolveDelayAfterTelegraph;
    public static float StackAt(int wave) => WaveAt(wave) - StackLeadBeforeWaves;

    // A wave's two lanes, each by the middle of its back edge.
    public static Placement[] LanesOf(UmadP5FloodState state, int wave)
    {
        var neSw = wave % 2 == 0 == state.NeSwFirst;
        var (points, reversed) = neSw ? (NeSwMarch, state.NeSwReversed) : (NwSeMarch, state.NwSeReversed);
        var (pair1, pair2) = MarchPairs(points, reversed);
        var (a, b) = wave < 2 ? pair1 : pair2;
        var rotation = neSw ? NeSwRotation : NwSeRotation;
        return [new Placement(a, rotation), new Placement(b, rotation)];
    }

    // From the real ActionEffect headers: helper actions 1.1s, FloodCast 3.1s. Sent as 0, the
    // caster dropped out of its action state the frame the effect fired and the 3s caster-bound
    // wave VFX was cut.
    private const float HelperAnimationLock = 1.1f;
    private const float FloodCastAnimationLock = 3.1f;

    // Each diagonal has a fixed +-45 deg rotation, and its 4 anchors sit at along=-20 (the wall),
    // offset +-5 or +-15 from the centreline, so the near and far rect on one side tile edge to
    // edge. The 40 x 10 rect (anchor at the back edge) runs straight through the arena. Its helper
    // stands at the lane's midpoint and casts onto the anchor: the wave VFX plays on the helper,
    // and played from the wall half its 40y sweep would fall outside the arena. The near
    // point on one side always resolves with the far point on the other, then the remaining
    // pair; NW-SE mirrors NE-SW in X. Both hit VFX (z5r2_b2_g02/g04_c0v) are action vfx the
    // native ActionEffectHandler renders on its own once the caster has a real DrawObject.

    private const float Along = 20f;
    private const float NearOffset = 5f;
    private const float FarOffset = 15f;
    private const float NeSwRotation = MathF.PI / 4f;
    private const float NwSeRotation = -MathF.PI / 4f;
    private static readonly float InvSqrt2 = 1f / MathF.Sqrt(2f);

    // Inverse of along=(x+z)*InvSqrt2, perp=(x-z)*InvSqrt2; NW-SE negates X.
    private static Vector3 NeSwPoint(float perp) => new((-Along + perp) * InvSqrt2, 0f, (-Along - perp) * InvSqrt2);
    private static Vector3 NwSePoint(float perp) => new(-(-Along + perp) * InvSqrt2, 0f, (-Along - perp) * InvSqrt2);

    private static Vector3 LaneMiddle(Vector3 anchor, float rotation)
        => anchor + new Vector3(MathF.Sin(rotation), 0f, MathF.Cos(rotation)) * Along;

    // [A, C, B, D] so MarchPairs' Forward (0&2, 1&3) gives the real cross-pairing (A,B) then
    // (C,D); Reversed swaps which goes first. [Near, Far, -Near, -Far] pairs the two near points
    // into a solid band over the centreline and wipes the party on tick 1.
    private static readonly Vector3[] NeSwMarch =
    [
        NeSwPoint(NearOffset),   // A: perp=+5
        NeSwPoint(FarOffset),    // C: perp=+15
        NeSwPoint(-FarOffset),   // B: perp=-15
        NeSwPoint(-NearOffset),  // D: perp=-5
    ];
    private static readonly Vector3[] NwSeMarch =
    [
        NwSePoint(NearOffset),   // E (mirrors A)
        NwSePoint(FarOffset),    // H (mirrors C)
        NwSePoint(-FarOffset),   // F (mirrors B)
        NwSePoint(-NearOffset),  // G (mirrors D)
    ];

    private SimEnemy? Kefka => objects.Kefka;

    public void Schedule(bool solo)
    {
        At(FloodCastStart, () => Kefka?.Cast(ActionId.FloodCast, animationLock: FloodCastAnimationLock));

        var neSw = MarchPairs(NeSwMarch, state.NeSwReversed);
        var nwSe = MarchPairs(NwSeMarch, state.NwSeReversed);
        // The leading diagonal gets ticks 0&2, the other 1&3; rotation is fixed per diagonal.
        var (first, second, firstRot, secondRot) = state.NeSwFirst
            ? (neSw, nwSe, NeSwRotation, NwSeRotation)
            : (nwSe, neSw, NwSeRotation, NeSwRotation);
        Span<(Vector3 a, Vector3 b, float rotation)> ticks =
        [
            (first.pair1.Item1, first.pair1.Item2, firstRot),
            (second.pair1.Item1, second.pair1.Item2, secondRot),
            (first.pair2.Item1, first.pair2.Item2, firstRot),
            (second.pair2.Item1, second.pair2.Item2, secondRot),
        ];

        for (var tick = 0; tick < TickCount; tick++)
        {
            var tTelegraph = FirstTelegraphAt + tick * TelegraphStagger;
            var tResolve = tTelegraph + ResolveDelayAfterTelegraph;
            var (a, b, rotation) = ticks[tick];
            At(tTelegraph, () => TelegraphTick(a, b, rotation));
            if (!solo) At(tResolve - StackLeadBeforeWaves, ResolveChaoticFlood);
            At(tResolve, () => ResolveWaves(a, b, rotation));
        }
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(state.StartsAt + time, action, file, line);

    // pair1 = points[0]&points[2] (cross-paired outer/inner), pair2 = points[1]&points[3].
    // Reversed walks the march array backwards, which naturally starts pairing from the other end.
    private static ((Vector3, Vector3) pair1, (Vector3, Vector3) pair2) MarchPairs(Vector3[] points, bool reversed)
    {
        var p = reversed ? [points[3], points[2], points[1], points[0]] : points;
        return ((p[0], p[2]), (p[1], p[3]));
    }

    // The cast alone draws the telegraph (the native ActorCastPacket path spawns the sheet omen);
    // an explicit SpawnOmen on top drew a second one.
    private void TelegraphTick(Vector3 a, Vector3 b, float rotation)
    {
        Kefka?.CastFromHelper(ActionId.FloodTelegraph, a, at: new Placement(LaneMiddle(a, rotation), rotation), animationLock: HelperAnimationLock);
        Kefka?.CastFromHelper(ActionId.FloodTelegraph, b, at: new Placement(LaneMiddle(b, rotation), rotation), animationLock: HelperAnimationLock);
    }

    private void ResolveWaves(Vector3 a, Vector3 b, float rotation)
    {
        Kefka?.CastFromHelper(UmadActions.FloodWave, a, at: new Placement(LaneMiddle(a, rotation), rotation));
        Kefka?.CastFromHelper(UmadActions.FloodWave, b, at: new Placement(LaneMiddle(b, rotation), rotation));
    }

    // Cast from arena centre, where the real caster stands, onto a fresh non-tank each tick.
    private void ResolveChaoticFlood()
    {
        SimCharacter? target = null;
        var role = state.PickStackTarget();
        for (var attempt = 0; attempt < 8 && target is null; attempt++)
        {
            var candidate = world.Party.Get(role);
            if (candidate is { } c && c.IsAlive()) target = c;
            else role = state.PickStackTarget();
        }
        if (target is null) return;
        Kefka?.CastFromHelper(UmadActions.ChaoticFlood, target, at: new Placement(Vector3.Zero, MathF.PI));
    }
}

using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Scenarios.Rolls;
using AnoMech.Scenarios.Fru;

namespace AnoMech.Scenarios.M12s;

// The bots' way while the coil lies there: out only by its gap and while that is there, and round it outside, the
// shorter way. Whoever would run into a pair about to break its chain waits for it, unless they run past its exit
// and are clear of it by the time that chain can break.
internal sealed class M12sRoundTheRing(Rolls<M12sRolls> rolls, Func<float> now, Func<int, bool> holds)
{
    private const float Inner = 9.3f, Outer = 13.3f, AtTheGap = 8.3f, Outside = 14.3f, Clear = 13.8f, HalfTheGap = 2.6f, RunSpeed = 6f;
    private const float Step = 15f, NoNearer = 30f, BreaksBy = 6.5f;
    private const float BreaksNoSooner = 1.9f, ClearBy = 5f;

    public Func<Vector3, Vector3, Vector3> Way(bool runsPast) => (at, spot) => Way(at, spot, runsPast);

    // Whether alpha 1's or 2's short way to their outer blob leads past where the next alpha comes out.
    public bool LeadsPastTheNextExit(int number)
        => Between(Degrees(M12sCoil.Gap(rolls, M12sCoil.LeavesByTurn(number))), Degrees(M12sCoil.Blob(rolls, number + 2))) < -90f;

    private Vector3 Way(Vector3 at, Vector3 spot, bool runsPast)
    {
        var time = now();
        var turn = M12sCoil.TurnsBy(time);
        if (turn == 0 || time >= M12sCoil.Gone) return spot;
        var (away, wanted) = (Away(at), Away(spot));
        if (away < Inner && wanted < Inner) return spot;
        if (wanted < Inner) return at;
        return away < Outer ? Out(at, spot, turn, time) : Around(at, spot, time, runsPast);
    }

    private Vector3 Out(Vector3 at, Vector3 spot, int turn, float time)
    {
        var gap = Degrees(M12sCoil.Gap(rolls, turn));
        var beside = Vector3.Dot(at, Towards(gap + 90f));
        if (Away(at) < Inner)
        {
            var shutsAgain = turn < M12sCoil.LastTurn ? M12sCoil.TurnAt(turn + 1) + M12sCoil.Hits : float.MaxValue;
            if (time < M12sCoil.TurnAt(turn) + M12sCoil.Opens || time + (Outer - Away(at)) / RunSpeed > shutsAgain)
                return Towards(gap) * AtTheGap;
            if (MathF.Abs(beside) > HalfTheGap || Vector3.Dot(at, Towards(gap)) < 0f && MathF.Abs(beside) > 1f) return Towards(gap) * AtTheGap;
        }
        var goesStraight = Vector3.Dot(spot, Towards(gap)) > Outer && MathF.Abs(Vector3.Dot(spot, Towards(gap + 90f))) < HalfTheGap;
        return goesStraight ? spot : Towards(gap) * Outside;
    }

    private Vector3 Around(Vector3 at, Vector3 spot, float time, bool runsPast)
    {
        var (from, turnsBy) = (Degrees(at), Between(Degrees(at), Degrees(spot)));
        var way = MathF.Sign(turnsBy);
        foreach (var number in M12sCoil.Places.Where(n => time > M12sCoil.ChainedAt(n) && time < M12sCoil.ChainedAt(n) + BreaksBy && holds(n)))
        {
            var exit = Degrees(M12sCoil.Gap(rolls, M12sCoil.LeavesByTurn(number)));
            var ahead = Between(from, exit) * way;
            if (runsPast && float.DegreesToRadians(ahead) * Outside + ClearBy < SeatWalk.SprintSpeed * (M12sCoil.ChainedAt(number) + BreaksNoSooner - time)) continue;
            if (ahead > NoNearer - 4f && ahead < MathF.Abs(turnsBy) && ahead - Step - 7f < NoNearer) return Towards(exit - way * NoNearer) * Outside;
        }
        if (PassesOutside(at, spot)) return spot;
        var next = way > 0 ? MathF.Floor((from + 7f) / Step) + 1f : MathF.Ceiling((from - 7f) / Step) - 1f;
        return Towards(next * Step) * Outside;
    }

    private static bool PassesOutside(Vector3 from, Vector3 to)
    {
        var way = to - from;
        var nearest = Math.Clamp(-Vector3.Dot(from, way) / MathF.Max(way.LengthSquared(), 0.01f), 0f, 1f);
        return nearest is 0f or 1f || Away(from + way * nearest) >= Clear;
    }

    private static float Away(Vector3 at) => new Vector2(at.X, at.Z).Length();
    private static float Degrees(Core.Scenarios.Direction direction) => float.RadiansToDegrees(direction.RadiansFromNorth);
    private static float Degrees(Vector3 at) => float.RadiansToDegrees(MathF.Atan2(at.X, -at.Z));
    private static float Between(float from, float to) => MathF.IEEERemainder(to - from, 360f);

    private static Vector3 Towards(float degrees)
    {
        var (sin, cos) = MathF.SinCos(float.DegreesToRadians(degrees));
        return new Vector3(sin, 0f, -cos);
    }
}

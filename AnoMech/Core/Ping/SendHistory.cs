using System;
using System.Collections.Generic;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Core.Ping;

// The spots a player's client has told the server, by the clock of what their screen shows: at once on a stop, a turn on
// the spot and an action; while running only every so often, the first of them still the old spot.
// The real client also sends at other moments of a run, which ones is UNVERIFIED, so for someone
// running through this is the strict end.
internal sealed class SendHistory
{
    private const float SendEvery = 1f / 3f;
    private const float KeptSeconds = 2f;
    private const double StartsOverSeconds = 1;
    // Faster than any run, dash or knockback: a move the server made, which it knows at once.
    private const float TeleportYalms = 1.5f;
    private const float TeleportSpeed = 50f;

    private readonly List<(double Time, Placement At)> sends = [];
    private double clock;
    private Placement last;
    private double lastTick;
    private bool moving;

    public void Clear()
    {
        sends.Clear();
        moving = false;
    }

    // The clock at the last sample.
    public double Clock => clock;

    // Once a frame, before anything is judged in it. A clock that starts over is another run's.
    public void Sample(Placement live, double now)
    {
        if (now < clock - StartsOverSeconds) Clear();
        else now = Math.Max(now, clock);
        var deltaSeconds = (float)Math.Max(0, now - clock);
        clock = now;
        var step = Vector3.Distance(live.Position, last.Position);
        if (sends.Count == 0 || step > MathF.Max(TeleportYalms, TeleportSpeed * deltaSeconds))
        {
            Clear();
            Send(live);
        }
        else if (step > 1e-4f)
        {
            if (!moving)
            {
                moving = true;
                lastTick = clock;
                Send(last);
            }
            else if (clock - lastTick >= SendEvery)
            {
                lastTick = clock;
                Send(live);
            }
        }
        else if (moving)
        {
            moving = false;
            Send(live);
        }
        else if (MathF.Abs(MathF.IEEERemainder(live.Rotation - last.Rotation, MathF.Tau)) > 1e-3f)
            Send(live);
        last = live;
        while (sends.Count > 1 && sends[1].Time < clock - KeptSeconds) sends.RemoveAt(0);
    }

    // An action carries the spot it was pressed at.
    public void Send(Placement live) => sends.Add((clock, live));

    // The last one sent by then; the oldest known when there is none.
    public Placement At(double time)
    {
        for (var i = sends.Count - 1; i > 0; i--)
            if (sends[i].Time <= time + 1e-6) return sends[i].At;
        return sends[0].At;
    }

    // Whether At is a spot they walked to, and not the first after a move the server made.
    public bool WalkedTo(double time) => sends.Count > 1 && sends[1].Time <= time + 1e-6;

    // Whether the server heard of a move, a turn or an action between two moments.
    public bool SentBetween(double from, double to)
        => sends.Exists(s => s.Time >= from && s.Time <= to);

    public bool Any => sends.Count > 0;
}

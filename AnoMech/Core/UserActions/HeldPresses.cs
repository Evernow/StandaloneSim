using System;
using System.Collections.Generic;

namespace AnoMech.Core.UserActions;

// Sequence: the client's number of the press.
internal sealed record HeldPress(ushort Sequence, bool HardCast);

// What the player pressed that the server hasn't answered yet, with a simulated ping: answers come
// in the order of the presses.
internal sealed class HeldPresses
{
    private readonly Queue<(double Due, Action Answer)> held = new();
    private double clock;
    private double lastDue;

    public void Hold(float seconds, Action answer)
    {
        lastDue = Math.Max(lastDue, clock + seconds);
        held.Enqueue((lastDue, answer));
    }

    public void Tick(float deltaSeconds)
    {
        clock += deltaSeconds;
        while (held.TryPeek(out var next) && next.Due <= clock) held.Dequeue().Answer();
    }

    public void Clear()
    {
        held.Clear();
        lastDue = clock;
    }
}

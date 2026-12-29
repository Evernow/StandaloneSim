using System;

namespace AnoMech.Core.Ping;

// What a network ping, as ping tools show it, comes to in a fight. Both grow by more than the ping
// itself; why is UNVERIFIED.
// PressToEffect: from the client running an action to its effect. LookBack: how old a position the
// server has when a hit shows. Lines through what was measured at 76 and
// 203 ms; every other ping is UNVERIFIED.
internal readonly record struct PingTiming(int Ms, float PressToEffect, float LookBack)
{
    public const int MaxMs = 400;

    // Of the recordings the scenarios' times come from.
    public static readonly PingTiming Recorded = Of(76);

    public static PingTiming Of(int pingMs)
    {
        var ms = Math.Clamp(pingMs, 0, MaxMs);
        var ping = ms / 1000f;
        return new PingTiming(ms, 1.65f * ping + 0.058f, 1.45f * ping + 0.05f);
    }
}

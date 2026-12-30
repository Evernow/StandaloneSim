using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// The settings of a P5 Kefka run that starts at one of its mechanics.
internal static class KefkaPart
{
    // How far into a run that opens the phase its clock starts.
    public const float Opens = -UmadP5KefkaPractice.PartyIsFree;

    public static float StartOf(UmadP5Part part) => UmadP5KefkaPractice.Of(part).PhaseTime;

    public static Action<object> From(UmadP5Part start, AfterStart then = AfterStart.Stop, Action<UmadP5KefkaStateOverrides>? pin = null) => o =>
    {
        var overrides = (UmadP5KefkaStateOverrides)o;
        (overrides.Practice, overrides.Then) = (start, then);
        pin?.Invoke(overrides);
    };

    public static Action<object> Flood(Action<UmadP5FloodStateOverrides>? pin = null) => From(UmadP5Part.Flood, pin: o => pin?.Invoke(o.Flood));
    public static Action<object> Celestriad(Action<UmadP5CelestriadStateOverrides>? pin = null) => From(UmadP5Part.Celestriad, pin: o => pin?.Invoke(o.Celestriad));
    public static Action<object> Exaflares(Action<UmadP5ExaflaresStateOverrides>? pin = null) => From(UmadP5Part.Exaflares, pin: o => pin?.Invoke(o.Exaflares));

    public static UmadP5KefkaState? Rolled(ScenarioProbe p) => ((UmadP5KefkaScenario)p.Game.ActiveScenario!).LastState;
}

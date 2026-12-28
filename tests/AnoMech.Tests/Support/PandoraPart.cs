using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5Pandora;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;

namespace AnoMech.Tests;

// The settings of a P5 Pandora run that starts at one of its mechanics.
internal static class PandoraPart
{
    // How far into a run that opens the phase its clock starts, which is the first Fulgent Blade's too.
    public const float Opens = -FruP5PandoraPractice.PartyIsFree;

    public static Action<object> From(P5Practice start, AfterStart then = AfterStart.Stop, Action<FruP5PandoraStateOverrides>? pin = null) => o =>
    {
        var overrides = (FruP5PandoraStateOverrides)o;
        (overrides.Practice, overrides.Then) = (start, then);
        pin?.Invoke(overrides);
    };

    public static Action<object> FulgentBlade(Action<FruP5FulgentBladeStateOverrides>? pin = null)
        => From(P5Practice.FulgentBladeOne, pin: o => pin?.Invoke(o.FulgentBlade1));

    public static Action<object> ParadiseRegained(Action<FruP5ParadiseRegainedStateOverrides>? pin = null)
        => From(P5Practice.ParadiseRegainedOne, pin: o => pin?.Invoke(o.ParadiseRegained1));

    public static IParadiseStrat ParadiseStrat(int strat) => ((FruP5PandoraAi)new FruP5PandoraScenario().AiStrats[strat]).ParadiseRegained(0);

    // The first round's, counted from its own start.
    private static readonly FruP5ParadiseRegainedState FirstRound = FruP5ParadiseRegainedState.FromNetworkReplay(0, false, 0)!;
    public static float LinesAt(int pair) => FirstRound.LinesAt(pair);
    public static float EchoAt(int pair) => FirstRound.EchoAt(pair);
}

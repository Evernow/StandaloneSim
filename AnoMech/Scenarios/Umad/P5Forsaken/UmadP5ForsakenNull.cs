using System;
using System.Runtime.CompilerServices;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

// The enrage: whoever hasn't beaten Kefka by its end is gone.
internal sealed class UmadP5ForsakenNull(SimWorld world, UmadP5KefkaObjects objects, float startsAt)
{
    // On the phase's clock.
    public const float StartsAt = 191.2f;
    public const float CastAt = 3.01f;
    private const float KefkaLeavesAt = 33.44f;
    private const float EverybodyDiesAt = 35.5f;
    private const uint TheLightsGo = 0x00080004;
    private const uint TheSkyBreaks = 0x00100008;
    private const byte Sky = 0x21;

    private SimEnemy? Kefka => objects.Kefka;

    public void Schedule(Func<bool> beaten, Action onBeaten)
    {
        At(CastAt, () => Kefka?.Cast(ActionId.ForsakenNull, animationLock: 6.1f));
        At(3.81f, () =>
        {
            world.Map.AddEffect(TheSkyBreaks, Sky);
            for (byte light = 0x1D; light <= 0x20; light++) world.Map.AddEffect(TheLightsGo, light);
        });
        At(7.3f, () => objects.Talk(world, 0x2C));
        At(24.85f, () => objects.Talk(world, 0x2D));
        var won = false;
        At(UmadP5KefkaHealth.DiesAt - StartsAt, () =>
        {
            won = beaten();
            if (won) onBeaten();
        });
        At(KefkaLeavesAt, () =>
        {
            if (!won) Kefka?.SetTargetable(false);
        });
        At(EverybodyDiesAt, () =>
        {
            if (!won) world.Party.WipeAllPlayers(ActionId.ForsakenNull, "Kefka was still standing when Forsaken Null ended");
        });
    }

    private void At(float time, Action action, [CallerFilePath] string file = "", [CallerLineNumber] int line = 0)
        => world.Events.Add(startsAt + time, action, file, line);
}

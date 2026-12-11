using System;

namespace AnoMech.Scenarios.Top.P6AlphaOmega;

public enum LimitBreakKind { Tank, Healer, Melee, PhysRanged, Caster }

// The party's limit break gauge as Alpha Omega moves it: a tick every few seconds once a limit
// break has landed, the mechanics' fills, and a third bar that can be held a tick short of full.
public sealed class TopP6AlphaOmegaGauge
{
    public const float BarUnits = 10_000f;
    public const float FullUnits = 3 * BarUnits;
    private const float TickUnits = 220f;
    private const float TickSeconds = 3f;
    private const float FirstTickAfterSpend = 2.98f;

    public float Units { get; private set; } = FullUnits;
    public bool ThirdBarHeld { get; private set; } = true;
    private float nextTick = float.MaxValue;

    public bool Full => Units >= FullUnits;

    public void Spend(float units, float now)
    {
        Units = MathF.Max(0f, Units - units);
        nextTick = now + FirstTickAfterSpend;
    }

    public void Add(float units)
        => Units = MathF.Min(ThirdBarHeld ? FullUnits - TickUnits : FullUnits, Units + units);

    public void ReleaseThirdBar()
    {
        ThirdBarHeld = false;
        Add(TickUnits);
    }

    // At most one tick a call, as the run checks once a frame.
    public bool Tick(float now)
    {
        if (now < nextTick) return false;
        nextTick += TickSeconds;
        Add(TickUnits);
        return true;
    }

    // How long after a press a bot's limit break lands, and after it lands a Brilliant Dynamis
    // holder gets its bars back.
    public static float LandsAfter(LimitBreakKind kind) => kind switch
    {
        LimitBreakKind.Tank => 0f,
        LimitBreakKind.Healer => 1.47f,
        _ => 3.97f,
    };

    public static float RefundDelay(LimitBreakKind kind) => kind switch
    {
        LimitBreakKind.Tank => 3.83f,
        LimitBreakKind.Healer => 6.01f,
        _ => 5.03f,
    };
}

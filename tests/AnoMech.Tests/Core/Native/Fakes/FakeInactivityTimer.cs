using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Tests;

// The client's inactivity count for a player who never touches a key, as nobody does in a headless
// run. It runs in a duty, the sim's or a real one, and nowhere else.
internal sealed class FakeInactivityTimer(FakeZoneControl zone) : IInactivityTimer
{
    public const float Limit = 600f;
    private static readonly float[] WarnedBeforeLimit = [300f, 180f, 60f];

    private float idle;
    private int warnings;

    public bool InRealDuty { get; set; }

    // What it says in chat.
    public List<string> Log { get; } = [];
    public int ExpulsionsRequested { get; private set; }

    public void Reset() => idle = 0f;

    public void Tick(float deltaSeconds)
    {
        if (!zone.IsActive && !InRealDuty)
        {
            idle = 0f;
            return;
        }
        idle += deltaSeconds;
        if (idle > Limit)
        {
            ExpulsionsRequested++;
            idle = -1f;
        }
        else if (warnings < WarnedBeforeLimit.Length && idle > Limit - WarnedBeforeLimit[warnings])
        {
            var minutes = (Limit - WarnedBeforeLimit[warnings++]) / 60f;
            Log.Add($"{minutes:F0} minutes have elapsed since your last activity. If you are inactive for {Limit / 60f:F0} minutes, you will be expelled from the duty.");
        }
    }
}

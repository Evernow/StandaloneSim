using System.Linq;

namespace AnoMech.Scenarios.Umad.P5Orchestra;

// The first Holies land on three people, the second ones on the other three.
public enum OrchestraHoly { First, Second }

public sealed class UmadP5OrchestraStateOverrides
{
    private const int FirstHolies = 3, NonTanks = 6;

    public PerRoleSetting<OrchestraHoly> Holy { get; set => field = value ?? new(); } = new();

    public static string Label(OrchestraHoly holy) => holy == OrchestraHoly.First ? "first Holy" : "second Holy";

    public void Validate(SettingsConflicts conflicts)
    {
        if (!PerRole.SeatsActive) return;
        var seats = PerRole.All.Where(r => r.TakesHoly()).ToList();
        conflicts.AtMost(FirstHolies, seats.Where(r => Holy[r] == OrchestraHoly.First).ToList(), "the first Holy");
        conflicts.AtMost(NonTanks - FirstHolies, seats.Where(r => Holy[r] == OrchestraHoly.Second).ToList(), "the second Holy");
    }
}

using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Top.P3Monitors;

public enum MonitorCleave { Left, Right }

// User-controlled overrides for TopP3MonitorsState's randomized fields. Bound by the scenario's
// settings UI; null values leave the field randomized at scenario start.
public sealed class TopP3MonitorsStateOverrides
{
    // --- Fight-wide: one roll the whole sim shares -------------------------------------
    public MonitorCleave? BossSide { get; set; }

    // --- Per player: everyone has their own ---------------------------------------------
    public PerRoleSetting<bool> Monitor { get; set; } = new();

    // Headless runs pin the rest of the roll. Internal, so settings sync and the summary skip them.
    internal IReadOnlyList<PartyRole>? Monitors { get; set; }
    // By index into Monitors.
    internal IReadOnlyList<MonitorCleave>? MonitorSides { get; set; }

    public SettingsConflicts Validate()
    {
        var conflicts = new SettingsConflicts();
        if (!PerRole.SeatsActive) return conflicts;

        conflicts.AtMost(3, PerRole.All.Where(r => Monitor[r] == true).ToList(), "a monitor");
        conflicts.AtLeast(3, PerRole.All.Where(r => Monitor[r] == false).ToList(), 8, "a monitor");
        return conflicts;
    }
}

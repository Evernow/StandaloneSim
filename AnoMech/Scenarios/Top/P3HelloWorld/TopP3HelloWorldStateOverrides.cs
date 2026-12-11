using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;

namespace AnoMech.Scenarios.Top.P3HelloWorld;

public enum DefamationRot { Red, Blue }

// User-controlled overrides for TopP3HelloWorldState's rolls; null leaves a roll random.
public sealed class TopP3HelloWorldStateOverrides
{
    // The rot colour the defamations carry for the whole mechanic.
    public DefamationRot? DefamationColor { get; set; }

    // The role for the first patch; two seats start in each.
    public PerRoleSetting<HelloWorldRole> Role { get; set; } = new();

    // Headless runs pin the towers. Internal, so settings sync and the summary skip it.
    internal IReadOnlyList<HelloWorldTowers>? Towers { get; set; }

    public SettingsConflicts Validate()
    {
        var conflicts = new SettingsConflicts();
        if (!PerRole.SeatsActive) return conflicts;

        foreach (var role in Enum.GetValues<HelloWorldRole>())
            conflicts.AtMost(2, PerRole.All.Where(r => Role[r] == role).ToList(), $"a first-patch {role}");
        return conflicts;
    }
}

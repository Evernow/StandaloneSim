using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Umad.P5Forsaken;

internal static class UmadP5ForsakenSettings
{
    private static readonly string[] Targets = ["Random", .. Enum.GetValues<PartyRole>().Select(SettingsGrid.RoleLabel)];

    public static void Draw(UmadP5ForsakenStateOverrides overrides)
    {
        SettingsGrid.Row("Stacks on:");
        var target = overrides.StackTarget is { } role ? (int)role + 1 : 0;
        SettingsGrid.ItemWidth(180);
        if (ImGui.Combo("##stacktarget", ref target, Targets, Targets.Length))
            overrides.StackTarget = target == 0 ? null : (PartyRole)(target - 1);
    }

    public static void Reset(UmadP5ForsakenStateOverrides overrides) => overrides.StackTarget = null;

    public static IEnumerable<string> Forced(UmadP5ForsakenStateOverrides overrides)
    {
        if (overrides.StackTarget is { } role) yield return $"stacks on {SettingsGrid.RoleLabel(role)}";
    }
}

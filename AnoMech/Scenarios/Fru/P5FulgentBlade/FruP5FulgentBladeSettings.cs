using System.Collections.Generic;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P5FulgentBlade;

internal static class FruP5FulgentBladeSettings
{
    private static readonly string[] Pockets = ["S", "N", "E", "W"];

    public static void Draw(FruP5FulgentBladeStateOverrides overrides)
    {
        SettingsGrid.Row("Starting pocket:");
        if (ImGui.RadioButton("Auto##fbpocket", overrides.PositionIndex == null)) overrides.PositionIndex = null;
        for (var i = 0; i < Pockets.Length; i++)
        {
            ImGui.SameLine();
            if (ImGui.RadioButton($"{Pockets[i]}##fbpocket", overrides.PositionIndex == i)) overrides.PositionIndex = i;
        }

        SettingsGrid.Row("Mirrored:");
        if (ImGui.RadioButton("Auto##fbmirror", overrides.Mirrored == null)) overrides.Mirrored = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("No##fbmirror", overrides.Mirrored == false)) overrides.Mirrored = false;
        ImGui.SameLine();
        if (ImGui.RadioButton("Yes##fbmirror", overrides.Mirrored == true)) overrides.Mirrored = true;
    }

    public static void Reset(FruP5FulgentBladeStateOverrides overrides)
    {
        overrides.PositionIndex = null;
        overrides.RotationIndex = null;
        overrides.Mirrored = null;
    }

    public static IEnumerable<string> Forced(FruP5FulgentBladeStateOverrides overrides)
    {
        if (overrides.PositionIndex is >= 0 and < 4 and var pocket) yield return $"starting pocket {Pockets[pocket]}";
        if (overrides.Mirrored is { } mirrored) yield return mirrored ? "mirrored" : "not mirrored";
    }
}

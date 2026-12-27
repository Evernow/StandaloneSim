using System.Collections.Generic;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

internal static class FruP5ParadiseRegainedSettings
{
    public static void Draw(FruP5ParadiseRegainedStateOverrides overrides)
    {
        overrides.DarkFirst = PairRow("First wing:", "Dark", "Light", overrides.DarkFirst);
        overrides.EastSecond = PairRow("Second tower:", "East", "West", overrides.EastSecond);
    }

    private static bool? PairRow(string label, string yes, string no, bool? value)
    {
        SettingsGrid.Row(label);
        if (ImGui.RadioButton($"Auto##{label}", value == null)) value = null;
        ImGui.SameLine();
        if (ImGui.RadioButton($"{yes}##{label}", value == true)) value = true;
        ImGui.SameLine();
        if (ImGui.RadioButton($"{no}##{label}", value == false)) value = false;
        return value;
    }

    public static void Reset(FruP5ParadiseRegainedStateOverrides overrides)
    {
        overrides.Rotation = null;
        overrides.EastSecond = null;
        overrides.DarkFirst = null;
    }

    public static IEnumerable<string> Forced(FruP5ParadiseRegainedStateOverrides overrides)
    {
        if (overrides.DarkFirst is { } dark) yield return $"{(dark ? "dark" : "light")} wing first";
        if (overrides.EastSecond is { } east) yield return $"{(east ? "east" : "west")} tower second";
    }
}

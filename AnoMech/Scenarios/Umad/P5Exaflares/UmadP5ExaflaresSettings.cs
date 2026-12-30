using System;
using System.Collections.Generic;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Umad.P5Exaflares;

internal static class UmadP5ExaflaresSettings
{
    // Index-aligned with the ExaFlareOrder enum (Random = 0, then the six fixed orders).
    private static readonly string[] OrderLabels =
    [
        "Random",
        "1/4 - 2/5 - 3/6",
        "1/4 - 3/6 - 2/5",
        "2/5 - 1/4 - 3/6",
        "2/5 - 3/6 - 1/4",
        "3/6 - 1/4 - 2/5",
        "3/6 - 2/5 - 1/4",
    ];

    public static void Draw(UmadP5ExaflaresStateOverrides overrides)
    {
        DrawOrderRow("Left order:", "##leftorder", overrides.LeftOrder, v => overrides.LeftOrder = v);
        DrawOrderRow("Right order:", "##rightorder", overrides.RightOrder, v => overrides.RightOrder = v);
    }

    public static void Reset(UmadP5ExaflaresStateOverrides overrides) => overrides.LeftOrder = overrides.RightOrder = ExaFlareOrder.Random;

    public static IEnumerable<string> Forced(UmadP5ExaflaresStateOverrides overrides)
    {
        if (overrides.LeftOrder != ExaFlareOrder.Random) yield return $"left {OrderLabels[(int)overrides.LeftOrder]}";
        if (overrides.RightOrder != ExaFlareOrder.Random) yield return $"right {OrderLabels[(int)overrides.RightOrder]}";
    }

    private static void DrawOrderRow(string label, string id, ExaFlareOrder current, Action<ExaFlareOrder> set)
    {
        SettingsGrid.Row(label);
        var idx = (int)current;
        SettingsGrid.ItemWidth(180);
        if (ImGui.Combo(id, ref idx, OrderLabels, OrderLabels.Length))
            set((ExaFlareOrder)idx);
    }
}

using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Umad.P5Orchestra;

internal static class UmadP5OrchestraSettings
{
    private static readonly string[] HolyLabels = ["Random", "First Holy", "Second Holy"];

    public static void Draw(UmadP5OrchestraStateOverrides overrides, PartyRole seat)
    {
        SettingsGrid.Row($"{(PerRole.SeatsActive ? "" : "Your ")}Holy (not tanks):");
        var holy = overrides.Holy.Effective(seat) is { } h ? (int)h + 1 : 0;
        SettingsGrid.ItemWidth(180);
        if (ImGui.Combo("##orchestraholy", ref holy, HolyLabels, HolyLabels.Length))
            overrides.Holy.Set(seat, holy == 0 ? null : (OrchestraHoly)(holy - 1));
    }

    public static void Reset(UmadP5OrchestraStateOverrides overrides) => overrides.Holy.Clear();

    public static IEnumerable<string> Forced(UmadP5OrchestraStateOverrides overrides)
    {
        if (overrides.Holy.Describe() is { } seats) yield return $"Holy {seats}";
    }
}

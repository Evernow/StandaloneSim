using System.Linq;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Windows.ScenarioSettings;

// What a self-marking strat's bots press and read, so the player knows which mark means what.
internal static class SelfMarkPanel
{
    public static void Draw(SelfMarkMacro macro)
    {
        if (!SettingsGrid.Begin("##selfmarks")) return;
        SettingsGrid.Section("Self-marks", "Each player marks themselves once their debuff shows; a sign's number is the order its holders pressed.");
        foreach (var family in macro.Families)
        {
            SettingsGrid.Row($"{family.Holders}:");
            ImGui.TextUnformatted(string.Join(", ", family.Signs.Select(Label)));
        }
        SettingsGrid.Row("Your mark:");
        ImGui.TextUnformatted("Placed for you on your turn. Don't press your own.");
        SettingsGrid.End();
    }

    private static string Label(Sign sign) => Regex.Replace(sign.ToString(), "(\\d+)$", " $1");
}

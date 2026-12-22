using System.Text.RegularExpressions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Windows.ScenarioSettings;

// How a self-marking strat's signs go round and what each one's holder does, so the player presses
// their own and bots and player read them alike.
internal static class SelfMarkPanel
{
    public static void Draw(SelfMarkMacro macro)
    {
        if (!SettingsGrid.Begin("##selfmarks")) return;
        SettingsGrid.Section("Self-marks", "Each player marks themselves once their debuff shows; a sign's number is the order its holders pressed.");
        SettingsGrid.Row("Your mark:");
        ImGui.TextUnformatted("Press your own macro once your debuff shows. Bots press theirs");
        ImGui.TextUnformatted("in no set order and go by the signs on the party list.");
        SettingsGrid.Row("If you're late:");
        ImGui.TextUnformatted("With no sign just before the first job, you get your next free");
        ImGui.TextUnformatted("number. A sign you already have stays, even a wrong one.");
        foreach (var family in macro.Families)
        {
            SettingsGrid.Row($"{family.Holders}:");
            ImGui.TextUnformatted(family.Command);
            foreach (var mark in family.Marks)
            {
                SettingsGrid.Row($"   {Label(mark.Sign)}:");
                foreach (var step in mark.Takes) ImGui.TextUnformatted(step);
            }
        }
        SettingsGrid.End();
    }

    private static string Label(Sign sign) => Regex.Replace(sign.ToString(), "(\\d+)$", " $1");
}

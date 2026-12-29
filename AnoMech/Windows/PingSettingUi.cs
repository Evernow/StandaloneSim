using AnoMech.Core.Ping;
using AnoMech.PingSimulation;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows;

internal static class PingSettingUi
{
    private const string About =
        "In the real game the server only hears about you a moment later: attacks hit where you were, " +
        "and your buttons take effect after a short delay. This adds that delay to the simulator.\n\n" +
        "Off: everything reacts at once, as before.";

    public static void Draw(PingSetting ping, bool running)
    {
        var enabled = ping.Enabled;
        if (ImGui.Checkbox("Simulate ping (experimental)", ref enabled)) ping.Enable(enabled);
        if (ImGui.IsItemHovered()) Tooltip(About);
        if (!enabled) return;

        ImGui.Indent();
        if (ping.Measuring is { } measuring)
            ImGui.ProgressBar(measuring.Progress, new(-1f, 0f), "Measuring your ping...");
        else
            ImGui.TextUnformatted("Which servers do you play on?");

        foreach (var region in ServerRegion.All) DrawRegion(ping, region);
        DrawCustom(ping);

        ImGui.BeginDisabled(ping.Measuring != null);
        if (ImGui.Button("Measure again")) ping.Measure();
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            Tooltip("Pings one Square Enix login server per region for 5 seconds and shows the average.");

        if (ping.Timing is { } timing) DrawResult(timing, running);
        else if (ping.Measuring == null) ImGui.TextColored(MultiplayerUi.BadColor, ping.Choice == "" ? "No server answered. Enter your ping yourself." : "No answer from there. Pick another, or enter your ping.");
        ImGui.Unindent();
    }

    private static void DrawRegion(PingSetting ping, ServerRegion region)
    {
        var ms = ping.Of(region);
        var pickable = ms != null && ping.Measuring == null;
        ImGui.BeginDisabled(!pickable);
        if (ImGui.RadioButton(region.Name, ping.Choice == region.Key)) ping.Choose(region.Key);
        ImGui.EndDisabled();
        var text = ms is { } known ? ping.Silent(region) ? $"no answer (was {known} ms)" : $"{known} ms" : ping.Measuring != null ? "..." : ping.Measured ? "no answer" : "";
        AlignRight(text);
        if (pickable) ImGui.TextUnformatted(text);
        else ImGui.TextDisabled(text);
    }

    private static void DrawCustom(PingSetting ping)
    {
        if (ImGui.RadioButton("My own number", ping.Choice == PingSetting.Custom)) ping.Choose(PingSetting.Custom);
        if (ping.Choice != PingSetting.Custom) return;
        var ms = ping.CustomMs;
        ImGui.SameLine();
        ImGui.SetNextItemWidth(-1f);
        if (ImGui.SliderInt("##ownPing", ref ms, 0, PingTiming.MaxMs, "%d ms", ImGuiSliderFlags.AlwaysClamp)) ping.SetCustom(ms);
        if (ImGui.IsItemHovered()) Tooltip("Your ping as a ping tool shows it. Ctrl+click to type it.");
    }

    private static void DrawResult(PingTiming timing, bool running)
    {
        ImGui.Spacing();
        ImGui.PushTextWrapPos();
        ImGui.TextDisabled($"Attacks hit where you were {timing.LookBack:F2} s ago.\nYour buttons take effect after {timing.PressToEffect:F2} s.");
        if (running) ImGui.TextColored(MultiplayerUi.WarnColor, "A change counts from the next pull.");
        ImGui.PopTextWrapPos();
    }

    private static void AlignRight(string text)
    {
        ImGui.SameLine();
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + ImGui.GetContentRegionAvail().X - ImGui.CalcTextSize(text).X);
    }

    private static void Tooltip(string text)
    {
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(320f * ImGuiHelpers.GlobalScale);
        ImGui.TextUnformatted(text);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
    }
}

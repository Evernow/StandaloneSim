using System.Linq;
using System.Numerics;
using AnoMech.Core.Scenarios;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows;

// Where a phase's run starts and what follows that part: rows under the phase in the scenario list, and
// the picked start above Start. `locked` is why this player can't change it, null when they can.
internal static class StartPointsUi
{
    private const float BadgeText = 0.82f;
    private const float ClockText = 0.85f;
    private const float RowIndent = 14f;
    private const float ArrowRoom = 16f;
    private const float CoversWidth = 440f;
    private static readonly Vector2 RowPadding = new(10f, 2f);
    private static readonly Vector4 Lit = new(0.27f, 0.45f, 0.68f, 1f);

    // The start a guest was last shown, so the list follows the host's pick.
    private static (IStartPoints Starts, int Picked)? scrolledTo;

    private static float Ui => ImGuiHelpers.GlobalScale;

    private static string Badge(IStartPoints starts) => $"{starts.All.Count - 1} starts";

    internal static float BadgeWidth(IStartPoints starts)
        => ImGui.CalcTextSize(Badge(starts)).X * BadgeText + (ArrowRoom + 30f) * Ui;

    internal static float WidestRow(IStartPoints starts)
        => starts.All.Max(start => ImGui.CalcTextSize(start.Label).X + ImGui.CalcTextSize(StartPointWords.Clock(start.Start)).X * ClockText)
           + (RowIndent + RowPadding.X * 2f + 12f) * Ui;

    // Over the phase's row, the last item drawn.
    internal static void DrawBadge(IStartPoints starts, bool unfolded)
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var middle = (min.Y + max.Y) / 2f;
        var list = ImGui.GetWindowDrawList();
        var dim = ImGui.GetColorU32(ImGuiCol.Text, 0.6f);
        var arrow = new Vector2(max.X - 13f * Ui, middle);
        var r = 5f * Ui;
        if (unfolded)
            list.AddTriangleFilled(arrow + new Vector2(-r, -r * 0.6f), arrow + new Vector2(r, -r * 0.6f), arrow + new Vector2(0f, r * 0.8f), dim);
        else
            list.AddTriangleFilled(arrow + new Vector2(-r * 0.6f, -r), arrow + new Vector2(r * 0.8f, 0f), arrow + new Vector2(-r * 0.6f, r), dim);

        var text = Badge(starts);
        var size = ImGui.CalcTextSize(text) * BadgeText;
        var right = max.X - (8f + ArrowRoom) * Ui;
        var corner = new Vector2(right - size.X - 10f * Ui, middle - size.Y / 2f - 1.5f * Ui);
        list.AddRectFilled(corner, new Vector2(right, corner.Y + size.Y + 3f * Ui), ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.38f)), 7f * Ui);
        list.AddText(ImGui.GetFont(), ImGui.GetFontSize() * BadgeText, corner + new Vector2(5f, 1.5f) * Ui, ImGui.GetColorU32(ImGuiCol.Text, 0.9f), text);
    }

    internal static void DrawRows(IStartPoints starts, float right, string? locked)
    {
        ImGui.Indent(RowIndent * Ui);
        ImGui.PushStyleVar(ImGuiStyleVar.FramePadding, RowPadding * Ui);
        ImGui.PushStyleVar(ImGuiStyleVar.ItemSpacing, new Vector2(ImGui.GetStyle().ItemSpacing.X, 2f * Ui));
        var top = ImGui.GetCursorScreenPos();
        for (var i = 0; i < starts.All.Count; i++)
        {
            var picked = starts.Picked == i;
            if (Choice($"{starts.All[i].Label}###start{i}", picked, locked != null, new Vector2(right - ImGui.GetCursorScreenPos().X, 0f)))
                Pick(starts, i);
            if (locked != null && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(locked);
            if (i > 0) DrawClock(starts.All[i].Start, picked);
            if (picked && scrolledTo != (starts, i))
            {
                if (!ImGui.IsItemVisible()) ImGui.SetScrollHereY();
                scrolledTo = (starts, i);
            }
        }
        var bottom = ImGui.GetItemRectMax().Y;
        ImGui.PopStyleVar(2);
        var x = top.X - 7f * Ui;
        ImGui.GetWindowDrawList().AddLine(new Vector2(x, top.Y), new Vector2(x, bottom), ImGui.GetColorU32(MainWindow.SelectionColor), 2f * Ui);
        ImGui.Unindent(RowIndent * Ui);
        ImGui.Dummy(new Vector2(0f, 1f * Ui));
    }

    private static void DrawClock(float start, bool picked)
    {
        var text = StartPointWords.Clock(start);
        var size = ImGui.CalcTextSize(text) * ClockText;
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        ImGui.GetWindowDrawList().AddText(ImGui.GetFont(), ImGui.GetFontSize() * ClockText,
            new Vector2(max.X - size.X - 8f * Ui, (min.Y + max.Y - size.Y) / 2f), ImGui.GetColorU32(ImGuiCol.Text, picked ? 0.85f : 0.6f), text);
    }

    internal static void DrawPicked(IStartPoints starts, string? locked, bool inSession, bool running)
    {
        ImGui.TextUnformatted(starts.Start.Label);
        if (starts.Picked > 0)
        {
            ImGui.SameLine();
            ImGui.TextDisabled(starts.Start.Start > 0f ? $"{StartPointWords.Clock(starts.Start.Start)} into the phase" : "from the start of the phase");
        }
        ImGui.PushTextWrapPos(ImGui.GetCursorPosX() + CoversWidth * Ui);
        ImGui.PushStyleColor(ImGuiCol.Text, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        ImGui.TextUnformatted(starts.Start.Covers);
        ImGui.PopStyleColor();
        ImGui.PopTextWrapPos();
        ImGui.Dummy(new Vector2(0f, 1f * Ui));
        DrawThen(starts, "After this mechanic:", locked, inSession, running);
        ImGui.Spacing();
    }

    // The small window's.
    internal static void DrawDropdown(IStartPoints starts, float width, string? locked, bool inSession, bool running)
    {
        var labels = starts.All.Select((start, i) => i == 0 ? start.Label : $"{start.Label}  ({StartPointWords.Clock(start.Start)})").ToArray();
        var picked = starts.Picked;
        ImGui.SetNextItemWidth(width);
        ImGui.BeginDisabled(locked != null);
        if (ImGui.Combo("###start-point", ref picked, labels, labels.Length)) Pick(starts, picked);
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled) && (locked ?? (running ? FromTheNextStart : null)) is { } tooltip)
            ImGui.SetTooltip(tooltip);
        DrawThen(starts, "After it:", locked, inSession, running);
    }

    private const string FromTheNextStart = "Counts from the next start.";

    // Nothing follows the last start, so it can't keep going.
    private static void Pick(IStartPoints starts, int picked)
    {
        starts.Picked = picked;
        scrolledTo = (starts, picked);
        if (picked == starts.All.Count - 1 && starts.Then == AfterStart.KeepGoing) starts.Then = AfterStart.Stop;
    }

    private static void DrawThen(IStartPoints starts, string label, string? locked, bool inSession, bool running)
    {
        if (starts.Picked == 0) return;
        // A session never reruns on its own, so there Repeat is a Stop.
        var then = inSession && starts.Then == AfterStart.Repeat ? AfterStart.Stop : starts.Then;
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(label);
        Option(AfterStart.Stop, "Stop", "The run ends once this mechanic is over.", locked);
        Option(AfterStart.Repeat, "Repeat", Plugin.Practice.AutoDisableAutoRestart
                ? "Plays this mechanic again after every clean run. After a failed one it waits for you to start again."
                : "Plays this mechanic again after every run, failed or not (Settings: Disable auto-restart on failure is off).",
            locked ?? (inSession ? MainWindow.MpDisabledReason : null));
        Option(AfterStart.KeepGoing, "Keep going", running
                ? $"Plays on from this mechanic to the end of the phase. {FromTheNextStart}"
                : "Plays on from this mechanic to the end of the phase.",
            locked ?? (starts.Picked == starts.All.Count - 1 ? "This is the last part of the phase." : null));

        void Option(AfterStart option, string text, string tooltip, string? off)
        {
            ImGui.SameLine();
            if (Choice($"{text}###then{option}", then == option, off != null)) starts.Then = option;
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(off ?? tooltip);
        }
    }

    // The picked one keeps its colour when it's locked, so a guest sees what the host picked.
    private static bool Choice(string label, bool picked, bool locked, Vector2 size = default)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, picked ? Lit : new Vector4(0.24f, 0.24f, 0.26f, 0.75f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, picked ? Lit : MainWindow.HoverColor);
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, picked ? Lit : MainWindow.SelectionActiveColor);
        ImGui.BeginDisabled(locked && !picked);
        var clicked = ImGui.Button(label, size);
        ImGui.EndDisabled();
        ImGui.PopStyleColor(3);
        return clicked && !locked;
    }
}

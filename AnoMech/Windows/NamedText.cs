using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Review;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows;

// A review's text, with every word only its mechanic uses underlined and explained while the mouse is on it.
internal static class NamedText
{
    private const float MeaningWidth = 340f;

    private static readonly Vector4 NameColor = new(1f, 0.65f, 0.25f, 1f);
    public static uint Underline => ImGui.GetColorU32(NameColor);

    private sealed record Run(string Text, ReviewName? Name, Vector2 At, float Width);

    public static void Draw(ReviewView view, string text, float width)
    {
        var at = ImGui.GetCursorScreenPos();
        var runs = LaidOut(view, text, width, out var size);
        ImGui.Dummy(size);
        Draw(ImGui.GetWindowDrawList(), runs, at, ImGui.GetColorU32(ImGuiCol.Text));
    }

    public static void DrawAt(ReviewView view, string text, Vector2 at, float width, uint color)
        => Draw(ImGui.GetWindowDrawList(), LaidOut(view, text, width, out _), at, color);

    public static Vector2 Size(ReviewView view, string text, float width)
    {
        LaidOut(view, text, width, out var size);
        return size;
    }

    public static void Explain(ReviewName name)
    {
        ImGui.PushStyleColor(ImGuiCol.PopupBg, ImGui.GetColorU32(ImGuiCol.PopupBg) | 0xFF000000);
        ImGui.PushStyleColor(ImGuiCol.Border, NameColor);
        // The line the name is in can be grey or red.
        ImGui.PushStyleColor(ImGuiCol.Text, Vector4.One);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupBorderSize, ImGuiHelpers.GlobalScale);
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(MeaningWidth * ImGuiHelpers.GlobalScale);
        ImGui.TextColored(NameColor, name.Name);
        ImGui.TextUnformatted(name.Meaning);
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        ImGui.PopStyleVar();
        ImGui.PopStyleColor(3);
    }

    private static void Draw(ImDrawListPtr draw, IReadOnlyList<Run> runs, Vector2 at, uint color)
    {
        var height = ImGui.GetTextLineHeight();
        foreach (var run in runs)
        {
            var from = at + run.At;
            draw.AddText(from, run.Name is null ? color : Underline, run.Text);
            if (run.Name is not { } name) continue;
            var end = from + new Vector2(run.Width, height);
            draw.AddLine(end with { X = from.X }, end, Underline, ImGuiHelpers.GlobalScale);
            if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(from, end)) Explain(name);
        }
    }

    // By hand, as ImGui can't change colour inside a paragraph and breaks lines after any full stop.
    private static List<Run> LaidOut(ReviewView view, string text, float width, out Vector2 size)
    {
        var words = new List<List<(string Text, ReviewName? Name)>> { new() };
        foreach (var (said, name) in view.Parts(text))
        {
            var pieces = said.Split(' ');
            for (var i = 0; i < pieces.Length; i++)
            {
                if (i > 0) words.Add([]);
                if (pieces[i].Length > 0) words[^1].Add((pieces[i], name));
            }
        }
        var runs = new List<Run>();
        var space = ImGui.CalcTextSize(" ").X;
        var height = ImGui.GetTextLineHeight();
        var (x, y, widest) = (0f, 0f, 0f);
        foreach (var word in words)
        {
            var wide = word.Sum(p => ImGui.CalcTextSize(p.Text).X);
            var spaced = x > 0f;
            if (spaced && x + space + wide > width) (x, y, spaced) = (0f, y + height, false);
            foreach (var (piece, name) in word)
            {
                var between = spaced ? space : 0f;
                var w = ImGui.CalcTextSize(piece).X;
                if (runs.Count > 0 && runs[^1] is var last && last.Name == name && last.At.Y == y && x > 0f)
                {
                    // Measured whole: ImGui rounds every size up, and word by word that leaves a gap before the next name.
                    var said = $"{last.Text}{(spaced ? " " : "")}{piece}";
                    runs[^1] = last with { Text = said, Width = ImGui.CalcTextSize(said).X };
                }
                else runs.Add(new Run(piece, name, new Vector2(x + between, y), w));
                (x, spaced) = (runs[^1].At.X + runs[^1].Width, false);
            }
            widest = float.Max(widest, x);
        }
        size = new Vector2(widest, y + height);
        return runs;
    }
}

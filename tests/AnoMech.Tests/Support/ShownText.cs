using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Tests;

// A line of text as it stands on an ImGui screen, read back from the letters drawn.
internal sealed record ShownText(string Text, Vector2 Min, Vector2 Max, uint Color)
{
    private const float Exact = 0.6f;

    // 1 for normal text, less for one that's dimmed or greyed out.
    public float Strength => (Color >> 24) / 255f;

    public static IReadOnlyList<ShownText> In(ImDrawListPtr list)
    {
        var font = ImGui.GetIO().Fonts.Fonts[0];
        var letters = new Dictionary<Vector2, ImFontGlyph>();
        var blank = 0f;
        for (var i = 0; i < font.Glyphs.Size; i++)
            if (font.Glyphs[i] is var glyph && glyph.Codepoint == ' ') blank = glyph.AdvanceX;
            else if (glyph.X1 > glyph.X0) letters.TryAdd(new Vector2(glyph.U0, glyph.V0), glyph);

        var lines = new List<ShownText>();
        ShownText? line = null;
        var next = Vector2.Zero;
        for (var i = 0; i < list.VtxBuffer.Size; i++)
        {
            var corner = list.VtxBuffer[i];
            if (i + 3 >= list.VtxBuffer.Size || !letters.TryGetValue(corner.Uv, out var glyph) || list.VtxBuffer[i + 2] is var end && end.Uv != new Vector2(glyph.U1, glyph.V1))
            {
                End();
                continue;
            }
            var scale = (end.Pos.X - corner.Pos.X) / (glyph.X1 - glyph.X0);
            var at = corner.Pos - new Vector2(glyph.X0, glyph.Y0) * scale;
            var space = blank * scale;
            var gap = (at.X - next.X) / space;
            if (line is not null && (MathF.Abs(at.Y - next.Y) > Exact || gap < -Exact / space || gap > 2.1f || MathF.Abs(gap - MathF.Round(gap)) > Exact / space)) End();
            var letter = ((char)glyph.Codepoint).ToString();
            line = line is null ? new ShownText(letter, corner.Pos, end.Pos, corner.Col)
                : line with { Text = line.Text + new string(' ', (int)MathF.Round(gap)) + letter, Min = Vector2.Min(line.Min, corner.Pos), Max = Vector2.Max(line.Max, end.Pos) };
            next = at with { X = at.X + glyph.AdvanceX * scale };
            i += 3;
        }
        End();
        return lines;

        void End()
        {
            if (line is not null) lines.Add(line);
            line = null;
        }
    }

    // The colour of the smallest shape drawn around it.
    public static uint Behind(ImDrawListPtr list, ShownText text)
    {
        var (smallest, color) = (float.MaxValue, 0u);
        for (var from = 0; from < list.VtxBuffer.Size;)
        {
            var (min, max, to) = (list.VtxBuffer[from].Pos, list.VtxBuffer[from].Pos, from);
            for (; to < list.VtxBuffer.Size && list.VtxBuffer[to].Uv == list.VtxBuffer[from].Uv && (list.VtxBuffer[to].Col & 0xFFFFFF) == (list.VtxBuffer[from].Col & 0xFFFFFF); to++)
                (min, max) = (Vector2.Min(min, list.VtxBuffer[to].Pos), Vector2.Max(max, list.VtxBuffer[to].Pos));
            var size = (max.X - min.X) * (max.Y - min.Y);
            if (min.X <= text.Min.X && min.Y <= text.Min.Y && max.X >= text.Max.X && max.Y >= text.Max.Y && size < smallest)
                (smallest, color) = (size, list.VtxBuffer[from].Col);
            from = to;
        }
        return color;
    }
}

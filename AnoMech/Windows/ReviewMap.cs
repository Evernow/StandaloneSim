using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows;

// The replay window's arena at one moment of a pull, and a tip's small pictures of it.
internal sealed class ReviewMap(ReviewView view, float time, bool ownNorthUp)
{
    private const float ViewPerRadius = 1.12f;
    private const float DotRadius = 0.95f;
    private const uint Background = 0xFF1B1817, Arena = 0xFF2D2623, Outline = 0xFF645C5A, Faint = 0x12FFFFFF, Dim = 0xFF938D8D, White = 0xFFFFFFFF, Panel = 0xE0100F0F,
        Dead = 0xFF504A4A, Ghost = 0xFFB0FF7D, Red = 0xFF5961FF;

    private static readonly Dictionary<WaymarkSlot, uint> WaymarkColors = new()
    {
        [WaymarkSlot.A] = 0x606A6AE0, [WaymarkSlot.One] = 0x606A6AE0, [WaymarkSlot.B] = 0x605AC9E0, [WaymarkSlot.Two] = 0x605AC9E0,
        [WaymarkSlot.C] = 0x60E0B66A, [WaymarkSlot.Three] = 0x60E0B66A, [WaymarkSlot.D] = 0x60E07AB5, [WaymarkSlot.Four] = 0x60E07AB5,
    };

    private readonly PullReview review = view.Review;
    private ImDrawListPtr draw;
    private Vector2 middle, lookingAt;
    private float perYalm;
    private float ui;

    public void Draw(float size)
    {
        var shown = review.Marks.Where(m => time >= m.From && time <= m.Until).ToList();
        Start(size, Vector2.Zero, review.ArenaRadius * ViewPerRadius * 2f);
        Floor(shown.Where(m => m.Kind != MarkKind.Tag).ToList(), time);
        Compass();
        if (view.ShownAt(time) is { } mistake)
            foreach (var fix in mistake.Fixes) WhereTheyShouldBe(fix);
        foreach (var role in Enum.GetValues<PartyRole>().Where(r => review.Seats[(int)r] is not null).OrderBy(r => r == view.Viewer)) Seat(role);
        foreach (var tags in shown.Where(m => m.Kind == MarkKind.Tag && m.At.On is not null).GroupBy(m => m.At.On!.Value)) Tags(tags.Key, tags.ToList());
        draw.PopClipRect();
    }

    // `when`: the moment it is of.
    public void Draw(Picture picture, float when, PartyRole role, float size)
    {
        Start(size, picture.Middle.At, picture.Across);
        Floor(picture.Marks.Where(m => m.Kind != MarkKind.Cross).ToList(), when);
        Dot(Put(picture.At), role, alive: true);
        foreach (var mark in picture.Marks.Where(m => m.Kind == MarkKind.Cross)) Shape(mark);
        draw.PopClipRect();
    }

    private void Start(float size, Vector2 at, float across)
    {
        draw = ImGui.GetWindowDrawList();
        ui = ImGuiHelpers.GlobalScale;
        var corner = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(size));
        middle = corner + new Vector2(size / 2f);
        lookingAt = at;
        perYalm = size / across;
        draw.PushClipRect(corner, corner + new Vector2(size), true);
        draw.AddRectFilled(corner, corner + new Vector2(size), Background);
    }

    private void Floor(IReadOnlyList<MapMark> marks, float when)
    {
        var arena = Put(Vector2.Zero);
        var corners = review.FloorAt(when) is { } floor ? new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) }.Select(c => Put(new Vector2(floor.HalfWidth * c.Item1, floor.HalfDepth * c.Item2))).ToArray() : null;
        if (corners is not null) draw.AddQuadFilled(corners[0], corners[1], corners[2], corners[3], Arena);
        else draw.AddCircleFilled(arena, review.ArenaRadius * perYalm, Arena, 96);
        if (corners is null)
            for (var r = 5f; r < review.ArenaRadius; r += 5f) draw.AddCircle(arena, r * perYalm, Faint, 64, ui);
        foreach (var mark in review.Waymarks) Center(new Vector2(mark.X, mark.Z), MechanicReview.MarkName(mark.Slot), WaymarkColors[mark.Slot], 1.5f);
        foreach (var mark in marks.Where(m => m.Filled)) Shape(mark);
        if (corners is not null) draw.AddQuad(corners[0], corners[1], corners[2], corners[3], Outline, 1.5f * ui);
        else draw.AddCircle(arena, review.ArenaRadius * perYalm, Outline, 96, 1.5f * ui);
        foreach (var mark in marks.Where(m => !m.Filled)) Shape(mark);
    }

    private Vector2 Put(Vector2 at) => middle + (ownNorthUp ? ReviewView.Turned(at - lookingAt, review.North) : at - lookingAt) * perYalm;
    private Vector2 Put(Spot at) => Put(at.On is { } role ? review.Track.At(role, time).At : at.At);

    // A direction by the game's angles, where 0 is +Z.
    private Vector2 Way(float angle)
    {
        var way = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
        return ownNorthUp ? ReviewView.Turned(way, review.North) : way;
    }

    private static uint Rgba(uint rgb, float alpha)
        => (uint)(Math.Clamp(alpha, 0f, 1f) * 255f) << 24 | (rgb & 0xFF) << 16 | rgb & 0xFF00 | rgb >> 16 & 0xFF;

    private void Center(Vector2 at, string text, uint color, float yalms = 1.05f) => CenterOnScreen(Put(at), text, color, yalms);

    private void CenterOnScreen(Vector2 at, string text, uint color, float yalms = 1.05f)
    {
        if (text.Length == 0) return;
        var height = MathF.Max(yalms * perYalm * 1.35f, 11f * ui);
        var full = ImGui.CalcTextSize(text) * (height / ImGui.GetFontSize());
        draw.AddText(ImGui.GetFont(), height, at - full / 2f, color, text);
        ExplainOnHover(text, at - full / 2f, at + full / 2f);
    }

    private void ExplainOnHover(string label, Vector2 from, Vector2 to)
    {
        if (view.Parts(label).FirstOrDefault(p => p.Name is not null).Name is not { } name) return;
        draw.AddLine(to with { X = from.X }, to, NamedText.Underline, ui);
        if (ImGui.IsWindowHovered() && ImGui.IsMouseHoveringRect(from, to)) NamedText.Explain(name);
    }

    private void Compass()
    {
        foreach (var (letter, at) in new[] { ("N", new Vector2(0, -1)), ("E", new Vector2(1, 0)), ("S", new Vector2(0, 1)), ("W", new Vector2(-1, 0)) })
            Center(at * review.ArenaRadius * (1f + (ViewPerRadius - 1f) / 2f), letter, Dim, 1.3f);
    }

    private void Shape(MapMark mark)
    {
        var line = Rgba(mark.Color, 0.95f);
        var fill = Rgba(mark.Color, 0.20f);
        var thick = 1.6f * ui;
        var at = Put(mark.At);
        var label = mark.Label ?? "";
        switch (mark.Kind)
        {
            case MarkKind.Circle:
                if (mark.Filled) draw.AddCircleFilled(at, mark.Size * perYalm, fill, 64);
                draw.AddCircle(at, mark.Size * perYalm, line, 64, thick);
                CenterOnScreen(at, label, line);
                break;
            case MarkKind.Ring:
                if (mark.Filled)
                {
                    var band = (mark.Size - mark.Inner) * perYalm;
                    draw.AddCircle(at, mark.Inner * perYalm + band / 2f, fill, 96, band);
                }
                draw.AddCircle(at, mark.Size * perYalm, line, 96, thick);
                draw.AddCircle(at, mark.Inner * perYalm, line, 64, thick);
                break;
            case MarkKind.Cone:
            {
                var steps = 3 * Math.Max(4, (int)MathF.Ceiling(mark.Width * 10f));
                Vector2 On(int i) => at + Way(mark.Angle - mark.Width + 2f * mark.Width * i / steps) * mark.Size * perYalm;
                // In thirds: ImGui only fills convex shapes, and a cone can be wider than half a turn.
                for (var third = 0; mark.Filled && third < 3; third++)
                {
                    draw.PathLineTo(at);
                    for (var i = third * steps / 3; i <= (third + 1) * steps / 3; i++) draw.PathLineTo(On(i));
                    draw.PathFillConvex(fill);
                }
                draw.PathLineTo(at);
                for (var i = 0; i <= steps; i++) draw.PathLineTo(On(i));
                draw.PathStroke(line, ImDrawFlags.Closed, thick);
                break;
            }
            case MarkKind.Rect:
            {
                var ahead = Way(mark.Angle);
                var side = new Vector2(ahead.Y, -ahead.X) * mark.Width / 2f * perYalm;
                var end = at + ahead * mark.Size * perYalm;
                if (mark.Filled) draw.AddQuadFilled(at + side, end + side, end - side, at - side, fill);
                draw.AddQuad(at + side, end + side, end - side, at - side, line, thick);
                CenterOnScreen((at + end) / 2f, label, line);
                break;
            }
            case MarkKind.Line:
            {
                var to = Put(mark.To);
                var tooShort = mark.Width > 0f && Vector2.Distance(at, to) < mark.Width * perYalm;
                draw.AddLine(at, to, tooShort ? Red : line, (tooShort ? 3f : 2f) * ui);
                CenterOnScreen((at + to) / 2f, label, line);
                break;
            }
            case MarkKind.Arrow:
                Arrow(at, Put(mark.To), line, thick);
                break;
            case MarkKind.Turn:
                Turn(at, mark, line);
                break;
            case MarkKind.Diamond:
            {
                var r = 0.55f * perYalm;
                draw.AddQuadFilled(at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0), Rgba(mark.Color, 0.35f));
                draw.AddQuad(at + new Vector2(0, -r), at + new Vector2(r, 0), at + new Vector2(0, r), at + new Vector2(-r, 0), line, thick);
                CenterOnScreen(at + new Vector2(0, -1.25f * perYalm), label, line, 0.85f);
                break;
            }
            case MarkKind.Text:
                CenterOnScreen(at, label, line);
                break;
            case MarkKind.Server:
                draw.AddCircle(at, mark.Size * perYalm, line, 64, 2f * thick);
                CenterOnScreen(at + new Vector2(0, (mark.Size + 0.9f) * perYalm), label, White, 0.85f);
                break;
            case MarkKind.Cross:
                Cross(at, mark.Size * perYalm, line, 3f * ui);
                break;
        }
    }

    private void Cross(Vector2 at, float r, uint color, float thick)
    {
        draw.AddLine(at - new Vector2(r), at + new Vector2(r), color, thick);
        draw.AddLine(at + new Vector2(-r, r), at + new Vector2(r, -r), color, thick);
    }

    private void Arrow(Vector2 from, Vector2 to, uint color, float thick)
    {
        var way = to - from;
        if (way.LengthSquared() < 1f) return;
        way = Vector2.Normalize(way);
        var head = MathF.Min(0.9f * perYalm, Vector2.Distance(from, to) / 2f);
        var side = new Vector2(way.Y, -way.X) * head * 0.6f;
        draw.AddLine(from, to - way * head * 0.5f, color, thick);
        draw.AddTriangleFilled(to, to - way * head + side, to - way * head - side, color);
    }

    private void Turn(Vector2 at, MapMark mark, uint color)
    {
        const int steps = 14;
        var radius = mark.Size * perYalm;
        // Clockwise on the map is backwards by the game's angles.
        Vector2 On(float k) => at + Way(mark.Angle + MathF.PI + mark.Width / 2f - mark.Width * k) * radius;
        for (var i = 0; i <= steps; i++) draw.PathLineTo(On(i / (float)steps));
        draw.PathStroke(color, ImDrawFlags.None, 2f * ui);
        var tip = On(1f);
        var way = Vector2.Normalize(tip - On(1f - 1f / steps));
        var side = new Vector2(way.Y, -way.X) * 0.45f * perYalm;
        draw.AddTriangleFilled(tip + way * 0.6f * perYalm, tip + side, tip - side, color);
    }

    private void WhereTheyShouldBe(Fix fix)
    {
        var from = Put((Spot)fix.Role);
        var to = Put(fix.Where);
        if (Vector2.Distance(from, to) < 1f * perYalm) return;
        var way = Vector2.Normalize(to - from);
        var end = to - way * 1.15f * perYalm;
        for (var d = DotRadius * perYalm; d < Vector2.Distance(from, end); d += 9f * ui)
            draw.AddLine(from + way * d, from + way * MathF.Min(d + 5f * ui, Vector2.Distance(from, end)), Ghost, 2f * ui);
        draw.AddCircleFilled(to, 1.15f * perYalm, Panel, 32);
        draw.AddCircle(to, 1.15f * perYalm, Ghost, 32, 2.2f * ui);
        CenterOnScreen(to, Voice.ShortName(fix.Role), Ghost);
    }

    private void Seat(PartyRole role)
    {
        var seat = review.Track.At(role, time);
        var at = Put(seat.At);
        var radius = DotRadius * perYalm;
        if (seat.Alive)
        {
            var way = Way(seat.Facing);
            var side = new Vector2(way.Y, -way.X);
            draw.AddTriangleFilled(at + way * radius * 1.55f, at + way * radius * 0.7f + side * radius * 0.6f, at + way * radius * 0.7f - side * radius * 0.6f, role == view.Viewer ? White : 0xB0FFFFFF);
        }
        Dot(at, role, seat.Alive);
        if (!seat.Alive) Cross(at, radius * 0.8f, Red, 2.4f * ui);
    }

    private void Dot(Vector2 at, PartyRole role, bool alive)
    {
        var me = role == view.Viewer;
        // A small picture of the whole floor would make it smaller than its name.
        var radius = MathF.Max(DotRadius * perYalm, 7f * ui);
        draw.AddCircleFilled(at, radius, alive ? RoleColor(role) : Dead, 32);
        draw.AddCircle(at, radius, me ? White : 0xA0000000, 32, (me ? 2.6f : 1f) * ui);
        CenterOnScreen(at, Voice.ShortName(role), White);
    }

    internal static uint RoleColor(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0xFFD8733F,
        PartyRole.RegenHealer or PartyRole.ShieldHealer => 0xFF509A3C,
        _ => 0xFF3F43B8,
    };

    private void Tags(PartyRole role, List<MapMark> tags)
    {
        var seat = review.Track.At(role, time);
        if (!seat.Alive) return;
        var height = MathF.Max(1.2f * perYalm, 12f * ui);
        var at = Put(seat.At) + new Vector2(0, DotRadius * perYalm + height * 0.7f);
        foreach (var tag in tags)
        {
            var wide = ImGui.CalcTextSize(tag.Label ?? "").X * (height / ImGui.GetFontSize()) * 0.95f + 6f * ui;
            var half = new Vector2(wide / 2f, height / 2f);
            draw.AddRectFilled(at - half, at + half, Panel, 2f * ui);
            draw.AddRect(at - half, at + half, Rgba(tag.Color, 1f), 2f * ui, ImDrawFlags.None, ui);
            var full = ImGui.CalcTextSize(tag.Label ?? "") * (height * 0.95f / ImGui.GetFontSize());
            draw.AddText(ImGui.GetFont(), height * 0.95f, at - full / 2f, Rgba(tag.Color, 1f), tag.Label ?? "");
            ExplainOnHover(tag.Label ?? "", at - full / 2f, at + full / 2f);
            at.Y += height * 1.1f;
        }
    }
}

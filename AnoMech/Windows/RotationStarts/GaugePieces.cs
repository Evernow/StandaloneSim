using System;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows.RotationStarts;

// Where a gauge picture is drawn: its corner on screen and pixels per unit. Every piece returns true
// when a click or drag changed the start.
internal readonly record struct Easel(ImDrawListPtr List, Vector2 Corner, float Unit, byte[] Gauge)
{
    public Vector2 At(Vector2 place) => Corner + place * Unit;

    public void Text(string text, Vector2 place, float size, uint color, bool centered = false)
    {
        var pixels = size * Unit;
        var width = ImGui.CalcTextSize(text) * (pixels / ImGui.GetFontSize());
        var min = At(place) - (centered ? width / 2f : Vector2.Zero);
        var shadow = ImGui.GetColorU32(new Vector4(0f, 0f, 0f, 0.85f));
        foreach (var step in (ReadOnlySpan<Vector2>)[new(-1, 0), new(1, 0), new(0, -1), new(0, 1)]) List.AddText(ImGui.GetFont(), pixels, min + step * ImGuiHelpers.GlobalScale, shadow, text);
        List.AddText(ImGui.GetFont(), pixels, min, color, text);
    }

    public bool Hovered(string id, Vector2 place, Vector2 size, out bool clicked, out bool held)
    {
        ImGui.SetCursorScreenPos(At(place));
        clicked = ImGui.InvisibleButton(id, size * Unit);
        held = ImGui.IsItemActive();
        return ImGui.IsItemHovered();
    }
}

internal abstract record GaugePiece(string Name, Vector2 Place)
{
    public abstract bool Draw(Easel easel);

    // Takes over what the piece shows of another gauge, as far as a click could set it.
    public virtual void Take(byte[] from, byte[] to) { }

    protected static void Take(GaugeField field, byte[] from, byte[] to)
    {
        var value = Math.Clamp(field.Read(from), 0, field.Max);
        if (field.Read(to) != value) field.Write(to, value);
    }

    protected static uint White => ImGui.GetColorU32(new Vector4(1f, 0.98f, 0.93f, 1f));
    protected static uint Glow => ImGui.GetColorU32(new Vector4(0.98f, 0.82f, 0.45f, 0.9f));
}

// Art that only sets the scene.
internal sealed record Scenery(Art Art, Vector2 Place, float Scale = 1f, float Alpha = 1f, bool Mirrored = false) : GaugePiece("", Place)
{
    public override bool Draw(Easel easel)
    {
        Art.Draw(easel.List, easel.At(Place), Art.Size * Scale * easel.Unit, alpha: Alpha, mirrored: Mirrored);
        return false;
    }
}

// A gauge that fills from the left, or upwards: drag along it. The fill's art may start and end inside its
// box. Milliseconds: it counts down, and shows seconds.
internal sealed record Bar(string Name, GaugeField Field, Art? Empty, Art Full, Vector2 Place, Vector2 Number, float From = 0f, float To = 1f, int Step = 5) : GaugePiece(Name, Place)
{
    public Vector2 Scale { get; init; } = Vector2.One;
    public uint? Tint { get; init; }
    public bool Upwards { get; init; }
    public bool Milliseconds { get; init; }
    // The gauge counts up to a gain: the bar shows how far it is, the number what is left.
    public bool Fills { get; init; }
    public float TextSize { get; init; } = 19f;

    public override void Take(byte[] from, byte[] to) => Take(Field, from, to);

    public override bool Draw(Easel easel)
    {
        var value = Field.Read(easel.Gauge);
        var units = Full.Size * Scale;
        var size = units * easel.Unit;
        var hovered = easel.Hovered(Name, Place, units, out _, out var held);
        var changed = false;
        if (held)
        {
            var at = (ImGui.GetMousePos() - easel.At(Place)) / size;
            var step = Milliseconds ? 500 : Step;
            var wanted = (int)MathF.Round(((Upwards ? 1f - at.Y : at.X) - From) / (To - From) * Field.Max / step) * step;
            wanted = Math.Clamp(wanted, 0, Field.Max);
            changed = wanted != value;
            if (changed) Field.Write(easel.Gauge, value = wanted);
        }
        Empty?.Draw(easel.List, easel.At(Place), size);
        Full.Draw(easel.List, easel.At(Place), size, value == 0 ? 0f : From + (To - From) * Math.Min(value, Field.Max) / Field.Max, tint: Tint, upwards: Upwards);
        var seconds = (Fills && value > 0 ? Field.Max - value : value) / 1000f;
        var text = !Milliseconds ? $"{value}" : value > 0 ? $"{seconds:0}s" : "-";
        easel.Text(text, Number, TextSize, value > 0 || !Milliseconds ? White : ImGui.GetColorU32(ImGuiCol.TextDisabled), centered: true);
        if (hovered) ImGui.SetTooltip(Milliseconds ? $"{Name}: {seconds:0} s left\nDrag to change it" : $"{Name}: {value} of {Field.Max}\nDrag to change it");
        return changed;
    }
}

// Lit pictures out of a row of them: click one to have that many.
internal sealed record Pips(string Name, GaugeField Field, Art? Off, Art On, Vector2[] Places, float Scale = 1f, Func<byte[], bool>? Shown = null) : GaugePiece(Name, Places[0])
{
    public Vector3 Tint { get; init; } = Vector3.One;

    public override void Take(byte[] from, byte[] to)
    {
        if (Shown?.Invoke(to) != false) Take(Field, from, to);
    }

    public override bool Draw(Easel easel)
    {
        if (Shown?.Invoke(easel.Gauge) == false) return false;
        var value = Field.Read(easel.Gauge);
        var size = On.Size * Scale;
        for (var i = 0; i < Places.Length; i++)
        {
            var place = Places[i] - size / 2f;
            var hovered = easel.Hovered($"{Name}{i}", place, size, out var clicked, out _);
            if (clicked)
            {
                Field.Write(easel.Gauge, value == i + 1 ? i : i + 1);
                return true;
            }
            var lit = i < value;
            (lit ? On : Off ?? On).Draw(easel.List, easel.At(place), size * easel.Unit, tint: lit || Off == null ? ImGui.GetColorU32(new Vector4(Tint, lit ? 1f : hovered ? 0.35f : 0.12f)) : null);
            if (hovered) ImGui.SetTooltip($"{Name}: {value} of {Field.Max}\nClick to change it");
        }
        return false;
    }
}

// One of several pictures, or none: click for the next one.
internal sealed record Choice(string Name, GaugeField Field, (int Value, string Label, Art Art, uint Tint)[] Options, Vector2 Place, Vector2 Size) : GaugePiece(Name, Place)
{
    public override void Take(byte[] from, byte[] to)
    {
        if (Array.Exists(Options, o => o.Value == Field.Read(from))) Take(Field, from, to);
    }

    public override bool Draw(Easel easel)
    {
        var value = Field.Read(easel.Gauge);
        var at = Math.Max(0, Array.FindIndex(Options, o => o.Value == value));
        var hovered = easel.Hovered(Name, Place, Size, out var clicked, out _);
        var option = Options[clicked ? (at + 1) % Options.Length : at];
        if (clicked) Field.Write(easel.Gauge, option.Value);
        option.Art.Draw(easel.List, easel.At(Place), Size * easel.Unit, tint: option.Tint == 0 ? null : option.Tint);
        if (hovered) ImGui.SetTooltip($"{Name}: {option.Label}\nClick for the next one");
        return clicked;
    }
}

// Seconds the gauge counts down: drag up or down on the number.
internal sealed record Timer(string Name, GaugeField Milliseconds, Vector2 Place, float TextSize = 15f) : GaugePiece(Name, Place)
{
    public override void Take(byte[] from, byte[] to) => Take(Milliseconds, from, to);

    public override bool Draw(Easel easel)
    {
        var left = Milliseconds.Read(easel.Gauge) / 1000f;
        var size = new Vector2(TextSize * 2.4f, TextSize * 1.3f);
        var hovered = easel.Hovered(Name, Place - size / 2f, size, out _, out var held);
        var changed = held && ImGui.GetIO().MouseDelta.X != 0f;
        if (changed)
        {
            left = Math.Clamp(left + ImGui.GetIO().MouseDelta.X * 0.25f / ImGuiHelpers.GlobalScale, 0f, Milliseconds.Max / 1000f);
            Milliseconds.Write(easel.Gauge, (int)(left * 1000f));
        }
        easel.Text(left > 0f ? $"{left:0}s" : "-", Place, TextSize, left > 0f ? White : ImGui.GetColorU32(ImGuiCol.TextDisabled), centered: true);
        if (hovered) ImGui.SetTooltip($"{Name}: {left:0} s\nDrag sideways to change it");
        return changed;
    }
}

// Which step of a route was just pressed, on the buttons' own icons: click one to stand there.
internal sealed record Route(string Name, GaugeField Field, (int Value, uint Action)[] Steps, Vector2 Place, float Size = 28f) : GaugePiece(Name, Place)
{
    public override void Take(byte[] from, byte[] to) => Take(Field, from, to);

    public override bool Draw(Easel easel)
    {
        var value = Field.Read(easel.Gauge);
        var changed = false;
        easel.Text(Name, Place, 10.5f, ImGui.GetColorU32(ImGuiCol.TextDisabled));
        for (var i = 0; i < Steps.Length; i++)
        {
            var place = Place + new Vector2(i * (Size + 4f), 15f);
            var (step, action) = Steps[i];
            var hovered = easel.Hovered($"{Name}{i}", place, new Vector2(Size), out var clicked, out _);
            if (clicked)
            {
                Field.Write(easel.Gauge, value = value == step ? 0 : step);
                changed = true;
            }
            var min = easel.At(place);
            GameIcons.Draw(easel.List, GameIcons.OfAction(action), min, new Vector2(Size * easel.Unit), value == step ? 1f : hovered ? 0.55f : 0.3f);
            if (value == step) easel.List.AddRect(min, min + new Vector2(Size * easel.Unit), Glow, 4f * easel.Unit, ImDrawFlags.None, 2f * easel.Unit);
            if (hovered) ImGui.SetTooltip($"{Natives.Data.Action(action)?.Name}: {(value == step ? "just used" : "not just used")}\nClick to change it");
        }
        return changed;
    }
}

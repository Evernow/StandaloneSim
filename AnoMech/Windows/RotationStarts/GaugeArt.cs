using System;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;

namespace AnoMech.Windows.RotationStarts;

// A piece of the game's own gauge art: `Part` in the gauge layout's units, half the texture's pixels.
internal readonly record struct Art(string Sheet, int X, int Y, int W, int H)
{
    public Vector2 Size => new(W, H);

    // The left `shown` of it, or the bottom, at `alpha`.
    public void Draw(ImDrawListPtr list, Vector2 min, Vector2 size, float shown = 1f, float alpha = 1f, uint? tint = null, bool upwards = false, bool mirrored = false)
    {
        var texture = Plugin.TextureProvider.GetFromGame($"ui/uld/{Sheet}_hr1.tex").GetWrapOrEmpty();
        if (texture.Width <= 1 || shown <= 0f) return;
        var whole = new Vector2(texture.Width, texture.Height);
        var cut = upwards ? new Vector2(0f, 1f - shown) : Vector2.Zero;
        var end = upwards ? Vector2.One : new Vector2(shown, 1f);
        var from = (new Vector2(X, Y) + Size * cut) * 2f / whole;
        var to = (new Vector2(X, Y) + Size * end) * 2f / whole;
        if (mirrored) (from.X, to.X) = (to.X, from.X);
        list.AddImage(texture.Handle, min + size * cut, min + size * end, from, to, tint ?? ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)));
    }
}

internal static class GameIcons
{
    public static uint OfAction(uint action) => Natives.Data.Action(action)?.Icon ?? 0;

    // A stacking status has an icon for each count, one after the other.
    public static uint OfStatus(ushort status, int stacks = 0)
        => Natives.Data.Status(status) is { Icon: > 0 } row ? row.Icon + (uint)Math.Clamp(Math.Min(stacks, row.MaxStacks) - 1, 0, 15) : 0;

    public static void Draw(ImDrawListPtr list, uint icon, Vector2 min, Vector2 size, float alpha = 1f)
    {
        if (icon == 0) return;
        var texture = Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty();
        list.AddImage(texture.Handle, min, min + size, Vector2.Zero, Vector2.One, ImGui.GetColorU32(new Vector4(1f, 1f, 1f, alpha)));
    }
}

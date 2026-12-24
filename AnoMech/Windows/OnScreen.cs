using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Windows;

// Moves the window being drawn back inside the game's screen, with whatever is docked to its sides:
// a window saved at a bigger game size, or dragged past an edge.
internal static class OnScreen
{
    public static void Keep(float dockedLeft = 0f, float dockedRight = 0f, float height = 0f)
    {
        // The player lets windows out onto their other monitors; ImGui keeps those on one of them.
        if (ImGui.GetIO().ConfigFlags.HasFlag(ImGuiConfigFlags.ViewportsEnable)) return;
        var screen = ImGui.GetMainViewport();
        var position = ImGui.GetWindowPos();
        var size = ImGui.GetWindowSize();
        var shift = new Vector2(
            Shift(position.X - dockedLeft, position.X + size.X + dockedRight, screen.Pos.X, screen.Pos.X + screen.Size.X),
            Shift(position.Y, position.Y + MathF.Max(size.Y, height), screen.Pos.Y, screen.Pos.Y + screen.Size.Y));
        if (shift != Vector2.Zero) ImGui.SetWindowPos(position + shift);
    }

    // Too big to fit: the start stays on screen, where the title bar is.
    private static float Shift(float start, float end, float low, float high)
        => start < low ? low - start : end > high ? MathF.Max(high - end, low - start) : 0f;
}

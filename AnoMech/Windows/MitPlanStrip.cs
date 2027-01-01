using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// During a run: this player's next buttons on the mit sheet, lit when it's time, ticked or crossed once it's over.
internal sealed class MitPlanStrip : Window
{
    private const int Most = 4;
    private const float First = 44f, Others = 30f, LooksAhead = 45f;
    private static readonly Vector4 Now = new(0.98f, 0.80f, 0.30f, 1f), Good = new(0.35f, 0.85f, 0.40f, 1f), Bad = new(0.95f, 0.30f, 0.28f, 1f);

    private readonly OwnPlan plan = new();
    private IReadOnlyList<OwnPlan.Item> shown = [];

    public MitPlanStrip()
        : base("##AnoMechMitPlanStrip",
            ImGuiWindowFlags.NoDecoration | ImGuiWindowFlags.NoFocusOnAppearing | ImGuiWindowFlags.NoNav | ImGuiWindowFlags.AlwaysAutoResize)
    {
        RespectCloseHotkey = false;
        DisableWindowSounds = true;
        IsOpen = true;
    }

    internal IReadOnlyList<OwnPlan.Item> Shown => shown;

    public override bool DrawConditions()
    {
        shown = Plugin.Config.ShowNextMitButtons && !Plugin.Game.Spectating && Plugin.Game.World is var world
            ? plan.Update(Plugin.Game).Where(i => i.State != OwnPress.Waiting || i.At - world.Events.Elapsed < LooksAhead).Take(Most).ToList() : [];
        return shown.Count > 0;
    }

    public override void PreDraw()
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.Pos + viewport.Size * new Vector2(0.5f, 0.74f), ImGuiCond.FirstUseEver, new Vector2(0.5f, 0.5f));
    }

    public override void Draw()
    {
        var now = Plugin.Game.World.Events.Elapsed;
        for (var i = 0; i < shown.Count; i++)
        {
            if (i > 0) ImGui.SameLine(0f, 8f * ImGuiHelpers.GlobalScale);
            DrawItem(shown[i], (i == 0 ? First : Others) * ImGuiHelpers.GlobalScale, now);
        }
        var next = shown.FirstOrDefault(i => i.State is OwnPress.Waiting or OwnPress.Due) ?? shown[0];
        ImGui.TextDisabled(next.Press.Row.Hit);
    }

    private static void DrawItem(OwnPlan.Item item, float size, float now)
    {
        ImGui.BeginGroup();
        ImGui.Image(Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(Natives.Data.Action(item.Action)?.Icon ?? 0)).GetWrapOrEmpty().Handle, new Vector2(size),
            Vector2.Zero, Vector2.One, new Vector4(1f, 1f, 1f, item.State == OwnPress.Waiting && !item.Press.Required ? 0.6f : 1f));
        var (from, to) = (ImGui.GetItemRectMin(), ImGui.GetItemRectMax());
        var draw = ImGui.GetWindowDrawList();
        var thick = 3f * ImGuiHelpers.GlobalScale;
        if (item.State == OwnPress.Due) draw.AddRect(from, to, ImGui.GetColorU32(Now), 4f, ImDrawFlags.None, thick);
        if (item.State == OwnPress.Pressed)
        {
            var (a, b, c) = (Vector2.Lerp(from, to, 0.2f) with { Y = float.Lerp(from.Y, to.Y, 0.55f) }, new Vector2(float.Lerp(from.X, to.X, 0.42f), float.Lerp(from.Y, to.Y, 0.78f)), new Vector2(float.Lerp(from.X, to.X, 0.82f), float.Lerp(from.Y, to.Y, 0.25f)));
            draw.AddLine(a, b, ImGui.GetColorU32(Good), thick);
            draw.AddLine(b, c, ImGui.GetColorU32(Good), thick);
        }
        if (item.State == OwnPress.Missed)
        {
            draw.AddLine(Vector2.Lerp(from, to, 0.2f), Vector2.Lerp(from, to, 0.8f), ImGui.GetColorU32(Bad), thick);
            draw.AddLine(new Vector2(float.Lerp(from.X, to.X, 0.8f), float.Lerp(from.Y, to.Y, 0.2f)), new Vector2(float.Lerp(from.X, to.X, 0.2f), float.Lerp(from.Y, to.Y, 0.8f)), ImGui.GetColorU32(Bad), thick);
        }
        var text = item.State switch { OwnPress.Due => "now", OwnPress.Waiting => $"{MathF.Ceiling(MathF.Max(0f, item.At - now)):0}", _ => "" };
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (size - ImGui.CalcTextSize(text).X) / 2f));
        ImGui.TextColored(item.State == OwnPress.Due ? Now : ImGui.GetStyle().Colors[(int)ImGuiCol.Text], text);
        ImGui.EndGroup();
    }
}

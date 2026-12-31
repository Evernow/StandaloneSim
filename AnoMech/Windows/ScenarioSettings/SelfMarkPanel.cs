using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows.ScenarioSettings;

// A self-marking strat's signs in pictures: whose macro is whose, and where each sign goes.
internal static class SelfMarkPanel
{
    private const string Help = "Press your own macro once your debuff shows; you get the lowest number nobody has.\n"
                                + "Bots press theirs in no set order and go by the signs on the party list.\n"
                                + "With no sign just before the first job, you're given your next free number.\n"
                                + "A sign you already have stays, even a wrong one.";

    private const string HelpByPlace = "Press the macro of the place you stand at.\n"
                                       + "Bots press theirs in no set order.\n"
                                       + "With no sign by the time the next clones appear, you're given yours.\n"
                                       + "A sign you already have stays, even a wrong one.";

    private static float Scale => ImGuiHelpers.GlobalScale;
    private static float RowHeight => 26f * Scale;
    private static float SignSize => 24f * Scale;

    public static void Draw(SelfMarkMacro macro)
    {
        ImGui.Spacing();
        ImGui.TextDisabled("Self-marks (?)");
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(macro.GoesByPlace ? HelpByPlace : Help);
        DrawMacros(macro);
        ImGui.Separator();
        switch (macro.Picture)
        {
            case SelfMarkHits hits: DrawHits(macro, hits); break;
            case SelfMarkSpots spots: DrawSpots(macro, spots); break;
        }
        var card = Plugin.Config.ShowSelfMarkCard;
        if (ImGui.Checkbox("Show my next job during the run", ref card))
        {
            Plugin.Config.ShowSelfMarkCard = card;
            Plugin.Config.Save();
        }
    }

    private static void DrawMacros(SelfMarkMacro macro)
    {
        if (!ImGui.BeginTable("##selfmark-macros", 5, ImGuiTableFlags.SizingFixedFit)) return;
        var box = macro.Families.Max(f => ImGui.CalcTextSize(SelfMarkArt.Macro(f)).X) + ImGui.GetStyle().FramePadding.X * 2f + 4f * Scale;
        foreach (var family in macro.Families)
        {
            ImGui.PushID(family.Marks[0].Sign.ToString());
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            for (var i = 0; i < family.Debuffs.Count; i++) DrawDebuff(family.Debuffs[i], first: i == 0);
            ImGui.TableNextColumn();
            SelfMarkArt.Text(family.Holders, RowHeight);
            ImGui.TableNextColumn();
            var command = SelfMarkArt.Macro(family);
            SelfMarkArt.Center(ImGui.GetFrameHeight(), RowHeight);
            ImGui.SetNextItemWidth(box);
            ImGui.InputText("##macro", ref command, 64, ImGuiInputTextFlags.ReadOnly);
            ImGui.TableNextColumn();
            SelfMarkArt.Center(ImGui.GetFrameHeight(), RowHeight);
            if (ImGui.Button("Copy")) ImGui.SetClipboardText(command);
            ImGui.TableNextColumn();
            DrawSigns(macro, family.Marks.Select(m => m.Sign));
            ImGui.PopID();
        }
        ImGui.EndTable();
    }

    private static void DrawDebuff(SelfMarkDebuff debuff, bool first)
    {
        if (!first)
        {
            ImGui.SameLine();
            SelfMarkArt.Text("or", RowHeight, muted: true);
            ImGui.SameLine();
        }
        SelfMarkArt.DebuffIcon(debuff.StatusId, RowHeight, RowHeight);
        if (debuff.Seconds is not { } seconds) return;
        ImGui.SameLine(0f, 4f * Scale);
        SelfMarkArt.Text($"{seconds:0}s", RowHeight);
    }

    private static void DrawSigns(SelfMarkMacro macro, IEnumerable<Sign> signs)
    {
        var first = true;
        foreach (var sign in signs)
        {
            if (!first) ImGui.SameLine(0f, 4f * Scale);
            SelfMarkArt.SignIcon(sign, SignSize, RowHeight, macro.Mark(sign));
            first = false;
        }
    }

    private static void DrawHits(SelfMarkMacro macro, SelfMarkHits hits)
    {
        DrawNotes(macro, hits.OpeningNotes, hits.Opening);
        ImGui.Separator();
        if (ImGui.BeginTable("##selfmark-hits", 1 + hits.Sets.Count, ImGuiTableFlags.SizingFixedFit | ImGuiTableFlags.BordersInnerV))
        {
            ImGui.TableNextRow();
            ImGui.TableNextColumn();
            ImGui.TextDisabled(hits.CountedFrom);
            foreach (var set in hits.Sets)
            {
                ImGui.TableNextColumn();
                ImGui.TextDisabled(set.Name);
            }
            for (var tether = 0; tether < hits.Sets.Max(s => s.Tethers.Count); tether++)
            {
                ImGui.TableNextRow();
                ImGui.TableNextColumn();
                SelfMarkArt.Text($"{Ordinal(tether + 1)} tether", RowHeight);
                foreach (var set in hits.Sets)
                {
                    ImGui.TableNextColumn();
                    if (tether >= set.Tethers.Count) continue;
                    DrawSigns(macro, set.Tethers[tether]);
                    if (set.LastNote is not { } note || tether != set.Tethers.Count - 1) continue;
                    ImGui.SameLine();
                    SelfMarkArt.Text(note, RowHeight, muted: true);
                }
            }
            ImGui.EndTable();
        }
        ImGui.TextDisabled("Each sign is one hit. When the sign changes, take the tether over.");
    }

    private static void DrawSpots(SelfMarkMacro macro, SelfMarkSpots spots)
    {
        ImGui.TextDisabled($"North is {spots.North}.");
        var size = 150f * Scale;
        var corner = ImGui.GetCursorScreenPos();
        var centre = corner + new Vector2(size / 2f);
        ImGui.Dummy(new Vector2(size));
        var draw = ImGui.GetWindowDrawList();
        draw.AddCircle(centre, size / 2f, ImGui.GetColorU32(ImGuiCol.TextDisabled), 48);
        foreach (var (sign, clock) in spots.Clocks)
        {
            var (sin, cos) = MathF.SinCos(clock * MathF.PI / 4f);
            var towards = new Vector2(sin, -cos);
            var spot = centre + towards * (size / 2f - SignSize * 0.75f);
            if (spots.Notes.FirstOrDefault(n => n.Signs.Contains(sign))?.Tether is { } color)
                draw.AddLine(centre, spot - towards * (SignSize * 0.6f), ImGui.GetColorU32(new Vector4(color, 1f)), 2f * Scale);
            var half = new Vector2(SignSize / 2f);
            draw.AddImage(SelfMarkArt.SignTexture(sign), spot - half, spot + half);
            if (ImGui.IsMouseHoveringRect(spot - half, spot + half) && ImGui.IsWindowHovered() && macro.Mark(sign) is { } mark) ImGui.SetTooltip(SelfMarkArt.Describe(mark));
        }
        ImGui.SameLine(0f, 16f * Scale);
        ImGui.BeginGroup();
        ImGui.Dummy(new Vector2(0f, (size - spots.Notes.Count * (RowHeight + ImGui.GetStyle().ItemSpacing.Y)) / 2f));
        DrawNotes(macro, spots.Notes);
        ImGui.EndGroup();
    }

    private static void DrawNotes(SelfMarkMacro macro, IReadOnlyList<SelfMarkNote> notes, string? heading = null)
    {
        if (!ImGui.BeginTable("##selfmark-notes", heading is null ? 2 : 3, ImGuiTableFlags.SizingFixedFit)) return;
        for (var i = 0; i < notes.Count; i++)
        {
            ImGui.TableNextRow();
            if (heading is not null)
            {
                ImGui.TableNextColumn();
                if (i == 0) SelfMarkArt.Text(heading, RowHeight, muted: true);
            }
            ImGui.TableNextColumn();
            DrawSigns(macro, notes[i].Signs);
            ImGui.TableNextColumn();
            SelfMarkArt.Text(notes[i].Text, RowHeight);
        }
        ImGui.EndTable();
    }

    private static string Ordinal(int n) => n switch { 1 => "1st", 2 => "2nd", 3 => "3rd", _ => $"{n}th" };
}

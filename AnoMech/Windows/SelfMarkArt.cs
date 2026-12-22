using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text.RegularExpressions;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Interface.Textures;
using Lumina.Excel.Sheets;

namespace AnoMech.Windows;

// A self-marking strat's signs, debuffs and macros as the game itself shows and spells them.
internal static class SelfMarkArt
{
    private static readonly Dictionary<string, string> LocalWords = new();

    public static string Label(Sign sign) => Regex.Replace(sign.ToString(), "(\\d+)$", " $1");

    public static string Macro(SelfMarkFamily family) => $"/mk {LocalWord(family.Word)} <me>";

    // The word /mk takes in the client's language: "ignore" is "stop" in a Japanese or French one.
    private static string LocalWord(string english)
    {
        if (LocalWords.TryGetValue(english, out var known)) return known;
        var word = english;
        if (Plugin.DataManager?.GetExcelSheet<TextCommandParam>(ClientLanguage.English) is { } sheet
            && sheet.FirstOrDefault(r => r.Param.ExtractText() == english) is { RowId: not 0 } row
            && Plugin.DataManager.GetExcelSheet<TextCommandParam>().GetRowOrDefault(row.RowId)?.Param.ExtractText() is { Length: > 0 } local)
            word = local;
        return LocalWords[english] = word;
    }

    // `row`: the height it is centered in.
    public static void SignIcon(Sign sign, float size, float row, SelfMark? jobs = null)
    {
        Icon(IconOf(sign), new Vector2(size), row);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip(jobs is null ? Label(sign) : Describe(jobs));
    }

    public static ImTextureID SignTexture(Sign sign) => Texture(IconOf(sign));

    public static void DebuffIcon(ushort statusId, float height, float row)
    {
        var status = Plugin.DataManager?.GetExcelSheet<Status>().GetRowOrDefault(statusId);
        Icon(status?.Icon ?? 0, new Vector2(height * 0.75f, height), row);
        if (status is { } known && ImGui.IsItemHovered()) ImGui.SetTooltip(known.Name.ExtractText());
    }

    public static void Text(string text, float row, bool muted = false)
    {
        Center(ImGui.GetTextLineHeight(), row);
        if (muted) ImGui.TextDisabled(text);
        else ImGui.TextUnformatted(text);
    }

    public static string Describe(SelfMark mark)
        => string.Join("\n", mark.Jobs.Select(job => job.What + (job.How is { } how ? $", {how}" : "") + (job.GivesTo is { } next ? $", then {Label(next)} takes it" : ""))
            .Prepend(Label(mark.Sign)));

    public static void Center(float height, float row) => ImGui.SetCursorPosY(ImGui.GetCursorPosY() + MathF.Max(0f, (row - height) / 2f));

    private static void Icon(uint icon, Vector2 size, float row)
    {
        Center(size.Y, row);
        if (icon == 0) ImGui.Dummy(size);
        else ImGui.Image(Texture(icon), size);
    }

    private static uint IconOf(Sign sign) => (uint)(Plugin.DataManager?.GetExcelSheet<Marker>().GetRowOrDefault((uint)sign + 1)?.Icon ?? 0);

    private static ImTextureID Texture(uint icon) => Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(icon)).GetWrapOrEmpty().Handle;
}

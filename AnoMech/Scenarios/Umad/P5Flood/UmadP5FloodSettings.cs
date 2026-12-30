using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Umad.P5Flood;

internal static class UmadP5FloodSettings
{
    // Index-aligned with the FloodDirection enum.
    private static readonly string[] DirectionLabels = ["Random", "Forward", "Reversed"];

    private static readonly string[] FirstLabels = ["Random", "NE-SW", "NW-SE"];

    // Index-aligned with AnchorRoles below (0 = a fresh random non-tank every tick).
    private static readonly string[] AnchorLabels =
        ["Random per tick", "Regen healer", "Shield healer", "Melee A", "Melee B", "Phys ranged", "Caster"];
    private static readonly PartyRole[] AnchorRoles =
    [
        PartyRole.RegenHealer, PartyRole.ShieldHealer,
        PartyRole.MeleeDpsA, PartyRole.MeleeDpsB, PartyRole.PhysRangedDps, PartyRole.CasterDps,
    ];

    // Index-aligned with UmadP5FloodState.StartQuadrant; "Random" = derive it from the line rolls.
    private static readonly string[] QuadrantLabels = ["Random", "North", "East", "South", "West"];
    private static readonly string[] RotationLabels = ["Random", "Clockwise", "Counter-clockwise"];

    public static void Draw(UmadP5FloodStateOverrides overrides)
    {
        DrawDirectionRow("NE-SW line:", "##nesw", overrides.LineNeSw, v => overrides.LineNeSw = v);
        DrawDirectionRow("NW-SE line:", "##nwse", overrides.LineNwSe, v => overrides.LineNwSe = v);

        SettingsGrid.Row("Leads first:");
        var idx = overrides.NeSwFirst switch { true => 1, false => 2, null => 0 };
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo("##firstline", ref idx, FirstLabels, FirstLabels.Length))
            overrides.NeSwFirst = idx switch { 1 => true, 2 => false, _ => null };

        SettingsGrid.Row("Stack target:");
        var anchorIdx = overrides.AnchorRole is { } r ? Array.IndexOf(AnchorRoles, r) + 1 : 0;
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo("##anchorrole", ref anchorIdx, AnchorLabels, AnchorLabels.Length))
            overrides.AnchorRole = anchorIdx == 0 ? null : AnchorRoles[anchorIdx - 1];

        SettingsGrid.Row("Starting quadrant:");
        var quadIdx = (overrides.StartQuadrant ?? -1) + 1;
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo("##startquadrant", ref quadIdx, QuadrantLabels, QuadrantLabels.Length))
            overrides.StartQuadrant = quadIdx == 0 ? null : quadIdx - 1;

        SettingsGrid.Row("Rotation:");
        var rotIdx = overrides.RotationClockwise switch { true => 1, false => 2, null => 0 };
        SettingsGrid.ItemWidth(160);
        if (ImGui.Combo("##rotationdir", ref rotIdx, RotationLabels, RotationLabels.Length))
            overrides.RotationClockwise = rotIdx switch { 1 => true, 2 => false, _ => null };
    }

    public static void Reset(UmadP5FloodStateOverrides overrides)
    {
        overrides.LineNeSw = FloodDirection.Random;
        overrides.LineNwSe = FloodDirection.Random;
        overrides.NeSwFirst = null;
        overrides.AnchorRole = null;
        overrides.StartQuadrant = null;
        overrides.RotationClockwise = null;
    }

    public static IEnumerable<string> Forced(UmadP5FloodStateOverrides overrides)
    {
        if (overrides.LineNeSw != FloodDirection.Random) yield return $"NE-SW line {DirectionLabels[(int)overrides.LineNeSw].ToLowerInvariant()}";
        if (overrides.LineNwSe != FloodDirection.Random) yield return $"NW-SE line {DirectionLabels[(int)overrides.LineNwSe].ToLowerInvariant()}";
        if (overrides.NeSwFirst is { } neSwFirst) yield return $"{FirstLabels[neSwFirst ? 1 : 2]} first";
        if (overrides.AnchorRole is { } role) yield return $"stacks on {SettingsGrid.RoleLabel(role)}";
        if (overrides.StartQuadrant is { } quadrant) yield return $"starts {QuadrantLabels[quadrant + 1].ToLowerInvariant()}";
        if (overrides.RotationClockwise is { } clockwise) yield return RotationLabels[clockwise ? 1 : 2].ToLowerInvariant();
    }

    private static void DrawDirectionRow(string label, string id, FloodDirection current, Action<FloodDirection> set)
    {
        SettingsGrid.Row(label);
        var idx = (int)current;
        SettingsGrid.ItemWidth(140);
        if (ImGui.Combo(id, ref idx, DirectionLabels, DirectionLabels.Length))
            set((FloodDirection)idx);
    }
}

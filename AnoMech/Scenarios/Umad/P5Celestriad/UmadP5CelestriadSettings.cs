using System;
using System.Collections.Generic;
using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Umad.P5Celestriad;

// Fight-wide rolls (which element doubles when, the sector layout, which towers light, each
// Catastrophic Choice's variant) in Draw;
// the per-seat debuff in DrawDebuff.
internal static class UmadP5CelestriadSettings
{
    private static readonly string[] DebuffLabels = ["Random", "Fire", "Ice", "Lightning", "Free (no debuff)"];
    private static readonly string[] VariantLabels = ["Random", "Aero (green)", "Earth (brown)"];
    private static readonly string[] LitTowerLabels = ["Random", "Middle single, outer pair"];
    private static readonly string[] OrderLabels =
    [
        "Random",
        "Fire, Ice, Lightning", "Fire, Lightning, Ice",
        "Ice, Fire, Lightning", "Ice, Lightning, Fire",
        "Lightning, Fire, Ice", "Lightning, Ice, Fire",
    ];

    public static void Draw(UmadP5CelestriadStateOverrides overrides)
    {
        SettingsGrid.Row("Doubled element:");
        DrawOrder("##celdoubleorder", overrides.DoubleOrder, v => overrides.DoubleOrder = v);

        SettingsGrid.Row("Sectors from NE:");
        DrawOrder("##celsectororder", overrides.SectorOrder, v => overrides.SectorOrder = v);

        SettingsGrid.Row("Lit towers:");
        var lit = overrides.FixedLitTowers ? 1 : 0;
        SettingsGrid.ItemWidth(200);
        if (ImGui.Combo("##cellit", ref lit, LitTowerLabels, LitTowerLabels.Length))
            overrides.FixedLitTowers = lit == 1;

        SettingsGrid.Row("Set 1 variant:");
        DrawVariant("##celset1", overrides.Set1, v => overrides.Set1 = v);

        SettingsGrid.Row("Set 3 variant:");
        DrawVariant("##celset3", overrides.Set3, v => overrides.Set3 = v);
    }

    public static void DrawDebuff(UmadP5CelestriadStateOverrides overrides, PartyRole seat)
    {
        SettingsGrid.Row($"{(PerRole.SeatsActive ? "" : "Your ")}debuff:");
        var debuff = overrides.Debuff.Effective(seat) is { } d ? (int)d + 1 : 0;
        SettingsGrid.ItemWidth(180);
        if (ImGui.Combo("##celdebuff", ref debuff, DebuffLabels, DebuffLabels.Length))
            overrides.Debuff.Set(seat, debuff == 0 ? null : (CelestriadDebuff)(debuff - 1));
    }

    private static void DrawOrder(string id, CelestriadElementOrder? current, Action<CelestriadElementOrder?> set)
    {
        var index = current is { } o ? (int)o + 1 : 0;
        SettingsGrid.ItemWidth(200);
        if (ImGui.Combo(id, ref index, OrderLabels, OrderLabels.Length))
            set(index == 0 ? null : (CelestriadElementOrder)(index - 1));
    }

    private static void DrawVariant(string id, CatastrophicVariantOverride current, Action<CatastrophicVariantOverride> set)
    {
        var index = (int)current;
        SettingsGrid.ItemWidth(200);
        if (ImGui.Combo(id, ref index, VariantLabels, VariantLabels.Length))
            set((CatastrophicVariantOverride)index);
    }

    public static void Reset(UmadP5CelestriadStateOverrides overrides)
    {
        overrides.DoubleOrder = null;
        overrides.SectorOrder = null;
        overrides.FixedLitTowers = false;
        overrides.Set1 = CatastrophicVariantOverride.Random;
        overrides.Set3 = CatastrophicVariantOverride.Random;
    }

    public static IEnumerable<string> Forced(UmadP5CelestriadStateOverrides overrides)
    {
        if (overrides.DoubleOrder is { } doubled) yield return $"doubled {OrderLabels[(int)doubled + 1]}";
        if (overrides.SectorOrder is { } sectors) yield return $"from northeast {OrderLabels[(int)sectors + 1]}";
        if (overrides.FixedLitTowers) yield return "middle single and outer pair lit";
        if (overrides.Set1 != CatastrophicVariantOverride.Random) yield return $"set 1 {VariantLabels[(int)overrides.Set1]}";
        if (overrides.Set3 != CatastrophicVariantOverride.Random) yield return $"set 3 {VariantLabels[(int)overrides.Set3]}";
        if (overrides.Debuff.Describe() is { } seats) yield return $"debuffs {seats}";
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;

namespace AnoMech.Windows.ScenarioSettings;

// Two-column "Label : options" layout for scenario config panels. SizingFixedFit
// makes column 0 fit the widest label, so every option group in column 1 starts at
// the same x. See TopP5DeltaSettingsWindow for the canonical usage.
internal static class SettingsGrid
{
    public static bool Begin(string id) =>
        ImGui.BeginTable(id, 2, ImGuiTableFlags.SizingFixedFit);

    // Widths of the panels' combos, scaled down inside the lobby's compact settings section.
    public static float WidthScale = 1f;

    public static void ItemWidth(float width) => ImGui.SetNextItemWidth(width * WidthScale * ImGuiHelpers.GlobalScale);

    private static readonly string[] RoleLabels = ["MT", "OT", "H1", "H2", "M1", "M2", "R1", "R2"];
    private static readonly string[] LightPartyLabels = ["T", "H", "D1", "D2"];

    private static string[] Labels => LightParty.IsLight(Seats) ? LightPartyLabels : RoleLabels;

    // The selected fight's zone, set by the main window: it decides which ranged seat is R1, unless
    // the strat says otherwise.
    public static IZone? Zone { get; set; }

    // The strat picked in Setup, set by the main window; for a multiplayer guest the host's. A row
    // that only means something to one strat shows with it alone.
    public static IScenarioAi? Strat { get; set; }

    // The strat whose party names the seats, set by the main window: the picked one, for a
    // multiplayer guest the host's.
    public static IScenarioAi? NamingStrat { get; set; }

    // The seats in label order.
    public static IReadOnlyList<PartyRole> Seats => NamingStrat?.SeatOrder ?? Zone?.SeatOrder ?? PerRole.All;

    // A light party names a seat it leaves empty after its own seat of that kind.
    public static int SeatIndex(PartyRole role)
    {
        var seats = Seats;
        var seat = LightParty.SeatFor(role, seats);
        for (var i = 0; i < seats.Count; i++)
            if (seats[i] == seat) return i;
        return (int)role;
    }

    // The selected strat's IScenarioAi.ThirdHealerSeat, set by the main window.
    public static PartyRole? ThirdHealer { get; set; }

    public static string RoleLabel(PartyRole role) => role == ThirdHealer ? "H3" : Labels[SeatIndex(role)];

    public static string AutoLabel(uint job) => $"Auto ({RoleLabel(PartyPresets.SkipRoleForJob(job))})";

    // A divider inside the grid: the rows below it are a different kind of setting. Used to
    // split a panel's fight-wide rolls from its per-player ones.
    public static void Section(string label, string? tooltip = null)
    {
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        ImGui.Spacing();
        ImGui.TextDisabled(label);
        if (tooltip != null && ImGui.IsItemHovered()) ImGui.SetTooltip(tooltip);
        ImGui.TableSetColumnIndex(1);
        ImGui.Spacing();
    }

    // For a panel with no per-player rows at all. Only worth saying while hosting, where the
    // host would otherwise go looking for a seat picker that isn't there.
    public static void FightOnlyNote()
    {
        if (!PerRole.SeatsActive) return;
        Section("Fight", "Every setting in this scenario is one roll the whole sim shares.");
    }

    // Who the per-player rows below are editing. Every seat keeps its own values, so this only
    // chooses which one is on screen. Drawn while hosting a session, where the eight seats are
    // real and claimed; solo has a single player whose seat follows their job, so the rows just
    // say "you". Returns the seat to edit.
    public static PartyRole SeatRow(string id, PartyRole current)
    {
        var mp = Plugin.Multiplayer;
        if (!PerRole.SeatsActive || mp == null) return current;
        Row("Editing:");
        var seats = Seats;
        var labels = new string[seats.Count];
        for (var i = 0; i < seats.Count; i++)
        {
            var seat = mp.Session.ClaimedBy.TryGetValue(seats[i], out var peerId)
                ? peerId == mp.MyPeerId ? "you" : mp.Session.NameOf(peerId)
                : "bot";
            labels[i] = $"{Labels[i]} — {seat}";
        }
        var idx = SeatIndex(current);
        ItemWidth(220);
        if (ImGui.Combo(id, ref idx, labels, labels.Length) && idx >= 0 && idx < seats.Count)
            current = seats[idx];
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Which seat the rows below are for. Each seat keeps its own settings; everyone left on Random gets the fight's usual roll.");
        return current;
    }

    // Read-only recap of every seat a per-player setting is forced for, so the host can see the
    // whole assignment without clicking through eight seats.
    public static void ForcedRecapRow(string label, IPerRoleSetting setting)
    {
        if (!PerRole.SeatsActive || setting.Describe() is not { } text) return;
        Row(label);
        ImGui.TextDisabled(text);
    }

    // Combinations the fight can't produce, shown while the host is still editing rather than
    // left for the run to drop and log. Drawn at the bottom of the panel, after End().
    public static void ConflictRows(SettingsConflicts conflicts)
    {
        if (!conflicts.Any) return;
        foreach (var problem in conflicts.Problems)
            ImGui.TextColored(new Vector4(1f, 0.45f, 0.35f, 1f), $"Can't happen: {problem}");
    }

    // Begin a new option row: writes the label in column 0 and leaves the cursor
    // in column 1, ready for the option widgets.
    public static void Row(string label)
    {
        ImGui.TableNextRow();
        ImGui.TableSetColumnIndex(0);
        ImGui.AlignTextToFramePadding();   // vertically center label against the radio buttons
        ImGui.TextUnformatted(label);
        ImGui.TableSetColumnIndex(1);
    }

    // A per-player row. Solo it is one of the scenario panel's own rows, so it starts with a
    // capital; with seats it reads after the seat picker.
    public static void PlayerRow(string label) =>
        Row(PerRole.SeatsActive ? label : char.ToUpperInvariant(label[0]) + label[1..]);

    // How the bots play something that groups do in more than one way: the picked strat's own way is
    // the default, and null stands for it. An option the other picks rule out is greyed out with the
    // reason. Returns the pick.
    public static T? BotPlan<T>(string label, IReadOnlyList<(T Way, string Label, string? RuledOut)> options, T usual, T? picked) where T : struct, Enum
    {
        Row(label);
        string Named((T Way, string Label, string? RuledOut) option) => option.Way.Equals(usual) ? $"{option.Label} (default)" : option.Label;
        var shown = options.FirstOrDefault(o => o.Way.Equals(picked ?? usual) && o.RuledOut is null, options.First(o => o.Way.Equals(usual)));
        ItemWidth(280);
        if (!ImGui.BeginCombo($"##{label}", Named(shown))) return picked;
        foreach (var option in options)
        {
            if (ImGui.Selectable(Named(option), option.Way.Equals(shown.Way), option.RuledOut is null ? ImGuiSelectableFlags.None : ImGuiSelectableFlags.Disabled))
                picked = option.Way.Equals(usual) ? null : option.Way;
            if (option.RuledOut is { } reason && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip(reason);
        }
        ImGui.EndCombo();
        return picked;
    }

    public static void End() => ImGui.EndTable();
}

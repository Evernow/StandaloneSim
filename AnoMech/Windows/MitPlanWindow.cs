using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.RotationStarts;
using AnoMech.Core.Scenarios;
using AnoMech.Core.UserActions;
using AnoMech.Offline;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Components;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace AnoMech.Windows;

// The picked scenario's mit sheet: every hit, who presses what for it, and how many clears have it up there.
internal sealed class MitPlanWindow : Window
{
    private const float IconSize = 34f, SheetWidth = 230f;
    private static readonly Vector4 Mine = new(0.98f, 0.80f, 0.30f, 1f), Next = new(0.30f, 0.55f, 0.85f, 0.28f);
    private static readonly string[] ModeNames = ["Off", "Flexible (Recommended)", "Strict (Experimental)"];
    private static readonly string[] ModeNotes =
    [
        "Setting Mits to Off means no HP damage from hits, so only mistakes kill, though some tankbusters still need mitigation.",
        "Hits do real damage. Any mitigation that keeps everyone alive is fine. The bots heal and mitigate perfectly, so they can hide your mitigation mistakes.",
        "Hits do real damage, and every required button has to be up. If one is missing, everyone dies, so it can show you the mistakes that Flexible hides.",
    ];

    private IScenario? scenario;
    private MitRegion region;
    private IReadOnlyList<(PartyRole Seat, JobId Job)> party = [];
    private bool guest, onlyMine, everyJob;
    private PartyRole? own;

    public MitPlanWindow() : base("Mit Plan###AnoMechMitPlan")
    {
        Flags = ImGuiWindowFlags.NoCollapse;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(460, 300), MaximumSize = new Vector2(float.MaxValue, float.MaxValue) };
        Size = new Vector2(720, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
    }

    // What is picked in the main window, each time it draws.
    public void Follow(IScenario? followed, IScenarioAi? strat, IReadOnlyList<(PartyRole, JobId)> seats, PartyRole? ownSeat, bool isGuest)
        => (scenario, region, party, own, guest) = (followed, MitPlans.RegionOf(strat), seats, ownSeat, isGuest);

    public static bool Has(IScenario scenario) => scenario.Phase.Zone.Numbers is not null;

    // The row in Setup.
    public void DrawRow(float width)
    {
        SettingsGrid.Row("Mit plan:");
        DrawMode(width * 0.5f);
        ImGui.SameLine();
        ImGui.BeginDisabled(scenario?.Phase.Zone.MitPlans.Count is not > 0);
        if (ImGui.Button(IsOpen ? "Close plan" : "Open plan")) IsOpen = !IsOpen;
        ImGui.EndDisabled();
        ImGui.SameLine();
        ImGuiComponents.HelpMarker(string.Join("\n\n", ModeNames.Zip(ModeNotes, (name, note) => $"{name}: {note}")) + "\n\nCounts from the next run. If anything is wrong in any mode, please tell us with \"Send feedback\".");
    }

    private void DrawMode(float width)
    {
        var resolved = Natives.UserActions.Enabled;
        var mode = (int)(guest ? MitPlanModes.Current : resolved ? Plugin.Config.MitPlanMode : MitPlanMode.Off);
        ImGui.SetNextItemWidth(width * ImGuiHelpers.GlobalScale);
        ImGui.BeginDisabled(guest || !resolved);
        if (ImGui.Combo("##mit-plan-mode", ref mode, ModeNames, ModeNames.Length))
        {
            Plugin.Config.MitPlanMode = (MitPlanMode)mode;
            Plugin.Config.Save();
        }
        ImGui.EndDisabled();
        if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            ImGui.SetTooltip(guest ? "The host picks this." : resolved ? ModeNotes[mode] : "Needs \"Resolve your own actions\" in the settings.");
    }

    public override void Draw()
    {
        OnScreen.Keep();
        if (scenario is null || MitPlans.Chosen(scenario.Phase.Zone, region) is not { } plan)
        {
            ImGui.TextDisabled("There is no mit plan for this scenario yet.");
            return;
        }
        ImGui.TextUnformatted(scenario.Name);
        DrawSheets(scenario.Phase.Zone, plan);
        ImGui.Separator();
        ImGui.Checkbox("Only my buttons", ref onlyMine);
        ImGui.SameLine();
        ImGui.Checkbox("Every job", ref everyJob);
        if (ImGui.IsItemHovered()) ImGui.SetTooltip("Also shows the buttons of jobs that aren't in your party.");
        DrawRows(plan, scenario.KnownHitsIn(region) ?? []);
    }

    private void DrawSheets(IZone zone, MitPlan plan)
    {
        var plans = guest ? [plan] : MitPlans.For(zone, region);
        var index = Math.Max(0, plans.IndexOf(plan));
        ImGui.AlignTextToFramePadding();
        ImGui.TextUnformatted("Sheet:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(SheetWidth * ImGuiHelpers.GlobalScale);
        ImGui.BeginDisabled(guest || plans.Count < 2);
        if (ImGui.Combo("##mit-sheet", ref index, plans.Select(p => $"{RegionName(p.Region)}: {p.Name}").ToArray(), plans.Count))
        {
            Plugin.Config.MitSheets[MitPlans.Key(zone, region)] = plans[index].Id;
            Plugin.Config.Save();
        }
        ImGui.EndDisabled();
        if (guest && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("The host picks this.");
        ImGui.SameLine();
        MultiplayerUi.DrawLink("Open the sheet", plan.Link);
        ImGui.SameLine();
        ImGuiComponents.HelpMarker($"Required: mitigation or a shield that's on the sheet, and that at least {MitPlan.RequiredFrom:P0} of {RegionName(plan.Region)} clears have up for that hit.\n\n"
            + "Recommended: it helps, but it only heals, fewer groups use it there, or it isn't on the sheet. You never have to press it, and how you heal is up to you.\n\nThe number under a button is how many clears have it up.");
    }

    private static string RegionName(MitRegion region) => region switch { MitRegion.Na => "NA", MitRegion.Eu => "EU", _ => "JP" };

    private void DrawRows(MitPlan plan, IReadOnlyList<KnownHit> known)
    {
        if (!ImGui.BeginTable("##mit-plan", 4, ImGuiTableFlags.RowBg | ImGuiTableFlags.BordersInnerH | ImGuiTableFlags.ScrollY | ImGuiTableFlags.Resizable)) return;
        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Time", ImGuiTableColumnFlags.WidthFixed, 44f * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn("Hit", ImGuiTableColumnFlags.WidthFixed, 150f * ImGuiHelpers.GlobalScale);
        ImGui.TableSetupColumn("Required", ImGuiTableColumnFlags.WidthStretch, 1f);
        ImGui.TableSetupColumn("Recommended", ImGuiTableColumnFlags.WidthStretch, 1f);
        ImGui.TableHeadersRow();
        var given = Given(plan, known);
        var now = Clock();
        var next = true;
        foreach (var (row, at) in plan.Of(scenario!.Name).Select(r => (Row: r, r.In(known)?.At)).Where(r => r.At is not null).OrderBy(r => r.At))
        {
            var lines = row.Lines.Select(l => (Line: l, Press: given.GetValueOrDefault(l))).Where(l => (everyJob || l.Press is not null) && (!onlyMine || l.Press is { } press && press.Seat == own)).ToList();
            if (lines.Count == 0) continue;
            ImGui.TableNextRow();
            if (next && now is { } clock && at > clock)
            {
                ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg1, ImGui.GetColorU32(Next));
                next = false;
            }
            ImGui.TableNextColumn();
            ImGui.TextDisabled($"{(int)at! / 60}:{(int)at % 60:00}");
            ImGui.TableNextColumn();
            ImGui.TextWrapped(row.Hit);
            ImGui.TableNextColumn();
            DrawLines(plan, lines.Where(l => IsRequired(plan, l)));
            ImGui.TableNextColumn();
            DrawLines(plan, lines.Where(l => !IsRequired(plan, l)).OrderBy(l => l.Line.Extra).ThenByDescending(l => l.Line.Clears.In(plan.Region)));
        }
        ImGui.EndTable();
    }

    private static bool IsRequired(MitPlan plan, (MitLine Line, MitPress? Press) line) => line.Press is { } press ? press is { Required: true, Fits: true } : plan.Requires(line.Line);

    private (MitPlan Plan, string Scenario, string Party) givenFor;
    private Dictionary<MitLine, MitPress> given = new(ReferenceEqualityComparer.Instance);

    // Who presses each line, as the bots go by it too.
    private Dictionary<MitLine, MitPress> Given(MitPlan plan, IReadOnlyList<KnownHit> known)
    {
        var key = (plan, scenario!.Name, string.Join(",", party));
        if (key == givenFor) return given;
        givenFor = key;
        given = new(ReferenceEqualityComparer.Instance);
        foreach (var press in MitSchedule.Of(plan, plan.Of(scenario.Name), known, party, CommonStarts.LevelOf(scenario))) given[press.Line] = press;
        return given;
    }

    // Seconds into the scenario's whole run; null outside one.
    private float? Clock()
        => Plugin.Game is { ActiveScenario: { } active } game && ReferenceEquals(active, scenario) ? game.World.Events.Elapsed + (scenario!.StartPoints?.ClockAhead ?? 0f) : null;

    private void DrawLines(MitPlan plan, IEnumerable<(MitLine Line, MitPress? Press)> lines)
    {
        var size = IconSize * ImGuiHelpers.GlobalScale;
        var right = ImGui.GetCursorScreenPos().X + ImGui.GetContentRegionAvail().X;
        var first = true;
        foreach (var (line, press) in lines)
        {
            if (!first)
            {
                ImGui.SameLine();
                if (ImGui.GetCursorScreenPos().X + size > right) ImGui.NewLine();
            }
            first = false;
            DrawLine(plan, line, press, size);
        }
    }

    private static void Under(string text, float size, Vector4 color)
    {
        ImGui.SetCursorPosX(ImGui.GetCursorPosX() + MathF.Max(0f, (size - ImGui.CalcTextSize(text).X) / 2f));
        ImGui.TextColored(color, text);
    }

    private void DrawLine(MitPlan plan, MitLine line, MitPress? press, float size)
    {
        var action = MitButton.AtLevel(line.Button.IconAction((byte)(press?.Job ?? 0)), CommonStarts.LevelOf(scenario!));
        var share = line.Clears.In(plan.Region);
        ImGui.BeginGroup();
        ImGui.Image(Plugin.TextureProvider.GetFromGameIcon(new GameIconLookup(Natives.Data.Action(action)?.Icon ?? 0)).GetWrapOrEmpty().Handle, new Vector2(size),
            Vector2.Zero, Vector2.One, new Vector4(1f, 1f, 1f, line.Extra || press is { StillUp: true } ? 0.65f : 1f));
        if (press?.Seat == own && own is not null) ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(), ImGui.GetColorU32(Mine), 4f, ImDrawFlags.None, 2f * ImGuiHelpers.GlobalScale);
        Under(press is { } theirs ? SettingsGrid.RoleLabel(theirs.Seat) : "", size, press?.Seat == own && own is not null ? Mine : ImGui.GetStyle().Colors[(int)ImGuiCol.Text]);
        Under(float.IsNaN(share) ? "" : $"{share:P0}".Replace(" ", ""), size, ImGui.GetStyle().Colors[(int)ImGuiCol.TextDisabled]);
        ImGui.EndGroup();
        if (!ImGui.IsItemHovered()) return;
        var by = press is { } holder ? $"{SettingsGrid.RoleLabel(holder.Seat)}, {OfflineLoadouts.JobName((byte)holder.Job)}" : "Nobody in your party has it.";
        var when = press is { StillUp: true } ? "Still up from an earlier hit, so there is nothing to press." : line.Button.IsHeal ? "Heals the party back up after the hit." : $"Usually pressed about {MathF.Max(1f, MathF.Round(line.Early)):0} s before the hit.";
        var clears = float.IsNaN(share) ? "" : $"\n{share:P0} of {RegionName(plan.Region)} clears have it up here.";
        ImGui.SetTooltip($"{Natives.Data.ActionName(action)}\n{by}\n{when}{clears}{(line.Extra ? "\nNot on this sheet." : "")}");
    }
}

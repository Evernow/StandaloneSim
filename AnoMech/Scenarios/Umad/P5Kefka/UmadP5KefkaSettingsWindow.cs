using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Umad.P5Celestriad;
using AnoMech.Scenarios.Umad.P5Exaflares;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Forsaken;
using AnoMech.Scenarios.Umad.P5Orchestra;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Umad.P5Kefka;

// Only the rows of the mechanics the run comes to. What a single seat carries is in DrawPerPlayer for a
// host, and at the top of its mechanic for someone playing alone with bots.
public sealed class UmadP5KefkaSettingsWindow
{
    private static readonly string[] MeleeLabels = ["M1", "M2"];

    public UmadP5KefkaStateOverrides Overrides { get; } = new();

    // Which seat the per-player rows are showing. UI state only; never broadcast.
    private PartyRole editingSeat = PartyRole.MainTank;

    private sealed record Mechanic(UmadP5Part Part, Action Reset, Func<IEnumerable<string>> Forced, Action? Draw = null, Action<PartyRole>? DrawSeat = null, IPerRoleSetting? Seats = null, Action? ForgetMine = null);

    private List<Mechanic> Mechanics() => new Mechanic[]
    {
        new(UmadP5Part.Flood, () => UmadP5FloodSettings.Reset(Overrides.Flood), () => UmadP5FloodSettings.Forced(Overrides.Flood), () => UmadP5FloodSettings.Draw(Overrides.Flood)),
        Orchestra(UmadP5Part.OrchestraOne, Overrides.Orchestra1),
        new(UmadP5Part.Celestriad, () => UmadP5CelestriadSettings.Reset(Overrides.Celestriad), () => UmadP5CelestriadSettings.Forced(Overrides.Celestriad),
            () => UmadP5CelestriadSettings.Draw(Overrides.Celestriad), seat => UmadP5CelestriadSettings.DrawDebuff(Overrides.Celestriad, seat), Overrides.Celestriad.Debuff, () => Overrides.Celestriad.Debuff.Mine = null),
        new(UmadP5Part.Exaflares, () => UmadP5ExaflaresSettings.Reset(Overrides.Exaflares), () => UmadP5ExaflaresSettings.Forced(Overrides.Exaflares), () => UmadP5ExaflaresSettings.Draw(Overrides.Exaflares)),
        Orchestra(UmadP5Part.OrchestraTwo, Overrides.Orchestra2),
        new(UmadP5Part.Forsaken, () => UmadP5ForsakenSettings.Reset(Overrides.Forsaken), () => UmadP5ForsakenSettings.Forced(Overrides.Forsaken), () => UmadP5ForsakenSettings.Draw(Overrides.Forsaken)),
    }.Where(mechanic => Overrides.Plays(mechanic.Part)).ToList();

    private static Mechanic Orchestra(UmadP5Part part, UmadP5OrchestraStateOverrides its)
        => new(part, () => { }, () => UmadP5OrchestraSettings.Forced(its), DrawSeat: seat => UmadP5OrchestraSettings.Draw(its, seat), Seats: its.Holy, ForgetMine: () => its.Holy.Mine = null);

    public bool HasPerPlayerRows => Mechanics().Any(mechanic => mechanic.DrawSeat is not null);

    public void Draw()
    {
        var alone = !PerRole.SeatsActive;
        var mechanics = Mechanics().Where(mechanic => mechanic.Draw is not null || alone).ToList();
        if (ImGui.Button("Auto"))
        {
            foreach (var mechanic in mechanics)
            {
                mechanic.Reset();
                if (alone) mechanic.ForgetMine?.Invoke();
            }
            Overrides.MeleeDpsBLimitBreaks = false;
        }
        if (!SettingsGrid.Begin("##umadp5kefka")) return;
        SettingsGrid.FightOnlyNote();
        if (Overrides.Plays(UmadP5Part.Forsaken)) Overrides.MeleeDpsBLimitBreaks = Pick("Enrage LB3:", MeleeLabels, Overrides.MeleeDpsBLimitBreaks);
        foreach (var mechanic in mechanics)
        {
            ImGui.PushID((int)mechanic.Part);
            if (mechanics.Count > 1) SettingsGrid.Section(UmadP5KefkaPractice.Of(mechanic.Part).Label);
            if (alone) mechanic.DrawSeat?.Invoke(editingSeat);
            mechanic.Draw?.Invoke();
            ImGui.PopID();
        }
        SettingsGrid.End();
    }

    public void DrawPerPlayer()
    {
        var mechanics = Mechanics().Where(mechanic => mechanic.DrawSeat is not null).ToList();
        if (ImGui.Button("Auto"))
            foreach (var mechanic in mechanics) mechanic.Seats?.Clear();
        if (SettingsGrid.Begin("##umadp5kefkaplayers"))
        {
            editingSeat = SettingsGrid.SeatRow("##kefkaseat", editingSeat);
            foreach (var mechanic in mechanics)
            {
                ImGui.PushID((int)mechanic.Part);
                if (mechanics.Count > 1) SettingsGrid.Section(UmadP5KefkaPractice.Of(mechanic.Part).Label);
                mechanic.DrawSeat!(editingSeat);
                if (mechanic.Seats is { } seats) SettingsGrid.ForcedRecapRow("Set:", seats);
                ImGui.PopID();
            }
            SettingsGrid.End();
        }
        SettingsGrid.ConflictRows(Overrides.Validate());
    }

    private static bool Pick(string label, string[] options, bool second)
    {
        SettingsGrid.Row(label);
        if (ImGui.RadioButton($"{options[0]}##{label}", !second)) second = false;
        ImGui.SameLine();
        if (ImGui.RadioButton($"{options[1]}##{label}", second)) second = true;
        return second;
    }

    // The lobby's read-only lines.
    public List<string> Summary()
    {
        var lines = new List<string> { Overrides.RunInWords() };
        if (Overrides.Plays(UmadP5Part.Forsaken)) lines.Add($"Enrage LB3: {MeleeLabels[Overrides.MeleeDpsBLimitBreaks ? 1 : 0]}");
        foreach (var mechanic in Mechanics())
            if (string.Join(", ", mechanic.Forced()) is { Length: > 0 } forced) lines.Add($"{UmadP5KefkaPractice.Of(mechanic.Part).Label}: {forced}");
        return lines;
    }
}

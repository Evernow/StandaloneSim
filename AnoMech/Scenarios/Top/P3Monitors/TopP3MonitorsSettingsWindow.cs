using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Top.P3Monitors;

public sealed class TopP3MonitorsSettingsWindow
{
    public TopP3MonitorsStateOverrides Overrides { get; } = new();

    // Which seat the per-player rows are showing. UI state only; never broadcast.
    private PartyRole editingSeat = PartyRole.MainTank;

    // Solo, the player's own pick sits in this panel; a host assigns seats from the Multiplayer
    // window.
    public void Draw()
    {
        var solo = !PerRole.SeatsActive;
        if (ImGui.Button("Auto"))
        {
            Overrides.BossSide = null;
            if (solo) Overrides.Monitor.Mine = null;
        }
        if (SettingsGrid.Begin("##p3monitors"))
        {
            DrawBossSide();
            if (solo) DrawMonitor();
            SettingsGrid.End();
        }
    }

    public void DrawPerPlayer()
    {
        if (ImGui.Button("Auto")) Overrides.Monitor.Clear();
        if (SettingsGrid.Begin("##p3monitorsplayers"))
        {
            editingSeat = SettingsGrid.SeatRow("##monitorsseat", editingSeat);
            DrawMonitor();
            SettingsGrid.ForcedRecapRow("Monitors set:", Overrides.Monitor);
            SettingsGrid.End();
        }
        SettingsGrid.ConflictRows(Overrides.Validate());
    }

    private void DrawBossSide()
    {
        var v = Overrides.BossSide;
        SettingsGrid.Row("Omega's monitor:");
        if (ImGui.RadioButton("Auto##omegamon", v == null)) Overrides.BossSide = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("Left (west)##omegamon", v == MonitorCleave.Left)) Overrides.BossSide = MonitorCleave.Left;
        ImGui.SameLine();
        if (ImGui.RadioButton("Right (east)##omegamon", v == MonitorCleave.Right)) Overrides.BossSide = MonitorCleave.Right;
    }

    private void DrawMonitor()
    {
        var m = Overrides.Monitor.Effective(editingSeat);
        SettingsGrid.PlayerRow("monitor:");
        if (ImGui.RadioButton("Auto##mon", m == null))  Overrides.Monitor.Set(editingSeat, null);
        ImGui.SameLine();
        if (ImGui.RadioButton("Yes##mon",  m == true))  Overrides.Monitor.Set(editingSeat, true);
        ImGui.SameLine();
        if (ImGui.RadioButton("No##mon",   m == false)) Overrides.Monitor.Set(editingSeat, false);
    }
}

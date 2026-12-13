using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Top.P3Intermission;

public sealed class TopP3IntermissionSettingsWindow
{
    public TopP3IntermissionStateOverrides Overrides { get; } = new();

    // Which seat the per-player rows are showing. UI state only; never broadcast.
    private PartyRole editingSeat = PartyRole.MainTank;

    // Solo, the player's own pick sits in this panel; a host assigns seats from the Multiplayer
    // window.
    public void Draw()
    {
        var solo = !PerRole.SeatsActive;
        if (ImGui.Button("Auto"))
        {
            Overrides.Hands = null;
            if (solo) Overrides.Debuff.Mine = null;
        }
        if (SettingsGrid.Begin("##p3intermission"))
        {
            DrawHands();
            if (solo) DrawDebuff();
            SettingsGrid.End();
        }
    }

    public void DrawPerPlayer()
    {
        if (ImGui.Button("Auto")) Overrides.Debuff.Clear();
        if (SettingsGrid.Begin("##p3intermissionplayers"))
        {
            editingSeat = SettingsGrid.SeatRow("##p3iseat", editingSeat);
            DrawDebuff();
            SettingsGrid.ForcedRecapRow("Debuffs set:", Overrides.Debuff);
            SettingsGrid.End();
        }
        SettingsGrid.ConflictRows(Overrides.Validate());
    }

    private void DrawHands()
    {
        var v = Overrides.Hands;
        SettingsGrid.Row("First hands:");
        if (ImGui.RadioButton("Auto##p3ihands",       v == null))              Overrides.Hands = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("N / SE / SW##p3ihands", v == FirstHands.North)) Overrides.Hands = FirstHands.North;
        ImGui.SameLine();
        if (ImGui.RadioButton("NE / S / NW##p3ihands", v == FirstHands.South)) Overrides.Hands = FirstHands.South;
    }

    private void DrawDebuff()
    {
        var d = Overrides.Debuff.Effective(editingSeat);
        SettingsGrid.PlayerRow("debuff:");
        if (ImGui.RadioButton("Auto##p3idebuff",      d == null))                SetDebuff(null);
        ImGui.SameLine();
        if (ImGui.RadioButton("Spread##p3idebuff",    d == SniperDebuff.Spread)) SetDebuff(SniperDebuff.Spread);
        ImGui.SameLine();
        if (ImGui.RadioButton("Stack##p3idebuff",     d == SniperDebuff.Stack))  SetDebuff(SniperDebuff.Stack);
        ImGui.SameLine();
        if (ImGui.RadioButton("No debuff##p3idebuff", d == SniperDebuff.None))   SetDebuff(SniperDebuff.None);
    }

    private void SetDebuff(SniperDebuff? value) => Overrides.Debuff.Set(editingSeat, value);
}

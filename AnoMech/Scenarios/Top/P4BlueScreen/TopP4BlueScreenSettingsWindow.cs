using AnoMech.Core.Game.Party;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Top.P4BlueScreen;

public sealed class TopP4BlueScreenSettingsWindow
{
    public TopP4BlueScreenStateOverrides Overrides { get; } = new();

    public void Draw()
    {
        if (ImGui.Button("Auto")) ResetAll();
        if (SettingsGrid.Begin("##p4bluescreen"))
        {
            SettingsGrid.FightOnlyNote();
            Overrides.FirstStacks = DrawStacks("Wave Cannon 1 stacks:", "##p4stacks1", Overrides.FirstStacks);
            Overrides.SecondStacks = DrawStacks("Wave Cannon 2 stacks:", "##p4stacks2", Overrides.SecondStacks);
            Overrides.ThirdStacks = DrawStacks("Wave Cannon 3 stacks:", "##p4stacks3", Overrides.ThirdStacks);
            DrawMeleeLimitBreakBy();
            DrawMeleeLimitBreakTiming();
            SettingsGrid.End();
        }
    }

    private void ResetAll()
    {
        Overrides.FirstStacks = null;
        Overrides.SecondStacks = null;
        Overrides.ThirdStacks = null;
        Overrides.MeleeLimitBreakBy = null;
        Overrides.MeleeLimitBreakTiming = null;
    }

    private static StackSplit? DrawStacks(string label, string id, StackSplit? value)
    {
        SettingsGrid.Row(label);
        if (ImGui.RadioButton($"Auto{id}", value == null)) value = null;
        ImGui.SameLine();
        if (ImGui.RadioButton($"One per side{id}", value == StackSplit.OnePerSide)) value = StackSplit.OnePerSide;
        ImGui.SameLine();
        if (ImGui.RadioButton($"Both on one side (flex){id}", value == StackSplit.OneSide)) value = StackSplit.OneSide;
        return value;
    }

    private void DrawMeleeLimitBreakBy()
    {
        var v = Overrides.MeleeLimitBreakBy;
        SettingsGrid.Row("Melee LB3:");
        if (ImGui.RadioButton("Auto (NIN = MNK > DRG > VPR > SAM > RPR)##p4lb", v == null)) Overrides.MeleeLimitBreakBy = null;
        foreach (var melee in new[] { PartyRole.MeleeDpsA, PartyRole.MeleeDpsB })
        {
            ImGui.SameLine();
            if (ImGui.RadioButton($"{SettingsGrid.RoleLabel(melee)}##p4lb", v == melee)) Overrides.MeleeLimitBreakBy = melee;
        }
    }

    private void DrawMeleeLimitBreakTiming()
    {
        var v = Overrides.MeleeLimitBreakTiming;
        SettingsGrid.Row("Melee LB3 timing:");
        if (ImGui.RadioButton("Phase start (guide)##p4lbtime", v is null or LimitBreakTiming.PhaseStart)) Overrides.MeleeLimitBreakTiming = null;
        ImGui.SameLine();
        if (ImGui.RadioButton("During Blue Screen##p4lbtime", v == LimitBreakTiming.BlueScreen)) Overrides.MeleeLimitBreakTiming = LimitBreakTiming.BlueScreen;
        ImGui.SameLine();
        if (ImGui.RadioButton("Off##p4lbtime", v == LimitBreakTiming.Off)) Overrides.MeleeLimitBreakTiming = LimitBreakTiming.Off;
    }
}

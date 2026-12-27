using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios.Fru.P5FulgentBlade;
using AnoMech.Scenarios.Fru.P5ParadiseRegained;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Fru.P5Pandora;

// Only the rows of the rounds and limit breaks the run comes to.
public sealed class FruP5PandoraSettingsWindow
{
    private static readonly string[] TankLabels = ["MT", "OT"];
    private static readonly string[] MeleeLabels = ["M1", "M2"];

    public FruP5PandoraStateOverrides Overrides { get; } = new();

    private sealed record Round(string Label, Action Draw, Action Reset, Func<IEnumerable<string>> Forced);

    private IReadOnlyList<Round> Rounds()
    {
        var rounds = new List<(P5Practice Part, Round Round)>();
        for (var i = 0; i < FruP5PandoraState.FulgentBladeParts.Count; i++)
        {
            var (part, its) = (FruP5PandoraState.FulgentBladeParts[i], Overrides.FulgentBlade(i));
            rounds.Add((part, new Round(FruP5PandoraPractice.Of(part).Label, () => FruP5FulgentBladeSettings.Draw(its), () => FruP5FulgentBladeSettings.Reset(its), () => FruP5FulgentBladeSettings.Forced(its))));
        }
        for (var i = 0; i < FruP5PandoraState.ParadiseRegainedParts.Count; i++)
        {
            var (part, its) = (FruP5PandoraState.ParadiseRegainedParts[i], Overrides.ParadiseRegained(i));
            rounds.Add((part, new Round(FruP5PandoraPractice.Of(part).Label, () => FruP5ParadiseRegainedSettings.Draw(its), () => FruP5ParadiseRegainedSettings.Reset(its), () => FruP5ParadiseRegainedSettings.Forced(its))));
        }
        return rounds.Where(r => Overrides.Plays(r.Part)).OrderBy(r => r.Part).Select(r => r.Round).ToList();
    }

    public void Draw()
    {
        var rounds = Rounds();
        if (ImGui.Button("Auto"))
        {
            foreach (var round in rounds) round.Reset();
            Overrides.OffTankLimitBreaks = Overrides.MeleeDpsBLimitBreaks = false;
        }
        if (!SettingsGrid.Begin("##frup5pandora")) return;
        SettingsGrid.FightOnlyNote();
        if (Overrides.Plays(P5Practice.PandorasBox)) Overrides.OffTankLimitBreaks = Pick("Pandora's Box LB3:", TankLabels, Overrides.OffTankLimitBreaks);
        if (Overrides.Plays(P5Practice.ParadiseLost)) Overrides.MeleeDpsBLimitBreaks = Pick("Enrage LB3:", MeleeLabels, Overrides.MeleeDpsBLimitBreaks);
        foreach (var round in rounds)
        {
            ImGui.PushID(round.Label);
            if (rounds.Count > 1) SettingsGrid.Section(round.Label);
            round.Draw();
            ImGui.PopID();
        }
        SettingsGrid.End();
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
        if (Overrides.Plays(P5Practice.PandorasBox)) lines.Add($"Pandora's Box LB3: {TankLabels[Overrides.OffTankLimitBreaks ? 1 : 0]}");
        if (Overrides.Plays(P5Practice.ParadiseLost)) lines.Add($"Enrage LB3: {MeleeLabels[Overrides.MeleeDpsBLimitBreaks ? 1 : 0]}");
        foreach (var round in Rounds())
            if (string.Join(", ", round.Forced()) is { Length: > 0 } forced) lines.Add($"{round.Label}: {forced}");
        return lines;
    }
}

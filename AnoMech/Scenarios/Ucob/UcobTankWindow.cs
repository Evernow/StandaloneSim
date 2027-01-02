using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Review;
using AnoMech.Core.Scenarios;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.Ucob;

// A strat that says how its groups' tanks usually play the phase.
public interface IUcobStrat
{
    IReadOnlyList<TankWay> Tanks { get; }
}

// What the bot tanks do for each tankbuster the run comes to, below the rows for its rolls.
public sealed class UcobTankWindow(UcobTankPicks picked, IReadOnlyList<TankStretch> stretches, (float From, float Until)? part = null, UcobDuty? duty = null)
{
    private readonly (float From, float Until) played = part ?? UcobTanks.WholePhase;

    private UcobDuty? PlayedDuty => duty?.IsPlayedIn(played) == true ? duty : null;

    public void Draw()
    {
        if (SettingsGrid.Strat is not IUcobStrat strat) return;
        ImGui.Separator();
        ImGui.TextUnformatted("What the bots do:");
        if (!SettingsGrid.Begin("##ucobtanks")) return;
        var ways = UcobTanks.Of(picked, stretches, strat.Tanks, played).Ways;
        for (var i = 0; i < stretches.Count; i++)
        {
            if (!stretches[i].IsPlayedIn(played)) continue;
            var before = ways.Take(i).ToList();
            picked[i] = SettingsGrid.BotPlan($"{stretches[i].Label}:", [.. stretches[i].Ways.Select(way => (way, stretches[i].Name(way), RuledOut(before, way)))],
                UcobTanks.Usual(stretches, strat.Tanks, before, played), picked[i]);
        }
        if (PlayedDuty is { } asked) picked.Duty = SettingsGrid.BotPlan(asked.Label, [.. asked.Seats.Select(seat => (seat, Voice.ShortName(seat), (string?)null))], asked.Usual, picked.Duty);
        SettingsGrid.End();
    }

    // The lobby's read-only lines, with the plan in full: it's what a guest who tanks goes by.
    public IReadOnlyList<string> Summary()
    {
        var lines = new List<string>();
        if (picked is IStartPoints starts) lines.Add(starts.RunInWords());
        if (SettingsGrid.Strat is not IUcobStrat strat) return lines;
        var ways = UcobTanks.Of(picked, stretches, strat.Tanks, played).Ways;
        lines.AddRange(stretches.Select((stretch, i) => (Stretch: stretch, Way: ways[i])).Where(s => s.Stretch.IsPlayedIn(played)).Select(s => $"{s.Stretch.Label}: {s.Stretch.Name(s.Way)}"));
        if (PlayedDuty is { } asked) lines.Add($"{asked.Label} {Voice.ShortName(asked.Seat(picked))}");
        return lines;
    }

    private string? RuledOut(IReadOnlyList<TankWay> before, TankWay way)
        => UcobTanks.IsPossible(stretches, before, way, played) ? null : $"{(way == TankWay.MainTank ? "MT" : "OT")} was already invulnerable for an earlier one, and it isn't back up by then.";
}

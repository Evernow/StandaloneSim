using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Scenarios;
using AnoMech.Scenarios;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Scenarios.Fru.P1Fatebreaker;

// How the bot tanks take his tank busters, below the rows for his rolls.
public sealed class FruP1FatebreakerSettingsWindow
{
    private const string FirstTrail = "First Powder Mark Trail:", SecondTrail = "Second Powder Mark Trail:", SecondMark = "Second Burn Mark:";
    private static readonly IReadOnlyList<(P1SecondMark, string, string?)> SecondMarks = [(P1SecondMark.Apart, "Tanks apart", null), (P1SecondMark.Together, "Tanks together, with cooldowns", null)];

    public FruP1FatebreakerSettings Picked { get; } = new();

    // The first one always counts: it decides who has him in the parts after it.
    private bool PlaysTheSecond => Picked.Plays(P1Practice.LastTowers);

    private static string Way(P1Trail trail, PartyRole on)
    {
        var (tank, other) = on == MainTank ? ("MT", "OT") : ("OT", "MT");
        return trail switch
        {
            P1Trail.InvulnerableAndKeepsHim => $"{tank} invulns and keeps him",
            P1Trail.InvulnerableThenSwap => $"{tank} invulns, {other} provokes",
            _ => $"{tank} mitigates, {other} provokes",
        };
    }

    public void Draw()
    {
        if (SettingsGrid.Strat is not FruP1FatebreakerMovementAi strat) return;
        ImGui.Separator();
        ImGui.TextUnformatted("Tank busters (what the bot tanks do):");
        if (!SettingsGrid.Begin("##frup1tanks")) return;
        P1Trail[] ways = [P1Trail.InvulnerableAndKeepsHim, P1Trail.MitigatedThenSwap, P1Trail.InvulnerableThenSwap];
        Picked.FirstTrail = SettingsGrid.BotPlan(FirstTrail, ways.Select(w => (w, Way(w, MainTank), (string?)null)).ToList(), strat.FirstTrailAsUsual, Picked.FirstTrail);
        var plan = FruP1TankPlan.Of(Picked, strat);
        if (PlaysTheSecond)
            Picked.SecondTrail = SettingsGrid.BotPlan(SecondTrail,
                ways.Select(w => (w, Way(w, plan.HasHimBetween), FruP1TankPlan.Allows(plan.First, w) ? null : "MT was already invulnerable for the first one, and it isn't back up by then.")).ToList(),
                FruP1TankPlan.SecondAsUsual(plan.First), Picked.SecondTrail);
        if (PlaysTheSecond && strat.SharesTheSecondMark) Picked.SecondMark = SettingsGrid.BotPlan(SecondMark, SecondMarks, P1SecondMark.Apart, Picked.SecondMark);
        SettingsGrid.End();
    }

    // The lobby's read-only lines, with the plan in full: it's what a guest who tanks goes by.
    public IReadOnlyList<string> Summary()
    {
        var lines = new List<string> { ((IStartPoints)Picked).RunInWords() };
        if (SettingsGrid.Strat is not FruP1FatebreakerMovementAi strat) return lines;
        var plan = FruP1TankPlan.Of(Picked, strat);
        lines.Add($"{FirstTrail} {Way(plan.First, MainTank)}");
        if (!PlaysTheSecond) return lines;
        lines.Add($"{SecondTrail} {Way(plan.Second, plan.HasHimBetween)}");
        if (strat.SharesTheSecondMark) lines.Add($"{SecondMark} {SecondMarks[plan.TogetherForTheSecondMark ? 1 : 0].Item2}");
        return lines;
    }
}

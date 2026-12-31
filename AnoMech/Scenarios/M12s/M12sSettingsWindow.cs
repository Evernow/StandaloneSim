using System;
using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Scenarios;
using AnoMech.Windows.ScenarioSettings;
using Dalamud.Bindings.ImGui;

namespace AnoMech.Scenarios.M12s;

// How the bots play what groups have more than one way for, below the rows for the rolls.
public sealed class M12sSettingsWindow(M12sPart wholePhase)
{
    private static readonly IReadOnlyList<(MortalSlayerPlan, string, string?)> MortalSlayers =
        [(MortalSlayerPlan.Roles, "Mortal Roles", null), (MortalSlayerPlan.Priority, "Priority, sides swap", null)];

    private static readonly IReadOnlyList<(Act1BusterPlan, string, string?)> Act1Busters =
        [(Act1BusterPlan.BothInvulnerable, "Together, both invuln", null), (Act1BusterPlan.OneInvulnerable, "Together, MT invulns", null), (Act1BusterPlan.Mitigated, "Together, both mitigate", null), (Act1BusterPlan.Apart, "Apart, both mitigate", null)];

    private static readonly IReadOnlyList<(Replication1Plan, string, string?)> Replications1 =
        [(Replication1Plan.TrueNorth, "DN", null), (Replication1Plan.CloneRelative, "Clone Relative", null), (Replication1Plan.Static, "Static", null), (Replication1Plan.Zenith, "Zenith", null), (Replication1Plan.Fixed, "Nukemaru", null)];

    private static readonly IReadOnlyList<(Replication2Plan, string, string?)> Replications2 =
        [(Replication2Plan.TrueNorth, "DN (Clone Zone)", null), (Replication2Plan.BananaCodex, "Banana Codex", null), (Replication2Plan.Ushiko, "Ushiko", null)];

    private static readonly IReadOnlyList<(IdyllicDreamPlan, string, string?)> IdyllicDreams =
    [
        (IdyllicDreamPlan.TrueNorthUptime, "DN uptime", null), (IdyllicDreamPlan.TrueNorth, "DN", null), (IdyllicDreamPlan.CaroUptime, "Caro uptime", null),
        (IdyllicDreamPlan.Caro, "Caro", null), (IdyllicDreamPlan.OneAce, "One Ace", null),
    ];

    private static readonly string[] Sobats = ["Double Sobat 1:", "Double Sobat 2:", "Double Sobat 3:"];

    public M12sSettings Picked { get; } = new() { Part = wholePhase };

    public void Draw()
    {
        if (SettingsGrid.Strat is not M12sStrat strat) return;
        var usual = strat.AsUsual;
        ImGui.Separator();
        ImGui.TextUnformatted("How the bots play it:");
        if (!SettingsGrid.Begin("##m12splans")) return;
        if (PlaysMortalSlayer) Picked.MortalSlayer = SettingsGrid.BotPlan("Mortal Slayer:", MortalSlayers, usual.MortalSlayer, Picked.MortalSlayer);
        if (Picked.Plays(M12sPart.Act1)) Picked.Act1Busters = SettingsGrid.BotPlan("Act 1 tankbusters:", Act1Busters, usual.Act1Busters, Picked.Act1Busters);
        if (Picked.Plays(M12sPart.Act3)) Picked.Heads = SettingsGrid.BotPlan("Act 3 tankbusters:", HeadsWays(Picked.Plays(M12sPart.Act1) ? Picked.Act1Busters ?? usual.Act1Busters : Act1BusterPlan.Mitigated), M12sPlans.HeadsOf(new M12sSettings { Act1Busters = Picked.Act1Busters }, usual), Picked.Heads);
        if (Picked.Plays(M12sPart.Replication1)) Picked.Replication1Way = SettingsGrid.BotPlan("Replication 1:", Replications1, usual.Replication1, Picked.Replication1Way);
        if (Picked.Plays(M12sPart.Replication2)) Picked.Replication2Way = SettingsGrid.BotPlan("Replication 2:", Replications2, usual.Replication2, Picked.Replication2Way);
        if (PlaysIdyllicDream) Picked.IdyllicDreamWay = SettingsGrid.BotPlan("Idyllic Dream:", IdyllicDreams, usual.IdyllicDream, Picked.IdyllicDreamWay);
        if (PlaysSobat(0)) Picked.FirstSobat = SettingsGrid.BotPlan(Sobats[0], SobatWays(FirstSobatByTheJobs(usual), null), SobatPlan.ByTheJobs, Picked.FirstSobat);
        if (PlaysSobat(1)) Picked.SecondSobat = SettingsGrid.BotPlan(Sobats[1], SobatWays("The other tank invulns", PlaysSobat(0) ? Picked.FirstSobat : null), SobatPlan.ByTheJobs, Picked.SecondSobat);
        if (PlaysSobat(2)) Picked.ThirdSobat = SettingsGrid.BotPlan(Sobats[2], SobatWays("Same tank as the first (shared if PLD)", PlaysSobat(1) ? Picked.SecondSobat : null), SobatPlan.ByTheJobs, Picked.ThirdSobat);
        SettingsGrid.End();
    }

    // The lobby's read-only lines, with the plans in full: they're what a guest goes by.
    public IReadOnlyList<string> Summary()
    {
        var lines = new List<string> { ((IStartPoints)Picked).RunInWords() };
        if (SettingsGrid.Strat is not M12sStrat strat) return lines;
        var usual = strat.AsUsual;
        if (PlaysMortalSlayer) lines.Add($"Mortal Slayer: {Named(MortalSlayers, Picked.MortalSlayer ?? usual.MortalSlayer)}");
        if (Picked.Plays(M12sPart.Act1)) lines.Add($"Act 1 tankbusters: {Named(Act1Busters, Picked.Act1Busters ?? usual.Act1Busters)}");
        if (Picked.Plays(M12sPart.Act3)) lines.Add($"Act 3 tankbusters: {Named(HeadsWays(Act1BusterPlan.Mitigated), M12sPlans.HeadsOf(Picked, usual))}");
        if (Picked.Plays(M12sPart.Replication1)) lines.Add($"Replication 1: {Named(Replications1, Picked.Replication1Way ?? usual.Replication1)}");
        if (Picked.Plays(M12sPart.Replication2)) lines.Add($"Replication 2: {Named(Replications2, Picked.Replication2Way ?? usual.Replication2)}");
        if (PlaysIdyllicDream) lines.Add($"Idyllic Dream: {Named(IdyllicDreams, Picked.IdyllicDreamWay ?? usual.IdyllicDream)}");
        if (PlaysSobat(0)) lines.Add($"{Sobats[0]} {Named(SobatWays(FirstSobatByTheJobs(usual), null), Picked.FirstSobat ?? SobatPlan.ByTheJobs)}");
        if (PlaysSobat(1)) lines.Add($"{Sobats[1]} {Named(SobatWays("The other tank invulns", null), Picked.SecondSobat ?? SobatPlan.ByTheJobs)}");
        if (PlaysSobat(2)) lines.Add($"{Sobats[2]} {Named(SobatWays("Same tank as the first (shared if PLD)", null), Picked.ThirdSobat ?? SobatPlan.ByTheJobs)}");
        return lines;
    }

    private bool PlaysMortalSlayer => Picked.Plays(M12sPart.MortalSlayer) || Picked.Plays(M12sPart.SecondMortalSlayer);
    private bool PlaysIdyllicDream => Picked.Plays(M12sPart.IdyllicDream) || Picked.Plays(M12sPart.IdyllicTowers);

    private static string FirstSobatByTheJobs(M12sPlans usual) => usual.DarkKnightsGoBeforeGunbreakers ? "First of WAR, DRK, GNB, PLD invulns" : "First of WAR, GNB, DRK, PLD invulns";

    private bool PlaysSobat(int which) => Picked.Plays(which switch { 0 => M12sPart.Replication1, 1 => M12sPart.MutatingCells, _ => M12sPart.ArcadianHell });

    private static string Named<T>(IReadOnlyList<(T Way, string Label, string? RuledOut)> ways, T picked) where T : struct, Enum => ways.First(w => w.Way.Equals(picked)).Label;

    private static IReadOnlyList<(HeadsPlan, string, string?)> HeadsWays(Act1BusterPlan before)
    {
        string? RuledOut(HeadsPlan plan) => M12sPlans.IsPossibleAfter(before, plan) ? null
            : $"{(before == Act1BusterPlan.BothInvulnerable ? "Both tanks are" : "MT is")} invulnerable for Act 1's tankbusters, and it isn't back up by then.";
        (HeadsPlan, string, string?) Way(HeadsPlan plan, string label) => (plan, label, RuledOut(plan));
        return
        [
            Way(HeadsPlan.RunInBothInvulnerable, "Run in, both invuln"), Way(HeadsPlan.RunInMainTankInvulnerable, "Run in, MT invulns"), Way(HeadsPlan.RunInOffTankInvulnerable, "Run in, OT invulns"),
            Way(HeadsPlan.RunInMitigated, "Run in, both mitigate"), Way(HeadsPlan.StayOutInvulnerable, "Stay out, both invuln"),
        ];
    }

    private static IReadOnlyList<(SobatPlan, string, string?)> SobatWays(string byTheJobs, SobatPlan? before)
    {
        string? RuledOut(SobatPlan plan, string tank) => before is { } taken && !M12sPlans.IsPossibleAfter(taken, plan) ? $"{tank} was already invulnerable for the one before, and it isn't back up by then." : null;
        return
        [
            (SobatPlan.ByTheJobs, byTheJobs, null), (SobatPlan.MainTank, "MT invulns", RuledOut(SobatPlan.MainTank, "MT")),
            (SobatPlan.OffTank, "OT invulns", RuledOut(SobatPlan.OffTank, "OT")), (SobatPlan.Both, "Both tanks share it", null),
        ];
    }
}

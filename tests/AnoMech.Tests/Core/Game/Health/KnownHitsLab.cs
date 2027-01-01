using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// Writes each scenario's KnownHits, off runs that nobody dies in: one text file a scenario, for one <Family>Hits.cs.
// dotnet test ... -- TestRunParameters.Parameter(name=\"Scenario\", value=\"AnoMech.Scenarios.Fru...\")
[Explicit]
public class KnownHitsLab
{
    [Test]
    public void Write()
    {
        var name = Environment.GetEnvironmentVariable("LAB_SCENARIO")!;
        var outTo = Environment.GetEnvironmentVariable("LAB_OUT")!;
        var type = Type.GetType(name + ", AnoMech")!;
        var seeds = int.Parse(Environment.GetEnvironmentVariable("LAB_SEEDS") ?? "8");
        var all = new List<(int Seed, float At, uint Action, int Struck, bool TanksOnly, float Lead)>();
        for (var seed = 1; seed <= seeds; seed++)
        {
            var hits = new List<(float At, uint Action, PartyRole Who, float Lead)>();
            var decided = new Dictionary<(SimCharacter, uint), float>();
            var hooked = false;
            ScenarioRun.Execute(type, 0, seed, new ScenarioRunOptions
            {
                UserActionsEnabled = true, WriteArtifactsOnFailure = false, GodMode = true, Configure = c => c.MitPlanMode = MitPlanMode.Flexible,
                Probe = p =>
                {
                    if (hooked || p.World.Party.Health is not { } health) return;
                    hooked = true;
                    health.Decided += (who, action) => decided[(who, action)] = p.World.Events.Elapsed;
                    health.Taken += h => { if (h.ActionId != 0 && h.Raw > 0) hits.Add((p.World.Events.Elapsed, h.ActionId, ((ISimPartyMember)h.Who).Role, p.World.Events.Elapsed - decided.GetValueOrDefault((h.Who, h.ActionId), p.World.Events.Elapsed))); };
                },
            });
            foreach (var one in hits.GroupBy(h => (h.Action, Moment: MathF.Round(h.At * 4f))))
                all.Add((seed, one.Min(h => h.At), one.Key.Action, one.Select(h => h.Who).Distinct().Count(), one.All(h => h.Who.IsTank()), one.Max(h => h.Lead)));
        }
        var text = new StringBuilder();
        var rows = new List<(float At, string Line)>();
        foreach (var action in all.GroupBy(h => h.Action))
        {
            var cluster = new List<(int Seed, float At, uint Action, int Struck, bool TanksOnly, float Lead)>();
            void Flush()
            {
                if (cluster.Count == 0) return;
                var at = cluster.Select(c => c.At).Order().ElementAt(cluster.Count / 2);
                var struck = cluster.Select(c => c.Struck).Order().ElementAt(cluster.Count / 2);
                var share = cluster.Select(c => c.Seed).Distinct().Count() / (float)seeds;
                rows.Add((at, FormattableString.Invariant($"{at:F2}|{action.Key}|{struck}|{(cluster.Count(c => c.TanksOnly) * 2 > cluster.Count ? 1 : 0)}|{share:F2}|{cluster.Select(c => c.Lead).Order().ElementAt(cluster.Count / 2):F2}|{Natives.Data.ActionName(action.Key)}")));
                cluster.Clear();
            }
            foreach (var hit in action.OrderBy(h => h.At))
            {
                if (cluster.Count > 0 && hit.At - cluster[^1].At > 0.45f) Flush();
                cluster.Add(hit);
            }
            Flush();
        }
        foreach (var (_, line) in rows.OrderBy(r => r.At)) text.AppendLine(line);
        File.WriteAllText(Path.Combine(outTo, type.Name + ".txt"), text.ToString());
    }
}

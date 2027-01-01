using System.Text;
using AnoMech.Core.Game.Health;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Real HP over several seeds with bots in every seat, for whoever tunes a fight's numbers.
[Explicit]
public class HealthLab
{
    [Test]
    public void Trace()
    {
        string Get(string key, string otherwise) => Environment.GetEnvironmentVariable("LAB_" + key) ?? otherwise;
        var type = Type.GetType(Get("SCENARIO", "") + ", AnoMech")!;
        var (from, seeds, detail) = (int.Parse(Get("FROM", "1")), int.Parse(Get("SEEDS", "6")), Get("DETAIL", "0") == "1");
        var text = new StringBuilder();
        for (var seed = from; seed < from + seeds; seed++)
        {
            var hooked = false;
            Func<float> clock = () => 0f;
            var lines = new List<string>();
            var moving = new Dictionary<SimCharacter, bool>();
            var lowest = new Dictionary<string, (double Left, string What)>();
            var presses = new Dictionary<SimCharacter, HashSet<(uint, float)>>();
            void Press(BotHands who, uint action) => lines.Add($"{clock(),7:F2} {who.Seat.Role,-12} * {Natives.Data.ActionName(action)}");
            void Begin(BotHands who, uint action) => lines.Add($"{clock(),7:F2} {who.Seat.Role,-12} begins {Natives.Data.ActionName(action)}");
            if (detail) BotHands.Pressed += Press;
            if (detail) BotHands.Began += Begin;
            var run = ScenarioRun.Execute(type, int.Parse(Get("STRAT", "0")), seed, new ScenarioRunOptions
            {
                UserActionsEnabled = true, WriteArtifactsOnFailure = false, GodMode = Get("GOD", "0") == "1", Start = Get("START", "") is { Length: > 0 } start ? new StartPick(int.Parse(start), default) : null,
                // SET: Setting=Way,...  SITS: the player's seat. JOB: their job.
                Settings = Get("SET", "") is { Length: > 0 } sets ? s => Set(s, sets) : null,
                PlayerRole = Enum.TryParse<PartyRole>(Get("SITS", ""), out var sits) ? sits : null,
                Jobs = Get("JOB", "") is { Length: > 0 } job ? new Dictionary<PartyRole, JobId> { [sits] = Enum.Parse<JobId>(job) } : new Dictionary<PartyRole, JobId>(),
                Configure = c => c.MitPlanMode = Enum.Parse<MitPlanMode>(Get("MODE", "Flexible")),
                Probe = p =>
                {
                    if (detail)
                        foreach (var healer in p.World.Party.ActiveMembers().Where(m => m is ISimPartyMember { Role: PartyRole.RegenHealer or PartyRole.ShieldHealer }))
                            if (moving.GetValueOrDefault(healer) != healer.OnTheMove)
                            {
                                moving[healer] = healer.OnTheMove;
                                lines.Add($"{p.World.Events.Elapsed,7:F2} {((ISimPartyMember)healer).Role,-12} {(healer.OnTheMove ? "walks" : "stands")}");
                            }
                    if (hooked || p.World.Party.Health is not { } health) return;
                    hooked = true;
                    if (detail && p.Game.LastRun?.Scenario is { KnownHits: { } known } its && MitPlans.Chosen(its.Phase.Zone, MitPlans.RegionOf(its.AiStrats[int.Parse(Get("STRAT", "0"))])) is { } plan)
                        foreach (var it in MitSchedule.Of(plan, plan.Of(its), known, MitSchedule.PartyOf(p.World), FightLevel.Now, its.StartPoints?.Start.Start ?? 0f).OrderBy(i => i.HitAt))
                            lines.Add($"PLAN {it.At,7:F1} {it.HitAt,7:F1} {it.Seat,-12} {it.Line.Button.Name}{(it.Required ? ", required" : it.Line.Extra ? ", extra" : "")}{(it.StillUp ? ", still up" : "")}{(it.Fits ? "" : ", NO ROOM")}  [{it.Row.Hit}]");
                    clock = () => p.World.Events.Elapsed;
                    health.Taken += h =>
                    {
                        var who = ((ISimPartyMember)h.Who).Role.ToString();
                        var max = h.Who.Vitals?.Max ?? 1;
                        var up = string.Join(",", h.Who.ActiveStatuses.Where(s => Reductions.OnParty(s.StatusId)).Select(s => Natives.Data.StatusName(s.StatusId)).Concat(
                            p.World.Children.OfType<SimEnemy>().SelectMany(e => e.ActiveStatuses).Where(s => Reductions.OnEnemy(s.StatusId)).Select(s => Natives.Data.StatusName(s.StatusId))).Distinct());
                        lines.Add($"{p.World.Events.Elapsed,7:F2} {who,-12} {Natives.Data.ActionName(h.ActionId),-26} {h.ActionId,6} {h.Amount,7} of {h.Raw,7} {h.HpBefore,7}+{h.ShieldBefore,-6} -> {h.HpAfter,7} {100.0 * h.HpAfter / max,3:F0}% [{up}]");
                        if (h.Raw > 0 && (!lowest.TryGetValue(who, out var was) || 100.0 * h.HpAfter / max < was.Left)) lowest[who] = (100.0 * h.HpAfter / max, $"{p.World.Events.Elapsed:F1} {Natives.Data.ActionName(h.ActionId)} {h.ActionId}");
                    };
                    p.World.Party.Health.Healed += (who, amount) => { if (detail) lines.Add($"{p.World.Events.Elapsed,7:F2} {((ISimPartyMember)who).Role,-12} +{amount}"); };
                },
            });
            BotHands.Pressed -= Press;
            BotHands.Began -= Begin;
            text.AppendLine($"== seed {seed}: {(lines.Count == 0 ? $"NOT RUN {run.Failure}" : run.Deaths.Count == 0 ? "everyone lives" : string.Join(" | ", run.Deaths.Select(d => $"{d.Time:F1} {d.Role} {d.Cause} ({d.ActionId})")))}");
            text.AppendLine("   lowest: " + string.Join("; ", lowest.OrderBy(l => l.Value.Left).Take(4).Select(l => $"{l.Key} {l.Value.Left:F0}% at {l.Value.What}")));
            if (detail) foreach (var line in lines) text.AppendLine(line);
        }
        File.WriteAllText(Get("OUT", Path.GetTempFileName()), text.ToString());
    }

    private static void Set(object scenario, string settings)
    {
        foreach (var one in settings.Split(','))
        {
            var property = scenario.GetType().GetProperty(one.Split('=')[0])!;
            property.SetValue(scenario, Enum.Parse(Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType, one.Split('=')[1]));
        }
    }
}

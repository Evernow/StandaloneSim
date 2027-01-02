using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Ucob;

namespace AnoMech.Tests;

// A start partway into a phase, next to the whole phase as it comes to that moment.
public class UcobStartStateTests
{
    private static readonly int Seed = TestContext.Parameters.Get("StateSeed", 4177);
    // Everyone is in place, and nothing new has begun.
    private const float LooksAt = 1f;
    private const float CountdownsWithin = 1.5f;
    private const float HpWithin = 0.01f;
    private const float StandsWithin = 6f;
    private const float BarsWithin = 0.05f;
    private const float WithHim = 7f;

    // But for Neurolink, which is only where its holder stands.
    private static readonly HashSet<ushort> TheFights = [.. typeof(UcobConstants.StatusId).GetFields().Where(field => field is { IsLiteral: true, Name: not nameof(UcobConstants.StatusId.Neurolink) }).Select(field => (ushort)field.GetRawConstantValue()!)];
    private static readonly Dictionary<(Type, int), List<Scene>> wholePhases = [];

    private sealed record Held(PartyRole? By, float Hp, Vector2 At, IReadOnlyDictionary<ushort, float> Statuses);

    private sealed record Scene(IReadOnlyDictionary<PartyRole, IReadOnlyDictionary<ushort, float>> Party, IReadOnlyDictionary<PartyRole, Vector2> Spots, IReadOnlyDictionary<uint, Held> Bosses, float LimitBreakBars);

    private static IEnumerable<TestCaseData> LaterStarts()
        => from scenario in ScenarioCatalog.Create().Scenarios
           where scenario.SettingsOverrides is UcobSettings
           from strat in scenario.AiStrats.Select((ai, index) => (ai, index))
           from start in Enumerable.Range(2, scenario.StartPoints!.All.Count - 2)
           select new TestCaseData(scenario.GetType(), strat.index, start).SetArgDisplayNames(scenario.DisplayName(), strat.ai.Name, scenario.StartPoints!.All[start].Label);

    private static IReadOnlyDictionary<ushort, float> Statuses(SimCharacter who)
        => who.ActiveStatusSnapshot.Where(status => TheFights.Contains(status.StatusId)).GroupBy(status => status.StatusId).ToDictionary(same => same.Key, same => same.First().RemainingTime);

    private static Scene Look(ScenarioProbe p)
    {
        var members = Enum.GetValues<PartyRole>().Where(role => p.Member(role) is not null).ToList();
        PartyRole? Of(SimCharacter? who) => members.Cast<PartyRole?>().FirstOrDefault(role => ReferenceEquals(p.Member(role!.Value), who));
        static Vector2 Flat(SimCharacter who) => new(who.Position.X, who.Position.Z);
        return new Scene(
            members.ToDictionary(role => role, role => Statuses(p.Member(role)!)),
            members.ToDictionary(role => role, role => Flat(p.Member(role)!)),
            p.World.Children.OfType<SimEnemy>().Where(e => e is { IsActive: true, Targetable: true }).ToDictionary(e => e.BNpcBaseId, e => new Held(Of(e.Target), e.HpFraction, Flat(e), Statuses(e))),
            Natives.LimitBreak.Read() is { BarUnits: > 0 } gauge ? (float)gauge.CurrentUnits / gauge.BarUnits : 0f);
    }

    private static List<Scene> Play(Type phase, int strat, int start, IReadOnlyList<float> times)
    {
        var seen = new List<Scene>();
        ScenarioRun.Execute(phase, strat, Seed, new ScenarioRunOptions
        {
            WriteArtifactsOnFailure = false,
            Start = new StartPick(start, AfterStart.KeepGoing),
            StopAt = times[^1] + 0.5f,
            Probe = p =>
            {
                if (seen.Count < times.Count && p.Time >= times[seen.Count]) seen.Add(Look(p));
            },
        });
        return seen;
    }

    [TestCaseSource(nameof(LaterStarts))]
    public void ItBeginsAsThePhaseLeavesIt(Type phase, int strat, int start)
    {
        var starts = ((IScenario)Activator.CreateInstance(phase)!).StartPoints!.All;
        if (!wholePhases.TryGetValue((phase, strat), out var whole))
            wholePhases[(phase, strat)] = whole = Play(phase, strat, 0, [.. starts.Skip(2).Select(s => s.Start + LooksAt)]);
        // Bahamut follows his tank through the Exaflares: where they leave him is down to the draw.
        var drawn = phase.Name == "UcobP5GoldenScenario";
        var left = whole[start - 2];
        var begins = Play(phase, strat, start, [LooksAt])[0];
        Assert.Multiple(() =>
        {
            foreach (var (role, statuses) in left.Party) Same(statuses, begins.Party[role], $"{role}");
            Assert.That(begins.Bosses.Keys, Is.EquivalentTo(left.Bosses.Keys), "who can be targeted");
            foreach (var (id, boss) in left.Bosses)
            {
                if (!begins.Bosses.TryGetValue(id, out var there)) continue;
                Assert.That(there.By, Is.EqualTo(boss.By), $"who has {id}");
                Assert.That(there.Hp, Is.EqualTo(boss.Hp).Within(HpWithin), $"the HP of {id}");
                if (!drawn) Assert.That(Vector2.Distance(there.At, boss.At), Is.LessThan(StandsWithin), $"{id} stands on {there.At}, not {boss.At}");
                Same(boss.Statuses, there.Statuses, $"{id}");
            }
            Assert.That(begins.LimitBreakBars, Is.EqualTo(left.LimitBreakBars).Within(BarsWithin), "the limit break gauge");
            foreach (var (role, spot) in left.Spots)
                if (drawn && starts[start].Label != "Enrage") Assert.That(Vector2.Distance(begins.Spots[role], begins.Bosses.Values.Single().At), Is.LessThan(WithHim), $"{role} stands on {begins.Spots[role]}, away from him");
                else Assert.That(Vector2.Distance(begins.Spots[role], spot), Is.LessThan(StandsWithin), $"{role} stands on {begins.Spots[role]}, not {spot}");
        });
    }

    private static void Same(IReadOnlyDictionary<ushort, float> left, IReadOnlyDictionary<ushort, float> begins, string who)
    {
        Assert.That(begins.Keys, Is.EquivalentTo(left.Keys), $"what {who} carries");
        foreach (var (id, seconds) in left)
            if (begins.TryGetValue(id, out var there)) Assert.That(there, Is.EqualTo(seconds).Within(CountdownsWithin), $"{who}'s {id}");
    }
}

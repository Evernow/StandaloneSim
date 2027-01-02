using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P1Fatebreaker;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Fru.P1Fatebreaker.FruP1FatebreakerRolls;

namespace AnoMech.Tests;

// The client shows many attacks where whoever does them stands. For these the server moves the one doing it onto a player it
// hits first, as recordings of the real fights show: done from anywhere else, the players see nothing on themselves.
public class HitsFromAPlayersSpotTests
{
    private const float OnThem = 1f;
    // On a guest's screen everyone but themself is a moment behind.
    private const float OnThemForAGuest = 3.5f;
    private const int Seeds = 3;

    private static readonly Dictionary<uint, string> FromAPlayersSpot = new()
    {
        [26382] = "DSR Dark High Jump", [26383] = "DSR Dark Spineshatter Dive", [26384] = "DSR Dark Elusive Jump", [29740] = "DSR Entangled Flames",
        [40142] = "FRU Fall of Faith Sinsmite", [40149] = "FRU Cyclonic Break Sinsmite", [40156] = "FRU Sinblaze", [40169] = "FRU Burn Mark", [40199] = "FRU Frigid Stone",
        [31625] = "TOP Hello, Near World", [33040] = "TOP Hello, Distant World",
        [9920] = "UCoB Meteor Stream", [9921] = "UCoB Dalamud Dive",
        [11117] = "UWU Granite Impact", [11130] = "UWU Viscous Aetheroplasm",
        [47896] = "Dancing Mad Death Bolt", [47898] = "Dancing Mad Death Wave", [47900] = "Dancing Mad Death Surge",
    };

    private static IEnumerable<TestCaseData> Scenarios()
        => ScenarioCatalog.Create().Scenarios.Where(s => s.AiStrats.Count > 0).Select(s => new TestCaseData(s.GetType()).SetName($"ItComesFromSomeoneItHits({s.FullName()})"));

    [TestCaseSource(nameof(Scenarios))]
    public void ItComesFromSomeoneItHits(Type scenario)
    {
        var (seen, astray) = (new HashSet<string>(), new SortedSet<string>());
        for (var seed = 1; seed <= Seeds; seed++)
        {
            var run = ScenarioRun.Execute(scenario, 0, seed, new ScenarioRunOptions { WriteArtifactsOnFailure = false, Configure = _ => Watch((FakeBattleCharas)Natives.BattleCharas, seen, astray, true) });
            Assert.That(run.Failure, Is.Null, $"seed {seed}");
        }
        TestContext.Out.WriteLine($"seen: {string.Join(", ", seen.Order())}");
        Assert.That(astray, Is.Empty);
    }

    // The first and the second Cyclonic Break as lightning, on the host's screen and on the guest's.
    [Test]
    public void EveryoneSeesTheirOwnLightningInCyclonicBreak()
    {
        var astray = new Dictionary<bool, SortedSet<string>> { [true] = [], [false] = [] };
        var seen = new Dictionary<bool, HashSet<string>> { [true] = [], [false] = [] };
        var shown = new Dictionary<bool, int> { [true] = 0, [false] = 0 };
        var run = MultiplayerRun.Play(typeof(FruP1FatebreakerScenario), 0, 1, new(MainTank), [new(RegenHealer)], immortal: true, configure: client =>
        {
            Watch(client.Fake.BattleCharas, seen[client.IsHost], astray[client.IsHost], client.IsHost);
            client.Fake.BattleCharas.EffectSent += (_, hit) => shown[client.IsHost] += hit.ActionId == 40149 ? 1 : 0;
            var pins = client.Game.Catalog.Scenarios.Single(s => s is FruP1FatebreakerScenario).Pins!;
            pins.Pin(FirstCyclonicBreak, CyclonicBreakKind.Spread);
            pins.Pin(SecondCyclonicBreak, CyclonicBreakKind.Spread);
        });
        Assert.Multiple(() =>
        {
            Assert.That(run.Failure, Is.Null);
            foreach (var client in new[] { true, false })
            {
                Assert.That(shown[client], Is.GreaterThanOrEqualTo(16), $"{(client ? "host" : "guest")}: eight players, twice");
                Assert.That(astray[client], Is.Empty, client ? "host" : "guest");
            }
        });
    }

    // The sim's own client goes by where the sim has everyone: a bot's model trails a little behind that while it walks.
    private static void Watch(FakeBattleCharas actors, HashSet<string> seen, SortedSet<string> astray, bool isTheSims)
        => actors.EffectSent += (caster, hit) =>
        {
            if (!FromAPlayersSpot.TryGetValue(hit.ActionId, out var name) || actors.Find(caster) is not { } from) return;
            var hits = (hit.Targets ?? []).Select(t => t.Id.ObjectId).ToHashSet();
            var players = isTheSims
                ? Plugin.Game.World.Party.ActiveMembers().Where(m => hits.Contains(m.EntityId)).Select(m => m.Position).ToList()
                : hits.Select(actors.Find).OfType<FakeCharacter>().Select(p => p.Position).ToList();
            if (players.Count == 0) return;
            seen.Add(name);
            var at = isTheSims ? Plugin.Game.World.Coordinates.ToLocal(from.Position) : from.Position;
            var nearest = players.Min(p => Vector2.Distance(new(p.X, p.Z), new(at.X, at.Z)));
            if (nearest > (isTheSims ? OnThem : OnThemForAGuest)) astray.Add($"{name} ({hit.ActionId}): {nearest:F1} yalms from the nearest it hit");
        };
}

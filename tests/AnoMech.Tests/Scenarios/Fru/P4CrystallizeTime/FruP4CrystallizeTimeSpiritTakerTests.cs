using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Fru.P4CrystallizeTime;

namespace AnoMech.Tests;

// Spirit Taker throws everyone within 5 yalms of whoever it jumps on into the wall, and it can jump on anyone.
public class FruP4CrystallizeTimeSpiritTakerTests
{
    private const int Pulls = 30;
    private const float SpreadStarts = 45f, Jumps = 48.5f, Reach = 5f, TimeToMakeRoom = 1.5f;

    // In the JP strat everyone has a place on the floor, so taking somebody else's is the player's own mistake.
    private static IEnumerable<TestCaseData> Strats()
    {
        var strats = new FruP4CrystallizeTimeScenario().AiStrats;
        for (var strat = 0; strat < strats.Count; strat++)
            if (strats[strat].Group != "JP") yield return new TestCaseData(strat).SetArgDisplayNames(strats[strat].Name);
    }

    // The player goes wherever they like, then changes their mind and takes a bot's place. A bot only has an excuse when the player came at it too late to get away.
    [TestCaseSource(nameof(Strats))]
    public void BotsMakeRoomForAPlayerWhoTakesAnotherSpot(int strat)
    {
        var tooClose = new List<string>();
        for (var seed = 1; seed <= Pulls; seed++)
        {
            var random = new Random(seed);
            var player = (PartyRole)random.Next(8);
            var robbed = (PartyRole)(((int)player + random.Next(1, 8)) % 8);
            var goal = Vector2.Transform(new Vector2(17f * MathF.Sqrt((float)random.NextDouble()), 0f), Matrix3x2.CreateRotation(MathF.Tau * (float)random.NextDouble()));
            var (sets, turns) = (SpreadStarts + (float)random.NextDouble(), SpreadStarts + 1f + 2f * (float)random.NextDouble());
            var walk = Astray.Walk(player, sets, Jumps + 1f, _ => goal);
            Dictionary<PartyRole, Vector2> Places(ScenarioProbe p) => PerRole.All.ToDictionary(r => r, r => p.Member(r)!.Position is var at ? new Vector2(at.X, at.Z) : default);
            var (early, places) = (new Dictionary<PartyRole, Vector2>(), new Dictionary<PartyRole, Vector2>());
            ScenarioRun.Execute(typeof(FruP4CrystallizeTimeScenario), strat, seed, new ScenarioRunOptions
            {
                PlayerRole = player, WriteArtifactsOnFailure = false, StopAt = Jumps + 0.1f, Takeovers = [new Takeover(sets - 1f, null)],
                Probe = p =>
                {
                    if (p.Crossed(turns)) goal = Places(p)[robbed];
                    walk(p);
                    if (p.Crossed(Jumps - TimeToMakeRoom)) early = Places(p);
                    if (p.Crossed(Jumps)) places = Places(p);
                },
            });
            var stoodStill = Vector2.Distance(early[player], places[player]) < 0.1f;
            foreach (var bot in PerRole.All.Where(r => r != player))
            foreach (var other in PerRole.All.Where(r => r == player ? stoodStill : r > bot))
                if (Vector2.Distance(places[bot], places[other]) is var apart && apart < Reach)
                    tooClose.Add($"seed {seed}: {bot} at {places[bot]:F1} is {apart:F1} from {other}{(other == player ? ", the player, who had stopped there" : "")}");
        }
        Assert.That(tooClose, Is.Empty, () => string.Join(Environment.NewLine, tooClose));
    }
}

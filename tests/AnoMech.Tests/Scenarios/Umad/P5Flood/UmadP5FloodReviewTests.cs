using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Game.Review;
using AnoMech.Scenarios.Umad.P5Flood;
using AnoMech.Scenarios.Umad.P5Kefka;

namespace AnoMech.Tests;

// Whichever wave somebody is in the wrong place for, the replay window has to say which way they went wrong.
public class UmadP5FloodReviewTests
{
    private const PartyRole Player = PartyRole.MeleeDpsA;
    private static readonly string[] Sides = ["north", "east", "south", "west"];

    private sealed record Turning(int Start, bool Clockwise)
    {
        private int Quarter(int turns) => ((Start + (Clockwise ? turns : -turns)) % 4 + 4) % 4;
        public string Side(int turns) => Sides[Quarter(turns)];
        public Vector2 Spot(int turns) => 5f * (Quarter(turns) switch { 0 => new Vector2(0f, -1f), 1 => new(1f, 0f), 2 => new(0f, 1f), _ => new(-1f, 0f) });
    }

    private static Turning Rolled(int seed)
    {
        UmadP5FloodState? state = null;
        ScenarioRun.Execute(typeof(UmadP5KefkaScenario), 0, seed, new ScenarioRunOptions
        {
            PlayerRole = Player, WriteArtifactsOnFailure = false, StopAt = 2f, Overrides = KefkaPart.Flood(),
            Probe = p => state ??= KefkaPart.Rolled(p)?.Flood,
        });
        return new Turning(state!.StartQuadrant, state.RotationClockwise);
    }

    private static readonly Dictionary<string, (float From, float Until, Func<Turning, Vector2> Goes, Func<Turning, string> Told)> Slips = new()
    {
        ["stays for the third wave"] = (7.9f, 9.4f, t => t.Spot(0), t => $"You were still {t.Side(0)} of Kefka when the third wave went off."),
        ["stays for the fourth wave"] = (8.95f, 10.5f, t => t.Spot(1), t => $"You were still {t.Side(1)} of Kefka when the fourth wave went off."),
        ["turns the wrong way"] = (8.1f, 9.4f, t => t.Spot(-1), t => $"You turned the wrong way, {t.Side(-1)} instead of {t.Side(1)}."),
        ["turns a wave too early"] = (7f, 8.4f, t => t.Spot(1), t => $"You turned {t.Side(1)} too early."),
        ["starts on the far side"] = (2f, 7.4f, t => t.Spot(2), t => $"You started {t.Side(2)} of Kefka, and the first wave goes through there."),
    };

    private static IEnumerable<string> SlipNames => Slips.Keys;

    [TestCaseSource(nameof(SlipNames))]
    public void EveryWrongTurnIsCalledWhatItWas(string name)
    {
        var slip = Slips[name];
        var died = 0;
        foreach (var seed in Enumerable.Range(1, 8))
        {
            var turning = Rolled(seed);
            if (WrongPull.Play(typeof(UmadP5KefkaScenario), 0, seed, Player, slip.From, slip.Until, _ => slip.Goes(turning), KefkaPart.Flood()) is not { } wrong) continue;
            died++;
            Assert.That(wrong.Told, Does.StartWith(slip.Told(turning)), $"seed {seed}");
        }
        Assert.That(died, Is.GreaterThan(0), "nobody ever died of it");
    }

    [Test]
    public void SomebodyAwayFromTheStackIsNamed()
    {
        var turning = Rolled(1);
        var wrong = WrongPull.Play(typeof(UmadP5KefkaScenario), 0, 1, Player, 4f, 7.2f, _ => turning.Spot(0) * 3f, KefkaPart.Flood());
        Assert.That(wrong?.Told, Does.Contain("stack for Chaotic Flood"));
        Assert.That(wrong!.Mistake.By, Is.EqualTo(new[] { Player }));
    }
}

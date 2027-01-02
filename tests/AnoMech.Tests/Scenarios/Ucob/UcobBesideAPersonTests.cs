using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Scenarios.Ucob.P2Nael;
using AnoMech.Scenarios.Ucob.P3Bahamut;
using static AnoMech.Scenarios.Ucob.UcobConstants;

namespace AnoMech.Tests;

// Somebody a couple of steps off their place when the party is spread out: the bots next to them move over.
public class UcobBesideAPersonTests
{
    private const int Seeds = 3;
    private const float Off = 2f, SetsOff = 4f, WavesApart = 4f;
    private static readonly uint[] Spreads = [ActionId.MeteorStream, ActionId.RavenDive, ActionId.MegaflareSpread, ActionId.ChainLightningSplash];

    [Test]
    public void BotsMakeRoomForSomebodyOffTheirPlace([Values(typeof(UcobP2NaelScenario), typeof(UcobP3BahamutScenario))] Type phase, [Values(0, 1, 2)] int strat)
    {
        var crowded = new List<string>();
        var asked = 0;
        for (var seed = 1; seed <= Seeds; seed++)
            foreach (var wave in Waves(phase, strat, seed))
            {
                var random = new Random(seed * 100 + asked++);
                var person = (PartyRole)random.Next(8);
                var step = Vector2.Transform(new Vector2(Off, 0f), Matrix3x2.CreateRotation(MathF.Tau * (float)random.NextDouble()));
                var run = ScenarioRun.Execute(phase, strat, seed, new ScenarioRunOptions
                {
                    PlayerRole = person, WriteArtifactsOnFailure = false, StopAt = wave.To + 1.4f, Takeovers = [new Takeover(wave.From - SetsOff - 1f, null)],
                    Probe = Astray.Walk(person, wave.From - SetsOff, wave.To + 0.8f, home => home + step),
                });
                crowded.AddRange(run.Deaths.Where(death => death.ActionId == wave.Id).Select(death => $"seed {seed}, {wave.Id} at {wave.From:F1}, {person} off by {step:F1}: {death.Role} at {death.Time:F1}, {death.Cause}"));
            }
        Assert.That(asked, Is.Not.Zero);
        Assert.That(crowded, Is.Empty, () => string.Join(Environment.NewLine, crowded));
    }

    private static List<(float From, float To, uint Id)> Waves(Type phase, int strat, int seed)
    {
        ScenarioRun.Execute(phase, strat, seed, new ScenarioRunOptions { WriteArtifactsOnFailure = false });
        var waves = new List<(float From, float To, uint Id)>();
        foreach (var (at, id) in ((FakeBattleCharas)Natives.BattleCharas).Timeline.Rows
                     .Where(r => r["kind"] == "ability").Select(r => (At: ShownRun.Time(r), Id: uint.Parse(r["id"], CultureInfo.InvariantCulture))).Where(s => Spreads.Contains(s.Id)).OrderBy(s => s.At))
            if (waves.Count > 0 && waves[^1].Id == id && at - waves[^1].To < WavesApart) waves[^1] = waves[^1] with { To = at };
            else waves.Add((at, at, id));
        return waves;
    }
}

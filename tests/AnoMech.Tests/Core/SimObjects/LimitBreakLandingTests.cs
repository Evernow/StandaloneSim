using System.Globalization;
using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios.Umad.P3LimitCut;
using static AnoMech.Core.Game.Party.PartyRole;

namespace AnoMech.Tests;

// What the run hears of the local player's own limit break (SimWorld.OnLimitBreakLanded): once, as
// it resolves, aimed where it was placed. The debug bot presses it through the client in UMAD P3
// Limit Cut (full gauge, pinned as its scenario tests pin it), seated as the BLM at 2s, with the
// UserActions module off.
public class LimitBreakLandingTests
{
    private const float PressAt = 2f;
    private const uint Meteor = 205;
    private static readonly Vector3 GroundPoint = new(-3f, 0f, 5f);

    [Test]
    public void PlayersLimitBreakIsHeardOnceWhereItWasPlaced()
    {
        var run = Press();

        Assert.That(run.Pressed, Is.True);
        var (landedAt, landing) = run.Landings.Single();
        Assert.That(landedAt, Is.EqualTo(run.At + 4.5f).Within(2 * ScenarioRun.FrameSeconds + 1e-3f));
        Assert.That((landing.Role, landing.ActionId, landing.Level), Is.EqualTo((CasterDps, Meteor, 3)));
        Assert.That(landing.User, Is.TypeOf<SimPlayer>());
        Assert.That(Vector3.Distance(landing.Aim.Location!.Value, GroundPoint), Is.LessThan(1e-3f));
        Assert.That(Vector3.Distance(landing.Aim.Origin, run.From), Is.LessThan(0.01f));
        Assert.That(run.FilledBarsAfter, Is.Zero);
        Assert.That(run.Gauge.CurrentUnits, Is.Zero);
    }

    // The client plays its own player's cast and action without a packet; the party gets the
    // limit break's ActorControls.
    [Test]
    public void PlayersPressSendsOnlyTheLimitBreaksControls()
    {
        var run = Press();

        var own = run.Rows.Where(r => Actor(r) == run.EntityId).ToList();
        Assert.That(own.Where(r => r["kind"] is "cast" or "ability" && r["id"] == Meteor.ToString(CultureInfo.InvariantCulture)), Is.Empty);
        Assert.That(own.Count(r => r["kind"] == "ac_self" && r["id"] == "0x47"), Is.EqualTo(1));
        Assert.That(own.Count(r => r["kind"] == "ac_self" && r["id"] == "0x48"), Is.EqualTo(1));
    }

    [Test]
    public void DebugBotStandsThroughItsLimitBreak()
    {
        var run = Press();

        Assert.That(run.Locked.Where(s => s.At < run.At + 4.5f - 0.53f + 8.1f - ScenarioRun.FrameSeconds).All(s => s.Locked), Is.True);
        Assert.That(run.Locked.Last().Locked, Is.False);
    }

    [Test]
    public void DeathMidCastLeavesTheGaugeFull()
    {
        var run = Press(dieAt: PressAt + 1f);

        Assert.That(run.Landings, Is.Empty);
        Assert.That(run.FilledBarsAfter, Is.EqualTo(3));
        Assert.That(run.Rows.Any(r => Actor(r) == run.EntityId && r["kind"] == "ac_self" && r["id"] == "0xF" && r["p"] == $"0x21C,0x1,0x{Meteor:X},0x1"));
    }

    [Test]
    public void HandlerLastsOneRun()
    {
        FakeGame.Install();
        var world = new SimWorld(new EventScheduler());
        var heard = 0;
        world.OnLimitBreakLanded(_ => heard++);
        world.Despawn();

        world.RunLimitBreakRules(new LimitBreakLanding(null!, CasterDps, Meteor, 3, default));

        Assert.That(heard, Is.Zero);
    }

    private sealed class Run
    {
        public bool Pressed;
        public float At;
        public Vector3 From;
        public uint EntityId;
        public int FilledBarsAfter;
        public LimitBreakBars Gauge;
        public List<(float At, LimitBreakLanding Landing)> Landings { get; } = [];
        public List<(float At, bool Locked)> Locked { get; } = [];
        public List<Dictionary<string, string>> Rows { get; } = [];
    }

    private static Run Press(float? dieAt = null)
    {
        var run = new Run();
        ScenarioRun.Execute(typeof(UmadP3LimitCutScenario), 0, 1, new ScenarioRunOptions
        {
            PlayerRole = CasterDps,
            StopAt = 16f,
            WriteArtifactsOnFailure = false,
            Overrides = o => UmadP3LimitCutScenarioTests.Pin((UmadP3LimitCutStateOverrides)o),
            Probe = p =>
            {
                var player = p.World.Party.Player!;
                if (p.Crossed(PressAt))
                {
                    p.World.OnLimitBreakLanded(landing => run.Landings.Add((p.Time, landing)));
                    run.At = p.Time;
                    run.From = player.Position;
                    run.EntityId = player.EntityId;
                    run.Pressed = p.World.Party.UseLimitBreak(CasterDps, GroundPoint, mechanic: true);
                }
                if (dieAt is { } at && p.Crossed(at)) player.Die(SimCharacterDeathExtensions.Environment, "test");
                if (p.Time >= PressAt) run.Locked.Add((p.Time, player.AnimationLock));
                run.FilledBarsAfter = p.World.Party.LimitBreak.FilledBars;
                run.Gauge = Natives.LimitBreak.Read() ?? default;
            },
            Finished = fake => run.Rows.AddRange(fake.Timeline.RunRows),
        });
        return run;
    }

    private static uint Actor(Dictionary<string, string> row)
        => row["actor"] is { Length: > 0 } hex ? uint.Parse(hex, NumberStyles.HexNumber) : 0;
}

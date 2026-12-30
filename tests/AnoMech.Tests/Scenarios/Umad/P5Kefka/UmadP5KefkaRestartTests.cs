using System.Numerics;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Kefka;
using static AnoMech.Scenarios.Umad.UmadConstants;
using static AnoMech.Tests.KefkaPart;

namespace AnoMech.Tests;

// Stopping and starting again with the player somewhere there's no floor.
public class UmadP5KefkaRestartTests
{
    private const float HoleRadius = 8f, ArenaRadius = 20f;

    [Test]
    public void WhoeverStandsPastTheWallAtTheNextStartIsPutBackInside([Values(UmadP5Part.UltimaRepeater, UmadP5Part.Celestriad, UmadP5Part.Forsaken)] UmadP5Part part)
    {
        using var stay = new Stay(part, seed: 1, bot: false);
        stay.Start();
        stay.PlayTo(1f);
        stay.Stop();
        stay.PutThePlayerAt(new Vector3(0f, 0f, ArenaRadius + 2f));
        stay.Start();
        stay.PlayTo(1f);
        Assert.Multiple(() =>
        {
            Assert.That(stay.Player.IsAlive(), "dead at the start");
            Assert.That(stay.At.Length(), Is.LessThan(ArenaRadius));
        });
    }

    [Test]
    public void StoppingOverAHoleDropsNobodyIntoAnother([Range(1, 8)] int seed)
    {
        using var stay = new Stay(UmadP5Part.Forsaken, seed, bot: true);
        stay.Start();
        stay.PlayTo(11.49f + 8.16f * 3f + 6.5f);
        var holes = stay.Game.World.SimEvents.Recorder!.Pull.HitsOf(ActionId.ForsakenGround).Select(h => h.Centre).ToList();
        Assert.That(holes, Has.Count.EqualTo(8));
        stay.PutThePlayerAt(Vector3.Zero);
        stay.Stop();
        Assert.That(holes.Min(hole => Vector2.Distance(hole, stay.At)), Is.GreaterThan(HoleRadius), $"put at {stay.At}");
    }

    private sealed class Stay : IDisposable
    {
        private readonly FakeGame fake = FakeGame.Install();
        private readonly IScenario scenario;
        private readonly int seed;
        private int starts;

        public Game Game { get; }
        public SimPlayer Player => Game.World.Party.Player!;
        public Vector2 At => Game.World.Coordinates.ToLocal(Natives.BattleCharas.LocalPlayer.Position) is var at ? new Vector2(at.X, at.Z) : default;

        public Stay(UmadP5Part part, int seed, bool bot)
        {
            this.seed = seed;
            DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
            DalamudServices.Install(nameof(Plugin.Config), new Configuration());
            DebugBotControl.Enabled = bot;
            PerRole.ForceSeats = true;
            Game = new Game();
            DalamudServices.Install(nameof(Plugin.Game), Game);
            Game.RunStarted += (_, _) => starts++;
            scenario = Game.Catalog.Scenarios.Single(s => s is UmadP5KefkaScenario);
            (scenario.StartPoints!.Picked, scenario.StartPoints.Then) = ((int)part, AfterStart.KeepGoing);
            Game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        }

        public void Start()
        {
            var before = starts;
            Game.StartScenario(new RunScenarioParams(scenario, new LocalPartyProvider(), 0, 0, seed));
            while (starts == before) Frame();
        }

        public void Stop()
        {
            Game.Reset();
            Frame();
        }

        public void PlayTo(float time)
        {
            while (Game.World.Events.Elapsed < time) Frame();
        }

        public void PutThePlayerAt(Vector3 place) => Player.SetPosition(place);

        private void Frame() => fake.Frame(ScenarioRun.FrameSeconds, Game.Tick);

        public void Dispose()
        {
            DebugBotControl.Enabled = false;
            PerRole.ForceSeats = false;
            Game.Dispose();
        }
    }
}

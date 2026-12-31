using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Scenarios;

namespace AnoMech.Tests;

// One client in a fight's zone, starting one scenario after another there with every seat on its
// strat, as a player who never goes back to the inn does. Nobody dies.
internal sealed class SoloStay : IDisposable
{
    private readonly PartyRole seat;

    private readonly FakeGame fake;
    private readonly Game game;
    private int runHistory;

    public SoloStay(Type anyScenario, PartyRole seat = PartyRole.MainTank)
    {
        this.seat = seat;
        fake = FakeGame.Install();
        Game? made = null;
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => made?.Events.Elapsed ?? 0f));
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        fake.Timeline.Clock = () => made?.Events.Elapsed ?? 0f;
        fake.BattleCharas.Player.ClassJob = PartyPresets.Standard[(int)seat].ClassJob;
        DebugBotControl.Enabled = true;
        PerRole.ForceSeats = true;
        game = made = new Game { GodMode = true };
        DalamudServices.Install(nameof(Plugin.Game), game);
        game.ZoneIn(Scenario(anyScenario).Phase.Zone, SessionMode.Local);
    }

    public FakeGame Fake => fake;
    public Game Game => game;
    public Action? AfterFrame { get; set; }

    // The arena as the client shows it now.
    public IReadOnlyDictionary<string, string> Arena => fake.Arena.Look;

    // The run's looks in order, from the one its first frame ended on, each with when it came up.
    public IReadOnlyList<(float At, IReadOnlyDictionary<string, string> Look)> RunLooks
        => fake.Arena.History.Skip(runHistory).Select((l, i) => i == 0 ? (0f, l.Look) : l).ToList();

    // Cuts short whatever is running, as the Start button does.
    public void Start(Type scenario, int seed)
    {
        string? refusal = null;
        if (game.Zone is null) game.ZoneIn(Scenario(scenario).Phase.Zone, SessionMode.Local);
        game.StartScenario(new RunScenarioParams(Scenario(scenario), new LocalPartyProvider { RoleOverride = seat }, 0, 0, seed), r => refusal = r);
        Frame();
        Assert.That(refusal, Is.Null);
        Assert.That(game.ActiveScenario, Is.Not.Null, "the run came up");
        runHistory = fake.Arena.History.Count - 1;
    }

    // To that many seconds into the run, or its end; gives how far it came.
    public float PlayTo(float seconds)
    {
        while (game.Events.Elapsed < seconds && game.Status is SessionStatus.Running or SessionStatus.RunningWithMistake or SessionStatus.Failed) Frame();
        return game.Events.Elapsed;
    }

    public void Reset()
    {
        game.Reset();
        Frame();
    }

    public void Leave()
    {
        game.LeaveNow();
        Frame();
    }

    public void Frame()
    {
        fake.Frame(ScenarioRun.FrameSeconds, dt =>
        {
            Natives.Tick(dt);
            game.Tick(dt);
        });
        AfterFrame?.Invoke();
    }

    private IScenario Scenario(Type type) => game.Catalog.Scenarios.Single(s => s.GetType() == type);

    public void Dispose()
    {
        DebugBotControl.Enabled = false;
        PerRole.ForceSeats = false;
        game.Dispose();
    }
}

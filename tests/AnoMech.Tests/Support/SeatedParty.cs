using AnoMech.Core.Game;
using AnoMech.Core.Game.Party;
using AnoMech.Core.SimObjects;

namespace AnoMech.Tests;

// A zone stay with every seat filled and no scenario running, for driving Core by hand a frame at
// a time: the local player in PlayerRole under the debug bot, a bot in every other seat, standing
// on the spawn ring.
internal sealed class SeatedParty : IDisposable
{
    public const PartyRole PlayerRole = PartyRole.MainTank;

    public FakeGame Fake { get; }
    public Game Game { get; }
    public TraceLog Log { get; }
    public List<Death> Deaths { get; } = [];
    public SimWorld World => Game.World;
    public float Time => World.Events.Elapsed;

    public SeatedParty()
    {
        Fake = FakeGame.Install();
        Game? game = null;
        Log = TraceLog.Create(() => game?.World.Events.Elapsed ?? 0f);
        Fake.Timeline.Clock = () => game?.World.Events.Elapsed ?? 0f;
        DalamudServices.Install(nameof(Plugin.Log), Log);
        DalamudServices.Install(nameof(Plugin.Config), new Configuration());
        DebugBotControl.Enabled = true;
        Game = game = new Game();
        DalamudServices.Install(nameof(Plugin.Game), Game);
        Game.PartyMemberKilled += (role, cause, actionId, statusId) => Deaths.Add(new Death(role, cause, actionId, statusId, Time, ""));
        var scenario = Game.Catalog.Scenarios[0];
        Game.ZoneIn(scenario.Phase.Zone, SessionMode.Local);
        Game.PrepareRun(new RunScenarioParams(scenario, new LocalPartyProvider { RoleOverride = PlayerRole }, null, 0, 1));
        Frame();
    }

    public SimCharacter this[PartyRole role] => World.Party.Get(role) ?? throw new InvalidOperationException($"No one sits in {role}.");

    public void Frame() => Fake.Frame(ScenarioRun.FrameSeconds, Game.Tick);

    public void RunFor(float seconds)
    {
        var until = Time + seconds;
        while (Time < until - ScenarioRun.FrameSeconds / 2) Frame();
    }

    public void Dispose()
    {
        DebugBotControl.Enabled = false;
        Game.Dispose();
    }
}

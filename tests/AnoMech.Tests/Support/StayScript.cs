using AnoMech.Core.Game.Party;

namespace AnoMech.Tests;

// A host that stops its first run StopAt seconds in and its second one a second in, and what each
// player does on their own client: by seconds into the first run, or after its Stop. For a
// MultiplayerRun with runs: 2, whose stay between them is where the players are left.
internal sealed class StayScript(double stopAt)
{
    private readonly List<(bool AfterStop, double At, PartyRole Who, Action<TestClient> Act)> steps = [];
    private int runs;
    private bool inRun, secondStopped;

    // On the relay's clock.
    public double? StartedAt { get; private set; }
    public double? StoppedAt { get; private set; }

    // The steps whose time never came.
    public int Left => steps.Count;

    public StayScript InRun(double at, PartyRole who, Action<TestClient> act)
    {
        steps.Add((false, at, who, act));
        return this;
    }

    public StayScript AfterStop(double at, PartyRole who, Action<TestClient> act)
    {
        steps.Add((true, at, who, act));
        return this;
    }

    public void BeforeFrame(TestClient client)
    {
        var now = (double)client.Fake.Timeline.Clock();
        if (client.IsHost) Direct(client, now);
        for (var i = 0; i < steps.Count; i++)
        {
            var (afterStop, at, who, act) = steps[i];
            if (who != client.Seat || (afterStop ? StoppedAt : StartedAt) is not { } from || now < from + at) continue;
            steps.RemoveAt(i--);
            act(client);
        }
    }

    private void Direct(TestClient host, double now)
    {
        var game = host.Game;
        if (game.ActiveScenario != null && !inRun)
        {
            inRun = true;
            runs++;
            if (runs == 1) StartedAt = now;
        }
        if (inRun && runs == 1 && StoppedAt == null && game.Events.Elapsed >= stopAt)
        {
            game.Reset();
            StoppedAt = now;
        }
        if (inRun && runs == 2 && !secondStopped && game.Events.Elapsed >= 1)
        {
            secondStopped = true;
            game.Reset();
        }
        if (game.ActiveScenario == null) inRun = false;
    }
}

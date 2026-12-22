using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// One seat's walk through a strat, as its own client saw it frame by frame on that client's run
// clock, recorded while a debug bot played the seat. Played back, it is the human's own movement
// input: the client puts the character where the strat had it and holds a key while it walks, as
// someone following the strat by hand would. The seat stays a human's, whose own mitigation the
// host judges; the debug bot itself would make it a bot.
internal sealed class StratWalk
{
    private const float ClockSlack = 1e-4f;

    private readonly List<Step> steps = [];
    private readonly List<Pressed> presses = [];
    private readonly List<(float Clock, Sign Sign)> signs = [];

    // Walking: the player moved during the frame that started here.
    internal readonly record struct Step(float Clock, Vector3 Position, float Rotation, bool Walking, bool ActionsLocked);

    public IReadOnlyList<Step> Steps => steps;

    // A press the strat had the seat's debug bot make, on its client's run clock.
    internal readonly record struct Pressed(float Clock, uint ActionId, ulong TargetId, Vector3? Location);

    public IReadOnlyList<Pressed> Presses => presses;

    public void RecordPress(TestClient client, uint actionId, ulong targetId, Vector3? location)
        => presses.Add(new Pressed(client.Game.Events.Elapsed, actionId, targetId, location));

    // The strat's presses from `next` up to the client's clock, made as its player makes them;
    // returns where the next replay starts.
    public int ReplayPresses(TestClient client, int next)
    {
        if (client.Game.ActiveScenario is null || client.Game.Player is not { Dead: false }) return next;
        var input = client.Fake.PlayerInput;
        for (; next < presses.Count && presses[next].Clock <= client.Game.Events.Elapsed + ClockSlack; next++)
        {
            var press = presses[next];
            if (LimitBreakHandler.IsLimitBreak(press.ActionId)) input.PressLimitBreakThree(press.TargetId, press.Location);
            else input.Press(press.ActionId, press.TargetId);
        }
        return next;
    }

    // At the start of each of the seat's own client's frames.
    public void Record(TestClient client)
    {
        if (client.Game.ActiveScenario is null || client.Game.Player is not { } player) return;
        if (client.Game.World.Party.SignOn(player) is { } sign && (signs.Count == 0 || signs[^1].Sign != sign)) signs.Add((client.Game.Events.Elapsed, sign));
        if (steps.Count > 0) steps[^1] = steps[^1] with { Walking = player.IsMoving };
        var character = client.Fake.BattleCharas.Player;
        steps.Add(new Step(client.Game.Events.Elapsed, character.Position, character.Rotation, false, player.ActionsLocked));
    }

    // A dead player stays where they fell.
    public void Replay(TestClient client)
    {
        if (client.Game.ActiveScenario is null || client.Game.Player is not { } player || steps.Count == 0) return;
        if (player.Dead)
        {
            client.Fake.PlayerInput.MovementInputActive = false;
            return;
        }
        var step = At(client.Game.Events.Elapsed);
        var character = client.Fake.BattleCharas.Player;
        character.Position = step.Position;
        character.Rotation = step.Rotation;
        client.Fake.PlayerInput.MovementInputActive = step.Walking;
        MarkAsTheBotWas(client, player);
    }

    private const float SignPressSeconds = 0.5f;

    // The strat marks a bot and leaves a person to mark themselves: the walk only fits the sign it
    // was recorded with.
    private void MarkAsTheBotWas(TestClient client, SimPlayer player)
    {
        var now = client.Game.Events.Elapsed;
        foreach (var (clock, sign) in signs)
            if (now >= clock && now < clock + SignPressSeconds && client.Game.World.Party.SignOn(player) != sign)
                PlayerMacro.Press(player, sign);
    }

    // The last step at or before `clock`; the first, before any.
    public Step At(float clock) => steps[IndexAt(clock)];

    // Whether the seat could act throughout [from, to].
    public bool FreeToAct(float from, float to)
    {
        for (var i = IndexAt(from); i < steps.Count && steps[i].Clock <= to + ClockSlack; i++)
            if (steps[i].ActionsLocked) return false;
        return true;
    }

    private int IndexAt(float clock)
    {
        var lo = 0;
        var hi = steps.Count - 1;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (steps[mid].Clock <= clock + ClockSlack) lo = mid;
            else hi = mid - 1;
        }
        return lo;
    }
}

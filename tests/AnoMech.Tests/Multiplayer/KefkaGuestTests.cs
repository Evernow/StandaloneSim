using System.Numerics;
using AnoMech.Core.Game.Party;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.Scenarios;
using AnoMech.Core.SimObjects;
using AnoMech.Core.UserActions;
using AnoMech.Scenarios;
using AnoMech.Scenarios.Umad.P5Kefka;
using FFXIVClientStructs.FFXIV.Client.Game;
using static AnoMech.Core.Game.Party.PartyRole;
using static AnoMech.Scenarios.Umad.UmadConstants;

namespace AnoMech.Tests;

// P5 Kefka with a person on a client of their own, who goes where the strat has their seat and presses their own buttons.
public class KefkaGuestTests
{
    private const uint HallowedGround = 30;
    private const float HoleRadius = 8f, Out = 13.5f;

    private static IEnumerable<int> Strats => Enumerable.Range(0, 3);

    // `person`: the one seat nobody but `does` presses anything for. The other client is a bot's.
    private static MultiplayerRun Play(int strat, UmadP5Part part, PartyRole host, PartyRole guest, PartyRole person, Action<TestClient, float> does, float? stopAt = null)
    {
        // Only the host works out where the strat has a person's seat.
        TestClient? leader = null;
        var link = TestRelay.Perfect with { Name = "100 ms ping", UploadLatency = 0.05, DownloadLatency = 0.05, DownloadJitter = 0.0125 };
        var run = MultiplayerRun.Play(typeof(UmadP5KefkaScenario), strat, 1, new PlayerSeat(host, BotControlled: host != person), [new PlayerSeat(guest, BotControlled: guest != person)], peerLink: link, stopAt: stopAt,
            start: new StartPick((int)part, AfterStart.Stop), beforeFrame: client =>
            {
                if (client.IsHost) leader = client;
                if (client.Seat != person || client.Game.ActiveScenario is null || client.Game.World.Party.Player is not { } me) return;
                if (me.IsAlive() && leader?.Game.World.Party.Get(person)?.StratPath is { } path) me.SetPosition(path.Position);
                does(client, client.Game.World.Events.Elapsed);
            });
        Assert.That(run.Failure, Is.Null);
        return run;
    }

    private static string Deaths(MultiplayerRun run) => string.Join(", ", run.Deaths.Select(d => $"{d.Role}: {d.Cause} at {d.Time:F1}s"));

    // Once, when the run's clock passes each of these times.
    private static Action<TestClient, float> At(params (float Time, Action<TestClient> Press)[] presses)
    {
        var done = 0;
        return (client, time) =>
        {
            if (done < presses.Length && time >= presses[done].Time) presses[done++].Press(client);
        };
    }

    private static void Provoke(TestClient client)
        => JobActions.ApplyEffects(client.Game.World.Party.Player!, JobActions.Provoke, (ulong)client.Game.World.Children.OfType<SimEnemy>().First(e => e.BNpcBaseId == BNpcBaseId.KefkaP5).GameObjectId, Random.Shared);

    private static void TurnInvulnerable(TestClient client)
    {
        var me = client.Game.World.Party.Player!;
        JobActions.ApplyEffects(me, HallowedGround, (ulong)me.GameObjectId, Random.Shared);
    }

    private static void BreakTheLimit(TestClient client)
    {
        var me = client.Game.World.Party.Player!;
        var (limitBreak, target) = (LimitBreakHandler.ActionId(me.ClassJob, 3), (ulong)me.GameObjectId);
        client.Fake.UserActions.Act(new PlayerAction(PlayerActionStep.Resolved, ActionType.Action, limitBreak, target));
        JobActions.ApplyEffects(me, limitBreak, target, Random.Shared);
        LimitBreakHandler.Resolve(client.Game.World, me, limitBreak, 3, LimitBreakHandler.Aim(me, null, null));
    }

    // The marks come 8 s into the run and go off 6.1 s later; the swings he takes alone follow.
    [Test]
    public void AGuestsProvokeAndInvulnerabilityAreWhatTheOrchestraNeeds([ValueSource(nameof(Strats))] int strat, [Values] bool provokes)
    {
        var run = Play(strat, UmadP5Part.OrchestraOne, MainTank, OffTank, OffTank, At((provokes ? 9f : 999f, Provoke), (12.5f, TurnInvulnerable)));
        if (provokes) Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
        else Assert.That(run.Deaths.Select(d => d.Role), Does.Contain(MainTank), () => Deaths(run));
    }

    // A bot melee would press it for a caster who doesn't.
    [TestCase(MeleeDpsA, true)]
    [TestCase(MeleeDpsA, false)]
    [TestCase(CasterDps, true)]
    public void AGuestsOwnLimitBreakBeatsHimBeforeTheEnrage(PartyRole guest, bool presses)
    {
        var run = Play(0, UmadP5Part.Forsaken, ShieldHealer, guest, guest, At((presses ? 46.1f : 999f, BreakTheLimit)));
        if (presses) Assert.That(run.Deaths, Is.Empty, () => Deaths(run));
        else Assert.That(run.Deaths.Select(d => d.Role).Distinct(), Is.EquivalentTo(PerRole.All), () => Deaths(run));
    }

    // The first two holes open 17.1 s into the run. Whoever falls lies on floor that never breaks, not over the hole in the middle.
    [Test]
    public void WhoeverFallsInForsakenIsPutBackOnTheFloor([Values] bool guestFalls)
    {
        const float overTheHoleAt = 18f, fallsAt = 18.4f, putBackBy = 18.6f;
        var lies = new List<Vector3>();
        var drops = At((fallsAt, client => client.Game.World.Party.Player!.SetPosition(new Vector3(0f, -10f, 0f))));
        var run = Play(0, UmadP5Part.Forsaken, guestFalls ? MeleeDpsA : MeleeDpsB, guestFalls ? MeleeDpsB : MeleeDpsA, MeleeDpsB, (client, time) =>
        {
            if (time is >= overTheHoleAt and < fallsAt) client.Game.World.Party.Player!.SetPosition(Vector3.Zero);
            drops(client, time);
            if (time > putBackBy) lies.Add(client.Game.World.Coordinates.ToLocal(client.Fake.BattleCharas.LocalPlayer.Position));
        }, stopAt: 22f);
        Assert.That(run.Deaths.Select(d => (d.Role, d.Cause)), Does.Contain((MeleeDpsB, "Fell off the arena")), () => Deaths(run));
        Assert.That(lies, Is.Not.Empty);
        Vector3[] breaks = [.. from x in new[] { -Out, 0f, Out } from z in new[] { -Out, 0f, Out } select new Vector3(x, 0f, z)];
        Assert.That(lies.Where(at => at.Y < -0.5f || breaks.Any(hole => Vector3.Distance(hole, at) < HoleRadius)), Is.Empty);
    }
}
